using FinCopilot.Application.Recurring;

namespace FinCopilot.Application.Enrichment;

public sealed record EnrichmentResult(MatchingResult Matching, RuleCategorizationResult Categorization, RecurringResult Recurring);

/// <summary>
/// Senkron sonrası iş (İP4-4): eşleştirmeler (2b, sözlük, taksit, iade, KK ödemesi) → kurallar + kanıt birleştirme →
/// kategorisiz kalanlara model → düzenli kalem tespiti (İP4-5; kategorisizler de girer, D12). Her adım idempotent:
/// iki kez çalışması sonucu değiştirmez.
/// </summary>
public sealed class EnrichmentPipeline(MatchingPipeline matching, RuleCategorizer categorizer, RecurringItemWriter recurring)
{
    public async Task<EnrichmentResult> RunAsync(Guid userId, CancellationToken ct)
    {
        var m = await matching.RunAsync(userId, ct);
        var c = await categorizer.CategorizeAsync(userId, ct);
        var r = await recurring.RunAsync(userId, ct);
        return new(m, c, r);
    }
}

/// <summary>Kullanıcı için kategorizasyon işi ister (birleştirilir: bekleyen varsa yenisi eklenmez). Hata fırlatmaz.</summary>
public interface IEnrichmentRequester
{
    Task RequestAsync(Guid userId, CancellationToken ct);
}
