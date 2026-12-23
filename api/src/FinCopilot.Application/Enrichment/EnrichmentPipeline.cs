using FinCopilot.Application.Kmh;
using FinCopilot.Application.Recurring;

namespace FinCopilot.Application.Enrichment;

public sealed record EnrichmentResult(MatchingResult Matching, RuleCategorizationResult Categorization, RecurringResult Recurring, int KmhSavings = 0, int Alerts = 0);

/// <summary>
/// Senkron sonrası iş (İP4-4): eşleştirmeler (2b, sözlük, taksit, iade, KK ödemesi) → kurallar + kanıt birleştirme →
/// kategorisiz kalanlara model → düzenli kalem tespiti (İP4-5; kategorisizler de girer, D12) → önlenen KMH faizi (İP5-4; kendi
/// hesaplar arası aktarım kategorisine bakar). Her adım idempotent:
/// iki kez çalışması sonucu değiştirmez.
/// </summary>
public sealed class EnrichmentPipeline(
    MatchingPipeline matching, RuleCategorizer categorizer, RecurringItemWriter recurring, KmhSavingsEvaluator kmh, Alerts.AlertEvaluator alerts)
{
    public async Task<EnrichmentResult> RunAsync(Guid userId, CancellationToken ct)
    {
        var m = await matching.RunAsync(userId, ct);
        var c = await categorizer.CategorizeAsync(userId, ct);
        var r = await recurring.RunAsync(userId, ct);
        var k = await kmh.RunAsync(userId, ct);
        // Uyarılar en son: kategoriler, düzenli kalemler ve KMH kazancı güncel.
        var a = await alerts.RunAsync(userId, ct);
        return new(m, c, r, k, a.Created.Count + a.Escalated.Count);
    }
}

/// <summary>Kullanıcı için kategorizasyon işi ister (birleştirilir: bekleyen varsa yenisi eklenmez). Hata fırlatmaz.</summary>
public interface IEnrichmentRequester
{
    Task RequestAsync(Guid userId, CancellationToken ct);
}
