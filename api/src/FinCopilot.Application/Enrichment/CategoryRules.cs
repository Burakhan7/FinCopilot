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
    /// <summary>Hesapta <c>islTur</c>. Kartta yok (ÖHVPS 09); kart tipi <see cref="MovementTypeClassifier"/>'dan.</summary>
    public string? IslTur { get; init; }
    public string? IslAmc { get; init; }
    /// <summary>Normalize açıklama (kartta üye işyeri, yoksa açıklama).</summary>
    public required string Description { get; init; }
    /// <summary>Ham açıklama (maskeli kelime tespiti için; normalize "***Z"yi bozar).</summary>
    public string? RawDescription { get; init; }
    /// <summary>Normalize karşı taraf adı (sadece hesap).</summary>
    public string? Counterparty { get; init; }
    /// <summary>Karşı tarafın maskeli IBAN'ı (sadece hesap; kullanıcı kuralı anahtarı).</summary>
    public string? CounterpartyIban { get; init; }
    /// <summary>Banka kartı harcamasında 09'dan ya da ayrıştırıcıdan gelen işyeri adının normalize hâli (9b anahtarı).</summary>
    public string? MerchantKey { get; init; }
    /// <summary>Satıcı kategori kodu (kartta 09 <c>saticiKategoriKodu</c>, hesapta 2b ile gelen).</summary>
    public string? Mcc { get; init; }
    /// <summary>Kartta <c>toplamTaksitSayisi</c> (1 = peşin).</summary>
    public int InstallmentCount { get; init; } = 1;
    /// <summary>Modelin en yüksek tahmini (İP4-4); yoksa model kanıtı yok.</summary>
    public int? ModelCategoryId { get; init; }
    public decimal? ModelProbability { get; init; }
}

/// <summary>Kullanıcıya özel bağlam: kurallar, kendi adları, kendi hesapları arası eşleşen işlemler, ayarlar.</summary>
public sealed record CategorizationContext
{
    public required MerchantMatcher Merchants { get; init; }
    /// <summary><c>user_category_rules</c>: match_key → kategori.</summary>
    public IReadOnlyDictionary<string, int> UserRules { get; init; } = new Dictionary<string, int>();
    /// <summary>Kullanıcının hesaplarındaki hesap sahibi adları (normalize).</summary>
    public IReadOnlySet<string> OwnNames { get; init; } = new HashSet<string>();
    /// <summary><see cref="OwnTransferDetector"/>'ın eşlediği hesap hareketleri.</summary>
    public IReadOnlySet<Guid> PairedOwnTransfers { get; init; } = new HashSet<Guid>();
    /// <summary><c>mcc_categories</c>: kod → satır. Boşsa MCC kanıtı yok.</summary>
    public IReadOnlyDictionary<string, MccCategory> Mccs { get; init; } = new Dictionary<string, MccCategory>();
    /// <summary>Ödeme kuruluşu adları (normalize, <c>Enrichment:PaymentFacilitators</c>).</summary>
    public IReadOnlySet<string> PaymentFacilitators { get; init; } = EnrichmentOptions.DefaultPaymentFacilitators.ToHashSet();
    /// <summary>Kişi transferi amaç sözcükleri (normalize sözcük → kategori, <c>Enrichment:PurposeKeywords</c>).</summary>
    public IReadOnlyDictionary<string, int> PurposeKeywords { get; init; } = DefaultPurposeKeywords;

    private static readonly IReadOnlyDictionary<string, int> DefaultPurposeKeywords = new EnrichmentOptions().EffectivePurposeKeywords;
    /// <summary>Global işyeri sözlüğü (İP4-3d-9b): eski ay banka kartı harcamalarına MCC yayılımı.</summary>
    public MerchantDictionary MerchantDictionary { get; init; } = MerchantDictionary.Empty;
    /// <summary>Skorlar (D5), baraj ve belirsizlik payı.</summary>
    public EnrichmentOptions Options { get; init; } = new();
}

/// <summary>Kararın sonucu. Kategori boşsa satır Kategorisiz (D12; işyeri bulunduysa <see cref="MerchantId"/> yazılır).</summary>
/// <param name="Reason"><c>category_reason</c>: katkı veren kaynaklar ya da Kategorisiz kalma nedeni.</param>
/// <param name="LowConfidence">K3: güven &lt; 0,60 ya da liste–MCC çelişkisi → kullanıcıdan onay.</param>
public sealed record CategoryDecision(
    int? CategoryId, string? Source, decimal? Confidence, Guid? MerchantId, string? Reason, bool LowConfidence, MovementType Type)
{
    public bool IsDecided => CategoryId is not null;
}

/// <summary>
/// Kategori kararı (İP4-3d-8): önce hareket tipi (<see cref="MovementTypeClassifier"/>), sonra tipin aşama zinciri
/// kanıt üretir, <see cref="EvidenceResolver"/> karar verir. Kesin kaynaklar (kendi hesabı, kullanıcı kuralı, islAmc,
/// islTur, kurum, hareket tipi) doğrudan kazanır; işyeri listesi, MCC ve model birleştirilir.
/// <list type="table">
/// <item><term>transfer_own</term><description>kendi-hesaplari-arasi</description></item>
/// <item><term>hepsi</term><description>kullanıcı kuralı; hesapta islAmc</description></item>
/// <item><term>card_payment / card_refund / bank_fee / atm</term><description>tipin kategorisi (kartta) ya da islTur (hesapta)</description></item>
/// <item><term>cc_payment / bill</term><description>islTur (faturada alt kategori kurumdan)</description></item>
/// <item><term>transfer_person</term><description>açıklamada amaç sözcüğü (kira, harçlık…; fusion) → yoksa transfer-giden / transfer-gelen (D10)</description></item>
/// <item><term>transfer_org</term><description>kurum kuralı → liste + MCC + model</description></item>
/// <item><term>card_purchase / installment / debit_purchase / other</term><description>(other: islTur) → liste + MCC + model</description></item>
/// </list>
/// </summary>
public static class CategoryRules
{
    /// <summary>Kişiye/kendine para gönderme türleri (ÖHVPS islTur).</summary>
    public static readonly IReadOnlySet<string> TransferTypes = new HashSet<string> { "HAVALE", "EFT", "FAST" };

    private static readonly int Fatura = CategoryCatalog.IdOf("fatura");

    /// <summary>
    /// Tipin zinciri model kanıtına ulaşır mı (İP4-4: yalnız kuralların kategorisiz bıraktığı bu satırlar modele gider).
    /// Maaş, kart borcu ödemesi, fatura, banka masrafı ve para çekmede tipin kesin kaynağı tutmazsa model de çalışmaz;
    /// kişi transferi ve kesin tipler her zaman karar verir.
    /// </summary>
    public static bool ModelApplies(MovementType type, string direction) => type switch
    {
        MovementType.Atm => direction == "A",
        MovementType.Salary or MovementType.CcPayment or MovementType.Bill or MovementType.BankFee => false,
        _ => true,
    };

    public static CategoryDecision Decide(CategorizationInput tx, CategorizationContext ctx)
    {
        var type = MovementTypeClassifier.Classify(tx, ctx);
        var match = MatchMerchant(tx, ctx.Merchants);
        var evidence = Chain(type, tx, match, ctx).ToList();
        var r = EvidenceResolver.Resolve(evidence, ctx.Options);
        return new CategoryDecision(r.CategoryId, r.Source, r.Confidence, match?.MerchantId, r.Reason, r.LowConfidence, type);
    }

    /// <summary>Tipin aşama zinciri; kesin kanıt ilk sırada gelir ve çözücüde kazanır.</summary>
    private static IEnumerable<Evidence> Chain(MovementType type, CategorizationInput tx, MerchantMatch? match, CategorizationContext ctx)
    {
        var s = ctx.Options.Scores;
        Evidence Precise(string slug, string source, string reason, decimal? score = null) =>
            new(EvidenceKind.Precise, CategoryCatalog.IdOf(slug), score ?? s.Precise, source, reason);
        Evidence PreciseId(int id, string source, string reason) => new(EvidenceKind.Precise, id, s.Precise, source, reason);

        if (type == MovementType.TransferOwn)
        {
            yield return Precise("kendi-hesaplari-arasi", CategorySource.Rule, "kendi hesapları arası");
            yield break;
        }
        if (FromUserRule(tx, match, ctx) is { } byUser)
        {
            yield return new(EvidenceKind.Precise, byUser, s.UserRule, CategorySource.User, "kullanıcı kuralı");
            yield break;
        }
        if (tx.Kind == "account" && FromIslAmc(tx) is { } byPurpose)
        {
            yield return PreciseId(byPurpose, CategorySource.IslAmc, $"islAmc {tx.IslAmc}");
            yield break;
        }

        int? byType = null;
        switch (type)
        {
            case MovementType.CardPayment:
                yield return Precise("kredi-karti-odemesi", CategorySource.Rule, "kart tipi: ödeme");
                yield break;
            case MovementType.CardRefund:
                yield return Precise("iade", CategorySource.Rule, "kart tipi: alacak/iade");
                yield break;
            case MovementType.DebitPurchase when tx.Direction == "A":
                // Orijinaline bağlanmayan banka kartı iadesi (bağlanan RefundMatcher'la orijinalin kategorisini alır).
                yield return Precise("iade", CategorySource.Rule, "banka kartı iadesi");
                yield break;
            case MovementType.BankFee when tx.Kind == "card":
                yield return Precise("banka-masrafi", CategorySource.Rule, "kart tipi: banka masrafı");
                yield break;
            case MovementType.BankFee when tx.Kind == "account" && tx.IslTur != "UCRET_KOMISYON_FAIZ":
                // Transferin türüyle gelen masraf satırı (MovementTypeClassifier.IsAccountFee).
                yield return Precise("banka-masrafi", CategorySource.Rule, "masraf satırı: karşı tarafsız, açıklamada masraf");
                yield break;
            case MovementType.Atm when tx.Kind == "card":
                yield return Precise("nakit-cekim", CategorySource.Rule, $"MCC {tx.Mcc}: nakit çekim");
                yield break;
            case MovementType.BankFee or MovementType.CcPayment or MovementType.Bill or MovementType.Atm or MovementType.Other
                when (byType = FromAccountIslTur(tx, match)) is not null:
                yield return PreciseId(byType.Value, CategorySource.IslTur, $"islTur {tx.IslTur}");
                yield break;
            case MovementType.TransferPerson:
                if (PurposeKeywordIn(tx, ctx) is { } purpose)
                {
                    yield return new(EvidenceKind.PurposeKeyword, purpose.CategoryId, s.PurposeKeyword, CategorySource.Rule,
                        $"amaç sözcüğü: {purpose.Word.ToLowerInvariant()}");
                    yield break;
                }
                if (tx.Direction is "A" or "B")
                    yield return Precise(tx.Direction == "B" ? "transfer-giden" : "transfer-gelen", CategorySource.Rule,
                        tx.Direction == "B" ? "kişiye transfer" : "kişiden transfer");
                yield break;
            case MovementType.TransferOrg when FromOrganization(tx) is { } byOrg:
                yield return PreciseId(byOrg, CategorySource.Rule, "karşı kurum");
                yield break;
            case MovementType.Atm when tx.Direction == "A":
                break; // para yatırma: gelir zinciri (liste/model)
            case MovementType.Salary or MovementType.CcPayment or MovementType.Bill or MovementType.Atm or MovementType.BankFee:
                yield break; // tipin kesin kaynağı tutmadı: model de bu tiplerde çalışmaz
        }

        // Ada dayanan grup + MCC (+ model): card_purchase, installment, debit_purchase, transfer_org, other.
        if (match?.CategoryId is { } listed)
            yield return new(EvidenceKind.MerchantList, listed, s.MerchantList, CategorySource.Alias, $"liste: {match.Pattern}");
        if (PreciseMcc(tx, ctx) is { } mcc)
        {
            var facilitator = PaymentFacilitatorIn(tx.Description, ctx);
            yield return facilitator is null
                ? new(EvidenceKind.Mcc, mcc.CategoryId, s.Mcc, CategorySource.Mcc, $"MCC {mcc.Mcc}")
                : new(EvidenceKind.Mcc, mcc.CategoryId, s.MccViaPaymentFacilitator, CategorySource.Mcc,
                    $"MCC {mcc.Mcc} (ödeme kuruluşu {facilitator} üzerinden)");
        }
        else if (SpreadMcc(type, tx, ctx) is { } spread)
        {
            // Eski ay banka kartı harcaması (09 yok): MCC işyeri sözlüğünden (İP4-3d-9b). Tam anahtar bağımsız MCC kanıtı,
            // bulanık eşleşme ada dayanan grupta, barajın altında (tek başına karar vermez). Ödeme kuruluşu adında MCC
            // kuruluşun olabilir: skor düşer.
            var facilitator = PaymentFacilitatorIn(tx.Description, ctx);
            if (spread.Hit.Exact)
                yield return new(EvidenceKind.Mcc, spread.Row.CategoryId, facilitator is null ? s.Mcc : s.MccViaPaymentFacilitator,
                    CategorySource.Mcc, $"MCC yayılımı (tam) {spread.Hit.Mcc}");
            else
            {
                var score = facilitator is null ? s.FuzzyPropagation : Math.Min(s.FuzzyPropagation, s.MccViaPaymentFacilitator);
                yield return new(EvidenceKind.FuzzySpread, spread.Row.CategoryId, score, CategorySource.Mcc,
                    string.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"),
                        $"bulanık eşleşme: {spread.Hit.Key} → {spread.Hit.Mcc} ({score:0.00})"));
            }
        }
        if (tx is { ModelCategoryId: { } predicted, ModelProbability: { } p })
            yield return new(EvidenceKind.Model, predicted, Math.Round(p * s.ModelFactor, 4), CategorySource.Ml,
                string.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), $"model {p:0.00}"));
    }

    /// <summary>MCC'siz banka kartı harcamasında sözlükten gelen kesin MCC (anahtar = normalize işyeri adı).</summary>
    private static (DictionaryHit Hit, MccCategory Row)? SpreadMcc(MovementType type, CategorizationInput tx, CategorizationContext ctx) =>
        type == MovementType.DebitPurchase && tx is { Direction: "B", Mcc: null }
        && ctx.MerchantDictionary.Lookup(tx.Description) is { } hit
        && ctx.Mccs.TryGetValue(hit.Mcc, out var row) && row.IsPrecise ? (hit, row) : null;

    /// <summary>Kesin MCC satırı; yalnız harcama (B). İade/ödeme yönünde MCC işyerinin türüdür, hareketin değil.</summary>
    private static MccCategory? PreciseMcc(CategorizationInput tx, CategorizationContext ctx) =>
        tx.Direction == "B" && tx.Mcc is { } code && ctx.Mccs.TryGetValue(code, out var row) && row.IsPrecise ? row : null;

    /// <summary>
    /// Açıklamada (tam kelime) amaç sözcüğü; kategorinin yönü hareketin yönüyle uyuşmalı (gelen "harclik" →
    /// burs-harclik, giden "harclik" eşleşmez). Birden çok sözcük varsa açıklamada ilk geçen. Karşı tarafın adındaki
    /// kelimeler sayılmaz ("AHMET YURT" soyadı eğitim değildir).
    /// </summary>
    public static (int CategoryId, string Word)? PurposeKeywordIn(CategorizationInput tx, CategorizationContext ctx)
    {
        if (ctx.PurposeKeywords.Count == 0 || tx.Direction is not ("A" or "B")) return null;
        var income = tx.Direction == "A";
        var name = string.IsNullOrEmpty(tx.Counterparty) ? [] : TokenSplit.Split(tx.Counterparty).ToHashSet(StringComparer.Ordinal);
        foreach (var token in TokenSplit.Split(tx.Description))
            if (token.Length > 0 && !name.Contains(token) && ctx.PurposeKeywords.TryGetValue(token, out var id)
                && CategoryCatalog.All.First(c => c.Id == id).IsIncome == income)
                return (id, token);
        return null;
    }

    private static readonly Regex TokenSplit = new("[^A-Z0-9]+", RegexOptions.Compiled);

    /// <summary>Açıklamada ödeme kuruluşu (PF) adı geçiyorsa o ad (normalize metinde ayrı kelime olarak).</summary>
    public static string? PaymentFacilitatorIn(string description, CategorizationContext ctx) =>
        ctx.PaymentFacilitators.Count == 0 ? null
        : TokenSplit.Split(description).FirstOrDefault(t => t.Length > 0 && ctx.PaymentFacilitators.Contains(t));

    /// <summary>
    /// Kullanıcı kuralının (K6, İP4-6) anahtarları, öncelik sırasıyla; hepsi yön dahil: işyeri kimliği
    /// (<c>m:</c>) → banka kartı harcamasının işyeri anahtarı (<c>k:</c>, 9b) → maskeli IBAN (<c>iban:</c>) → karşı taraf adı
    /// (<c>cp:</c>) → normalize açıklama (<c>d:</c>). Kural düzeltilen satırın ilk anahtarıyla kaydedilir; bir satıra,
    /// anahtarlarından kuralı olan ilki uygulanır.
    /// </summary>
    public static IEnumerable<string> UserRuleKeys(CategorizationInput tx, Guid? merchantId)
    {
        var dir = tx.Direction;
        if (merchantId is { } m) yield return Key($"m:{m}:{dir}");
        if (tx.MerchantKey is { Length: > 0 } k) yield return Key($"k:{k}:{dir}");
        if (tx.CounterpartyIban is { Length: > 0 } iban) yield return Key($"iban:{iban}:{dir}");
        if (tx.Counterparty is { Length: > 0 } cp) yield return Key($"cp:{cp}:{dir}");
        if (tx.Description.Length > 0) yield return Key($"d:{tx.Description}:{dir}");
    }

    /// <summary><c>user_category_rules.match_key</c> uzunluğu.</summary>
    public const int UserRuleKeyLength = 256;

    private static string Key(string s) => s.Length <= UserRuleKeyLength ? s : s[..UserRuleKeyLength];

    /// <summary>Satıra uygulanan kullanıcı kuralının anahtarı (yoksa null).</summary>
    public static string? MatchedUserRuleKey(CategorizationInput tx, Guid? merchantId, IReadOnlyDictionary<string, int> rules) =>
        rules.Count == 0 ? null : UserRuleKeys(tx, merchantId).FirstOrDefault(rules.ContainsKey);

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
    public static bool IsOwnTransfer(CategorizationInput tx, CategorizationContext ctx)
    {
        if (tx.IslTur is null || !TransferTypes.Contains(tx.IslTur)) return false;
        return ctx.PairedOwnTransfers.Contains(tx.Id)
               || ContainsPhrase(tx.Description, "HESAPLARIM ARASI")
               || (tx.Counterparty is { Length: > 0 } cp && ctx.OwnNames.Contains(cp));
    }

    private static int? FromUserRule(CategorizationInput tx, MerchantMatch? match, CategorizationContext ctx)
    {
        return MatchedUserRuleKey(tx, match?.MerchantId, ctx.UserRules) is { } key ? ctx.UserRules[key] : null;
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
            "KREDI_ODEMESI" => CategoryCatalog.IdOf("kredi-odemesi"),
            "PARA_CEKME" => CategoryCatalog.IdOf("nakit-cekim"),
            _ => null,
        };
    }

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
