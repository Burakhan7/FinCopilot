using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence.Seed;

namespace FinCopilot.RuleEval;

/// <summary>
/// CSV'deki her işleme <see cref="CategoryRules.Decide"/> uygular (gerçek kural aşamaları, seed işyeri kataloğu).
/// <para>Girdi sütunları: <c>id, kind, description, counterparty, islTur, islAmc, direction</c>; isteğe bağlı <c>owner</c>
/// (hesap sahibinin adı: karşı taraf buysa kendi hesapları arası).</para>
/// <para>Çıktı: <c>id, rule_category, rule_source, confidence, merchant</c>; kural karar veremediyse ortadaki üçü boş
/// (ML'e gider). <c>merchant</c>: listede bulunan işyeri; boşsa işyeri listede yok.</para>
/// Değerlendirme setinde olmayanlar: kullanıcı kuralı (yeni kullanıcı varsayımı) ve ±1 dk eşleşen transfer bacakları
/// (zaman ve hesap bilgisi yok). Kendi hesapları arası açıklama ve sahip adından yakalanır.
/// </summary>
internal static class RuleEvaluator
{
    public static readonly string[] OutputHeader = ["id", "rule_category", "rule_source", "confidence", "merchant"];

    private static readonly string[] Required = ["id", "kind", "description", "counterparty", "islTur", "islAmc", "direction"];

    public static int Run(TextReader input, TextWriter output)
    {
        var rows = Csv.Read(input);
        if (rows.Count > 0 && Required.FirstOrDefault(c => !rows[0].ContainsKey(c)) is { } missing)
            throw new FormatException($"Eksik sütun: {missing}");

        var matcher = new MerchantMatcher(
            MerchantCatalog.Aliases, MerchantCatalog.Merchants.ToDictionary(m => m.Id, m => m.DefaultCategoryId));
        var names = MerchantCatalog.Merchants.ToDictionary(m => m.Id, m => m.CanonicalName);
        var results = new List<string?[]>(rows.Count);
        var decided = 0;
        foreach (var row in rows)
        {
            var owner = DescriptionNormalizer.Normalize(row.GetValueOrDefault("owner"));
            var context = new CategorizationContext
            {
                Merchants = matcher,
                OwnNames = owner.Length > 0 ? new HashSet<string> { owner } : new HashSet<string>(),
            };
            var d = CategoryRules.Decide(new CategorizationInput
            {
                Id = Guid.Empty,
                Kind = row["kind"],
                Direction = row["direction"],
                IslTur = NullIfEmpty(row["islTur"]),
                IslAmc = NullIfEmpty(row["islAmc"]),
                Description = DescriptionNormalizer.Normalize(row["description"]),
                Counterparty = row["kind"] == "account" ? DescriptionNormalizer.Normalize(row["counterparty"]) : null,
            }, context);

            if (d.IsDecided) decided++;
            var merchant = d.MerchantId is { } m ? names[m] : null;
            results.Add(d.IsDecided
                ? [row["id"], Slug(d.CategoryId!.Value), d.Source, d.Confidence!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), merchant]
                : [row["id"], null, null, null, merchant]);
        }

        Csv.Write(output, OutputHeader, results);
        return decided;
    }

    private static string Slug(int id) => CategoryCatalog.All.First(c => c.Id == id).Slug;

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
