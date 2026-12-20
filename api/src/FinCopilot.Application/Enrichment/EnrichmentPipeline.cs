namespace FinCopilot.Application.Enrichment;

public sealed record EnrichmentResult(MatchingResult Matching, RuleCategorizationResult Categorization);

/// <summary>
/// Senkron sonrası iş (İP4-4): eşleştirmeler (2b, sözlük, taksit, iade, KK ödemesi) → kurallar + kanıt birleştirme →
/// kategorisiz kalanlara model. Her adım idempotent: iki kez çalışması sonucu değiştirmez. İP4-5 düzenli kalem buraya eklenir.
/// </summary>
public sealed class EnrichmentPipeline(MatchingPipeline matching, RuleCategorizer categorizer)
{
    public async Task<EnrichmentResult> RunAsync(Guid userId, CancellationToken ct)
    {
        var m = await matching.RunAsync(userId, ct);
        var c = await categorizer.CategorizeAsync(userId, ct);
        return new(m, c);
    }
}

/// <summary>Kullanıcı için kategorizasyon işi ister (birleştirilir: bekleyen varsa yenisi eklenmez). Hata fırlatmaz.</summary>
public interface IEnrichmentRequester
{
    Task RequestAsync(Guid userId, CancellationToken ct);
}
