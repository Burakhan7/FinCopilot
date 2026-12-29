using System.Globalization;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.Enrichment;

/// <summary>Kanıtın türü: birleştirmede nasıl sayılacağını belirler.</summary>
public enum EvidenceKind
{
    /// <summary>Kesin kaynak (kullanıcı kuralı, islAmc/islTur, kurum, kendi hesabı, hareket tipi, eşleştirme): doğrudan kazanır.</summary>
    Precise,
    /// <summary>İşyeri listesi: ada dayanan grup.</summary>
    MerchantList,
    /// <summary>Bulanık MCC yayılımı (İP4-3d-9b): ada dayanan grup.</summary>
    FuzzySpread,
    /// <summary>Kişi transferinde açıklamadaki amaç sözcüğü: ada dayanan grup.</summary>
    PurposeKeyword,
    /// <summary>Model (yalnız en yüksek tahmin, skor = olasılık × katsayı): ada dayanan grup.</summary>
    Model,
    /// <summary>Bankadan gelen ya da tam anahtarla yayılan kesin MCC: bağımsız kaynak.</summary>
    Mcc,
}

/// <param name="Source">Kesin kaynakta yazılacak <c>category_source</c> (user, islAmc, islTur, rule).</param>
/// <param name="Reason">Gerekçe parçası ("liste: MIGROS", "MCC 5411", "islAmc 05").</param>
public sealed record Evidence(EvidenceKind Kind, int CategoryId, decimal Score, string Source, string Reason);

/// <summary>Çözücünün kararı. <see cref="CategoryId"/> boşsa satır Kategorisiz (D12); gerekçe yine yazılır.</summary>
public sealed record Resolution(int? CategoryId, string? Source, decimal? Confidence, bool LowConfidence, string? Reason);

/// <summary>
/// Tek çözücü (İP4-3d-8; formül onaylı 17.12.2026, skorlar D5).
/// <list type="number">
/// <item>Kesin kaynak varsa ilk gelen doğrudan kazanır, birleştirmeye girmez.</item>
/// <item>Ada dayanan kaynaklar (liste, bulanık yayılım, amaç sözcüğü, model) bir grup: her kategori için en yükseği.</item>
/// <item>Kesin MCC bağımsız: aynı kategoride <c>1 − (1 − s_ad)(1 − s_mcc)</c>. Üst kategori (fatura) alt kategoriyi
/// (elektrik) destekler.</item>
/// <item>Liste ile MCC çelişirse liste kazanır, lowConfidence; MCC adayı düşer (belirsizlik koşulundan önce).</item>
/// <item>En iyi iki aday farkı &lt; <see cref="EnrichmentOptions.AmbiguityMargin"/> → Kategorisiz ("belirsiz").</item>
/// <item>En iyi skor ≥ <see cref="EnrichmentOptions.FusionThreshold"/> → <c>fusion</c>; değilse Kategorisiz ("baraj altı").</item>
/// </list>
/// </summary>
public static class EvidenceResolver
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static Resolution Resolve(IReadOnlyList<Evidence> evidence, EnrichmentOptions options)
    {
        if (evidence.FirstOrDefault(e => e.Kind == EvidenceKind.Precise) is { } precise)
            return new(precise.CategoryId, precise.Source, precise.Score, precise.Score < options.Scores.LowConfidence, precise.Reason);

        // Ada dayanan grup: kategori başına en yüksek; model yalnız en yüksek tahminiyle.
        var model = evidence.Where(e => e.Kind == EvidenceKind.Model).MaxBy(e => e.Score);
        var names = evidence.Where(e => e.Kind is EvidenceKind.MerchantList or EvidenceKind.FuzzySpread or EvidenceKind.PurposeKeyword)
            .Concat(model is null ? [] : [model])
            .GroupBy(e => e.CategoryId)
            .ToDictionary(g => g.Key, g => g.MaxBy(e => e.Score)!);
        var mccs = evidence.Where(e => e.Kind == EvidenceKind.Mcc).ToList();
        if (names.Count == 0 && mccs.Count == 0) return new(null, null, null, false, null);

        // Liste–MCC çelişkisi: liste kazanır, MCC adayı düşer.
        var list = evidence.Where(e => e.Kind == EvidenceKind.MerchantList).MaxBy(e => e.Score);
        var conflict = list is not null && mccs.Any(m => !SameFamily(m.CategoryId, list.CategoryId));
        var conflictReason = conflict
            ? string.Join(", ", mccs.Where(m => !SameFamily(m.CategoryId, list!.CategoryId)).Select(m => $"{m.Reason} ({Slug(m.CategoryId)}) ile çelişiyor"))
            : null;
        if (conflict) mccs = mccs.Where(m => SameFamily(m.CategoryId, list!.CategoryId)).ToList();

        // Aday kategoriler: ad grubu + MCC; MCC üst kategorisi alt kategori adayına katılır.
        var candidates = new Dictionary<int, (decimal Score, List<Evidence> Parts)>();
        foreach (var (category, e) in names) candidates[category] = (e.Score, [e]);
        foreach (var m in mccs)
        {
            var target = candidates.Keys.FirstOrDefault(c => c != m.CategoryId && IsChildOf(c, m.CategoryId), m.CategoryId);
            candidates[target] = candidates.TryGetValue(target, out var cur)
                ? (1 - (1 - cur.Score) * (1 - m.Score), [.. cur.Parts, m])
                : (m.Score, [m]);
        }

        var ranked = candidates.OrderByDescending(c => c.Value.Score).ThenBy(c => c.Key).ToList();
        var (best, (score, parts)) = (ranked[0].Key, ranked[0].Value);
        score = Math.Round(score, 4);
        if (ranked.Count > 1 && score - ranked[1].Value.Score < options.AmbiguityMargin)
            return new(null, null, null, false, string.Create(Tr,
                $"belirsiz: {Slug(best)} {score:0.00} / {Slug(ranked[1].Key)} {ranked[1].Value.Score:0.00}"));

        var reason = string.Join(" + ", parts.Select(p => p.Reason)) + (conflictReason is null ? "" : $"; liste kazandı, {conflictReason}");
        if (score < options.FusionThreshold)
            return new(null, null, null, false, string.Create(Tr, $"baraj altı: en iyi aday {Slug(best)} {score:0.00} ({reason})"));

        return new(best, CategorySource.Fusion, score, conflict || score < options.Scores.LowConfidence, reason);
    }

    /// <summary>Aynı kategori ya da biri ötekinin üst kategorisi (fatura ↔ elektrik).</summary>
    public static bool SameFamily(int a, int b) => a == b || IsChildOf(a, b) || IsChildOf(b, a);

    private static bool IsChildOf(int child, int parent) => CategoryCatalog.All.Any(c => c.Id == child && c.ParentId == parent);

    private static string Slug(int id) => CategoryCatalog.All.First(c => c.Id == id).Slug;
}

/// <summary>
/// <c>fusion</c> kararını veren kanıtların türleri (<c>TransactionDto.categoryEvidence</c>). Saklanan gerekçeden türetilir
/// (migration yok); gerekçe parçaları yalnız <see cref="Reason"/>'daki biçimlerle yazılır, türetme aynı biçimleri okur.
/// Banka kartının eski aylarındaki MCC yayılımı (tam ya da bulanık) aynı işyerinin başka hareketlerinden geldiği için
/// <see cref="NameSpread"/> sayılır (satırın kendi kart kodu yok).
/// </summary>
public static class CategoryEvidence
{
    public const string MerchantList = "merchant_list", Mcc = "mcc", NameSpread = "name_spread", PurposeKeyword = "purpose_keyword", Model = "model";

    /// <summary>Gerekçe parçalarının biçimleri; <see cref="CategoryRules"/> yalnız bunları kullanır.</summary>
    public static class Reason
    {
        public const string ListPrefix = "liste: ", MccPrefix = "MCC ", ExactSpreadPrefix = "MCC yayılımı (tam) ",
            FuzzySpreadPrefix = "bulanık eşleşme: ", PurposePrefix = "amaç sözcüğü: ", ModelPrefix = "model ";

        public static string List(string pattern) => ListPrefix + pattern;
        public static string MccCode(string mcc, string? facilitator) =>
            facilitator is null ? MccPrefix + mcc : $"{MccPrefix}{mcc} (ödeme kuruluşu {facilitator} üzerinden)";
        public static string ExactSpread(string mcc) => ExactSpreadPrefix + mcc;
        public static string FuzzySpread(string key, string mcc, decimal score) =>
            string.Create(CultureInfo.GetCultureInfo("tr-TR"), $"{FuzzySpreadPrefix}{key} → {mcc} ({score:0.00})");
        public static string Purpose(string word) => PurposePrefix + word.ToLowerInvariant();
        public static string ModelScore(decimal p) => string.Create(CultureInfo.GetCultureInfo("tr-TR"), $"{ModelPrefix}{p:0.00}");
    }

    /// <summary>
    /// Yalnız <c>fusion</c> satırında: gerekçenin " + " ile birleşen parçalarından (çelişki eki "; liste kazandı, …" hariç)
    /// tanınan türler, tekrarsız ve sırayla. Diğer kaynaklarda (kesin kaynak, kullanıcı, eşleştirme, kategorisiz) null.
    /// </summary>
    public static IReadOnlyList<string>? Of(string? source, string? reason)
    {
        if (source != CategorySource.Fusion || string.IsNullOrEmpty(reason)) return null;
        var main = reason.Split("; ", 2)[0];
        var kinds = new List<string>();
        foreach (var part in main.Split(" + "))
            if (KindOf(part) is { } k && !kinds.Contains(k)) kinds.Add(k);
        return kinds;
    }

    /// <summary>Tek gerekçe parçasının türü; tanınmayan biçimde null.</summary>
    public static string? KindOf(string part) =>
        part.StartsWith(Reason.ListPrefix, StringComparison.Ordinal) ? MerchantList
        : part.StartsWith(Reason.ExactSpreadPrefix, StringComparison.Ordinal) ? NameSpread
        : part.StartsWith(Reason.FuzzySpreadPrefix, StringComparison.Ordinal) ? NameSpread
        : part.StartsWith(Reason.PurposePrefix, StringComparison.Ordinal) ? PurposeKeyword
        : part.StartsWith(Reason.ModelPrefix, StringComparison.Ordinal) ? Model
        : part.StartsWith(Reason.MccPrefix, StringComparison.Ordinal) ? Mcc
        : null;
}
