using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence.Seed;

namespace FinCopilot.RuleEval;

/// <summary>
/// CSV'deki her işleme <see cref="CategoryRules.Decide"/> uygular (gerçek kural aşamaları, seed işyeri kataloğu).
/// <para>Girdi sütunları: <c>id, kind, description, counterparty, islTur, islAmc, direction</c>; isteğe bağlı <c>owner</c>
/// (hesap sahibinin adı: karşı taraf buysa kendi hesapları arası), <c>mcc</c> (MCC aşaması, <see cref="MccCatalog"/>)
/// ve <c>label</c> (varsa MCC'li ve MCC'siz skor ayrı raporlanır, <see cref="MccComparison"/>).</para>
/// <para>Çıktı: <c>id, rule_category, rule_source, confidence, merchant, type, low_confidence, reason</c>; karar yoksa
/// kategori/kaynak/güven boş (model ya da Kategorisiz). <c>merchant</c>: listede bulunan işyeri; <c>type</c>: hareket tipi
/// (<see cref="MovementTypeClassifier"/>, hata analizi tipe göre kırılır); <c>reason</c>: <c>category_reason</c>.</para>
/// Değerlendirme setinde olmayanlar: kullanıcı kuralı (yeni kullanıcı varsayımı) ve ±1 dk eşleşen transfer bacakları
/// (zaman ve hesap bilgisi yok). Kendi hesapları arası açıklama ve sahip adından yakalanır.
/// </summary>
internal static class RuleEvaluator
{
    public static readonly string[] OutputHeader =
        ["id", "rule_category", "rule_source", "confidence", "merchant", "type", "low_confidence", "reason"];

    // id isteğe bağlı: yoksa satır sırası (1'den).
    private static readonly string[] Required = ["kind", "description", "counterparty", "islTur", "islAmc", "direction"];

    public static int Run(TextReader input, TextWriter output) => Run(input, output, out _);

    public static int Run(TextReader input, TextWriter output, out MccComparison? comparison)
    {
        var rows = Csv.Read(input);
        if (rows.Count > 0 && Required.FirstOrDefault(c => !rows[0].ContainsKey(c)) is { } missing)
            throw new FormatException($"Eksik sütun: {missing}");

        var matcher = new MerchantMatcher(
            MerchantCatalog.Aliases, MerchantCatalog.Merchants.ToDictionary(m => m.Id, m => m.DefaultCategoryId));
        var names = MerchantCatalog.Merchants.ToDictionary(m => m.Id, m => m.CanonicalName);
        var mccs = MccCatalog.All.ToDictionary(m => m.Mcc);
        var noMcc = new Dictionary<string, MccCategory>();
        var labelled = rows.Count > 0 && rows[0].ContainsKey("label");
        var cmp = new MccComparison();
        var results = new List<string?[]>(rows.Count);
        var decided = 0;
        var index = 0;
        foreach (var row in rows)
        {
            index++;
            if (!row.ContainsKey("id")) row["id"] = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var owner = DescriptionNormalizer.Normalize(row.GetValueOrDefault("owner"));
            var context = new CategorizationContext
            {
                Merchants = matcher,
                OwnNames = owner.Length > 0 ? new HashSet<string> { owner } : new HashSet<string>(),
                Mccs = mccs,
            };
            // Banka kartı harcamasının hesap satırı: 09 eşleşmesi CSV'de yok, işyeri adı ayrıştırıcıdan (İP4-3d-9).
            var parsed = row["kind"] == "account" && row["islTur"] == DebitCardMatcher.DebitPurchase
                ? BankDescriptionParser.Parse(row["description"], NullIfEmpty(row.GetValueOrDefault("hhsKod"))) : null;
            var tx = new CategorizationInput
            {
                Id = Guid.Empty,
                Kind = row["kind"],
                Direction = row["direction"],
                IslTur = NullIfEmpty(row["islTur"]),
                IslAmc = NullIfEmpty(row["islAmc"]),
                Description = DescriptionNormalizer.Normalize(parsed?.Merchant ?? row["description"]),
                RawDescription = row["description"],
                Counterparty = row["kind"] == "account" ? DescriptionNormalizer.Normalize(row["counterparty"]) : null,
                Mcc = NullIfEmpty(row.GetValueOrDefault("mcc")),
            };
            var d = CategoryRules.Decide(tx, context);
            if (labelled)
                cmp.Add(row["label"], tx.Mcc is not null, CategoryRules.Decide(tx, context with { Mccs = noMcc }), d, Slug);

            if (d.IsDecided) decided++;
            var merchant = d.MerchantId is { } m ? names[m] : null;
            var type = MovementTypeClassifier.Name(d.Type);
            results.Add(d.IsDecided
                ? [row["id"], Slug(d.CategoryId!.Value), d.Source, d.Confidence!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), merchant,
                    type, d.LowConfidence ? "1" : "0", d.Reason]
                : [row["id"], null, null, null, merchant, type, null, d.Reason]);
        }

        Csv.Write(output, OutputHeader, results);
        comparison = labelled ? cmp : null;
        return decided;
    }

    private static string Slug(int id) => CategoryCatalog.All.First(c => c.Id == id).Slug;

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}

/// <summary>
/// Etiketli girdide MCC aşamasının etkisi: aynı satırlar MCC'siz (yalnız liste ve diğer kurallar) ve MCC'li çalıştırılır.
/// Kapsam = kuralın karar verdiği satır oranı, doğruluk = karar verilenlerde doğru oranı. Yalnız MCC'si olan satırlar
/// ayrıca verilir (MCC'siz satırda iki çalıştırma aynıdır).
/// </summary>
internal sealed class MccComparison
{
    private readonly Counts _all = new(), _withMcc = new();
    private readonly SortedDictionary<string, TypeCounts> _types = new(StringComparer.Ordinal);

    public void Add(string label, bool hasMcc, CategoryDecision without, CategoryDecision with, Func<int, string> slug)
    {
        _all.Add(label, without, with, slug);
        if (hasMcc) _withMcc.Add(label, without, with, slug);
        var type = MovementTypeClassifier.Name(with.Type);
        if (!_types.TryGetValue(type, out var t)) _types[type] = t = new TypeCounts();
        t.Add(label, with, slug);
    }

    /// <summary>Hareket tipi başına (MCC'li çalıştırma): kapsam, doğruluk ve en sık hatalar (etiket → karar).</summary>
    public string TypeReport() =>
        "| Tip | n | kapsam | doğruluk | sık hatalar |\n|---|---:|---:|---:|---|\n" +
        string.Concat(_types.Select(kv => kv.Value.Row(kv.Key)));

    /// <summary>Bir tipin doğruluğu (karar verilenlerde); tip hiç yoksa ya da karar yoksa null.</summary>
    public double? TypeAccuracy(string type) => _types.TryGetValue(type, out var t) ? t.Accuracy : null;

    private sealed class TypeCounts
    {
        private int _n, _decided, _correct;
        private readonly Dictionary<string, int> _errors = new(StringComparer.Ordinal);

        public double? Accuracy => _decided == 0 ? null : (double)_correct / _decided;

        public void Add(string label, CategoryDecision d, Func<int, string> slug)
        {
            _n++;
            if (!d.IsDecided) return;
            _decided++;
            var got = slug(d.CategoryId!.Value);
            if (got == label) _correct++;
            else _errors[$"{label} → {got}"] = _errors.GetValueOrDefault($"{label} → {got}") + 1;
        }

        public string Row(string type)
        {
            var errors = string.Join(", ", _errors.OrderByDescending(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal)
                .Take(3).Select(e => $"{e.Key} ({e.Value})"));
            return $"| {type} | {_n} | {Pct(_decided, _n)} | {Pct(_correct, _decided)} | {errors} |\n";
        }
    }

    private static string Pct(int a, int b) => b == 0 ? "-" : (100.0 * a / b).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";

    public string Report() =>
        "| Satırlar | n | MCC'siz kapsam | MCC'siz doğruluk | MCC'li kapsam | MCC'li doğruluk | MCC katkılı karar | düşük güven |\n" +
        "|---|---:|---:|---:|---:|---:|---:|---:|\n" +
        _withMcc.Row("MCC'si olan") + _all.Row("Tümü");

    private sealed class Counts
    {
        private int _n, _decidedWithout, _correctWithout, _decidedWith, _correctWith, _mccDecisions, _low;

        public void Add(string label, CategoryDecision without, CategoryDecision with, Func<int, string> slug)
        {
            _n++;
            if (without.IsDecided) { _decidedWithout++; if (slug(without.CategoryId!.Value) == label) _correctWithout++; }
            if (with.IsDecided) { _decidedWith++; if (slug(with.CategoryId!.Value) == label) _correctWith++; }
            if (with.IsDecided && with.Reason?.Contains("MCC", StringComparison.Ordinal) == true) _mccDecisions++;
            if (with.IsDecided && with.LowConfidence) _low++;
        }

        public string Row(string name) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"| {name} | {_n} | {Pct(_decidedWithout, _n)} | {Pct(_correctWithout, _decidedWithout)} | {Pct(_decidedWith, _n)} | {Pct(_correctWith, _decidedWith)} | {_mccDecisions} | {_low} |\n");
    }
}
