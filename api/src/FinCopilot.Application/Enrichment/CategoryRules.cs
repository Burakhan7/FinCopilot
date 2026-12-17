using System.Text.RegularExpressions;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.Enrichment;

/// <summary>Kurallara giren işlem (hesap ya da kart hareketi).</summary>
public sealed record CategorizationInput
{
    public required Guid Id { get; init; }
    /// <summary>account / card</summary>
    public required string Kind { get; init; }
    /// <summary>B: borç/harcama, A: alacak/iade/ödeme, N: nötr.</summary>
    public required string Direction { get; init; }
    /// <summary>Hesapta <c>islTur</c>, kartta <c>islemTuru</c>.</summary>
    public string? IslTur { get; init; }
    public string? IslAmc { get; init; }
    /// <summary>Normalize açıklama (kartta üye işyeri, yoksa açıklama).</summary>
    public required string Description { get; init; }
    /// <summary>Normalize karşı taraf adı (sadece hesap).</summary>
    public string? Counterparty { get; init; }
    /// <summary>Satıcı kategori kodu (kartta 09 <c>saticiKategoriKodu</c>, hesapta 2b ile gelen).</summary>
    public string? Mcc { get; init; }
}

/// <summary>Kullanıcıya özel bağlam: kurallar, kendi adları, kendi hesapları arası eşleşen işlemler.</summary>
public sealed record CategorizationContext
{
    public required MerchantMatcher Merchants { get; init; }
    /// <summary><c>user_category_rules</c>: match_key → kategori.</summary>
    public IReadOnlyDictionary<string, int> UserRules { get; init; } = new Dictionary<string, int>();
    /// <summary>Kullanıcının hesaplarındaki hesap sahibi adları (normalize).</summary>
    public IReadOnlySet<string> OwnNames { get; init; } = new HashSet<string>();
    /// <summary><see cref="OwnTransferDetector"/>'ın eşlediği hesap hareketleri.</summary>
    public IReadOnlySet<Guid> PairedOwnTransfers { get; init; } = new HashSet<Guid>();
    /// <summary><c>mcc_categories</c>: kod → satır. Boşsa MCC aşaması çalışmaz.</summary>
    public IReadOnlyDictionary<string, MccCategory> Mccs { get; init; } = new Dictionary<string, MccCategory>();
    /// <summary>Ödeme kuruluşu adları (normalize, <c>Enrichment:PaymentFacilitators</c>).</summary>
    public IReadOnlySet<string> PaymentFacilitators { get; init; } = EnrichmentOptions.DefaultPaymentFacilitators.ToHashSet();
}

/// <summary>Kuralların sonucu. Kategori boşsa işlem ML/LLM aşamasına gider (işyeri bulunduysa <see cref="MerchantId"/> yazılır).</summary>
/// <param name="Reason">Kararın gerekçesi (<c>category_reason</c>); şimdilik MCC ile ilgili kararlarda dolu.</param>
public sealed record CategoryDecision(int? CategoryId, string? Source, decimal? Confidence, Guid? MerchantId, string? Reason = null)
{
    public bool IsDecided => CategoryId is not null;
    /// <summary>K3: güven &lt; <see cref="CategoryRules.LowConfidenceThreshold"/> → kullanıcıdan onay.</summary>
    public bool LowConfidence => Confidence < CategoryRules.LowConfidenceThreshold;
}

/// <summary>
/// Kesin kural aşamaları (K2). Sıra önemli, ilk eşleşen kazanır:
/// <list type="number">
/// <item>Kendi hesapları arası (kaynak <c>rule</c>)</item>
/// <item>Kullanıcı kuralı (<c>user</c>)</item>
/// <item>İşlem amacı kodu islAmc (<c>islAmc</c>)</item>
/// <item>İşlem türü islTur / kartta islemTuru (<c>islTur</c>)</item>
/// <item>Havale/EFT/FAST'ta karşı kurumun adı (<c>rule</c>, <see cref="OrganizationRules"/>)</item>
/// <item>İşyeri eşleştirme (<c>alias</c>). Kesin MCC başka kategori diyorsa liste kazanır, güven
/// <see cref="ConflictConfidence"/> (lowConfidence); aynı diyorsa güven 1 ve gerekçe "liste + MCC".</item>
/// <item>Kesin MCC (<c>mcc</c>, İP4-3d-7): yalnız harcama yönünde (B) ve <c>is_precise</c> kodda; güven
/// <see cref="MccConfidence"/>, açıklamada ödeme kuruluşu adı varsa <see cref="PaymentFacilitatorMccConfidence"/>
/// (MCC ödeme kuruluşunun olabilir). Geniş kod karar vermez (ipucu, İP4-3d-8).</item>
/// </list>
/// Kurallar deterministiktir; güven 1 (MCC hariç). Hiçbiri tutmazsa karar modele kalır. Tek çözücü İP4-3d-8'de.
/// </summary>
public static class CategoryRules
{
    public const decimal RuleConfidence = 1m;
    public const decimal MccConfidence = 0.90m;
    public const decimal PaymentFacilitatorMccConfidence = 0.50m;
    /// <summary>Liste ile kesin MCC çeliştiğinde liste kazanır, bu güvenle (eşiğin altında: lowConfidence).</summary>
    public const decimal ConflictConfidence = 0.50m;
    /// <summary>K3 eşiği: altındaki karar kullanıcıya onaylatılır.</summary>
    public const decimal LowConfidenceThreshold = 0.60m;

    /// <summary>Kişiye/kendine para gönderme türleri (ÖHVPS islTur).</summary>
    public static readonly IReadOnlySet<string> TransferTypes = new HashSet<string> { "HAVALE", "EFT", "FAST" };

    private static readonly int Fatura = CategoryCatalog.IdOf("fatura");

    public static CategoryDecision Decide(CategorizationInput tx, CategorizationContext ctx)
    {
        var match = MatchMerchant(tx, ctx.Merchants);
        var merchantId = match?.MerchantId;

        int? category;
        if (tx.Kind == "account" && IsOwnTransfer(tx, ctx))
            return Decided(CategoryCatalog.IdOf("kendi-hesaplari-arasi"), CategorySource.Rule);
        if ((category = FromUserRule(tx, match, ctx)) is not null)
            return Decided(category.Value, CategorySource.User);
        if (tx.Kind == "account" && (category = FromIslAmc(tx)) is not null)
            return Decided(category.Value, CategorySource.IslAmc);
        if ((category = tx.Kind == "account" ? FromAccountIslTur(tx, match) : FromCardIslTur(tx)) is not null)
            return Decided(category.Value, CategorySource.IslTur);
        if (tx.Kind == "account" && (category = FromOrganization(tx)) is not null)
            return Decided(category.Value, CategorySource.Rule);
        var mcc = PreciseMcc(tx, ctx);
        var facilitator = PaymentFacilitatorIn(tx.Description, ctx);
        if (match?.CategoryId is { } aliasCategory)
        {
            if (mcc is null || facilitator is not null) return Decided(aliasCategory, CategorySource.Alias);
            return SameFamily(aliasCategory, mcc.CategoryId)
                ? new(aliasCategory, CategorySource.Alias, RuleConfidence, merchantId, $"liste + MCC {mcc.Mcc} uyumlu")
                : new(aliasCategory, CategorySource.Alias, ConflictConfidence, merchantId,
                    $"liste kazandı; MCC {mcc.Mcc} ({Slug(mcc.CategoryId)}) ile çelişiyor");
        }
        if (mcc is not null)
            return facilitator is null
                ? new(mcc.CategoryId, CategorySource.Mcc, MccConfidence, merchantId, $"MCC {mcc.Mcc}")
                : new(mcc.CategoryId, CategorySource.Mcc, PaymentFacilitatorMccConfidence, merchantId,
                    $"MCC {mcc.Mcc}; ödeme kuruluşu ({facilitator}) üzerinden, MCC kuruluşun olabilir");

        return new CategoryDecision(null, null, null, merchantId);

        CategoryDecision Decided(int id, string source) => new(id, source, RuleConfidence, merchantId);
    }

    /// <summary>Kesin MCC satırı; yalnız harcama (B). İade/ödeme yönünde MCC işyerinin türüdür, hareketin değil.</summary>
    private static MccCategory? PreciseMcc(CategorizationInput tx, CategorizationContext ctx) =>
        tx.Direction == "B" && tx.Mcc is { } code && ctx.Mccs.TryGetValue(code, out var row) && row.IsPrecise ? row : null;

    private static readonly Regex TokenSplit = new("[^A-Z0-9]+", RegexOptions.Compiled);

    /// <summary>Açıklamada ödeme kuruluşu (PF) adı geçiyorsa o ad (normalize metinde ayrı kelime olarak).</summary>
    public static string? PaymentFacilitatorIn(string description, CategorizationContext ctx) =>
        ctx.PaymentFacilitators.Count == 0 ? null
        : TokenSplit.Split(description).FirstOrDefault(t => t.Length > 0 && ctx.PaymentFacilitators.Contains(t));

    /// <summary>Aynı kategori ya da biri ötekinin üst kategorisi (fatura ↔ elektrik).</summary>
    private static bool SameFamily(int a, int b) =>
        a == b || CategoryCatalog.All.Any(c => (c.Id == a && c.ParentId == b) || (c.Id == b && c.ParentId == a));

    private static string Slug(int id) => CategoryCatalog.All.First(c => c.Id == id).Slug;

    /// <summary>Kullanıcı kuralının anahtarları: önce işyeri, sonra karşı taraf (yoksa açıklama) metni.</summary>
    public static string MerchantKey(Guid merchantId) => $"m:{merchantId}";

    public static string? TextKey(CategorizationInput tx) =>
        !string.IsNullOrEmpty(tx.Counterparty) ? tx.Counterparty
        : tx.Description.Length > 0 ? tx.Description
        : null;

    private static MerchantMatch? MatchMerchant(CategorizationInput tx, MerchantMatcher matcher)
    {
        // Banka kartı harcaması hesapta UYE_ISYERI_ISLEMLERI olarak, işyeri adı açıklamada gelir.
        if (tx.Kind == "account" && tx.IslTur != "UYE_ISYERI_ISLEMLERI" && !string.IsNullOrEmpty(tx.Counterparty))
            return matcher.Match(tx.Counterparty) ?? matcher.Match(tx.Description);
        return matcher.Match(tx.Description);
    }

    /// <summary>
    /// "HESAPLARIM ARASI" açıklaması; karşı taraf kullanıcının kendisi (hesap sahibi adı); ya da kullanıcının başka
    /// hesabında aynı tutarlı, ±1 dk içinde ters yönlü hareket. Sadece havale/EFT/FAST.
    /// </summary>
    private static bool IsOwnTransfer(CategorizationInput tx, CategorizationContext ctx)
    {
        if (tx.IslTur is null || !TransferTypes.Contains(tx.IslTur)) return false;
        return ctx.PairedOwnTransfers.Contains(tx.Id)
               || ContainsPhrase(tx.Description, "HESAPLARIM ARASI")
               || (tx.Counterparty is { Length: > 0 } cp && ctx.OwnNames.Contains(cp));
    }

    private static int? FromUserRule(CategorizationInput tx, MerchantMatch? match, CategorizationContext ctx)
    {
        if (match is not null && ctx.UserRules.TryGetValue(MerchantKey(match.MerchantId), out var byMerchant))
            return byMerchant;
        return TextKey(tx) is { } key && ctx.UserRules.TryGetValue(key, out var byText) ? byText : null;
    }

    /// <summary>
    /// ÖHVPS islAmc kodları (docs/ohvps-hesap-bilgisi-referans.md). Yalnızca yönle birlikte anlamı kesin olanlar;
    /// 04 e-ticaret, 07 bireysel, 09 finansal, 14 borç, 15 hediye gibi geniş kodlar ML'e bırakılır.
    /// </summary>
    private static int? FromIslAmc(CategorizationInput tx)
    {
        var slug = (tx.IslAmc, tx.Direction) switch
        {
            ("01" or "02" or "03", "B") => "kira",
            ("05", "A") => "maas",
            ("06", "A") => "serbest-gelir",
            ("10", "B") => "egitim",
            ("10", "A") => "burs-harclik",
            ("11", "B") => "aidat",
            ("16", "B") => "vergi-sgk",
            ("19", "B") => "saglik-kozmetik",
            ("21" or "22", "B") => "eglence",
            _ => null,
        };
        return slug is null ? null : CategoryCatalog.IdOf(slug);
    }

    /// <summary>Amaç kodu gelmeyen kurumsal havale: site yönetimi → aidat, vergi dairesi/SGK → vergi-sgk…</summary>
    private static int? FromOrganization(CategorizationInput tx)
    {
        if (tx.IslTur is null || !TransferTypes.Contains(tx.IslTur)) return null;
        return OrganizationRules.CategoryOf(tx.Direction, tx.Counterparty, tx.Description) is { } slug
            ? CategoryCatalog.IdOf(slug) : null;
    }

    private static int? FromAccountIslTur(CategorizationInput tx, MerchantMatch? match)
    {
        if (tx.Direction != "B") return null;
        return tx.IslTur switch
        {
            // Alt kategori kurumdan (CK BOGAZICI ELEKTRIK → elektrik); bilinmeyen kurum → fatura.
            "KURUM_FATURA_ODEMESI" => match?.CategoryId is { } c && IsUnderFatura(c) ? c : Fatura,
            "SGK_ODEMESI" or "VERGI_ODEMESI" => CategoryCatalog.IdOf("vergi-sgk"),
            "UCRET_KOMISYON_FAIZ" => CategoryCatalog.IdOf("banka-masrafi"),
            "KK_ODEMESI" => CategoryCatalog.IdOf("kredi-karti-odemesi"),
            "PARA_CEKME" => CategoryCatalog.IdOf("nakit-cekim"),
            _ => null,
        };
    }

    /// <summary>Kart hareket türleri (Mock HHS'nin kullandığı adlar; bkz. README "Doğrulanması gerekenler").</summary>
    private static int? FromCardIslTur(CategorizationInput tx) => (tx.IslTur, tx.Direction) switch
    {
        ("FAIZ" or "VERGI" or "UCRET", "B") => CategoryCatalog.IdOf("banka-masrafi"),
        ("ODEME", "A") => CategoryCatalog.IdOf("kredi-karti-odemesi"),
        ("ALISVERIS" or "TAKSITLI_ALISVERIS" or "YURTDISI_ALISVERIS", "A") => CategoryCatalog.IdOf("iade"),
        _ => null,
    };

    private static bool IsUnderFatura(int categoryId) =>
        categoryId == Fatura || CategoryCatalog.All.Any(c => c.Id == categoryId && c.ParentId == Fatura);

    private static bool ContainsPhrase(string text, string phrase) =>
        text == phrase || text.StartsWith(phrase + " ", StringComparison.Ordinal)
        || text.EndsWith(" " + phrase, StringComparison.Ordinal) || text.Contains($" {phrase} ", StringComparison.Ordinal);
}

/// <summary>Kendi hesapları arası transferin iki bacağını eşlemek için hesap hareketi özeti.</summary>
public sealed record TransferLeg(Guid Id, Guid AccountId, string Direction, decimal Amount, string Currency, DateTimeOffset OccurredAt);

/// <summary>
/// Kullanıcının bir hesabından çıkan (B) ve başka hesabına aynı tutar ve para birimiyle ±1 dk içinde giren (A)
/// havale/EFT/FAST hareketlerini eşler. Her hareket en fazla bir kez eşlenir (zamanca en yakın olan).
/// </summary>
public static class OwnTransferDetector
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IReadOnlySet<Guid> Detect(IEnumerable<TransferLeg> legs)
    {
        var all = legs.ToList();
        var incoming = all.Where(l => l.Direction == "A").ToList();
        var paired = new HashSet<Guid>();
        foreach (var o in all.Where(l => l.Direction == "B").OrderBy(l => l.OccurredAt))
        {
            var match = incoming
                .Where(i => !paired.Contains(i.Id) && i.AccountId != o.AccountId && i.Amount == o.Amount
                            && i.Currency == o.Currency && (i.OccurredAt - o.OccurredAt).Duration() <= Window)
                .MinBy(i => (i.OccurredAt - o.OccurredAt).Duration());
            if (match is null) continue;
            paired.Add(o.Id);
            paired.Add(match.Id);
        }
        return paired;
    }
}
