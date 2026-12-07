using FinCopilot.Application.Enrichment;

namespace FinCopilot.UnitTests.Enrichment;

public class DescriptionNormalizerTests
{
    [Theory]
    // Şube/terminal numarası, ilçe, TR eki
    [InlineData("MIGROS 4521 KADIKOY TR", "MIGROS")]
    [InlineData("MIGROS 3832 KARSIYAKA TR", "MIGROS")]
    [InlineData("SOK MARKETLER 6604 KONAK", "SOK MARKETLER")]
    [InlineData("A101 YENI MAGAZACILIK KARSIYAKA", "A101 YENI MAGAZACILIK")]
    [InlineData("STARBUCKS ALSANCAK 3329", "STARBUCKS")]
    [InlineData("BURGER KING 7531 BORNOVA", "BURGER KING")]
    [InlineData("ZARA KONAK AVM", "ZARA AVM")]
    [InlineData("OPET YUNUSEMRE AKARYAKIT", "OPET AKARYAKIT")]
    [InlineData("LOKANTA BORNOVA 8301", "LOKANTA")]
    [InlineData("SHELL ISTANBUL 0212-555", "SHELL")]
    // Yıldız ayrı token, uçtaki yıldız ve rakamlar düşer
    [InlineData("GETIR*BUYUK 1234", "GETIR * BUYUK")]
    [InlineData("GETIR YEMEK*4411", "GETIR YEMEK")]
    [InlineData("BITAKSI*552", "BITAKSI")]
    [InlineData("YEMEKSEPETI*SIPARIS", "YEMEKSEPETI * SIPARIS")]
    [InlineData("OPENAI *CHATGPT SUBSCR", "OPENAI * CHATGPT SUBSCR")]
    [InlineData("GOOGLE *YOUTUBEPREMIUM", "GOOGLE * YOUTUBEPREMIUM")]
    [InlineData("IYZICO**TRENDYOL", "IYZICO * TRENDYOL")]
    // Türkçe karakter katlama, küçük harf
    [InlineData("Şok Marketler Üsküdar", "SOK MARKETLER")]
    [InlineData("İGDAŞ doğalgaz", "IGDAS DOGALGAZ")]
    [InlineData("çiğköfteci ılgın", "CIGKOFTECI ILGIN")]
    // Noktalı alan adları ve harf+rakam kodlar korunur
    [InlineData("NETFLIX.COM", "NETFLIX.COM")]
    [InlineData("APPLE.COM/BILL ICLOUD", "APPLE.COM/BILL ICLOUD")]
    [InlineData("AMAZON.COM.TR", "AMAZON.COM.TR")]
    [InlineData("SPOTIFY P2F8A1 STOCKHOLM", "SPOTIFY P2F8A1 STOCKHOLM")]
    // Kesme işareti, noktalama, tek başına tire
    [InlineData("MCDONALD'S #12, KADIKOY", "MCDONALDS")]
    [InlineData("FAST GIDEN - SELIN AKSOY - kira", "FAST GIDEN SELIN AKSOY KIRA")]
    [InlineData("EFT - PERA YAYINCILIK AS - fatura 2026/011", "EFT PERA YAYINCILIK AS FATURA")]
    // İlk token yer adı olsa da silinmez (işyeri adı)
    [InlineData("ANKARA SIMIT 12", "ANKARA SIMIT")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Normalizes_bank_descriptions(string? raw, string expected)
    {
        Assert.Equal(expected, DescriptionNormalizer.Normalize(raw));
    }

    [Fact]
    public void Is_idempotent()
    {
        foreach (var raw in new[] { "MIGROS 4521 KADIKOY TR", "GETIR*BUYUK 1234", "İGDAŞ doğalgaz", "TRENDYOL GO*MARKET" })
        {
            var once = DescriptionNormalizer.Normalize(raw);
            Assert.Equal(once, DescriptionNormalizer.Normalize(once));
        }
    }
}
