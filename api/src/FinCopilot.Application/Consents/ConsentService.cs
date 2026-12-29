using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.Consents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinCopilot.Application.Consents;

public sealed record ConsentDto(
    Guid Id,
    string HhsKod,
    string BankName,
    [property: ValuesFrom(typeof(RizaDurumu))] string RizaDrm,
    string Durum,
    string GkdYontem,
    string? RizaIptDtyKod,
    string? IptalNedeni,
    IReadOnlyList<string> IzinTurleri,
    DateTimeOffset? ErisimIzniSonTrh,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    LastSyncDto? LastSync,
    DateTimeOffset? SyncedUntil);

/// <summary>Son senkron çalıştırması; mobil "veriler yükleniyor" durumunu buradan gösterir.</summary>
/// <param name="Kind">backfill / scheduled</param>
/// <param name="Status">running / succeeded / failed / quota / revoked</param>
public sealed record LastSyncDto([property: ValuesFrom(typeof(SyncKind))] string Kind, [property: ValuesFrom(typeof(SyncStatus))] string Status, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt);

/// <summary>Rıza işlemlerinin ortak parçaları. Kaydetmek (SaveChanges) çağıranın işidir.</summary>
public sealed class ConsentService(
    IAppDbContext db,
    IHhsClient hhs,
    ISecretProtector protector,
    TimeProvider clock,
    ILogger<ConsentService> logger)
{
    /// <summary>Erişim belirtecinin bitmesine bu kadar kala yenilenir.</summary>
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromMinutes(1);

    public async Task<Consent> GetOwnedAsync(Guid userId, Guid consentId, CancellationToken ct) =>
        await db.Consents.Include(c => c.Token).FirstOrDefaultAsync(c => c.Id == consentId && c.UserId == userId, ct)
        ?? throw new AppProblemException(404, "consent_not_found", "Banka bağlantısı bulunamadı.");

    /// <summary>
    /// Rızayı bankada iptal eder (ÖHVPS iptal kodu 03: kullanıcı YÖS üzerinden) ve sonucu kaydeder;
    /// bankada iptal yapıldığı için kaydetmek burada yapılır. Banka tarafında zaten bitmişse gerçek durum HHS'den alınır.
    /// </summary>
    public async Task RevokeAsync(Consent consent, CancellationToken ct)
    {
        if (consent.RizaNo is not null)
        {
            try
            {
                var accessToken = consent.RizaDrm == RizaDurumu.YetkiKullanildi
                    ? await GetAccessTokenAsync(consent, ct)
                    : null;
                await hhs.RevokeConsentAsync(consent.HhsKod, consent.RizaNo, accessToken, ct);
            }
            catch (HhsException e) when (e.IsConsentRevoked)
            {
                await SyncStatusAsync(consent, ct);
                await db.SaveChangesAsync(ct);
                return;
            }
        }

        await ApplyStatusAsync(consent, RizaDurumu.YetkiIptal, RizaIptalKodu.KullaniciYosUzerinden, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Durumu HHS'den okur (bankadan iptal, süre aşımı gibi değişiklikler için). Ayrık GKD'de kullanıcı bankanın
    /// uygulamasında onaylamışsa (Y + yetKod) token alınıp bağlantı tamamlanır.
    /// </summary>
    /// <returns>Bu çağrıda bağlantı kurulduysa (→ K) true: çağıran kaydettikten sonra ilk yüklemeyi kuyruğa atmalı.</returns>
    public async Task<bool> SyncStatusAsync(Consent consent, CancellationToken ct)
    {
        if (consent.RizaNo is null || !consent.IsActive)
            return false;

        var remote = await hhs.GetConsentAsync(consent.HhsKod, consent.RizaNo, ct);
        consent.ErisimIzniSonTrh = remote.ErisimIzniSonTrh;

        if (consent.GkdYontem == "A" && remote.RizaDrm == RizaDurumu.Yetkilendirildi && remote.YetKod is not null
            && consent.RizaDrm is RizaDurumu.YetkiBekleniyor or RizaDurumu.Yetkilendirildi)
            return await CompleteDecoupledAsync(consent, remote.YetKod, ct);

        await ApplyStatusAsync(consent, remote.RizaDrm, remote.RizaIptDtyKod, ct);
        return false;
    }

    private async Task<bool> CompleteDecoupledAsync(Consent consent, string yetKod, CancellationToken ct)
    {
        HhsToken token;
        try
        {
            token = await hhs.ExchangeAuthCodeAsync(consent.HhsKod, consent.RizaNo!, yetKod, ct);
        }
        catch (HhsException e) when (e.StatusCode == 401)
        {
            // Aynı yetKod'u başka bir süreç (olay işleyici / GET) az önce kullandı; o süreç bağlantıyı tamamlar.
            logger.LogInformation("Ayrık GKD yetKod'u zaten kullanılmış: rıza {ConsentId}", consent.Id);
            return false;
        }

        StoreTokens(consent, token);
        await ApplyStatusAsync(consent, RizaDurumu.YetkiKullanildi, null, ct);
        return true;
    }

    public async Task ApplyStatusAsync(Consent consent, string drm, string? iptalKodu, CancellationToken ct)
    {
        if (drm == RizaDurumu.YetkiKullanildi && consent.RizaDrm != drm)
        {
            await ConnectAsync(consent, iptalKodu, ct);
            return;
        }
        if (!consent.TransitionTo(drm, iptalKodu, clock.GetUtcNow()) || consent.IsActive)
            return;

        // Rıza bitti: veriler silinmez, pasifleşir (docs/veritabani.md §5). Token'lara artık gerek yok.
        await db.Accounts.Where(a => a.ConsentId == consent.Id && a.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false), ct);
        await db.Cards.Where(c => c.ConsentId == consent.Id && c.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false), ct);
        if (consent.Token is not null)
        {
            db.ConsentTokens.Remove(consent.Token);
            consent.Token = null;
        }
    }

    /// <summary>
    /// İzin bağlanıyor (→ K): önceki izinlerin devralınması (doğrudan güncellemeler), çağıranın bu izne yazdığı jeton ve K durumu
    /// tek transaction'da kaydedilir. Arada hata olursa hiçbiri yazılmaz: eski izin K, jetonu ve satırları yerinde kalır, yeni izin
    /// beklemede kalır (callback, ayrık GKD, olay ve bakım yollarının hepsi buradan geçer). Çağıranın sonraki SaveChanges'i
    /// bu değişiklikler için boştur.
    /// </summary>
    private async Task ConnectAsync(Consent consent, string? iptalKodu, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await AdoptPreviousAsync(consent, ct);
        if (!consent.TransitionTo(RizaDurumu.YetkiKullanildi, iptalKodu, clock.GetUtcNow()))
            return; // geçersiz geçiş: devralma geri alınır (commit yok)
        await db.SaveChangesAsync(ct);
        if (tx is not null)
            await tx.CommitAsync(ct);
    }

    /// <summary>
    /// D23 izin yenileme / yeniden bağlama: izin bağlanırken (→ K) aynı kullanıcının aynı bankadaki önceki izinlerinin hesap ve
    /// kart satırları bu izne taşınır (aynı HspRef / KartRef; birden çok eski satır varsa en yeni iznin satırı, eskiler
    /// birleştirilmez). Satırın kimliği değişmez, aktif olur: hareketler, düzeltmeler, düzenli kalemler, ekstreler, KMH geçmişi
    /// yerinde kalır. Bankada bu kez seçilmeyen hesap ilk yüklemede pasifleşir (BankDataWriter), silinmez. Önceki aktif izin
    /// yerelde 01 ile kapanır (banka onay anında iptal etti; olayı bundan önce ya da sonra gelebilir, sonuç aynı: o izne bağlı
    /// satır kalmadığı için pasifleştirme bir şeyi etkilemez) ve açık "izin bitiyor" uyarıları kapanır. Doğrudan güncellemeler
    /// (ExecuteUpdate) bu izin K olarak kaydedilmeden önce çalışır: tek K kuralı (ux_consents_user_bank_connected) bozulmaz.
    /// </summary>
    private async Task AdoptPreviousAsync(Consent consent, CancellationToken ct)
    {
        var previous = await db.Consents.AsNoTracking()
            .Where(c => c.UserId == consent.UserId && c.HhsKod == consent.HhsKod && c.Id != consent.Id)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.RizaDrm })
            .ToListAsync(ct);
        if (previous.Count == 0)
            return;
        var order = previous.Select(p => p.Id).ToList();
        var now = clock.GetUtcNow();

        var accounts = await db.Accounts.AsNoTracking().Where(a => order.Contains(a.ConsentId) || a.ConsentId == consent.Id)
            .Select(a => new { a.Id, a.ConsentId, Ref = a.HspRef }).ToListAsync(ct);
        var takenAccounts = accounts.Where(a => a.ConsentId == consent.Id).Select(a => a.Ref).ToHashSet();
        var moveAccounts = accounts.Where(a => a.ConsentId != consent.Id && !takenAccounts.Contains(a.Ref))
            .GroupBy(a => a.Ref).Select(g => g.MinBy(a => order.IndexOf(a.ConsentId))!.Id).ToList();
        if (moveAccounts.Count > 0)
            await db.Accounts.Where(a => moveAccounts.Contains(a.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.ConsentId, consent.Id).SetProperty(a => a.IsActive, true), ct);

        var cards = await db.Cards.AsNoTracking().Where(c => order.Contains(c.ConsentId) || c.ConsentId == consent.Id)
            .Select(c => new { c.Id, c.ConsentId, Ref = c.KartRef }).ToListAsync(ct);
        var takenCards = cards.Where(c => c.ConsentId == consent.Id).Select(c => c.Ref).ToHashSet();
        var moveCards = cards.Where(c => c.ConsentId != consent.Id && !takenCards.Contains(c.Ref))
            .GroupBy(c => c.Ref).Select(g => g.MinBy(c => order.IndexOf(c.ConsentId))!.Id).ToList();
        if (moveCards.Count > 0)
            await db.Cards.Where(c => moveCards.Contains(c.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ConsentId, consent.Id).SetProperty(c => c.IsActive, true), ct);

        var connected = previous.Where(p => p.RizaDrm == RizaDurumu.YetkiKullanildi).Select(p => p.Id).ToList();
        if (connected.Count > 0)
        {
            await db.Consents.Where(c => connected.Contains(c.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.RizaDrm, RizaDurumu.YetkiIptal)
                    .SetProperty(c => c.RizaIptDtyKod, RizaIptalKodu.YeniRiza).SetProperty(c => c.UpdatedAt, now), ct);
            await db.ConsentTokens.Where(t => connected.Contains(t.ConsentId)).ExecuteDeleteAsync(ct);
        }
        var keys = order.Select(id => $"{Domain.Outputs.AlertType.ConsentExpiring}:{id}").ToList();
        await db.Alerts.Where(a => a.UserId == consent.UserId && a.Type == Domain.Outputs.AlertType.ConsentExpiring && a.ResolvedAt == null
                                   && keys.Contains(a.DedupeKey))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ResolvedAt, now), ct);

        logger.LogInformation("İzin {ConsentId}: önceki izinlerden {Accounts} hesap ve {Cards} kart satırı devralındı, {Closed} aktif izin kapandı",
            consent.Id, moveAccounts.Count, moveCards.Count, connected.Count);
    }

    public void StoreTokens(Consent consent, HhsToken token)
    {
        var now = clock.GetUtcNow();
        consent.Token ??= new ConsentToken { ConsentId = consent.Id, AccessTokenEnc = [] };
        consent.Token.AccessTokenEnc = protector.Protect(token.AccessToken, SecretPurpose.BankToken);
        consent.Token.AccessExpiresAt = now + token.AccessLifetime;
        consent.Token.RefreshTokenEnc = protector.Protect(token.RefreshToken, SecretPurpose.BankToken);
        consent.Token.RefreshExpiresAt = now + token.RefreshLifetime;
        consent.Token.UpdatedAt = now;
    }

    /// <summary>Geçerli bir HHS erişim belirteci döndürür; süresi dolmak üzereyse yeniler.</summary>
    public async Task<string> GetAccessTokenAsync(Consent consent, CancellationToken ct)
    {
        var token = consent.Token
            ?? throw new InvalidOperationException($"Rıza {consent.Id} için erişim belirteci yok.");

        if (token.AccessExpiresAt - RefreshSkew > clock.GetUtcNow())
            return protector.Unprotect(token.AccessTokenEnc, SecretPurpose.BankToken);

        return await RefreshAccessTokenAsync(consent, ct);
    }

    /// <summary>Süresine bakmadan yeniler (HHS 401 döndürdüğünde).</summary>
    public async Task<string> RefreshAccessTokenAsync(Consent consent, CancellationToken ct)
    {
        var token = consent.Token
            ?? throw new InvalidOperationException($"Rıza {consent.Id} için erişim belirteci yok.");
        var refresh = protector.Unprotect(token.RefreshTokenEnc!, SecretPurpose.BankToken);
        var renewed = await hhs.RefreshAccessTokenAsync(consent.HhsKod, consent.RizaNo!, refresh, ct);
        StoreTokens(consent, renewed);
        return renewed.AccessToken;
    }

    public async Task<ConsentDto> ToDtoAsync(Consent c, CancellationToken ct)
    {
        var bankName = await db.Banks.Where(b => b.HhsKod == c.HhsKod).Select(b => b.Name).FirstAsync(ct);
        var lastSync = (await LastSyncsAsync(db, [c.Id], ct)).GetValueOrDefault(c.Id);
        var syncedUntil = (await Sync.SyncService.CoverageUntilAsync(db, [c.Id], ct)).GetValueOrDefault(c.Id);
        return ToDto(c, bankName, lastSync, syncedUntil == default ? null : syncedUntil);
    }

    /// <param name="syncedUntil">Verinin eksiksiz olduğu son an (bkz. SyncService.SyncedUntilAsync).</param>
    public static ConsentDto ToDto(Consent c, string bankName, LastSyncDto? lastSync, DateTimeOffset? syncedUntil) => new(
        c.Id, c.HhsKod, bankName, c.RizaDrm, RizaDurumu.Aciklama(c.RizaDrm), c.GkdYontem,
        c.RizaIptDtyKod, c.RizaIptDtyKod is null ? null : RizaIptalKodu.Aciklama(c.RizaIptDtyKod),
        c.IzinTurleri, c.ErisimIzniSonTrh, c.CreatedAt, c.UpdatedAt, lastSync, syncedUntil);

    public static async Task<Dictionary<Guid, LastSyncDto>> LastSyncsAsync(IAppDbContext db, IReadOnlyCollection<Guid> consentIds, CancellationToken ct)
    {
        var jobs = await db.SyncJobs.AsNoTracking()
            .Where(j => consentIds.Contains(j.ConsentId))
            .GroupBy(j => j.ConsentId)
            .Select(g => g.OrderByDescending(j => j.StartedAt).First())
            .ToListAsync(ct);
        return jobs.ToDictionary(j => j.ConsentId, j => new LastSyncDto(j.Resource, j.Status, j.StartedAt, j.FinishedAt));
    }
}
