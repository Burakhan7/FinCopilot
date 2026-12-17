namespace FinCopilot.Application.Enrichment;

/// <summary>Havale/EFT/FAST'ın karşı tarafı olan kurum türü.</summary>
public enum OrganizationKind
{
    /// <summary>Kurum belirteci yok (kişi ya da bilinmiyor).</summary>
    None,
    /// <summary>Site, apartman, blok yönetimi.</summary>
    HousingManagement,
    /// <summary>Gelir İdaresi, vergi dairesi, maliye, mal müdürlüğü.</summary>
    TaxOffice,
    /// <summary>Sosyal Güvenlik Kurumu.</summary>
    SocialSecurity,
    Municipality,
    /// <summary>Şirket (A.Ş., LTD ŞTİ…).</summary>
    Company,
}

/// <summary>
/// Havale/EFT/FAST'ta amaç kodu (islAmc) ve ödeme türü (SGK_ODEMESI…) gelmediğinde karşı tarafın adından kurumu tanır.
/// <list type="bullet">
/// <item>Site yönetimi, vergi dairesi, SGK ve belediyeye giden para: kurumun kendisi kategoriyi belirler.</item>
/// <item>Şirket: A.Ş./LTD tek başına kategori söylemez; açıklamadaki amaç sözcüğü (maaş, kira, fatura…) varsa karar
/// verilir, yoksa modele kalır.</item>
/// </list>
/// Karşı taraf adı boşsa açıklamaya bakılır. Metinler normalize gelir (<see cref="DescriptionNormalizer"/>).
/// </summary>
public static class OrganizationRules
{
    private static readonly string[] HousingPhrases =
    [
        "SITE YONETIMI", "SITESI YONETIMI", "APARTMANI YONETIMI", "APARTMAN YONETIMI", "APT YONETIMI",
        "BLOK YONETIMI", "BLOKLARI YONETIMI", "KONUTLARI YONETIMI", "EVLERI YONETIMI", "REZIDANS YONETIMI",
        "TOPLU YAPI YONETIMI", "SITE YONETICILIGI", "SITESI YONETICILIGI", "APARTMAN YONETICILIGI",
        "APARTMANI YONETICILIGI", "APT YONETICILIGI", "KAT MALIKLERI",
    ];

    private static readonly string[] TaxPhrases =
    [
        "GELIR IDARESI", "GIB", "VERGI DAIRESI", "VERGI DAIRESI MUDURLUGU", "MALIYE", "MALIYE BAKANLIGI",
        "MALIYE HAZINESI", "MAL MUDURLUGU", "MALMUDURLUGU", "DEFTERDARLIGI",
    ];

    private static readonly string[] SocialSecurityPhrases = ["SGK", "SOSYAL GUVENLIK KURUMU"];

    private static readonly string[] MunicipalityPhrases =
        ["BELEDIYE", "BELEDIYESI", "BELEDIYE BASKANLIGI", "BELEDIYESI BASKANLIGI"];

    /// <summary>Adında belediye geçen ama belediye olmayan karşı taraflar.</summary>
    private static readonly string[] NotMunicipality = ["SPOR", "SPORTIF", "SENDIKASI", "SEN", "VAKFI", "DERNEGI"];

    /// <summary>Noktasız yazım: "A.S." → "AS", "LTD.STI." → "LTDSTI".</summary>
    private static readonly string[] CompanyWords =
        ["AS", "LTD", "STI", "LTDSTI", "LIMITED", "ANONIM", "SIRKETI", "SIRKET"];

    public static OrganizationKind KindOf(string? counterparty, string description)
    {
        var text = Undotted(string.IsNullOrEmpty(counterparty) ? description : counterparty);
        if (HasAny(text, HousingPhrases)) return OrganizationKind.HousingManagement;
        if (HasAny(text, SocialSecurityPhrases)) return OrganizationKind.SocialSecurity;
        if (HasAny(text, TaxPhrases)) return OrganizationKind.TaxOffice;
        if (HasAny(text, CompanyWords)) return OrganizationKind.Company; // belediye şirketi (… BELEDIYESI … A.S.) şirkettir
        if (HasAny(text, MunicipalityPhrases) && !HasAny(text, NotMunicipality)) return OrganizationKind.Municipality;
        return OrganizationKind.None;
    }

    /// <summary>Kategori slug'ı; kurum ya da amaç belirsizse null (modele kalır).</summary>
    public static string? CategoryOf(string direction, string? counterparty, string description)
    {
        var kind = KindOf(counterparty, description);
        if (kind == OrganizationKind.None) return null;

        // Amaç sözcükleri karşı tarafın adında değil, kalan açıklamada aranır ("KIRA YAPI LTD STI" kira ödemesi değildir).
        var note = Undotted(string.IsNullOrEmpty(counterparty) ? description
            : description.Replace(counterparty, " ", StringComparison.Ordinal));
        return direction switch
        {
            "B" => Outgoing(kind, note),
            "A" => Incoming(kind, note),
            _ => null,
        };
    }

    private static string? Outgoing(OrganizationKind kind, string note) => kind switch
    {
        OrganizationKind.HousingManagement => "aidat",
        OrganizationKind.TaxOffice or OrganizationKind.SocialSecurity => "vergi-sgk",
        // Belediyeye su parası fatura, kalanı (emlak, çevre temizlik, ilan…) vergi/harçtır.
        OrganizationKind.Municipality => HasAny(note, ["SU"]) ? "su" : "vergi-sgk",
        OrganizationKind.Company when HasAny(note, ["AIDAT", "AIDATI"]) => "aidat",
        OrganizationKind.Company when HasAny(note, ["KIRA", "KIRASI"]) => "kira",
        _ => null,
    };

    private static string? Incoming(OrganizationKind kind, string note)
    {
        if (HasAny(note, ["IADE", "IADESI"])) return "iade";
        if (HasAny(note, ["BURS", "BURSU"])) return "burs-harclik";
        if (HasAny(note, ["MAAS", "MAASI", "MAAS ODEMESI"])) return "maas";
        if (kind == OrganizationKind.Company && HasAny(note, ["FATURA", "FATURASI", "HAKEDIS", "HAKEDISI", "SERBEST MESLEK"]))
            return "serbest-gelir";
        return null;
    }

    private static string Undotted(string text) =>
        string.Join(' ', text.Replace(".", "", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static bool HasAny(string text, IEnumerable<string> phrases)
    {
        var padded = $" {text} ";
        return phrases.Any(p => padded.Contains($" {p} ", StringComparison.Ordinal));
    }
}
