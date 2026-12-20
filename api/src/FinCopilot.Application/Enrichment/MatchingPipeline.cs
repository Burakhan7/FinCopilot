namespace FinCopilot.Application.Enrichment;

public sealed record MatchingResult(
    DebitMatchResult Debit, InstallmentLinkResult Installments, RefundMatchResult Refunds, CardPaymentMatchResult Payments);

/// <summary>
/// Kategorizasyondan önceki eşleştirmeler, sırasıyla (İP4-3d-9, -10): banka kartı (2b) → taksit grupları → iade
/// (taksit planına bakar) → KK ödemesi (iade olarak bağlanan alacak satırını ödeme sanmasın diye en son). Ardından
/// <see cref="RuleCategorizer"/> (bağlı iade/taksit satırlarına kategoriyi orijinalden kopyalar); İP4-4 işi bunu çağırır.
/// </summary>
public sealed class MatchingPipeline(DebitCardMatcher debit, InstallmentLinker installments, RefundMatcher refunds, CardPaymentMatcher payments)
{
    public async Task<MatchingResult> RunAsync(Guid userId, CancellationToken ct)
    {
        var d = await debit.MatchAsync(userId, ct);
        var i = await installments.LinkAsync(userId, ct);
        var r = await refunds.MatchAsync(userId, ct);
        var p = await payments.MatchAsync(userId, ct);
        return new(d, i, r, p);
    }
}
