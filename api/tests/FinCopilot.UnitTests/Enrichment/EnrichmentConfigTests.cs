using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using Microsoft.Extensions.Configuration;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>Api ve Worker appsettings'teki <c>Enrichment</c> bölümü koddaki varsayılanlarla aynı bağlanır.</summary>
public class EnrichmentConfigTests
{
    [Theory]
    [InlineData("FinCopilot.Api")]
    [InlineData("FinCopilot.Worker")]
    public void Appsettings_bind_to_the_defaults(string project)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", project))) dir = dir.Parent;
        Assert.NotNull(dir);
        var config = new ConfigurationBuilder().AddJsonFile(Path.Combine(dir.FullName, "src", project, "appsettings.json")).Build();

        var options = config.GetSection(EnrichmentOptions.SectionName).Get<EnrichmentOptions>()!;

        Assert.Equal(new EnrichmentOptions().EffectivePurposeKeywords, options.EffectivePurposeKeywords);
        Assert.Equal(CategoryCatalog.IdOf("kira"), options.EffectivePurposeKeywords["KIRASI"]);
        Assert.Equal(new EnrichmentOptions().EffectivePaymentFacilitators.Order(), options.EffectivePaymentFacilitators.Order());
    }
}
