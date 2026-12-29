using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Consents;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinCopilot.Application.Sync;

/// <summary>
/// Bankadan veri çekme. Çalıştırma türleri:
/// <list type="bullet">
/// <item>İlk yükleme (backfill): bağlanınca, PSU-Initiated=E, rızanın izin verdiği geçmiş (≤12 ay), 30 günlük pencereler.</item>
/// <item>Zamanlı (scheduled): günde 4 kez, PSU-Initiated=H, son 24 saat; rıza başına günde en fazla 4 (TR günü).</item>
/// <item>Kullanıcı yenilemesi (user_refresh): kullanıcı uygulamadayken, PSU-Initiated=E, son başarılı senkrondan bugüne;
/// Worker kapalıyken oluşan, 24 saati aşan boşlukları kapatır.</item>
/// <item>Olay (event): BAKIYE olayında tek hesabın bakiyesi.</item>
/// </list>
/// Hata sınıflandırması: kota/iptal/4xx → kaydedilir, tekrar denenmez; ağ ve 5xx → kaydedilir ve fırlatılır (Hangfire yeniden dener).
/// </summary>
public sealed class SyncService(
    IAppDbContext db,
    IHhsClient hhs,
    ConsentService consents,
    BankDataWriter writer,
    ProvisionSettler provisions,
    IEnrichmentRequester enrichment,
    TimeProvider clock,
    ILogger<SyncService> logger)
{
    public const int DailySystemQuota = 4;
    public const int PageSize = 100;
    /// <summary>Kart hareketlerinde sayfa başına en fazla 100 kayıt (Tablo 24).</summary>
    public const int CardPageSize = 100;
    public static readonly TimeSpan PsuWindow = TimeSpan.FromDays(30);
    public static readonly TimeSpan SystemWindow = TimeSpan.FromHours(24);

    public Task<string> BackfillAsync(Guid consentId, CancellationToken ct) =>
        RunAsync(consentId, SyncKind.Backfill, (s, start, end, plan) => FetchAsync(s, start, end, plan, ct), ct);

    public Task<string> ScheduledSyncAsync(Guid consentId, CancellationToken ct) =>
        RunAsync(consentId, SyncKind.Scheduled, (s, start, end, plan) => FetchAsync(s, start, end, plan, ct), ct);

    /// <summary>Kullanıcı tetikli yenileme: son başarılı senkronun ulaştığı andan bugüne (PSU-Initiated=E).</summary>
    public Task<string> UserRefreshAsync(Guid consentId, CancellationToken ct) =>
        RunAsync(consentId, SyncKind.UserRefresh, (s, start, end, plan) => FetchAsync(s, start, end, plan, ct), ct);

    /// <summary>Yenileme penceresi, boşluk kaçmasın diye bu kadar geriden başlar (tekrar gelen işlemler tekilleşir).</summary>
    public static readonly TimeSpan RefreshOverlap = TimeSpan.FromHours(1);

    /// <summary>İşlem verisini taşıyan senkron türleri (olay senkronu sadece bakiye çeker, sayılmaz).</summary>
    private static readonly string[] DataSyncKinds = [SyncKind.Backfill, SyncKind.Scheduled, SyncKind.UserRefresh];

    /// <summary>
    /// Bu rızanın verisi hangi ana kadar <b>kesintisiz</b> eksiksiz. Başarılı veri senkronlarının pencereleri, rızanın
    /// başından (ilk yükleme veya kullanıcı yenilemesi) başlayarak birbirine değdiği sürece zincirlenir; ilk boşlukta durur.
    /// Pencere sonlarının en büyüğü yeterli değildir: boşluktan sonraki bir zamanlı senkron (son 24 saat) boşluğu gizlerdi.
    /// Başarısız/yarım kalan çalıştırmalar sayılmaz. Kapsama hiç başlamadıysa null.
    /// </summary>
    public async Task<DateTimeOffset?> SyncedUntilAsync(Guid consentId, CancellationToken ct) =>
        (await SyncedUntilAsync(db, [consentId], ct)).TryGetValue(consentId, out var until) ? until : null;

    public static async Task<Dictionary<Guid, DateTimeOffset>> SyncedUntilAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> consentIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, DateTimeOffset>();
        foreach (var g in (await WindowsAsync(db, consentIds, ct)).GroupBy(w => w.ConsentId))
            if (ContiguousEnd(g) is { } end)
                result[g.Key] = end;
        return result;
    }

    /// <summary>
    /// Rızanın verisi hangi andan beri <b>kesintisiz</b> elimizde: kesintisiz kapsamayı başlatan senkronun (ilk yükleme ya da
    /// kullanıcı yenilemesi) penceresinin başı. Rızanın kendi başlangıcı değil, gerçekten çekilen veri (bkz. <see cref="ContiguousStart"/>).
    /// </summary>
    public static async Task<Dictionary<Guid, DateTimeOffset>> SyncedFromAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> consentIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, DateTimeOffset>();
        foreach (var g in (await WindowsAsync(db, consentIds, ct)).GroupBy(w => w.ConsentId))
            if (ContiguousStart(g) is { } start)
                result[g.Key] = start;
        return result;
    }

    /// <summary>
    /// D23: bankanın satırları izin yenilenince (ya da yeniden bağlanınca) yeni izne taşınır; verinin kapsaması o kullanıcının o
    /// bankadaki bütün izinlerinin pencerelerinden. "Son eşitleme" (<see cref="SyncedUntilAsync(IAppDbContext, IReadOnlyCollection{Guid}, CancellationToken)"/>
    /// yerine) ve KMH'nin veri başlangıcı bunu kullanır; kullanıcı yenilemesinin kaldığı yer rızanın kendi pencerelerinden kalır.
    /// </summary>
    public static async Task<Dictionary<Guid, DateTimeOffset>> CoverageUntilAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> consentIds, CancellationToken ct) =>
        await CoverageAsync(db, consentIds, ContiguousEnd, ct);

    /// <inheritdoc cref="CoverageUntilAsync"/>
    public static async Task<Dictionary<Guid, DateTimeOffset>> CoverageFromAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> consentIds, CancellationToken ct) =>
        await CoverageAsync(db, consentIds, ContiguousStart, ct);

    private static async Task<Dictionary<Guid, DateTimeOffset>> CoverageAsync(IAppDbContext db, IReadOnlyCollection<Guid> consentIds,
        Func<IEnumerable<SyncWindow>, DateTimeOffset?> pick, CancellationToken ct)
    {
        var owners = await db.Consents.AsNoTracking().Where(c => consentIds.Contains(c.Id)).Select(c => new { c.Id, c.UserId, c.HhsKod }).ToListAsync(ct);
        var users = owners.Select(o => o.UserId).Distinct().ToList();
        var siblings = await db.Consents.AsNoTracking().Where(c => users.Contains(c.UserId)).Select(c => new { c.Id, c.UserId, c.HhsKod }).ToListAsync(ct);
        var windows = (await WindowsAsync(db, siblings.Select(s => s.Id).ToList(), ct)).ToLookup(w => w.ConsentId);
        var result = new Dictionary<Guid, DateTimeOffset>();
        foreach (var o in owners)
        {
            var all = siblings.Where(s => s.UserId == o.UserId && s.HhsKod == o.HhsKod).SelectMany(s => windows[s.Id]);
            if (pick(all) is { } at) result[o.Id] = at;
        }
        return result;
    }

    private static Task<List<SyncWindow>> WindowsAsync(IAppDbContext db, IReadOnlyCollection<Guid> consentIds, CancellationToken ct) =>
        db.SyncJobs.AsNoTracking()
            .Where(j => consentIds.Contains(j.ConsentId) && j.Status == SyncStatus.Succeeded
                        && DataSyncKinds.Contains(j.Resource) && j.WindowStart != null && j.WindowEnd != null)
            .Select(j => new SyncWindow(j.ConsentId, j.Resource, j.WindowStart!.Value, j.WindowEnd!.Value))
            .ToListAsync(ct);

    public sealed record SyncWindow(Guid ConsentId, string Kind, DateTimeOffset Start, DateTimeOffset End);

    /// <summary>Kesintisiz kapsamanın sonu. Kapsama, rızanın başından çeken bir kullanıcı tetikli senkronla başlamalı.</summary>
    public static DateTimeOffset? ContiguousEnd(IEnumerable<SyncWindow> windows) => Contiguous(windows)?.End;

    /// <summary>
    /// Kesintisiz kapsamanın başı: zinciri başlatan ilk yükleme/yenilemenin penceresinin başı. Pencereler birden çok rızadan
    /// gelebilir (aynı hesabın verisi izin yenilenince yeni rızayla sürer): eski rızanın penceresine değen yeni rıza, verinin
    /// başlangıcını yeni rızanın başına çekmez.
    /// </summary>
    public static DateTimeOffset? ContiguousStart(IEnumerable<SyncWindow> windows) => Contiguous(windows)?.Start;

    /// <remarks>
    /// Boşluktan sonraki zamanlı senkronlar kesintisiz sayılmaz; yeni bir ilk yükleme (yeniden bağlanan bankanın yeni izni, D23)
    /// boşluktan sonra yeni zincir başlatır ve son zincir döner.
    /// </remarks>
    private static (DateTimeOffset Start, DateTimeOffset End)? Contiguous(IEnumerable<SyncWindow> windows)
    {
        (DateTimeOffset Start, DateTimeOffset End)? chain = null;
        foreach (var w in windows.OrderBy(w => w.Start))
        {
            if (chain is { } c && w.Start <= c.End)
            {
                if (w.End > c.End)
                    chain = (c.Start, w.End);
                continue;
            }
            // Zincir yok ya da boşluk: zamanlı senkron (son 24 saat) geçmişi kapsamaz; zincir ancak ilk yükleme/yenilemeyle başlar.
            if (w.Kind is SyncKind.Backfill or SyncKind.UserRefresh)
                chain = (w.Start, w.End);
        }
        return chain;
    }

    /// <summary>
    /// BAKIYE olayı: sadece o hesabın bakiyesi (GET /hesaplar/{hspRef}/bakiye). Zamanlı senkronun kullandığı
    /// /bakiye ve /islemler kotalarına dokunmaz; işlemler bir sonraki zamanlı senkronda gelir.
    /// </summary>
    public Task<string> EventBalanceAsync(Guid consentId, string hspRef, CancellationToken ct) =>
        RunAsync(consentId, SyncKind.Event, async (s, _, _, _) =>
        {
            var account = await db.Accounts.FirstOrDefaultAsync(a => a.ConsentId == consentId && a.HspRef == hspRef && a.IsActive, ct);
            if (account is null || !s.Consent.IzinTurleri.Contains("03"))
                return;
            var balance = await CallAsync(s, a => hhs.GetBalanceAsync(a, hspRef, ct), ct);
            await writer.InsertBalancesAsync([account], [balance], "event", ct);
        }, ct);

    /// <summary>Zamanlı senkrona girecek rızalar: bağlı (K) ve token'ı olanlar.</summary>
    public async Task<IReadOnlyList<Guid>> ActiveConsentIdsAsync(CancellationToken ct) =>
        await db.Consents.Where(c => c.RizaDrm == RizaDurumu.YetkiKullanildi && c.Token != null).Select(c => c.Id).ToListAsync(ct);

    /// <summary>
    /// Bugün (TR) bu rıza için bu türde HHS'ye giden sistem tetikli çalıştırma sayısı.
    /// Zamanlı ve olay senkronları farklı HHS yollarını kullandığı için ayrı sayılır.
    /// </summary>
    public async Task<int> SystemRunsTodayAsync(Guid consentId, string kind, CancellationToken ct)
    {
        var dayStart = TurkeyTime.StartOfDay(clock.GetUtcNow());
        return await db.SyncJobs.CountAsync(j =>
            j.ConsentId == consentId && j.Resource == kind && j.PsuInitiated == "H" && j.StartedAt >= dayStart
            // Yerelde kota yüzünden hiç denenmeyenler (HTTP kodu yok) sayılmaz.
            && !(j.Status == SyncStatus.Quota && j.HttpStatus == null), ct);
    }

    private async Task<string> RunAsync(
        Guid consentId, string kind, Func<Session, DateTimeOffset, DateTimeOffset, CardPlan, Task> work, CancellationToken ct)
    {
        var consent = await db.Consents.Include(c => c.Token).FirstOrDefaultAsync(c => c.Id == consentId, ct);
        if (consent is null || consent.RizaDrm != RizaDurumu.YetkiKullanildi || consent.Token is null)
        {
            logger.LogInformation("Senkron atlandı: rıza {ConsentId} bağlı değil", consentId);
            return SyncStatus.Revoked;
        }

        var psu = kind is SyncKind.Backfill or SyncKind.UserRefresh;
        var now = clock.GetUtcNow();
        var resumeFrom = kind == SyncKind.UserRefresh ? await SyncedUntilAsync(consent.Id, ct) - RefreshOverlap : null;
        var (start, end) = Window(consent, kind, now, resumeFrom);
        var job = new SyncJob
        {
            Id = Guid.NewGuid(),
            ConsentId = consent.Id,
            Resource = kind,
            PsuInitiated = psu ? "E" : "H",
            WindowStart = kind == SyncKind.Event ? null : start,
            WindowEnd = kind == SyncKind.Event ? null : end,
            Status = SyncStatus.Running,
            StartedAt = now,
        };

        if (!psu && await SystemRunsTodayAsync(consent.Id, kind, ct) >= DailySystemQuota)
        {
            job.Status = SyncStatus.Quota;
            job.FinishedAt = now;
            db.SyncJobs.Add(job);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Senkron atlandı: rıza {ConsentId} için günlük sistem sorgu kotası dolu", consent.Id);
            return job.Status;
        }

        db.SyncJobs.Add(job);
        await db.SaveChangesAsync(ct);

        try
        {
            var session = new Session(consent, psu, await consents.GetAccessTokenAsync(consent, ct));
            await work(session, start, end, CardPeriods.PlanFor(kind, now, resumeFrom));
            job.Status = SyncStatus.Succeeded;
        }
        catch (HhsException e) when (e.IsRateExceeded)
        {
            Fail(job, SyncStatus.Quota, e);
        }
        catch (HhsException e) when (e.IsConsentRevoked)
        {
            Fail(job, SyncStatus.Revoked, e);
            await consents.SyncStatusAsync(consent, ct);
        }
        catch (HhsException e) when (e.StatusCode is >= 400 and < 500)
        {
            // Kalıcı istemci hatası: tekrar denemek aynı sonucu verir.
            Fail(job, SyncStatus.Failed, e);
            logger.LogWarning("Senkron başarısız (tekrar denenmeyecek): rıza {ConsentId}, {Status} {ErrorCode}: {Message}",
                consent.Id, e.StatusCode, e.ErrorCode, e.Message);
        }
        catch (Exception e) when (e is HhsException or HttpRequestException or TimeoutException)
        {
            Fail(job, SyncStatus.Failed, e as HhsException);
            job.ErrorCode ??= e.GetType().Name;
            job.FinishedAt = clock.GetUtcNow();
            // Yarım kalan senkron da veri yazmış olabilir (İP4-4); istek birleştirilir, Hangfire tekrarı yeniden ister.
            await enrichment.RequestAsync(consent.UserId, CancellationToken.None);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        job.FinishedAt = clock.GetUtcNow();
        // Senkron sonrası kategorizasyon (İP4-4): ayrı iş, hata vermez; yeni veri yoksa da idempotent. Senkron durumu
        // kaydedilmeden önce istenir: "senkron bitti" görünen her an için iş kuyrukta ya da bitmiştir.
        await enrichment.RequestAsync(consent.UserId, CancellationToken.None);
        await db.SaveChangesAsync(ct);
        return job.Status;
    }

    private static (DateTimeOffset Start, DateTimeOffset End) Window(
        Consent consent, string kind, DateTimeOffset now, DateTimeOffset? resumeFrom)
    {
        var end = consent.HesapIslBtsZmn is { } bts && bts < now ? bts : now;
        // Rıza aralığının başı dahil; saniye altı yuvarlama farklarına karşı 1 dk içeriden başla.
        var consentStart = (consent.HesapIslBslZmn ?? now.AddDays(-365)).AddMinutes(1);
        var start = kind switch
        {
            SyncKind.Backfill => consentStart,
            // Hiç başarılı senkron yoksa (ilk yükleme başarısız olduysa) rızanın başından.
            SyncKind.UserRefresh => resumeFrom ?? consentStart,
            _ => now - SystemWindow,
        };
        return (start < consentStart ? consentStart : start, end);
    }

    private static void Fail(SyncJob job, string status, HhsException? e)
    {
        job.Status = status;
        job.HttpStatus = e?.StatusCode;
        job.ErrorCode = e?.ErrorCode;
    }

    private async Task FetchAsync(Session s, DateTimeOffset start, DateTimeOffset end, CardPlan cardPlan, CancellationToken ct)
    {
        var izin = s.Consent.IzinTurleri.ToHashSet();
        var window = s.Psu ? PsuWindow : SystemWindow;
        int txCount = 0, cardTxCount = 0;

        IReadOnlyList<Account> accounts = [];
        if (izin.Contains("01"))
            accounts = await writer.UpsertAccountsAsync(s.Consent, await CallAsync(s, a => hhs.GetAccountsAsync(a, ct), ct), ct);

        if (izin.Contains("03") && accounts.Count > 0)
            await writer.InsertBalancesAsync(accounts, await CallAsync(s, a => hhs.GetBalancesAsync(a, ct), ct), "sync", ct);

        if (izin.Contains("04"))
        {
            foreach (var account in accounts)
            foreach (var (ws, we) in SyncWindows.Split(start, end, window))
                txCount += await AllPagesAsync(s,
                    (a, page) => hhs.GetTransactionsAsync(a, account.HspRef, new HhsWindow(ws, we), page, PageSize, ct),
                    items => writer.InsertTransactionsAsync(account, items, ct), ct);
        }

        if (izin.Contains("07"))
        {
            var cards = await writer.UpsertCardsAsync(s.Consent, await CallAsync(s, a => hhs.GetCardsAsync(a, ct), ct), ct);

            // D6: kart sorguları bu senkronun içinde (günlük 4 senkron sınırı kartları da kapsar), ayrıca sorgu yok.
            // Banka kartı detayı (yalnız dönem içi toplam) şimdilik kullanılmıyor, çekilmez.
            foreach (var card in cards.Where(c => c.KartTipi is "K" or "B"))
            {
                if (izin.Contains("08") && card.KartTipi == "K")
                    await writer.UpsertStatementAsync(card, await CallAsync(s, a => hhs.GetCardDetailAsync(a, card.KartRef, ct), ct), ct);

                if (izin.Contains("09"))
                    cardTxCount += await FetchCardPeriodsAsync(s, card, cardPlan, ct);
            }
        }

        logger.LogInformation("Senkron tamam: rıza {ConsentId} ({Psu}), {Accounts} hesap, {Tx} yeni işlem, {CardTx} yeni kart hareketi",
            s.Consent.Id, s.Psu ? "E" : "H", accounts.Count, txCount, cardTxCount);
    }

    private async Task<int> FetchCardPeriodsAsync(Session s, Card card, CardPlan plan, CancellationToken ct)
    {
        // D6: kapanmış son dönem (-1) zamanlı senkronda yalnız yeni bir kesimden sonra, bir kez.
        var closedEnd = await ExpectedClosedPeriodEndAsync(card, ct);
        var periods = CardPeriods.For(card.KartTipi, plan.History)
            .Where(d => d != -1 || !plan.LastClosedOnce || CardPeriods.ShouldFetchLastClosed(card.LastClosedPeriodEnd, closedEnd))
            .ToList();

        int added = 0;
        bool provisionFetched = false;
        foreach (var donem in periods)
        {
            try
            {
                HhsCardPeriod? period = null;
                added += await AllPagesAsync(s,
                    async (a, page) =>
                    {
                        var r = await hhs.GetCardTransactionsAsync(a, card.KartRef, donem, page, CardPageSize, ct);
                        period ??= r.Period;
                        return r.AsPage();
                    },
                    items => writer.UpsertCardTransactionsAsync(card, items, ct), ct);
                provisionFetched |= donem == CardPeriods.Provision;
                if (donem == -1 && (period?.HesapKesimTarihi ?? period?.Bitis ?? closedEnd) is { } end
                    && (card.LastClosedPeriodEnd is null || end > card.LastClosedPeriodEnd))
                {
                    card.LastClosedPeriodEnd = end;
                    await db.SaveChangesAsync(ct);
                }
            }
            catch (HhsException e) when (e.IsStatementNotCreated && donem < 0)
            {
                // Kart yeni: geçmiş dönemler yeniden eskiye sıralı, daha eski ekstre de yok.
                logger.LogInformation("Kart {KartRef}: {Donem} döneminin ekstresi yok, daha eskisi istenmiyor", card.KartRef, donem);
                break;
            }
        }

        if (card.KartTipi != "B")
        {
            var r = await provisions.RunAsync(card, provisionFetched, ct);
            if (r.Settled + r.Cancelled + r.Ambiguous > 0)
                logger.LogInformation("Kart {KartRef} provizyon: {Settled} kesinleşti, {Cancelled} iptal, {Ambiguous} belirsiz",
                    card.KartRef, r.Settled, r.Cancelled, r.Ambiguous);
        }
        return added;
    }

    /// <summary>
    /// -1 döneminin beklenen bitişi: kredi kartında son kesilen ekstre (08'den, bu senkronda az önce yazıldı), banka
    /// kartında önceki takvim ayının son günü (TR). Kredi kartının henüz ekstresi yoksa null (-1 istenmez).
    /// </summary>
    private async Task<DateOnly?> ExpectedClosedPeriodEndAsync(Card card, CancellationToken ct)
    {
        if (card.KartTipi == "B")
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(3)).DateTime);
            return new DateOnly(today.Year, today.Month, 1).AddDays(-1);
        }
        var cuts = await db.CardStatements.Where(x => x.CardId == card.Id).Select(x => (DateOnly?)x.StatementDate).ToListAsync(ct);
        return cuts.Max();
    }

    private async Task<int> AllPagesAsync<T>(
        Session s, Func<HhsAccess, int, Task<HhsPage<T>>> fetch, Func<IReadOnlyList<T>, Task<int>> write, CancellationToken ct)
    {
        int added = 0, page = 1, pages;
        do
        {
            var current = page;
            var result = await CallAsync(s, a => fetch(a, current), ct);
            added += await write(result.Items);
            pages = result.TotalPages;
        } while (++page <= pages);
        return added;
    }

    /// <summary>HHS 401 dönerse (belirteç süresi beklenenden önce bitmiş) bir kez yenileyip tekrar dener.</summary>
    private async Task<T> CallAsync<T>(Session s, Func<HhsAccess, Task<T>> call, CancellationToken ct)
    {
        try
        {
            return await call(s.Access);
        }
        catch (HhsException e) when (e.StatusCode == 401 && !s.Refreshed)
        {
            s.Refreshed = true;
            s.AccessToken = await consents.RefreshAccessTokenAsync(s.Consent, ct);
            await db.SaveChangesAsync(ct);
            return await call(s.Access);
        }
    }

    private sealed class Session(Consent consent, bool psu, string accessToken)
    {
        public Consent Consent { get; } = consent;
        public bool Psu { get; } = psu;
        public string AccessToken { get; set; } = accessToken;
        public bool Refreshed { get; set; }
        public HhsAccess Access => new(Consent.HhsKod, AccessToken, Psu);
    }
}
