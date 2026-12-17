using System.Security.Cryptography;
using System.Text;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Infrastructure.Persistence.Seed;

/// <summary>
/// İşyeri ve açıklama kalıpları (<c>merchants</c>, <c>merchant_aliases</c>; kaynak <c>seed</c>).
/// Mock HHS üretecinin işyeri şablonlarından (<c>mock-hhs/app/generator/merchants.py</c>, personaların abonelik ve
/// fatura kurumları) ve yaygın birkaç Türk zincirinden türetildi. İkinci kaynak <c>osm_brands.csv</c>: OpenStreetMap'e
/// göre Türkiye'de en az 10 yeri olan zincirler (<c>api/tools/brands/build_brands.py</c>, elle seçim yok; ODbL).
/// <b>Katalog dondurulmuştur</b> (14.12.2026): bağımsız test seti bu listeye göre toplanır, sonrasında ekleme yapılmaz;
/// <c>CatalogTests.Catalog_is_frozen</c> denetler.
///
/// Kalıplar <b>normalize edilmiş açıklama</b> üzerinde çalışır (İP4-2 <c>DescriptionNormalizer</c>): büyük harf,
/// Türkçe karakterler katlanmış (İ→I, Ş→S…), rakam blokları / ilçe / "TR" eki atılmış, <c>*</c> iki yanında boşluk.
/// <list type="bullet">
/// <item><c>prefix</c>: açıklama kalıpla başlar ve ardından harf/rakam gelmez (MIGROS ≠ MIGROSX; BILETIX ✓ BILETIX.COM).</item>
/// <item><c>exact</c>: açıklama tam olarak kalıp.</item>
/// <item><c>regex</c>: .NET düzenli ifadesi.</item>
/// </list>
/// Birden çok kalıp eşleşirse en uzunu kazanır. Pazar yerlerinin (Trendyol, Hepsiburada, Amazon, n11) ve birden çok
/// kategoride satış yapan işyerlerinin varsayılan kategorisi yoktur: işyeri bulunur, kategori ML'e kalır.
/// Kimlikler adlardan türetilir (sabit GUID), böylece migration'lar tekrarlanabilir.
/// </summary>
public static class MerchantCatalog
{
    private sealed record Entry(string Canonical, string Display, string? Category, params AliasEntry[] Aliases);

    private sealed record AliasEntry(string Pattern, string Type = "prefix", string? Category = null);

    private static AliasEntry P(string pattern, string? category = null) => new(pattern, "prefix", category);

    private static AliasEntry R(string regex, string? category = null) => new(regex, "regex", category);

    private static readonly Entry[] Entries =
    [
        // Market
        new("MIGROS", "Migros", "market", P("MIGROS"), P("MACROCENTER")),
        new("A101", "A101", "market", P("A101")),
        new("BIM", "BİM", "market", P("BIM BIRLESIK MAGAZALAR"), P("BIM")),
        new("SOK", "ŞOK", "market", P("SOK MARKETLER"), P("SOK MARKET")),
        new("CARREFOURSA", "CarrefourSA", "market", P("CARREFOURSA"), P("CARREFOUR")),
        new("FILE", "File", "market", P("FILE MARKET")),
        new("METRO", "Metro", "market", P("METRO GROSMARKET"), P("METRO TOPTAN")),
        new("HAKMAR", "Hakmar", "market", P("HAKMAR")),
        new("TARIM KREDI", "Tarım Kredi", "market", P("TARIM KREDI")),
        new("GETIR", "Getir", "market", P("GETIR * BUYUK"), P("GETIR YEMEK", "yeme-icme"), P("GETIR")),

        // Yeme-içme
        new("STARBUCKS", "Starbucks", "yeme-icme", P("STARBUCKS")),
        new("KAHVE DUNYASI", "Kahve Dünyası", "yeme-icme", P("KAHVE DUNYASI")),
        new("BURGER KING", "Burger King", "yeme-icme", P("BURGER KING")),
        new("SIMIT SARAYI", "Simit Sarayı", "yeme-icme", P("SIMIT SARAYI")),
        new("MADO", "Mado", "yeme-icme", P("MADO")),
        new("YEMEKSEPETI", "Yemeksepeti", "yeme-icme", P("YEMEKSEPETI")),
        new("MCDONALDS", "McDonald's", "yeme-icme", P("MCDONALDS"), P("MC DONALDS")),
        new("DOMINOS", "Domino's", "yeme-icme", P("DOMINOS")),
        new("POPEYES", "Popeyes", "yeme-icme", P("POPEYES")),
        new("KFC", "KFC", "yeme-icme", P("KFC")),

        // Akaryakıt
        new("SHELL", "Shell", "akaryakit", P("SHELL")),
        new("OPET", "Opet", "akaryakit", P("OPET")),
        new("BP", "BP", "akaryakit", P("BP")),
        new("PETROL OFISI", "Petrol Ofisi", "akaryakit", P("PETROL OFISI"), P("PO PETROL")),
        new("TOTAL", "TotalEnergies", "akaryakit", P("TOTALENERGIES"), P("TOTAL ISTASYON")),
        new("AYTEMIZ", "Aytemiz", "akaryakit", P("AYTEMIZ")),

        // Ulaşım
        new("ISTANBULKART", "İstanbulkart", "ulasim", P("ISTANBULKART")),
        new("MARTI", "Martı", "ulasim", P("MARTI TEKNOLOJI"), P("MARTI SCOOTER")),
        new("BITAKSI", "BiTaksi", "ulasim", P("BITAKSI")),
        new("OBILET", "obilet", "ulasim", P("OBILET.COM"), P("OBILET")),
        new("THY", "Türk Hava Yolları", "ulasim", P("THY"), P("TURK HAVA YOLLARI")),
        new("UBER", "Uber", "ulasim", P("UBER * TRIP"), P("UBER")),
        // Uçak bileti hem ulaşım hem seyahat olabilir: kategori ML'e kalır.
        new("PEGASUS", "Pegasus", null, P("PEGASUS")),

        // Giyim
        new("LC WAIKIKI", "LC Waikiki", "giyim", P("LC WAIKIKI"), P("LCW")),
        new("DEFACTO", "DeFacto", "giyim", P("DEFACTO")),
        new("KOTON", "Koton", "giyim", P("KOTON")),
        new("ZARA", "Zara", "giyim", P("ZARA")),
        new("FLO", "FLO", "giyim", P("FLO * ONLINE"), P("FLO MAGAZACILIK"), P("FLO")),
        new("MAVI", "Mavi", "giyim", P("MAVI GIYIM")),

        // Elektronik
        new("MEDIAMARKT", "MediaMarkt", "elektronik", P("MEDIAMARKT"), P("MEDIA MARKT")),
        new("TEKNOSA", "Teknosa", "elektronik", P("TEKNOSA")),
        new("VATAN BILGISAYAR", "Vatan Bilgisayar", "elektronik", P("VATAN BILGISAYAR")),
        new("EASYCEP", "Easycep", "elektronik", R(@"\bEASYCEP\b")),

        // Sağlık ve kozmetik
        new("GRATIS", "Gratis", "saglik-kozmetik", P("GRATIS")),
        new("WATSONS", "Watsons", "saglik-kozmetik", P("WATSONS")),
        new("ROSSMANN", "Rossmann", "saglik-kozmetik", P("ROSSMANN")),

        // Eğlence
        new("CINEMAXIMUM", "Cinemaximum", "eglence", P("CINEMAXIMUM")),
        new("BILETIX", "Biletix", "eglence", P("BILETIX * ULASIM", "ulasim"), P("BILETIX")),
        new("STEAM", "Steam", "eglence", P("STEAM")),
        new("PLAYSTATION NETWORK", "PlayStation Network", "eglence", P("PLAYSTATION NETWORK"), P("PLAYSTATION")),

        // Ev ve yaşam
        new("KOCTAS", "Koçtaş", "ev-yasam", P("KOCTAS")),
        new("IKEA", "IKEA", "ev-yasam", P("IKEA")),
        new("ENGLISH HOME", "English Home", "ev-yasam", P("ENGLISH HOME")),

        // Seyahat
        new("BOOKING.COM", "Booking.com", "seyahat", P("BOOKING.COM"), P("BOOKING")),
        new("AIRBNB", "Airbnb", "seyahat", P("AIRBNB")),
        new("AVIS", "Avis", "seyahat", P("AVIS RENT A CAR"), P("AVIS")),

        // Abonelik
        new("SPOTIFY", "Spotify", "abonelik", P("SPOTIFY")),
        new("NETFLIX", "Netflix", "abonelik", P("NETFLIX.COM"), P("NETFLIX")),
        new("YOUTUBE PREMIUM", "YouTube Premium", "abonelik", P("GOOGLE * YOUTUBEPREMIUM"), P("GOOGLE * YOUTUBE"), P("YOUTUBEPREMIUM")),
        new("APPLE", "Apple", "abonelik", P("APPLE.COM/BILL"), P("APPLE.COM")),
        new("ADOBE", "Adobe", "abonelik", P("ADOBE")),
        new("FIGMA", "Figma", "abonelik", P("FIGMA")),
        new("OPENAI", "OpenAI", "abonelik", P("OPENAI")),
        new("MACFIT", "MACFit", "abonelik", P("MACFIT")),
        new("DISNEY PLUS", "Disney+", "abonelik", P("DISNEY PLUS"), P("DISNEYPLUS")),
        new("AMAZON PRIME", "Amazon Prime", "abonelik", P("AMAZON PRIME")),

        // Fatura: telefon ve internet
        new("TURKCELL", "Turkcell", "telefon-internet", P("TURKCELL")),
        new("VODAFONE", "Vodafone", "telefon-internet", P("VODAFONE")),
        new("TURK TELEKOM", "Türk Telekom", "telefon-internet", P("TURK TELEKOM")),

        // Fatura: elektrik, doğalgaz, su (kurum fatura ödemelerinde karşı taraf adı)
        new("CK BOGAZICI ELEKTRIK", "CK Boğaziçi Elektrik", "elektrik", P("CK BOGAZICI ELEKTRIK")),
        new("GEDIZ ELEKTRIK", "Gediz Elektrik", "elektrik", P("GEDIZ ELEKTRIK")),
        new("ENERJISA", "Enerjisa", "elektrik", P("ENERJISA")),
        new("IGDAS", "İGDAŞ", "dogalgaz", P("IGDAS")),
        new("IZMIRGAZ", "İzmirgaz", "dogalgaz", P("IZMIRGAZ")),
        new("BASKENTGAZ", "Başkentgaz", "dogalgaz", P("BASKENTGAZ")),
        new("ISKI", "İSKİ", "su", P("ISKI")),
        new("IZSU", "İZSU", "su", P("IZSU")),
        new("ASKI", "ASKİ", "su", P("ASKI")),

        // Pazar yerleri: işyeri bilinir, kategori ürüne göre değişir (ML). Trendyol'un yemek/market kolları ayrıdır.
        new("TRENDYOL", "Trendyol", null,
            P("TRENDYOL GO * MARKET", "market"), P("TRENDYOL GO", "market"), P("TRENDYOL YEMEK", "yeme-icme"),
            P("TRENDYOL.COM"), P("IYZICO * TRENDYOL"), P("TRENDYOL")),
        new("HEPSIBURADA", "Hepsiburada", null, P("HEPSIBURADA.COM"), P("HEPSIBURADA")),
        new("AMAZON", "Amazon", null, P("AMAZON.COM.TR"), P("AMAZON MKTPLACE"), P("AMAZON")),
        new("N11", "n11", null, P("N11.COM"), P("N11")),
    ];

    private static readonly Entry[] AllEntries = [.. Entries, .. OsmBrands()];

    public static IEnumerable<Merchant> Merchants => AllEntries.Select(e => new Merchant
    {
        Id = StableId("merchant", e.Canonical),
        CanonicalName = e.Canonical,
        DisplayName = e.Display,
        DefaultCategoryId = e.Category is null ? null : CategoryCatalog.IdOf(e.Category),
    });

    public static IEnumerable<MerchantAlias> Aliases => AllEntries.SelectMany(e => e.Aliases.Select(a => new MerchantAlias
    {
        Id = StableId("alias", $"{e.Canonical}|{a.Type}|{a.Pattern}"),
        MerchantId = StableId("merchant", e.Canonical),
        Pattern = a.Pattern,
        PatternType = a.Type,
        Source = "seed",
        CategoryId = a.Category is null ? null : CategoryCatalog.IdOf(a.Category),
    }));

    /// <summary>
    /// OSM zincirleri. Elle yazılmış kalıplardan birinin zaten tanıdığı marka atlanır (elle yazılan önceliklidir).
    /// Birden çok sözcüklü adların bitişik yazımı da kalıptır (banka ekstrelerinde boşluk sık düşer).
    /// </summary>
    private static IEnumerable<Entry> OsmBrands()
    {
        using var stream = typeof(MerchantCatalog).Assembly.GetManifestResourceStream("osm_brands.csv")
            ?? throw new InvalidOperationException("osm_brands.csv gömülü değil.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var curated = Entries.SelectMany(e => e.Aliases).ToList();
        var used = curated.Select(a => a.Pattern).ToHashSet(StringComparer.Ordinal);
        var names = Entries.Select(e => e.Canonical).ToHashSet(StringComparer.Ordinal);
        reader.ReadLine(); // başlık: pattern,display,category,match,places
        while (reader.ReadLine() is { } line)
        {
            // display virgül içerebilir: ilk alan ve son üç alan sabit.
            var first = line.IndexOf(',', StringComparison.Ordinal);
            var places = line.LastIndexOf(',');
            var match = line.LastIndexOf(',', places - 1);
            var category = line.LastIndexOf(',', match - 1);
            var type = line[(match + 1)..places];
            var pattern = line[..first];
            var slug = line[(category + 1)..match];
            if (names.Contains(pattern) || curated.Any(a => IsCoveredBy(pattern, a))) continue;

            var aliases = new[] { pattern, pattern.Replace(" ", "", StringComparison.Ordinal) }
                .Where(p => used.Add(p)).Select(p => new AliasEntry(p, type)).ToArray();
            if (aliases.Length == 0) continue;
            yield return new Entry(pattern, line[(first + 1)..category].Trim('"'), slug.Length == 0 ? null : slug, aliases);
        }
    }

    private static bool IsCoveredBy(string pattern, AliasEntry alias) =>
        alias.Type == "prefix" && (pattern == alias.Pattern || pattern.StartsWith(alias.Pattern + " ", StringComparison.Ordinal));

    /// <summary>Addan türetilmiş sabit GUID (MD5; güvenlik amaçlı değil, sadece tekrarlanabilirlik için).</summary>
    public static Guid StableId(string kind, string name) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"fincopilot:{kind}:{name}")));
}
