using System.Text.RegularExpressions;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.Enrichment;

/// <summary>Eşleşen işyeri ve kalıbın verdiği kategori (kalıba özel yoksa işyerinin varsayılanı; pazar yerinde boş).</summary>
public sealed record MerchantMatch(Guid MerchantId, int? CategoryId, string Pattern);

/// <summary>
/// <c>merchant_aliases</c> kalıplarını normalize metne uygular (<see cref="DescriptionNormalizer"/>).
/// <list type="bullet">
/// <item><c>exact</c>: metin kalıbın aynısı.</item>
/// <item><c>prefix</c>: metin kalıpla başlar ve ardından harf/rakam gelmez (MIGROS ✓ "MIGROS SANAL", ✓ "NETFLIX.COM" için
/// NETFLIX; ✗ "MIGROSX").</item>
/// <item><c>regex</c>: .NET düzenli ifadesi (100 ms zaman aşımı).</item>
/// </list>
/// Birden çok kalıp eşleşirse en uzun kalıp kazanır ("GETIR YEMEK" &gt; "GETIR"). Metin olduğu gibi eşleşmezse sırayla
/// ödeme kuruluşu öneki ("IYZICO * X" → "X") ve tire ("X-1" → "X1") atılarak yeniden denenir.
/// </summary>
public sealed class MerchantMatcher
{
    private readonly List<Entry> _entries;

    private sealed record Entry(MerchantAlias Alias, int? CategoryId, Regex? Regex);

    public MerchantMatcher(IEnumerable<MerchantAlias> aliases, IReadOnlyDictionary<Guid, int?> merchantDefaultCategories)
    {
        _entries = aliases
            .Select(a => new Entry(
                a,
                a.CategoryId ?? merchantDefaultCategories.GetValueOrDefault(a.MerchantId),
                a.PatternType == "regex"
                    ? new Regex(a.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))
                    : null))
            .OrderByDescending(e => e.Alias.Pattern.Length)
            .ToList();
    }

    /// <summary>Sanal POS ödeme kuruluşları: asıl işyeri '*' işaretinden sonra yazılır.</summary>
    private static readonly string[] PaymentPrefixes = ["IYZICO * ", "IYZ * ", "PAYTR * ", "PARAM * ", "SIPAY * ", "PAYU * "];

    public MerchantMatch? Match(string normalized)
    {
        if (Find(normalized) is { } direct) return direct;
        var merchant = PaymentPrefixes.FirstOrDefault(p => normalized.StartsWith(p, StringComparison.Ordinal)) is { } prefix
            ? normalized[prefix.Length..] : normalized;
        return Find(merchant) ?? Find(merchant.Replace("-", "", StringComparison.Ordinal));
    }

    private MerchantMatch? Find(string normalized)
    {
        if (normalized.Length == 0) return null;
        foreach (var e in _entries)
        {
            if (IsMatch(e, normalized))
                return new MerchantMatch(e.Alias.MerchantId, e.CategoryId, e.Alias.Pattern);
        }
        return null;
    }

    private static bool IsMatch(Entry e, string text) => e.Alias.PatternType switch
    {
        "exact" => text == e.Alias.Pattern,
        "prefix" => text.StartsWith(e.Alias.Pattern, StringComparison.Ordinal)
                    && (text.Length == e.Alias.Pattern.Length || !char.IsAsciiLetterOrDigit(text[e.Alias.Pattern.Length])),
        "regex" => e.Regex!.IsMatch(text),
        _ => false,
    };
}
