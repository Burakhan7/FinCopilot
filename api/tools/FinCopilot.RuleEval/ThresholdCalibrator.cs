using System.Globalization;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence.Seed;

namespace FinCopilot.RuleEval;

/// <summary>
/// Birleşik karar barajının kalibrasyonu (İP4-3d-9b, D13). Girdi: banka kartı alışverişleri
/// (<c>labels_debit_dense.csv</c>; sütunlar <c>user, date, hhsKod, description, label, window, mcc</c>, isteğe bağlı
/// <c>model_category, model_probability</c>). Her satır "eski ay" gibi değerlendirilir: MCC'si yok, işyeri sözlüğü
/// (<see cref="MerchantDictionary"/>) başka satırların 09 MCC'lerinden kurulur, karar gerçek
/// <see cref="CategoryRules.Decide"/> ile (liste, MCC yayılımı, model). Sızıntısız iki düzen:
/// <list type="bullet">
/// <item><b>Birini dışarıda bırak</b> (üretimde de yapılabilir): MCC'li pencere satırlarının her biri, sözlük kendisi
/// hariç diğerlerinden.</item>
/// <item><b>Zamana göre</b> (Mock'a özel: eski ayların gerçek kategorisi yalnız Mock'ta bilinir): sözlük bütün pencere
/// satırlarından, değerlendirme pencere dışı (eski) aylarda.</item>
/// </list>
/// Baraj 0,50–0,95 aralığında 0,05 adımla taranır; kapsam = güveni barajı geçen satır oranı, doğruluk = geçenlerde doğru
/// oranı. Seçilen = iki düzende de doğruluğu ≥ hedef veren en düşük baraj (büyük olanı); önerilen = seçilen + 0,05.
/// Belirsizlik payı (<see cref="EnrichmentOptions.AmbiguityMargin"/>) kararda aynen uygulanır.
/// </summary>
internal static class ThresholdCalibrator
{
    public const decimal Target = 0.95m;
    public const decimal Margin = 0.05m;
    public static readonly decimal[] Thresholds = [.. Enumerable.Range(10, 10).Select(i => i * 0.05m)];

    private static readonly string[] Required = ["user", "date", "hhsKod", "description", "label", "window", "mcc"];

    public sealed record Point(decimal Threshold, int N, int Covered, int Correct)
    {
        public double Coverage => N == 0 ? 0 : (double)Covered / N;
        public double? Accuracy => Covered == 0 ? null : (double)Correct / Covered;
    }

    public sealed record Result(IReadOnlyList<Point> LeaveOneOut, IReadOnlyList<Point> TimeSplit, decimal? Selected,
        int DictionaryKeys, int Conflicts, string ModelNote, IReadOnlyList<Point> FuzzyLeaveOneOut, IReadOnlyList<Point> FuzzyTimeSplit)
    {
        public decimal? Recommended => Selected is { } s ? Math.Min(s + Margin, 0.95m) : null;
    }

    private sealed record Row(string Key, string Label, bool Window, string? Mcc, CategorizationInput Input);

    public static Result Run(TextReader input)
    {
        var raw = Csv.Read(input);
        if (raw.Count > 0 && Required.FirstOrDefault(c => !raw[0].ContainsKey(c)) is { } missing)
            throw new FormatException($"Eksik sütun: {missing}");
        var withModel = raw.Count > 0 && raw[0].ContainsKey("model_category") && raw[0].ContainsKey("model_probability");
        var rows = raw.Select(r => ToRow(r, withModel)).ToList();

        var context = new CategorizationContext
        {
            Merchants = new MerchantMatcher(MerchantCatalog.Aliases, MerchantCatalog.Merchants.ToDictionary(m => m.Id, m => m.DefaultCategoryId)),
            Mccs = MccCatalog.All.ToDictionary(m => m.Mcc),
            // Baraj kararda uygulanmaz: güven değeri taramada barajla karşılaştırılır.
            Options = new EnrichmentOptions { FusionThreshold = 0m },
        };
        var learnable = rows.Where(r => r.Window && r.Mcc is not null).ToList();
        var counts = learnable.GroupBy(r => r.Key).ToDictionary(g => g.Key,
            g => g.GroupBy(r => r.Mcc!).ToDictionary(m => m.Key, m => m.Count(), StringComparer.Ordinal), StringComparer.Ordinal);

        // Birini dışarıda bırak: satırın kendi gözlemi sayılmaz.
        var loo = learnable.Select(r => (r.Label, Decide(r, Dictionary(counts, except: r), context))).ToList();
        // Zamana göre: sözlük bütün pencereden, test eski aylar.
        var full = Dictionary(counts, except: null);
        var old = rows.Where(r => !r.Window).Select(r => (r.Label, Decide(r, full, context))).ToList();

        var looPoints = Sweep(loo);
        var timePoints = Sweep(old);
        var selected = Lowest(looPoints) is { } a && Lowest(timePoints) is { } b ? Math.Max(a, b) : (decimal?)null;
        // Bulanık yayılımın katıldığı kararlar ayrı (risk: farklı işyerlerini birleştirmesi).
        static bool Fuzzy((string, CategoryDecision D) x) => x.D.Reason?.Contains("bulanık eşleşme:", StringComparison.Ordinal) == true;
        return new(looPoints, timePoints, selected, counts.Count, counts.Count(c => c.Value.Count > 1),
            withModel ? "model sütunları var (model = olasılık × 0,8)" : "model sütunu yok: yalnız liste ve MCC yayılımı",
            Sweep(loo.Where(Fuzzy).ToList()), Sweep(old.Where(Fuzzy).ToList()));
    }

    private static Row ToRow(Dictionary<string, string> r, bool withModel)
    {
        var hhs = NullIfEmpty(r["hhsKod"]);
        var merchant = BankDescriptionParser.Parse(r["description"], hhs)?.Merchant ?? r["description"];
        int? modelCategory = null;
        decimal? modelProbability = null;
        if (withModel && NullIfEmpty(r["model_category"]) is { } slug)
        {
            modelCategory = CategoryCatalog.All.First(c => c.Slug == slug).Id;
            modelProbability = decimal.Parse(r["model_probability"], CultureInfo.InvariantCulture);
        }
        return new(MerchantKey.Of(merchant), r["label"], r["window"] == "1", NullIfEmpty(r["mcc"]), new CategorizationInput
        {
            Id = Guid.Empty, Kind = "account", Direction = "B", IslTur = DebitCardMatcher.DebitPurchase, IslAmc = "99",
            Description = DescriptionNormalizer.Normalize(merchant), RawDescription = r["description"],
            Mcc = null, // eski ay: 09 yok
            ModelCategoryId = modelCategory, ModelProbability = modelProbability,
        });
    }

    private static MerchantDictionary Dictionary(Dictionary<string, Dictionary<string, int>> counts, Row? except) =>
        new(counts.Select(kv =>
        {
            var mccs = kv.Value.Where(m => m.Value - (except is not null && except.Key == kv.Key && except.Mcc == m.Key ? 1 : 0) > 0)
                .Select(m => m.Key).ToList();
            return (kv.Key, Mcc: mccs.FirstOrDefault(), Conflict: mccs.Count > 1);
        }).Where(e => e.Mcc is not null).Select(e => (e.Key, e.Mcc!, e.Conflict)));

    private static CategoryDecision Decide(Row r, MerchantDictionary dictionary, CategorizationContext context) =>
        CategoryRules.Decide(r.Input, context with { MerchantDictionary = dictionary });

    private static List<Point> Sweep(List<(string Label, CategoryDecision Decision)> results) =>
        Thresholds.Select(t =>
        {
            var covered = results.Where(x => x.Decision.IsDecided && x.Decision.Confidence >= t).ToList();
            return new Point(t, results.Count, covered.Count, covered.Count(x => Slug(x.Decision.CategoryId!.Value) == x.Label));
        }).ToList();

    private static decimal? Lowest(IEnumerable<Point> points) =>
        points.FirstOrDefault(p => p.Accuracy >= (double)Target)?.Threshold;

    private static string Slug(int id) => CategoryCatalog.All.First(c => c.Id == id).Slug;

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

    public static void WriteCsv(TextWriter w, Result r) =>
        Csv.Write(w, ["scheme", "threshold", "n", "covered", "correct", "coverage", "accuracy"],
            r.LeaveOneOut.Select(p => Line("leave-one-out", p)).Concat(r.TimeSplit.Select(p => Line("time-split", p))));

    private static string?[] Line(string scheme, Point p) =>
    [
        scheme, Num(p.Threshold), p.N.ToString(CultureInfo.InvariantCulture), p.Covered.ToString(CultureInfo.InvariantCulture),
        p.Correct.ToString(CultureInfo.InvariantCulture), p.Coverage.ToString("0.0000", CultureInfo.InvariantCulture),
        p.Accuracy?.ToString("0.0000", CultureInfo.InvariantCulture),
    ];

    public static string Markdown(Result r)
    {
        var lines = new List<string>
        {
            $"Sözlük: {r.DictionaryKeys} anahtar, {r.Conflicts} çakışan; {r.ModelNote}.",
            "",
            "| Baraj | Birini dışarıda bırak: kapsam | doğruluk | Zamana göre: kapsam | doğruluk |",
            "|---:|---:|---:|---:|---:|",
        };
        lines.AddRange(r.LeaveOneOut.Zip(r.TimeSplit).Select(p =>
            $"| {Num(p.First.Threshold)} | {Pct(p.First.Coverage)} | {Pct(p.First.Accuracy)} | {Pct(p.Second.Coverage)} | {Pct(p.Second.Accuracy)} |"));
        lines.Add("");
        // Bulanık eşleşmenin en iyi aday olduğu satırlar, kullanılan barajda (config varsayılanı).
        var at = new EnrichmentOptions().FusionThreshold;
        var fl = r.FuzzyLeaveOneOut.Single(p => p.Threshold == at);
        var ft = r.FuzzyTimeSplit.Single(p => p.Threshold == at);
        lines.Add($"Bulanık eşleşmenin en iyi aday olduğu satırlar (kullanılan baraj {Num(at)}): birini dışarıda bırak {fl.N} " +
                  $"({fl.Covered} karar, {fl.Correct} doğru, {fl.N - fl.Covered} Kategorisiz); zamana göre {ft.N} " +
                  $"({ft.Covered} karar, {ft.Correct} doğru, {ft.N - ft.Covered} Kategorisiz).");
        lines.Add("");
        lines.Add($"n: birini dışarıda bırak {r.LeaveOneOut[0].N}, zamana göre {r.TimeSplit[0].N}. " + (r.Selected is { } s
            ? $"Doğruluğu iki düzende de ≥ %{Target * 100:0} veren en düşük baraj **{Num(s)}**; önerilen (temkinli, + {Num(Margin)}) **{Num(r.Recommended!.Value)}**."
            : $"Hiçbir barajda iki düzende de doğruluk ≥ %{Target * 100:0} değil."));
        return string.Join('\n', lines);
    }

    /// <summary>Doğruluk ve kapsam eğrileri (bağımlılıksız SVG; GitHub markdown'da görüntülenir).</summary>
    public static string Svg(Result r)
    {
        const int W = 640, H = 360, L = 56, R = 150, T = 24, B = 44;
        const double YMin = 0.40;
        double X(decimal t) => L + (double)(t - 0.50m) / 0.45 * (W - L - R);
        double Y(double v) => T + (1 - (Math.Max(v, YMin) - YMin) / (1 - YMin)) * (H - T - B);
        string F(double d) => d.ToString("0.0", CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{W}\" height=\"{H}\" font-family=\"sans-serif\" font-size=\"12\">");
        sb.Append("<rect width=\"100%\" height=\"100%\" fill=\"white\"/>");
        for (var v = YMin; v <= 1.0001; v += 0.1)
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{L}\" x2=\"{W - R}\" y1=\"{F(Y(v))}\" y2=\"{F(Y(v))}\" stroke=\"#e5e5e5\"/><text x=\"{L - 6}\" y=\"{F(Y(v) + 4)}\" text-anchor=\"end\">%{100 * v:0}</text>");
        foreach (var t in Thresholds)
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(X(t))}\" y=\"{H - B + 16}\" text-anchor=\"middle\">{Num(t)}</text>");
        sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F((L + W - R) / 2.0)}\" y=\"{H - 8}\" text-anchor=\"middle\">baraj</text>");
        sb.Append(CultureInfo.InvariantCulture,
            $"<line x1=\"{L}\" x2=\"{W - R}\" y1=\"{F(Y((double)Target))}\" y2=\"{F(Y((double)Target))}\" stroke=\"#999\" stroke-dasharray=\"4 3\"/>");
        var series = new (string Name, string Color, string Dash, IEnumerable<(decimal, double)> Points)[]
        {
            ("doğruluk (LOO)", "#1f77b4", "", r.LeaveOneOut.Where(p => p.Accuracy is not null).Select(p => (p.Threshold, p.Accuracy!.Value))),
            ("kapsam (LOO)", "#1f77b4", "6 4", r.LeaveOneOut.Select(p => (p.Threshold, p.Coverage))),
            ("doğruluk (zaman)", "#d62728", "", r.TimeSplit.Where(p => p.Accuracy is not null).Select(p => (p.Threshold, p.Accuracy!.Value))),
            ("kapsam (zaman)", "#d62728", "6 4", r.TimeSplit.Select(p => (p.Threshold, p.Coverage))),
        };
        var legendY = T + 10;
        foreach (var s in series)
        {
            var pts = string.Join(' ', s.Points.Select(p => $"{F(X(p.Item1))},{F(Y(p.Item2))}"));
            sb.Append(CultureInfo.InvariantCulture,
                $"<polyline fill=\"none\" stroke=\"{s.Color}\" stroke-width=\"2\" stroke-dasharray=\"{s.Dash}\" points=\"{pts}\"/>");
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{W - R + 10}\" x2=\"{W - R + 34}\" y1=\"{legendY}\" y2=\"{legendY}\" stroke=\"{s.Color}\" stroke-width=\"2\" stroke-dasharray=\"{s.Dash}\"/><text x=\"{W - R + 40}\" y=\"{legendY + 4}\">{s.Name}</text>");
            legendY += 20;
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static string Num(decimal d) => d.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Pct(double? x) => x is { } v ? (100 * v).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "-";
}
