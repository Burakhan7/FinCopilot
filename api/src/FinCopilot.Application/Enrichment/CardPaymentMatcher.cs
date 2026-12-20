using System.Text.RegularExpressions;
using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Enrichment;

/// <summary>Ödemesi aranan kredi kartı: banka adının ayırt edici sözcükleri ve kart numarasının son 4 hanesi.</summary>
public sealed record PaymentCard(Guid CardId, IReadOnlySet<string> BankWords, string? Last4);

/// <summary>
/// KK ödemesi adaylığı (İP4-3d-10, karar 20.12.2026). Saf fonksiyonlar; eşleştirmeyi <see cref="CardPaymentMatcher"/> yapar.
/// <list type="bullet">
/// <item>Hesapta <c>islTur=KK_ODEMESI</c>: her kart için koşulsuz aday.</item>
/// <item>FAST/EFT/HAVALE: karşı taraf kartın bankasıysa ya da açıklamada "KREDI KARTI", "KART ODEME" vb. veya kartın
/// son 4 hanesi geçiyorsa aday. Karşı taraf kişi adıysa aday değil (kullanıcının kendi adı hariç: kendi kartına
/// ödemede alıcı adı kart sahibidir).</item>
/// <item>Kartta: alacak (A), MCC'siz, iade sözcüğü yok (iade MCC'li ya da işyeri adlıdır; önce
/// <see cref="RefundMatcher"/> çalışır).</item>
/// </list>
/// </summary>
public static class CardPaymentRules
{
    public const string CcPaymentIslTur = "KK_ODEMESI";

    /// <summary>Normalize açıklamada aranan ifadeler (sözcük sınırıyla).</summary>
    private static readonly string[] Phrases =
        ["KREDI KARTI", "KREDI KART", "KART ODEME", "KART ODEMESI", "KK ODEME", "KK ODEMESI", "KART BORCU", "KART BORC"];

    private static readonly HashSet<string> RefundWords = ["IADE", "IADESI", "IPTAL", "IPTALI"];

    /// <summary>Banka adında ayırt edici olmayan sözcükler.</summary>
    private static readonly HashSet<string> GenericBankWords = ["BANK", "BANKA", "BANKASI", "AS", "A", "S", "TAS", "T"];

    private static readonly Regex Tokens = new("[^A-Z0-9]+", RegexOptions.Compiled);

    public static IReadOnlySet<string> BankWords(string bankName) =>
        Tokens.Split(DescriptionNormalizer.Normalize(bankName)).Where(w => w.Length > 0 && !GenericBankWords.Contains(w)).ToHashSet();

    public static bool AccountMayPay(string? islTur, string? rawDescription, string? counterparty, PaymentCard card,
        IReadOnlySet<string> ownNames)
    {
        if (islTur == CcPaymentIslTur) return true;
        if (islTur is null || !CategoryRules.TransferTypes.Contains(islTur)) return false;
        var party = DescriptionNormalizer.Normalize(counterparty);
        var desc = DescriptionNormalizer.Normalize(rawDescription);
        if (IsBank(party, card.BankWords)) return true;
        var person = party.Length > 0 && !ownNames.Contains(party) && OrganizationRules.KindOf(party, desc) == OrganizationKind.None;
        if (person) return false;
        return Phrases.Any(p => $" {desc} ".Contains($" {p} ", StringComparison.Ordinal)) || HasLast4(rawDescription, card.Last4);
    }

    public static bool CardRowMayBePayment(string direction, string? mcc, string? rawDescription) =>
        direction == "A" && mcc is null
        && !Tokens.Split(DescriptionNormalizer.Normalize(rawDescription)).Any(RefundWords.Contains);

    /// <summary>Karşı taraf kartın bankası: banka adının ayırt edici sözcüklerinin hepsi ve "BANK…" ile başlayan bir sözcük.</summary>
    public static bool IsBank(string normalizedParty, IReadOnlySet<string> bankWords)
    {
        if (normalizedParty.Length == 0 || bankWords.Count == 0) return false;
        var words = Tokens.Split(normalizedParty).ToHashSet();
        return words.Any(w => w.StartsWith("BANK", StringComparison.Ordinal)) && bankWords.All(words.Contains);
    }

    private static bool HasLast4(string? raw, string? last4) =>
        raw is not null && last4 is { Length: 4 } && Regex.IsMatch(raw, $@"(?<!\d){Regex.Escape(last4)}(?!\d)");

    /// <summary>Kart numarasının (maskeli olabilir) son 4 hanesi.</summary>
    public static string? Last4(string? sonNo)
    {
        var digits = new string((sonNo ?? "").Where(char.IsAsciiDigit).ToArray());
        return digits.Length >= 4 ? digits[^4..] : null;
    }
}

/// <param name="Matched">Bu çalıştırmada eşleşen ödeme çifti.</param>
public sealed record CardPaymentMatchResult(int Matched);

/// <summary>
/// Hesaptaki KK ödemesi ↔ kredi kartının ödeme (A) satırı (İP4-3d-10, pencere D4 ±2 gün): bankalar arası, aynı tutar ve
/// para birimi, en yakın çift; eşitlik ya da birden çok aday → eşleşme yok (<see cref="DebitCardPairing"/>).
/// Eşleşen iki satır da <c>kredi-karti-odemesi</c> (transfer; harcama değil, <see cref="BankData.SpendingScope"/>),
/// kaynak <c>match</c>; kartta <c>matched_transaction_id</c>, hesapta <c>match_source=cardPayment</c>.
/// Kullanıcının seçtiği kategori korunur.
/// </summary>
public sealed class CardPaymentMatcher(IAppDbContext db, IOptions<MatchingOptions> options, IOptions<EnrichmentOptions> enrichment)
{
    public async Task<CardPaymentMatchResult> MatchAsync(Guid userId, CancellationToken ct)
    {
        var cards = await (from c in db.Cards
                           join b in db.Banks on c.HhsKod equals b.HhsKod
                           where c.UserId == userId && c.KartTipi != "B"
                           select new { c.Id, c.HhsKod, c.SonNo, BankName = b.Name }).ToListAsync(ct);
        if (cards.Count == 0) return new(0);
        var cardIds = cards.Select(c => c.Id).ToList();
        var cardRows = (await db.CardTransactions
                .Where(m => cardIds.Contains(m.CardId) && m.Direction == "A" && m.Mcc == null && m.MatchedTransactionId == null
                            && m.RefundOfCardTransactionId == null && m.Status == CardTransactionStatus.Posted)
                .ToListAsync(ct))
            .Where(m => CardPaymentRules.CardRowMayBePayment(m.Direction, m.Mcc, m.DescriptionRaw)).ToList();
        if (cardRows.Count == 0) return new(0);

        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.Id, a => new { a.HhsKod, a.HspShb }, ct);
        var accountIds = accounts.Keys.ToList();
        var ownNames = accounts.Values.Select(a => DescriptionNormalizer.Normalize(a.HspShb)).Where(n => n.Length > 0).ToHashSet();
        var window = options.Value.CardPaymentWindowDays;
        var from = cardRows.Min(m => m.OccurredAt).AddDays(-window - 1);
        var to = cardRows.Max(m => m.OccurredAt).AddDays(window + 1);
        var types = CategoryRules.TransferTypes.Append(CardPaymentRules.CcPaymentIslTur).ToList();
        var accountRows = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.Direction == "B" && t.MatchSource == null
                        && t.IslTur != null && types.Contains(t.IslTur) && t.OccurredAt >= from && t.OccurredAt <= to)
            .ToListAsync(ct);
        if (accountRows.Count == 0) return new(0);

        var paymentCards = cards.ToDictionary(c => c.Id,
            c => new PaymentCard(c.Id, CardPaymentRules.BankWords(c.BankName), CardPaymentRules.Last4(c.SonNo)));
        var accountById = accountRows.ToDictionary(t => t.Id);
        var cardById = cardRows.ToDictionary(m => m.Id);
        var pairs = DebitCardPairing.Pair(
            accountRows.Select(t => new DebitLeg(t.Id, accounts[t.AccountId].HhsKod, t.Amount, t.Currency, t.OccurredAt)).ToList(),
            cardRows.Select(m => new DebitLeg(m.Id, "", m.Amount, m.Currency, m.OccurredAt)).ToList(),
            window, sameBank: false,
            allowed: (a, c) => accountById[a] is var t
                && CardPaymentRules.AccountMayPay(t.IslTur, t.DescriptionRaw, t.CounterpartyName, paymentCards[cardById[c].CardId], ownNames));

        var category = CategoryCatalog.IdOf("kredi-karti-odemesi");
        var score = enrichment.Value.Scores.Precise;
        foreach (var (accountTxId, cardTxId) in pairs)
        {
            var t = accountById[accountTxId];
            var m = cardById[cardTxId];
            var last4 = paymentCards[m.CardId].Last4;
            m.MatchedTransactionId = t.Id;
            t.MatchSource = TransactionMatchSource.CardPayment;
            if (m.CategorySource != CategorySource.User)
                (m.CategoryId, m.CategorySource, m.CategoryConfidence, m.CategoryLowConfidence, m.CategoryReason, m.MerchantId) =
                    (category, CategorySource.Match, score, false, $"eşleşme: hesaptan ödeme {DebitCardPairing.DayOf(t.OccurredAt):dd.MM.yyyy}", null);
            if (t.CategorySource != CategorySource.User)
                (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence, t.CategoryReason, t.MerchantId) =
                    (category, CategorySource.Match, score, false,
                        last4 is null ? "eşleşme: kart ödemesi" : $"eşleşme: kart ödemesi ****{last4}", null);
        }
        await db.SaveChangesAsync(ct);
        return new(pairs.Count);
    }
}
