using System.Globalization;
using System.Text.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Rules;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Kmh;

/// <summary>KMH kurtarma (İP5-4). Bölüm: <c>Kmh</c>.</summary>
public sealed class KmhOptions
{
    public const string SectionName = "Kmh";

    /// <summary>Bundan küçük kazançlı öneri gösterilmez (TL).</summary>
    public decimal MinGain { get; set; } = 10m;

    /// <summary>Öneriden sonra kazancın sayıldığı süre (gün).</summary>
    public int RecommendationWindowDays { get; set; } = 3;

    /// <summary>Tahmin–tahakkuk karşılaştırmasının ve ödenen faiz toplamının geriye bakış süresi (ay).</summary>
    public int HistoryMonths { get; set; } = 12;

    /// <summary>Açık öneri tekrar gösterilirken KMH borcu ya da kaynak bakiye bundan fazla (göreli) değiştiyse tutarlar güncellenir.</summary>
    public decimal RecommendationUpdateThreshold { get; set; } = 0.10m;
}

/// <param name="Approximate">Tahmin yaklaşık: dönemde bakiye görüntüsü uyuşmazlığı var ya da dönem verimizin başladığı günden önce
/// başlıyor (<paramref name="Note"/>).</param>
/// <param name="Note">Dönemin bir kısmı verimizden önce: o günler bilinmiyor, tahmin verinin ilk gününden. Yoksa null.</param>
public sealed record KmhPeriodDto(
    DateOnly From, DateOnly To, int NegativeDays, decimal AverageNegative, decimal MonthlyRate, decimal Interest, decimal Taxes,
    decimal Total, bool Approximate, string? Note = null);

/// <param name="Actual">Bankanın aynı dönem için işlediği faiz + BSMV + KKDF (tahakkuk satırları); yoksa null.</param>
public sealed record KmhHistoryDto(KmhPeriodDto Estimate, decimal? ActualInterest, decimal? ActualTaxes, decimal? Actual);

public sealed record KmhStepDto(Guid AccountId, string AccountName, string BankName, decimal Amount, bool Fast, string Text);

/// <param name="Kind"><see cref="KmhRescueKind"/>; <c>hidden</c> ise mobil göstermez.</param>
/// <param name="RecommendationId">Gösterilen aktarım önerisinin kimliği (kazanç kaydı buna bağlanır).</param>
public sealed record KmhRescueDto(
    [property: ValuesFrom(typeof(KmhRescueKind))] string Kind, Guid? RecommendationId, decimal Transfer, DateOnly Horizon, int Days, bool HorizonAssumed, decimal InterestIfNothing,
    decimal Gain, IReadOnlyList<KmhStepDto> Steps, string Explanation);

/// <param name="Balance">Güncel bakiye (eksi: KMH kullanımı).</param>
/// <param name="Current">Bankanın son tahakkukundan bugüne işleyen tahmini faiz.</param>
/// <param name="ApproximateReason">Geriye kurulan bakiye bankanın bakiye görüntüsüyle uyuşmadı (eksik hareket olabilir).</param>
/// <summary>Son 12 ayda ödenen KMH faizi (faiz + BSMV + KKDF).</summary>
/// <param name="Source"><c>bank</c>: bankanın faiz satırlarından; <c>estimate</c>: hesapta faiz satırı yok, gün sonu bakiyelerinden tahmin.</param>
public sealed record KmhPaidDto(DateOnly From, DateOnly To, decimal Interest, decimal Taxes, decimal Total, string Source, bool Approximate);

/// <param name="NegativeStreakDays">Bugünle biten kesintisiz eksi gün sayısı (gün sonu bakiyesiyle; faiz satırı bölmez).</param>
public sealed record KmhAccountDto(
    Guid AccountId, string BankName, string AccountName, decimal Balance, decimal KmhUsed, bool InKmh, KmhPeriodDto Current,
    IReadOnlyList<KmhHistoryDto> History, KmhPaidDto Paid, KmhRescueDto? Rescue, string? ApproximateReason, string Explanation,
    int NegativeStreakDays = 0);

/// <param name="InKmh">Şu an KMH'de olan hesaplar.</param>
/// <param name="PastUse">Şu an KMH'de değil, son 12 ayda kullanılmış (gün sonunda eksi ya da faiz satırı).</param>
/// <param name="PaidTotal">Bütün hesaplarda son 12 ayda ödenen KMH faizi; <paramref name="PaidIncludesEstimate"/> ise en az bir hesap tahmin.</param>
public sealed record KmhOverviewDto(
    IReadOnlyList<KmhAccountDto> InKmh, IReadOnlyList<KmhAccountDto> PastUse, decimal PaidTotal, bool PaidIncludesEstimate, string Formula,
    bool ParametersApproximate);

/// <summary>KMH kullanımı, tahmini faiz ve kurtarma önerisi; gösterilen aktarım önerisi kaydedilir (kazanç için).</summary>
public sealed record GetKmhQuery(Guid UserId) : IRequest<KmhOverviewDto>;

internal static class KmhData
{
    public const string AccrualIslTur = "UCRET_KOMISYON_FAIZ";

    public static bool IsAccrual(string? islTur, string? description) =>
        islTur == AccrualIslTur && Words(description).Contains("FAIZ");

    public static bool IsAccrualTax(string? description) => Words(description).Overlaps(["BSMV", "KKDF"]);

    private static HashSet<string> Words(string? description) =>
        DescriptionNormalizer.Normalize(description).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();

    /// <summary>
    /// KMH'li hesaplar (limit tutarı ÖHVPS'te yok, yalnız ipuçları): <c>hspTip=KREDILI_MEVDUAT_HESABI</c>, son bakiyede
    /// <c>kulKrdTtr</c> &gt; 0 ya da <c>krdHsp</c> (<c>krdDhlGstr</c>) gelmesi, geçmişte eksi bakiye görüntüsü ya da bankanın KMH faiz satırı.
    /// </summary>
    public static async Task<HashSet<Guid>> KmhAccountsAsync(IAppDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var byFields = await (
            from a in db.Accounts.AsNoTracking()
            where ids.Contains(a.Id)
            let last = db.BalanceSnapshots.Where(x => x.AccountId == a.Id).OrderByDescending(x => x.BkyZmn).FirstOrDefault()
            where a.HspTip == "KREDILI_MEVDUAT_HESABI" || (last != null && (last.KulKrdTtr > 0 || last.KrdDhlGstr != null))
                  || db.BalanceSnapshots.Any(x => x.AccountId == a.Id && x.BkyTtr < 0)
            select a.Id).ToListAsync(ct);
        var accruals = (await db.Transactions.AsNoTracking().Where(t => ids.Contains(t.AccountId) && t.IslTur == AccrualIslTur)
                .Select(t => new { t.AccountId, t.IslTur, t.DescriptionRaw }).ToListAsync(ct))
            .Where(t => IsAccrual(t.IslTur, t.DescriptionRaw)).Select(t => t.AccountId);
        return byFields.Concat(accruals).ToHashSet();
    }

    public sealed record Row(Guid Id, DateTimeOffset At, decimal Amount, string Direction, string? IslTur, string? Description, int? CategoryId);

    public static BalanceMove Move(Row r) =>
        new(r.Id, r.At, r.Direction == "A" ? r.Amount : r.Direction == "B" ? -r.Amount : 0, IsAccrual(r.IslTur, r.Description));

    public static async Task<List<Row>> RowsAsync(IAppDbContext db, Guid accountId, DateTimeOffset since, CancellationToken ct) =>
        await db.Transactions.AsNoTracking().Where(t => t.AccountId == accountId && t.OccurredAt >= since)
            .Select(t => new Row(t.Id, t.OccurredAt, t.Amount, t.Direction, t.IslTur, t.DescriptionRaw, t.CategoryId))
            .ToListAsync(ct);
}

public sealed class GetKmhHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<KmhOptions> options, ILogger<GetKmhHandler> logger)
    : IRequestHandler<GetKmhQuery, KmhOverviewDto>
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<KmhOverviewDto> Handle(GetKmhQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = KmhCalculator.DayOf(now);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var o = options.Value;

        var accounts = await (
            from a in db.Accounts.AsNoTracking()
            join b in db.Banks on a.HhsKod equals b.HhsKod
            where a.UserId == request.UserId && a.IsActive && a.ParaBirimi == "TRY"
                  && (a.HspTip == null || AccountSources.AccountTypes.Contains(a.HspTip))
            let last = db.BalanceSnapshots.Where(x => x.AccountId == a.Id).OrderByDescending(x => x.BkyZmn).FirstOrDefault()
            where last != null
            select new { a.Id, a.ConsentId, a.HhsKod, Name = a.KisaAd ?? a.UrunAdi ?? "Hesap", BankName = b.Name, last!.BkyTtr, last.KulKrdTtr, last.BkyZmn })
            .ToListAsync(ct);
        // Verinin kesintisiz başladığı an (rızanın başlangıcı değil, başarılı senkron pencereleri). Hesap satırı rızaya bağlı ve
        // hareketler yalnız bu hesap satırından okunur; satır izin yenilenince yeni izne taşındığı için (D23) kapsama o bankadaki bütün
        // izinlerin pencerelerinden.
        var dataFrom = await SyncService.CoverageFromAsync(db, accounts.Select(a => a.ConsentId).Distinct().ToList(), ct);

        var historyFrom = new DateOnly(today.Year, today.Month, 1).AddMonths(-o.HistoryMonths);
        var since = KmhCalculator.StartOf(historyFrom.AddMonths(-1));
        var result = new List<KmhAccountDto>();
        List<CardState>? cardStates = null;
        foreach (var a in accounts)
        {
            var rows = await KmhData.RowsAsync(db, a.Id, since, ct);
            var moves = rows.Select(KmhData.Move).ToList();
            var accruals = rows.Where(r => KmhData.IsAccrual(r.IslTur, r.Description))
                .GroupBy(r => KmhCalculator.DayOf(r.At)).OrderBy(g => g.Key).ToList();
            var inKmh = a.BkyTtr < 0 || (a.KulKrdTtr ?? 0) > 0;
            var lastAccrual = accruals.Count > 0 ? accruals[^1].Key : (DateOnly?)null;
            var currentFrom = lastAccrual is { } la && la < today ? la.AddDays(1) : new DateOnly(today.Year, today.Month, 1);

            var firstDay = KmhCalculator.DayOf(since);
            var eod = KmhCalculator.EndOfDay(a.BkyTtr, a.BkyZmn, moves, firstDay, today);
            if (!inKmh && !eod.Any(kv => kv.Key >= historyFrom && kv.Value < 0) && accruals.Count == 0) continue;

            // Kontrol noktaları: bankanın bakiye görüntüleri, geriye kurulan bakiyeyle.
            var snapshots = await db.BalanceSnapshots.AsNoTracking().Where(s => s.AccountId == a.Id && s.BkyZmn >= since)
                .Select(s => new BalanceCheckpoint(s.BkyZmn, s.BkyTtr)).ToListAsync(ct);
            var mismatches = KmhCalculator.Check(a.BkyTtr, a.BkyZmn, moves, snapshots)
                .Where(c => Math.Abs(c.Difference) > KmhCalculator.CheckpointTolerance).ToList();
            foreach (var m in mismatches)
                logger.LogWarning("KMH hesap {AccountId}: {At} bakiye görüntüsü geriye kurulan bakiyeden {Difference} TL farklı (eksik hareket olabilir)",
                    a.Id, m.Checkpoint.At, m.Difference);
            var mismatchDays = mismatches.Select(m => KmhCalculator.DayOf(m.Checkpoint.At)).ToList();
            bool Approx(DateOnly from, DateOnly to) => mismatchDays.Any(d => d >= from && d <= to);

            // Dönem verimizin ilk gününden önce başlıyorsa önceki günlerin bakiyesi bilinmez (geriye kurulan bakiye orada ilk günün
            // açılışını tekrarlar ve sabah gelmeyen hareketler yüzünden o da yanlış olabilir): tahmin ilk günden, dönem yaklaşık.
            // İlk günün gün sonu doğrudur (sonrasındaki bütün hareketler elimizde). Bakiye görüntüsü uyuşmazlığı değildir:
            // ApproximateReason'a girmez, loglanmaz.
            var firstDataDay = dataFrom.TryGetValue(a.ConsentId, out var df) ? KmhCalculator.DayOf(df) : (DateOnly?)null;
            (KmhPeriodEstimate Est, string? Note) Period(DateOnly from, DateOnly to)
            {
                if (firstDataDay is not { } fd || from >= fd)
                    return (KmhCalculator.Estimate(eod, from, to, p, Approx(from, to)), null);
                var start = fd > to ? to : fd;
                var note = string.Format(Tr, "Verimiz {0:dd.MM.yyyy} tarihinde başlıyor; dönemin ilk {1} günü bilinmiyor, tahmin o günden itibaren.",
                    fd, fd.DayNumber - from.DayNumber);
                return (KmhCalculator.Estimate(eod, start, to, p, approximate: true), note);
            }

            var (current, currentNote) = Period(currentFrom, today);
            var history = new List<KmhHistoryDto>();
            for (var k = 0; k < accruals.Count; k++)
            {
                var day = accruals[k].Key;
                if (day < historyFrom) continue;
                var from = k > 0 ? accruals[k - 1].Key.AddDays(1) : new DateOnly(day.Year, day.Month, 1);
                var (est, note) = Period(from, day);
                var principal = accruals[k].Where(r => r.Direction == "B" && !KmhData.IsAccrualTax(r.Description)).Sum(r => r.Amount);
                var taxes = accruals[k].Where(r => r.Direction == "B" && KmhData.IsAccrualTax(r.Description)).Sum(r => r.Amount);
                history.Add(new KmhHistoryDto(Dto(est, note), principal, taxes, principal + taxes));
            }

            KmhRescueDto? rescue = null;
            if (inKmh && a.BkyTtr < 0)
            {
                cardStates ??= await CardStates.LoadAsync(db, request.UserId, today, p, ct);
                rescue = await RescueAsync(request.UserId, a.Id, a.HhsKod, a.BankName, a.Name, -a.BkyTtr, today, now, p, o, cardStates, ct);
            }

            var reason = mismatches.Count == 0 ? null : string.Format(Tr,
                "Geriye kurulan bakiye {0} bakiye görüntüsünde bankanınkinden 1 TL'den fazla farklı (en büyük {1:N2} TL); eksik hareket olabilir, tahmin yaklaşık.",
                mismatches.Count, mismatches.Max(m => Math.Abs(m.Difference)));
            var explanation = current.NegativeDays == 0
                ? "Bu dönemde gün sonunda eksi bakiye yok; KMH faizi işlemiyor."
                : string.Format(Tr, "{0:dd.MM.yyyy} tarihinden bu yana {1} gün gün sonunda eksi bakiye (ortalama {2:N2} TL); tahmini faiz {3:N2} TL, vergilerle {4:N2} TL.",
                    current.From, current.NegativeDays, current.AverageNegative, current.Interest, current.Total);
            // Ödenen faiz: bankanın faiz satırları (son 12 ay); hesapta hiç faiz satırı yoksa aynı süre için gün sonu tahmini.
            var paidFrom = today.AddMonths(-o.HistoryMonths).AddDays(1);
            KmhPaidDto paid;
            if (accruals.Count > 0)
            {
                var paidRows = accruals.Where(g => g.Key >= paidFrom).SelectMany(g => g).Where(r => r.Direction == "B").ToList();
                var interest = paidRows.Where(r => !KmhData.IsAccrualTax(r.Description)).Sum(r => r.Amount);
                var taxes = paidRows.Where(r => KmhData.IsAccrualTax(r.Description)).Sum(r => r.Amount);
                paid = new KmhPaidDto(paidFrom, today, interest, taxes, interest + taxes, "bank", false);
            }
            else
            {
                var (est, _) = Period(paidFrom, today);
                paid = new KmhPaidDto(paidFrom, today, est.Interest, est.Taxes, est.Total, "estimate", est.Approximate);
            }
            result.Add(new KmhAccountDto(a.Id, a.BankName, a.Name, a.BkyTtr, a.KulKrdTtr ?? 0, inKmh, Dto(current, currentNote), history, paid, rescue, reason, explanation,
                KmhCalculator.NegativeStreak(eod, today)));
        }
        await db.SaveChangesAsync(ct);
        return new KmhOverviewDto(result.Where(x => x.InKmh).ToList(), result.Where(x => !x.InKmh).ToList(), result.Sum(x => x.Paid.Total),
            result.Any(x => x.Paid.Source == "estimate"), KmhCalculator.FormulaNote(p), p.IsApproximate);
    }

    private static KmhPeriodDto Dto(KmhPeriodEstimate e, string? note = null) =>
        new(e.From, e.To, e.NegativeDays, e.AverageNegative, e.MonthlyRate, e.Interest, e.Taxes, e.Total, e.Approximate, note);

    private static bool Changed(decimal before, decimal after, KmhOptions o) =>
        before == 0 ? after != 0 : Math.Abs(after - before) / Math.Abs(before) > o.RecommendationUpdateThreshold;

    private Task<bool> TransferSinceAsync(Guid accountId, DateTimeOffset since, CancellationToken ct) =>
        db.Transactions.AnyAsync(t => t.AccountId == accountId && t.Direction == "A" && t.OccurredAt >= since && t.CategoryId == OwnTransfer, ct);

    private static readonly int OwnTransfer = CategoryCatalog.IdOf("kendi-hesaplari-arasi");

    private async Task<KmhRescueDto> RescueAsync(Guid userId, Guid accountId, string hhsKod, string bankName, string name, decimal debt,
        DateOnly today, DateTimeOffset now, FinancialParameters p, KmhOptions o, List<CardState> cardStates, CancellationToken ct)
    {
        var buffer = await db.UserSettings.AsNoTracking().Where(x => x.UserId == userId).Select(x => (decimal?)x.SafetyBuffer)
            .FirstOrDefaultAsync(ct) ?? UserSettings.DefaultSafetyBuffer;
        var assumedHorizon = today.AddDays(KmhRescuePlanner.DefaultHorizonDays);
        // Önce gelir günü (KMH'deki hesaba), sonra yükümlülükler o güne kadar.
        var (first, _) = await AccountSources.LoadAsync(db, userId, cardStates, null, today, assumedHorizon, assumedHorizon, ct);
        var income = first.Single(x => x.AccountId == accountId).Incomes.OrderBy(i => i.Date).FirstOrDefault();
        var horizon = income?.Date ?? assumedHorizon;
        var (sources, unattributed) = await AccountSources.LoadAsync(db, userId, cardStates, null, today, horizon, horizon, ct);

        var plan = KmhRescuePlanner.Plan(new KmhRescueInput(debt, hhsKod, bankName, name, today, income?.Date, income?.Amount ?? 0, income?.Name,
            buffer, unattributed, sources.Where(s => s.AccountId != accountId).ToList(), o.MinGain), p);

        Guid? id = null;
        if (plan.Kind == KmhRescueKind.Transfer)
        {
            // Pencere ilk gösterimden sayılır; tekrar gösterimde kimlik aynı kalır.
            var windowStart = now.AddDays(-o.RecommendationWindowDays);
            var sourceBalance = sources.Where(s => s.AccountId != accountId && s.KmhUsed == 0 && s.Balance > 0).Sum(s => s.Balance);
            var open = await db.KmhRecommendations.Where(r => r.AccountId == accountId && r.Status == KmhRecommendationStatus.Open && r.ShownAt >= windowStart)
                .OrderByDescending(r => r.ShownAt).FirstOrDefaultAsync(ct);
            if (open is null)
            {
                open = new KmhRecommendation
                {
                    Id = Guid.NewGuid(), UserId = userId, AccountId = accountId, ShownAt = now, KmhDebt = debt, TransferAmount = plan.Transfer,
                    HorizonDate = plan.Horizon, Days = plan.Days, ExpectedGain = plan.Gain, SourceBalance = sourceBalance,
                };
                db.KmhRecommendations.Add(open);
            }
            else if ((Changed(open.KmhDebt, debt, o) || Changed(open.SourceBalance, sourceBalance, o))
                     && !await TransferSinceAsync(accountId, open.ShownAt, ct))
            {
                // Kazanç kaydının üst sınırı güncel öneri; öneriye uyan aktarım geldiyse tutar değişmez (borcun azalması kazancı küçültmesin).
                (open.KmhDebt, open.TransferAmount, open.HorizonDate, open.Days, open.ExpectedGain, open.SourceBalance, open.UpdatedAt) =
                    (debt, plan.Transfer, plan.Horizon, plan.Days, plan.Gain, sourceBalance, now);
            }
            id = open.Id;
        }
        return new KmhRescueDto(plan.Kind, id, plan.Transfer, plan.Horizon, plan.Days, plan.HorizonAssumed, plan.InterestIfNothing, plan.Gain,
            plan.Steps.Select(s => new KmhStepDto(s.AccountId, s.AccountName, s.BankName, s.Amount, s.Transfer, s.Text)).ToList(), plan.Explanation);
    }
}

/// <summary>
/// Önlenen KMH faizi (İP5-4): açık öneriden sonraki pencere içinde KMH'deki hesaba kullanıcının kendi hesabından gelen
/// (<c>kendi-hesaplari-arasi</c>) ve borcu azaltan aktarım varsa kazanç = önerinin kazancı × azalan / önerilen (en çok önerinin
/// kazancı); maaş, kişiden gelen para vb. sayılmaz. Öneri başına bir kez; pencere geçince öneri kapanır. Kategorizasyondan sonra çalışır.
/// </summary>
public sealed class KmhSavingsEvaluator(IAppDbContext db, TimeProvider clock, IOptions<KmhOptions> options)
{
    private static readonly int OwnTransfer = CategoryCatalog.IdOf("kendi-hesaplari-arasi");

    public async Task<int> RunAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var window = TimeSpan.FromDays(options.Value.RecommendationWindowDays);
        var open = await db.KmhRecommendations.Where(r => r.UserId == userId && r.Status == KmhRecommendationStatus.Open).ToListAsync(ct);
        var written = 0;
        foreach (var rec in open)
        {
            var end = rec.ShownAt + window;
            var anchor = await db.BalanceSnapshots.AsNoTracking().Where(s => s.AccountId == rec.AccountId)
                .OrderByDescending(s => s.BkyZmn).FirstOrDefaultAsync(ct);
            var rows = anchor is null ? [] : await KmhData.RowsAsync(db, rec.AccountId, rec.ShownAt.AddDays(-1), ct);
            var moves = rows.Select(KmhData.Move).ToList();
            var transfers = rows.Where(r => r.Direction == "A" && r.CategoryId == OwnTransfer && r.At >= rec.ShownAt && r.At <= end)
                .OrderBy(r => r.At).ToList();

            decimal reduced = 0;
            var used = new List<Guid>();
            foreach (var t in transfers)
            {
                var before = KmhCalculator.BalanceAt(anchor!.BkyTtr, anchor.BkyZmn, moves, t.At.AddTicks(-1));
                var cut = Math.Min(t.Amount, Math.Max(0, -before));
                if (cut <= 0) continue;
                reduced += cut;
                used.Add(t.Id);
            }

            if (reduced > 0)
            {
                var share = rec.TransferAmount > 0 ? Math.Min(1, reduced / rec.TransferAmount) : 0;
                var saved = Math.Round(rec.ExpectedGain * share, 2, MidpointRounding.AwayFromZero);
                var ev = new SavingsEvent
                {
                    Id = Guid.NewGuid(), UserId = userId, Type = "kmh", AmountSaved = saved, AlertId = rec.AlertId, DetectedAt = now,
                    Evidence = JsonSerializer.Serialize(new
                    {
                        recommendationId = rec.Id, transactionIds = used, reduced, recommended = rec.TransferAmount, days = rec.Days,
                        horizon = rec.HorizonDate,
                    }),
                };
                db.SavingsEvents.Add(ev);
                (rec.Status, rec.SavingsEventId, rec.ClosedAt) = (KmhRecommendationStatus.Realized, ev.Id, now);
                written++;
            }
            else if (now > end)
                (rec.Status, rec.ClosedAt) = (KmhRecommendationStatus.Expired, now);
        }
        await db.SaveChangesAsync(ct);
        return written;
    }
}
