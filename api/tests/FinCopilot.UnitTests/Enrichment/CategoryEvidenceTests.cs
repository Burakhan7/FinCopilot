using System.Reflection;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using R = FinCopilot.Application.Enrichment.CategoryEvidence.Reason;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>
/// W4: <c>fusion</c> kararının kanıt türleri saklanan gerekçeden türetilir (<see cref="CategoryEvidence.Of"/>). Gerekçe parçaları
/// yalnız <see cref="CategoryEvidence.Reason"/> biçimleriyle yazılır; yeni biçim (yeni yöntem ya da kanıt türü) eklenip burada
/// karşılığı yazılmazsa test düşer.
/// </summary>
public class CategoryEvidenceTests
{
    private static readonly EnrichmentOptions O = new();
    private static int Id(string slug) => CategoryCatalog.IdOf(slug);

    /// <summary>Her biçim yöntemi ve beklenen türü. Yeni yöntem eklenince <see cref="Every_reason_format_has_a_kind"/> düşer.</summary>
    public static TheoryData<string, string, string> Formats => new()
    {
        { nameof(R.List), R.List("MIGROS"), CategoryEvidence.MerchantList },
        { nameof(R.MccCode), R.MccCode("5411", null), CategoryEvidence.Mcc },
        { nameof(R.MccCode), R.MccCode("5411", "IYZICO"), CategoryEvidence.Mcc },
        { nameof(R.ExactSpread), R.ExactSpread("5812"), CategoryEvidence.NameSpread },
        { nameof(R.FuzzySpread), R.FuzzySpread("KOSEBASI KAHVE", "5814", 0.55m), CategoryEvidence.NameSpread },
        { nameof(R.Purpose), R.Purpose("KIRA"), CategoryEvidence.PurposeKeyword },
        { nameof(R.ModelScore), R.ModelScore(0.91m), CategoryEvidence.Model },
    };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Every_reason_format_has_a_kind(string method, string reason, string kind)
    {
        Assert.Equal(kind, CategoryEvidence.KindOf(reason));
        Assert.Equal([kind], CategoryEvidence.Of(CategorySource.Fusion, reason)!);
        Assert.Contains(method, typeof(R).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(m => m.Name));
    }

    [Fact]
    public void Every_reason_method_and_evidence_kind_is_covered()
    {
        var covered = Formats.Select(row => (string)row[0]).ToHashSet();
        var methods = typeof(R).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => m.Name).ToHashSet();
        Assert.Equal(methods.Order(), covered.Order());

        // Ada dayanan ve MCC kanıt türlerinin hepsi bir türe eşlenir (kesin kaynak fusion'a girmez).
        var kinds = Enum.GetValues<EvidenceKind>().Where(k => k != EvidenceKind.Precise).ToList();
        Assert.Equal([EvidenceKind.MerchantList, EvidenceKind.FuzzySpread, EvidenceKind.PurposeKeyword, EvidenceKind.Model, EvidenceKind.Mcc], kinds);
    }

    private static Evidence E(EvidenceKind kind, string slug, decimal score, string source, string reason) => new(kind, Id(slug), score, source, reason);

    public static TheoryData<string, Evidence[], string[]> Decisions => new()
    {
        { "liste", [E(EvidenceKind.MerchantList, "market", 0.85m, CategorySource.Alias, R.List("MIGROS"))], [CategoryEvidence.MerchantList] },
        {
            "liste + MCC",
            [E(EvidenceKind.MerchantList, "market", 0.85m, CategorySource.Alias, R.List("MIGROS")), E(EvidenceKind.Mcc, "market", 0.90m, CategorySource.Mcc, R.MccCode("5411", null))],
            [CategoryEvidence.MerchantList, CategoryEvidence.Mcc]
        },
        { "MCC", [E(EvidenceKind.Mcc, "market", 0.90m, CategorySource.Mcc, R.MccCode("5411", null))], [CategoryEvidence.Mcc] },
        {
            "liste + ödeme kuruluşlu MCC",
            [E(EvidenceKind.MerchantList, "giyim", 0.85m, CategorySource.Alias, R.List("BUTIK")), E(EvidenceKind.Mcc, "giyim", 0.50m, CategorySource.Mcc, R.MccCode("5651", "IYZICO"))],
            [CategoryEvidence.MerchantList, CategoryEvidence.Mcc]
        },
        {
            // Çelişki eki ("; liste kazandı, MCC … ile çelişiyor") türe girmez.
            "liste MCC ile çelişiyor",
            [E(EvidenceKind.MerchantList, "market", 0.85m, CategorySource.Alias, R.List("MIGROS")), E(EvidenceKind.Mcc, "akaryakit", 0.90m, CategorySource.Mcc, R.MccCode("5541", null))],
            [CategoryEvidence.MerchantList]
        },
        { "tam yayılım", [E(EvidenceKind.Mcc, "yeme-icme", 0.90m, CategorySource.Mcc, R.ExactSpread("5812"))], [CategoryEvidence.NameSpread] },
        {
            "bulanık yayılım + MCC",
            [E(EvidenceKind.FuzzySpread, "yeme-icme", 0.55m, CategorySource.Mcc, R.FuzzySpread("KOSEBASI", "5814", 0.55m)), E(EvidenceKind.Mcc, "yeme-icme", 0.90m, CategorySource.Mcc, R.MccCode("5814", null))],
            [CategoryEvidence.NameSpread, CategoryEvidence.Mcc]
        },
        { "amaç sözcüğü", [E(EvidenceKind.PurposeKeyword, "kira", 0.85m, CategorySource.Rule, R.Purpose("KIRA"))], [CategoryEvidence.PurposeKeyword] },
        { "model", [E(EvidenceKind.Model, "saglik-kozmetik", 0.91m * 0.8m, CategorySource.Ml, R.ModelScore(0.91m))], [CategoryEvidence.Model] },
        {
            "model + MCC",
            [E(EvidenceKind.Model, "saglik-kozmetik", 0.70m * 0.8m, CategorySource.Ml, R.ModelScore(0.70m)), E(EvidenceKind.Mcc, "saglik-kozmetik", 0.90m, CategorySource.Mcc, R.MccCode("5912", null))],
            [CategoryEvidence.Model, CategoryEvidence.Mcc]
        },
    };

    [Theory]
    [MemberData(nameof(Decisions))]
    public void Resolver_decisions_map_to_their_evidence(string name, Evidence[] evidence, string[] expected)
    {
        var r = EvidenceResolver.Resolve(evidence, O);
        Assert.True(r.Source == CategorySource.Fusion, $"{name}: {r.Reason}");
        Assert.Equal(expected, CategoryEvidence.Of(r.Source, r.Reason)!);
    }

    [Fact]
    public void Only_fusion_has_evidence()
    {
        // Kesin kaynak, kullanıcı, eşleştirme: null. Kategorisiz (belirsiz / baraj altı): null.
        var precise = EvidenceResolver.Resolve([E(EvidenceKind.Precise, "maas", 0.95m, CategorySource.IslAmc, "islAmc 05")], O);
        Assert.Null(CategoryEvidence.Of(precise.Source, precise.Reason));
        Assert.Null(CategoryEvidence.Of(CategorySource.User, "kullanıcı kuralı"));
        Assert.Null(CategoryEvidence.Of(CategorySource.Match, "taksit: ilk taksitin kategorisi"));

        var low = EvidenceResolver.Resolve([E(EvidenceKind.FuzzySpread, "yeme-icme", 0.55m, CategorySource.Mcc, R.FuzzySpread("KOSEBASI", "5814", 0.55m))], O);
        Assert.Null(low.CategoryId);
        Assert.StartsWith("baraj altı", low.Reason);
        Assert.Null(CategoryEvidence.Of(low.Source, low.Reason));
        Assert.Null(CategoryEvidence.Of(CategorySource.Fusion, null));
    }
}
