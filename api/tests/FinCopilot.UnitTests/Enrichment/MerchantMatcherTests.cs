using System.Text.Json;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence.Seed;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>Gerçek seed kataloğu (<see cref="MerchantCatalog"/>) ile eşleştirme.</summary>
public class MerchantMatcherTests
{
    internal static readonly MerchantMatcher Seed = new(
        MerchantCatalog.Aliases, MerchantCatalog.Merchants.ToDictionary(m => m.Id, m => m.DefaultCategoryId));

    private static Guid Id(string canonical) => MerchantCatalog.StableId("merchant", canonical);

    [Theory]
    [InlineData("MIGROS 4521 KADIKOY TR", "MIGROS", "market")]
    [InlineData("MIGROS SANAL MARKET", "MIGROS", "market")]
    [InlineData("GETIR*BUYUK 1234", "GETIR", "market")]
    [InlineData("GETIR YEMEK*4411", "GETIR", "yeme-icme")]
    [InlineData("TRENDYOL GO*MARKET", "TRENDYOL", "market")]
    [InlineData("TRENDYOL YEMEK", "TRENDYOL", "yeme-icme")]
    [InlineData("BILETIX*ULASIM", "BILETIX", "ulasim")]
    [InlineData("BILETIX.COM", "BILETIX", "eglence")]
    [InlineData("UBER *TRIP", "UBER", "ulasim")]
    [InlineData("YENILENMIS TELEFON*EASYCEP", "EASYCEP", "elektronik")]
    [InlineData("TURKCELL SUPERONLINE FATURA", "TURKCELL", "telefon-internet")]
    [InlineData("CK BOGAZICI ELEKTRIK", "CK BOGAZICI ELEKTRIK", "elektrik")]
    [InlineData("SPOTIFY P2F8A1 STOCKHOLM", "SPOTIFY", "abonelik")]
    [InlineData("APPLE.COM/BILL ICLOUD", "APPLE", "abonelik")]
    [InlineData("FLO*ONLINE", "FLO", "giyim")]
    [InlineData("IYZICO*SPOTIFY", "SPOTIFY", "abonelik")] // ödeme kuruluşu öneki
    [InlineData("A-101 4412 BORNOVA", "A101", "market")] // tireli yazım
    [InlineData("LUKOIL 12 BORNOVA", "LUKOIL", "akaryakit")] // OSM listesi
    [InlineData("PASAPORTPIZZA KONAK", "PASAPORT PIZZA", "yeme-icme")] // bitişik yazım
    [InlineData("BEST", "BEST", "akaryakit")]
    public void Finds_merchant_and_category(string raw, string merchant, string category)
    {
        var m = Seed.Match(DescriptionNormalizer.Normalize(raw));

        Assert.NotNull(m);
        Assert.Equal(Id(merchant), m.MerchantId);
        Assert.Equal(CategoryCatalog.IdOf(category), m.CategoryId);
    }

    [Theory]
    [InlineData("TRENDYOL.COM", "TRENDYOL")]
    [InlineData("IYZICO*TRENDYOL", "TRENDYOL")]
    [InlineData("HEPSIBURADA.COM", "HEPSIBURADA")]
    [InlineData("AMAZON MKTPLACE PMTS", "AMAZON")]
    [InlineData("PEGASUS HAVA YOLLARI", "PEGASUS")]
    public void Marketplaces_are_found_without_category(string raw, string merchant)
    {
        var m = Seed.Match(DescriptionNormalizer.Normalize(raw));

        Assert.NotNull(m);
        Assert.Equal(Id(merchant), m.MerchantId);
        Assert.Null(m.CategoryId);
    }

    [Theory]
    [InlineData("LOKANTA BORNOVA 8301")] // genel kelime → ML
    [InlineData("ECZANE ALSANCAK 9039")]
    [InlineData("MIGROSX TICARET")] // kalıp kelimenin ortasında değil
    [InlineData("IYZICO*KUZEY KIRTASIYE")]
    [InlineData("BEST KIRTASIYE")] // genel sözcük olan marka yalnız birebir eşleşir
    [InlineData("KELEBEK ANAOKULU")]
    [InlineData("")]
    public void Unknown_or_generic_text_is_left_to_ml(string raw)
    {
        Assert.Null(Seed.Match(DescriptionNormalizer.Normalize(raw)));
    }

    [Fact]
    public void Real_mock_card_movements_are_mostly_matched()
    {
        // Gerçek Mock HHS yanıtı: alışverişlerin büyük kısmı kataloğa düşer, kalanlar genel adlardır (ML'e).
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Hhs", "Fixtures", "kart-hareketleri.json"));
        // Tablo 25: alışverişte MCC zorunlu ve açıklama yalnız işyeri adı; MCC'siz satırlar (faiz, ödeme) dışarıda.
        var shops = JsonDocument.Parse(json).RootElement.GetProperty("hareketBilgileri").EnumerateArray()
            .Where(m => m.TryGetProperty("saticiKategoriKodu", out _) && m.GetProperty("borcAlacak").GetString() == "B")
            .Select(m => DescriptionNormalizer.Normalize(m.GetProperty("islemAciklamasi").GetString()))
            .ToList();

        var unmatched = shops.Where(s => Seed.Match(s) is null).Distinct().Order().ToList();

        Assert.NotEmpty(shops);
        Assert.All(unmatched, s => Assert.Matches("^(LOKANTA|ECZANE|OTEL)$", s));
    }
}
