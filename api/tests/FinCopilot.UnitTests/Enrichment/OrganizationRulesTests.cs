using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.UnitTests.Enrichment;

public class OrganizationRulesTests
{
    private static CategoryDecision Decide(string direction, string description, string? counterparty,
        string islTur = "EFT", string? islAmc = null) =>
        CategoryRules.Decide(new CategorizationInput
        {
            Id = Guid.NewGuid(), Kind = "account", Direction = direction, IslTur = islTur, IslAmc = islAmc,
            Description = DescriptionNormalizer.Normalize(description),
            Counterparty = DescriptionNormalizer.Normalize(counterparty),
        }, new CategorizationContext { Merchants = MerchantMatcherTests.Seed });

    [Theory]
    [InlineData("B", "EFT GIDEN - Çamlık Sitesi Yönetimi - kasım", "Çamlık Sitesi Yönetimi", "aidat")]
    [InlineData("B", "FAST GIDEN - Gül Apt. Yönetimi", "Gül Apt. Yönetimi", "aidat")]
    [InlineData("B", "EFT GIDEN - T.C. Gelir İdaresi Başkanlığı - MTV", "T.C. Gelir İdaresi Başkanlığı", "vergi-sgk")]
    [InlineData("B", "HAVALE - Alaybey Vergi Dairesi Müdürlüğü", "Alaybey Vergi Dairesi Müdürlüğü", "vergi-sgk")]
    [InlineData("B", "EFT GIDEN - S.G.K. - prim", "S.G.K.", "vergi-sgk")]
    [InlineData("B", "EFT GIDEN - Yunusemre Belediyesi - emlak vergisi", "Yunusemre Belediyesi", "vergi-sgk")]
    [InlineData("B", "EFT GIDEN - Örnek Belediyesi - su faturası", "Örnek Belediyesi", "su")]
    [InlineData("B", "EFT GIDEN - Deniz Gayrimenkul A.Ş. - kasım kira", "Deniz Gayrimenkul A.Ş.", "kira")]
    [InlineData("B", "EFT GIDEN - Defne Tesis Yönetim Ltd. Şti. - aidat", "Defne Tesis Yönetim Ltd. Şti.", "aidat")]
    [InlineData("A", "EFT - Deniz Yazılım A.Ş. - kasım maaş", "Deniz Yazılım A.Ş.", "maas")]
    [InlineData("A", "EFT - Defne Medya LTD.ŞTİ. - fatura 2026/11", "Defne Medya LTD.ŞTİ.", "serbest-gelir")]
    [InlineData("A", "EFT - SGK - emekli maaşı", "SGK", "maas")]
    [InlineData("A", "EFT - Gelir İdaresi Başkanlığı - vergi iadesi", "Gelir İdaresi Başkanlığı", "iade")]
    public void Institution_decides_category(string direction, string description, string counterparty, string slug)
    {
        var d = Decide(direction, description, counterparty);

        Assert.Equal(CategoryCatalog.IdOf(slug), d.CategoryId);
        Assert.Equal(CategorySource.Rule, d.Source);
    }

    [Fact]
    public void Description_is_used_when_counterparty_is_missing()
    {
        Assert.Equal(CategoryCatalog.IdOf("aidat"), Decide("B", "EFT GIDEN CAMLIK SITESI YONETIMI", null).CategoryId);
    }

    [Theory]
    [InlineData("B", "EFT GIDEN - Deniz Ticaret A.Ş. - ödeme", "Deniz Ticaret A.Ş.")] // şirkete giden, amaç belirsiz
    [InlineData("A", "EFT - Deniz Ticaret A.Ş.", "Deniz Ticaret A.Ş.")]
    [InlineData("B", "EFT GIDEN - Kira Yapı Ltd Şti - ödeme", "Kira Yapı Ltd Şti")] // "kira" şirketin adında
    public void Unclear_cases_are_left_to_the_model(string direction, string description, string counterparty)
    {
        Assert.False(Decide(direction, description, counterparty).IsDecided);
    }

    [Theory]
    [InlineData("B", "EFT GIDEN - Örnek Belediye Spor Kulübü", "Örnek Belediye Spor Kulübü", "transfer-giden")] // kurum değil
    [InlineData("B", "FAST GIDEN - Selin Aksoy - aidat", "Selin Aksoy", "transfer-giden")] // kişi: D10
    [InlineData("A", "FAST - Selin Aksoy - sgk param", "Selin Aksoy", "transfer-gelen")] // kurum yalnızca karşı taraf adında aranır
    public void Non_institution_counterparty_is_a_person_transfer(string direction, string description, string counterparty, string slug)
    {
        var d = Decide(direction, description, counterparty);
        Assert.Equal((CategoryCatalog.IdOf(slug), MovementType.TransferPerson), (d.CategoryId, d.Type));
    }

    [Fact]
    public void Purpose_code_comes_before_institution_name()
    {
        var d = Decide("B", "EFT GIDEN - Deniz Gayrimenkul A.Ş. - aidat", "Deniz Gayrimenkul A.Ş.", islAmc: "01");

        Assert.Equal(CategoryCatalog.IdOf("kira"), d.CategoryId);
        Assert.Equal(CategorySource.IslAmc, d.Source);
    }

    [Fact]
    public void Applies_only_to_transfers()
    {
        // Üye işyeri harcamasında A.Ş. sıradandır; kurum kuralı çalışmaz.
        Assert.False(Decide("B", "DENIZ TICARET A.S. KIRA", null, islTur: "UYE_ISYERI_ISLEMLERI").IsDecided);
    }
}
