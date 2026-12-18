using System.Text;
using System.Text.RegularExpressions;

namespace FinCopilot.Domain.Enrichment;

/// <summary>Banka metni kalıbı. <see cref="HhsKod"/> boşsa her bankada denenir (bankası bilinmeyen kalıp).</summary>
/// <param name="Name">Kalıp adı (<c>category_reason</c> ve testlerde görünür).</param>
/// <param name="Regex">Katlanmış (büyük harf, TR → ASCII) metinde çalışır; işyeri adı <c>merchant</c> grubunda,
/// internet alışverişi isteğe bağlı <c>online</c> grubunda.</param>
public sealed record BankTextPattern(string Name, string? HhsKod, Regex Regex);

/// <param name="Merchant">Ham metinden kesilen işyeri adı (yazımı korunur, kenar boşlukları atılır).</param>
public sealed record ParsedBankText(string Merchant, bool Online, string Pattern);

/// <summary>
/// Hesap hareketindeki banka metninden (<c>islAcklm</c>) banka kartı harcamasının işyeri adını çıkarır (İP4-3d-9).
/// 2b eşleşmesi olmayan satırlar (eski aylar, 09 satırı gelmeyenler) için. Kalıplar banka başına bu tabloda; önce
/// hareketin bankasına ait kalıplar, sonra bankası belirtilmemiş kalıplar denenir.
/// </summary>
public static class BankDescriptionParser
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1); // metin ≤ 400 karakter; ilk çağrıda ısınma payı

    private static Regex R(string pattern) =>
        new(pattern, RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.Compiled, Timeout);

    /// <summary>
    /// Kalıp tablosu. Yeni banka = yeni satır + tablo testleri. Kaynak:
    /// <list type="bullet">
    /// <item><c>pos-isyeri</c>: gerçek bir banka ekstresi (teşhis seti, 85 POS satırı; bankanın HHS kodu bilinmiyor):
    /// <c>[…] [SANAL] POS ALIŞVERİŞ [(YURTİÇİ)] KART NO : **** İŞYERİ : &lt;ad&gt; MUTABAKAT : &lt;no&gt;</c>. Mock HHS 9003
    /// aynı biçimi üretir. Sondaki etiket PROV/REF/REFERANS/ONAY olan yazımlar da kabul edilir (plandaki örnek).</item>
    /// <item><c>pos-satis</c>: <c>POS SATIŞ … İŞYERİ: &lt;ad&gt; PROV: …</c> (planda verilen biçim; doğrulanmalı).</item>
    /// </list>
    /// </summary>
    public static readonly IReadOnlyList<BankTextPattern> Patterns =
    [
        new("pos-isyeri", null, R(Pos("ALISVERIS"))),
        new("pos-satis", null, R(Pos("SATIS"))),
    ];

    private const string Label = @"(?:MUTABAKAT|PROV(?:IZYON)?|REF(?:ERANS)?|ONAY)(?:\s+NO)?\s*:";

    /// <summary>
    /// <c>[önek] [SANAL] POS &lt;fiil&gt; … ISYERI : &lt;ad&gt; [&lt;etiket&gt; : &lt;no&gt;]</c>. Önek tembel ve isteğe bağlı: "SANAL"
    /// önek sayılmasın. Ad etiketle başlayamaz ("ISYERI : MUTABAKAT : 1" adsızdır).
    /// </summary>
    private static string Pos(string verb) =>
        $@"^(?:.*?\s)??(?<online>SANAL\s+)?POS\s+{verb}\b.*?\bISYERI\s*:\s*(?!{Label})(?<merchant>.+?)(?:\s*{Label}\s*\S*)?\s*$";

    public static ParsedBankText? Parse(string? text, string? hhsKod) => Parse(text, hhsKod, Patterns);

    public static ParsedBankText? Parse(string? text, string? hhsKod, IReadOnlyList<BankTextPattern> patterns)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 400) return null;
        var folded = Fold(text);
        var ordered = patterns.Where(p => p.HhsKod is not null && p.HhsKod == hhsKod).Concat(patterns.Where(p => p.HhsKod is null));
        foreach (var p in ordered)
        {
            Match m;
            try { m = p.Regex.Match(folded); }
            catch (RegexMatchTimeoutException) { continue; }
            if (!m.Success) continue;
            var g = m.Groups["merchant"];
            // Katlama karakter başına olduğundan konumlar ham metinde de aynıdır: yazım korunur.
            var merchant = text.Substring(g.Index, g.Length).Trim(' ', '-', '/', ':', '*');
            if (merchant.Length == 0 || !merchant.Any(char.IsLetter)) continue;
            return new(merchant, m.Groups["online"].Success, p.Name);
        }
        return null;
    }

    /// <summary>Büyük harf + Türkçe harfler ASCII'ye; her karakter tek karaktere iner (uzunluk değişmez).</summary>
    private static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var raw in text)
        {
            var c = char.ToUpperInvariant(raw);
            sb.Append(c switch
            {
                'İ' or 'ı' or 'Î' => 'I',
                'Ş' => 'S',
                'Ğ' => 'G',
                'Ü' or 'Û' => 'U',
                'Ö' => 'O',
                'Ç' => 'C',
                'Â' => 'A',
                _ => c,
            });
        }
        return sb.ToString();
    }
}
