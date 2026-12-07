using System.Text;

namespace FinCopilot.Application.Enrichment;

/// <summary>
/// Banka açıklamasını eşleştirme ve modele girdi için sadeleştirir. Aynı işyerinin farklı şube/terminal/ilçe
/// yazımları aynı metne iner: <c>"MIGROS 4521 KADIKOY TR"</c> → <c>"MIGROS"</c>,
/// <c>"GETIR*BUYUK 1234"</c> → <c>"GETIR * BUYUK"</c>.
/// <list type="number">
/// <item>Büyük harf, Türkçe karakterler ASCII'ye katlanır (İ→I, Ş→S, Ğ→G, Ü→U, Ö→O, Ç→C).</item>
/// <item><c>*</c> ayrı token olur; kesme işareti silinir (MCDONALD'S → MCDONALDS); harf, rakam ve <c>. / &amp; -</c> dışındaki
/// karakterler boşluk olur.</item>
/// <item>İlk token hariç: sadece rakamdan oluşan bloklar (şube/terminal no), il ve ilçe adları, ülke ekleri (TR…) silinir.
/// İlk token işyerinin adıdır, hiç silinmez.</item>
/// <item>Tek başına <c>-</c> silinir, art arda/uçtaki <c>*</c> temizlenir, boşluklar teke iner.</item>
/// </list>
/// <c>ai-service</c> aynı kuralları uygular (eğitim ve tahmin aynı girdiyi görsün); değişiklik iki tarafa birlikte yapılır.
/// </summary>
public static class DescriptionNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        var sb = new StringBuilder(text.Length + 8);
        foreach (var raw in text.ToUpperInvariant())
        {
            var c = Fold(raw);
            if (c is '\'' or '’' or '`' or '̇') continue;
            if (c == '*') sb.Append(" * ");
            else if (c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '/' or '&' or '-') sb.Append(c);
            else sb.Append(' ');
        }

        var tokens = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>(tokens.Length);
        for (var i = 0; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (t == "-" || (i > 0 && (IsNumberBlock(t) || Places.Contains(t) || CountrySuffixes.Contains(t))))
                continue;
            // Art arda iki '*' tek olur.
            if (t == "*" && kept.Count > 0 && kept[^1] == "*") continue;
            kept.Add(t);
        }

        // Baştaki/sondaki '*' anlamsız ("BITAKSI*1234" → "BITAKSI").
        var start = 0;
        var end = kept.Count;
        while (start < end && kept[start] == "*") start++;
        while (end > start && kept[end - 1] == "*") end--;
        return string.Join(' ', kept.Skip(start).Take(end - start));
    }

    private static char Fold(char c) => c switch
    {
        // Noktasız ı ToUpperInvariant ile büyümez; elle katlanır.
        'İ' or 'I' or 'ı' or 'Î' or 'Ì' or 'Í' => 'I',
        'Ş' => 'S',
        'Ğ' => 'G',
        'Ü' or 'Û' or 'Ù' or 'Ú' => 'U',
        'Ö' or 'Ô' or 'Ò' or 'Ó' => 'O',
        'Ç' => 'C',
        'Â' or 'À' or 'Á' or 'Ä' => 'A',
        'Ê' or 'È' or 'É' => 'E',
        _ => c,
    };

    /// <summary>"4521", "12.30", "0212-555": rakam içeren ve harf içermeyen token.</summary>
    private static bool IsNumberBlock(string t)
    {
        var hasDigit = false;
        foreach (var c in t)
        {
            if (char.IsAsciiDigit(c)) hasDigit = true;
            else if (c is not ('.' or '/' or '-')) return false;
        }
        return hasDigit;
    }

    private static readonly HashSet<string> CountrySuffixes = ["TR", "TUR", "TURKEY", "TURKIYE"];

    /// <summary>
    /// 81 il (katlanmış yazım + yaygın kısa adlar), Mock HHS ilçeleri ve büyük şehirlerin yaygın ilçe/semtleri.
    /// Kişi adı olabilecek yer adları (FATIH, KARTAL…) bilerek yok: karşı taraf adlarını bozmasın.
    /// </summary>
    private static readonly HashSet<string> Places =
    [
        // İller
        "ADANA", "ADIYAMAN", "AFYONKARAHISAR", "AFYON", "AGRI", "AMASYA", "ANKARA", "ANTALYA", "ARTVIN", "AYDIN",
        "BALIKESIR", "BILECIK", "BINGOL", "BITLIS", "BOLU", "BURDUR", "BURSA", "CANAKKALE", "CANKIRI", "CORUM",
        "DENIZLI", "DIYARBAKIR", "EDIRNE", "ELAZIG", "ERZINCAN", "ERZURUM", "ESKISEHIR", "GAZIANTEP", "ANTEP",
        "GIRESUN", "GUMUSHANE", "HAKKARI", "HATAY", "ISPARTA", "MERSIN", "ICEL", "ISTANBUL", "IST", "IZMIR",
        "KARS", "KASTAMONU", "KAYSERI", "KIRKLARELI", "KIRSEHIR", "KOCAELI", "IZMIT", "KONYA", "KUTAHYA",
        "MALATYA", "MANISA", "KAHRAMANMARAS", "MARAS", "MARDIN", "MUGLA", "MUS", "NEVSEHIR", "NIGDE", "ORDU",
        "RIZE", "SAKARYA", "ADAPAZARI", "SAMSUN", "SIIRT", "SINOP", "SIVAS", "TEKIRDAG", "TOKAT", "TRABZON",
        "TUNCELI", "SANLIURFA", "URFA", "USAK", "VAN", "YOZGAT", "ZONGULDAK", "AKSARAY", "BAYBURT", "KARAMAN",
        "KIRIKKALE", "BATMAN", "SIRNAK", "BARTIN", "ARDAHAN", "IGDIR", "YALOVA", "KARABUK", "KILIS", "OSMANIYE",
        "DUZCE",
        // Mock HHS ilçeleri (mock-hhs/app/generator/merchants.py DISTRICTS)
        "YUNUSEMRE", "SEHZADELER", "KADIKOY", "ATASEHIR", "BESIKTAS", "USKUDAR", "MALTEPE", "KONAK", "BORNOVA",
        "KARSIYAKA", "ALSANCAK",
        // İstanbul
        "SISLI", "BAKIRKOY", "BEYOGLU", "SARIYER", "BEYLIKDUZU", "ESENYURT", "PENDIK", "UMRANIYE", "BAGCILAR",
        "BAHCELIEVLER", "ZEYTINBURNU", "GAZIOSMANPASA", "KAGITHANE", "MECIDIYEKOY", "NISANTASI", "BOSTANCI",
        "ATAKOY", "KUCUKCEKMECE", "BUYUKCEKMECE", "AVCILAR", "SULTANBEYLI", "SANCAKTEPE", "CEKMEKOY", "TUZLA",
        // Ankara
        "CANKAYA", "KECIOREN", "YENIMAHALLE", "ETIMESGUT", "SINCAN", "MAMAK", "KIZILAY", "GOLBASI",
        // İzmir
        "BUCA", "BAYRAKLI", "CIGLI", "GAZIEMIR", "NARLIDERE", "BALCOVA", "KARABAGLAR",
        // Diğer büyükşehirler
        "NILUFER", "OSMANGAZI", "MURATPASA", "KONYAALTI", "SELCUKLU", "MERAM", "SEYHAN", "CUKUROVA",
        "TEPEBASI", "ODUNPAZARI", "ATAKUM", "ILKADIM", "ORTAHISAR",
    ];
}
