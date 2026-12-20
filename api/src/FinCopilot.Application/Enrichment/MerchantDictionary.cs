using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.Enrichment;

/// <summary>İşyeri anahtarı (İP4-3d-9b): ayrıştırılan adın normalize hali. Şube/ilçe/terminal farkı aynı anahtara iner.</summary>
public static class MerchantKey
{
    public static string Of(string? merchantName) => DescriptionNormalizer.Normalize(merchantName);

    public static string FirstToken(string key) => key.Split(' ', 2)[0];
}

/// <summary>Jaro-Winkler benzerliği (0–1; ortak önek ağırlığı 0,1, en çok 4 karakter).</summary>
public static class JaroWinkler
{
    public static double Similarity(string a, string b)
    {
        if (a == b) return 1;
        if (a.Length == 0 || b.Length == 0) return 0;
        var range = Math.Max(0, Math.Max(a.Length, b.Length) / 2 - 1);
        var aMatch = new bool[a.Length];
        var bMatch = new bool[b.Length];
        var matches = 0;
        for (var i = 0; i < a.Length; i++)
        {
            for (var j = Math.Max(0, i - range); j < Math.Min(b.Length, i + range + 1); j++)
            {
                if (bMatch[j] || a[i] != b[j]) continue;
                aMatch[i] = bMatch[j] = true;
                matches++;
                break;
            }
        }
        if (matches == 0) return 0;
        var transpositions = 0;
        for (int i = 0, k = 0; i < a.Length; i++)
        {
            if (!aMatch[i]) continue;
            while (!bMatch[k]) k++;
            if (a[i] != b[k]) transpositions++;
            k++;
        }
        var m = (double)matches;
        var jaro = (m / a.Length + m / b.Length + (m - transpositions / 2.0) / m) / 3;
        var prefix = 0;
        while (prefix < Math.Min(4, Math.Min(a.Length, b.Length)) && a[prefix] == b[prefix]) prefix++;
        return jaro + prefix * 0.1 * (1 - jaro);
    }
}

/// <summary>Sözlük araması sonucu. <see cref="Exact"/> değilse bulanık (ad grubunda, daha düşük skor).</summary>
public sealed record DictionaryHit(string Key, string Mcc, bool Exact, double Similarity);

/// <summary>
/// İşyeri sözlüğü üzerinde arama (İP4-3d-9b 4.2). Çakışan (farklı MCC'li) anahtarlar hiç kullanılmaz.
/// <list type="bullet">
/// <item>Tam anahtar → bağımsız MCC kanıtı (0,90).</item>
/// <item>Bulanık: aynı ilk sözcük ve Jaro-Winkler ≥ eşik (0,92); en benzer anahtar. En benzer birden çok anahtar farklı
/// MCC söylüyorsa sonuç yok.</item>
/// </list>
/// </summary>
public sealed class MerchantDictionary
{
    public const double DefaultFuzzyThreshold = 0.92;

    private readonly Dictionary<string, string> exact;
    private readonly ILookup<string, KeyValuePair<string, string>> byFirstToken;
    private readonly double fuzzyThreshold;

    public MerchantDictionary(IEnumerable<(string Key, string Mcc, bool Conflict)> entries, double fuzzyThreshold = DefaultFuzzyThreshold)
    {
        exact = entries.Where(e => !e.Conflict && e.Key.Length > 0).ToDictionary(e => e.Key, e => e.Mcc);
        byFirstToken = exact.ToLookup(kv => MerchantKey.FirstToken(kv.Key));
        this.fuzzyThreshold = fuzzyThreshold;
    }

    public static MerchantDictionary Empty { get; } = new([]);

    public int Count => exact.Count;

    public DictionaryHit? Lookup(string key)
    {
        if (key.Length == 0) return null;
        if (exact.TryGetValue(key, out var mcc)) return new(key, mcc, true, 1);
        var scored = byFirstToken[MerchantKey.FirstToken(key)]
            .Select(kv => (kv.Key, kv.Value, Sim: JaroWinkler.Similarity(key, kv.Key)))
            .Where(x => x.Sim >= fuzzyThreshold)
            .ToList();
        if (scored.Count == 0) return null;
        var best = scored.Max(x => x.Sim);
        var top = scored.Where(x => x.Sim == best).ToList();
        if (top.Select(x => x.Value).Distinct().Count() > 1) return null;
        return new(top[0].Key, top[0].Value, false, best);
    }
}

/// <summary>Sözlük satırlarını öğrenme kuralı (saf): aynı anahtar farklı MCC'yle görülürse çakışma.</summary>
public static class MerchantDictionaryRules
{
    public static void Observe(MerchantMccEntry entry, string mcc, int count, bool newUser, DateTimeOffset at)
    {
        if (entry.Mcc != mcc) entry.Conflict = true;
        entry.SeenCount += count;
        if (newUser) entry.DistinctUsers++;
        entry.LastSeenAt = at > entry.LastSeenAt ? at : entry.LastSeenAt;
    }
}
