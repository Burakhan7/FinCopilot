namespace FinCopilot.Application.Enrichment;

/// <summary>
/// ai-service'e giden kalem (<c>POST /categorize</c>, ai-service/app/schemas.py ile birebir). Açıklama ve karşı taraf ham
/// gönderilir, normalizasyonu servis yapar. Kartta <c>islTur</c> yok (ÖHVPS 09); taksit sayısı (<c>toplamTaksitSayisi</c>) var.
/// </summary>
public sealed record AiItem(
    string Id, string Kind, string? Description, string? Counterparty, string? IslTur, string? IslAmc, string Direction,
    string? Kanal, string? Amount, string? Mcc, int? InstallmentCount);

/// <summary>Modelin en olası kategorisi (slug) ve olasılığı.</summary>
public sealed record AiPrediction(string Id, string Category, decimal Confidence);

public sealed record AiBatchResult(string ModelVersion, IReadOnlyList<AiPrediction> Items);

/// <summary>Yerel kategorizasyon modeli (ai-service). Ulaşılamazsa <see cref="AiUnavailableException"/>.</summary>
public interface IAiCategorizer
{
    Task<AiBatchResult> CategorizeAsync(IReadOnlyList<AiItem> items, CancellationToken ct);
}

/// <summary>ai-service yapılandırılmamış, kapalı, zaman aşımı ya da hata döndü: model adımı atlanır, satırlar sonra denenir.</summary>
public sealed class AiUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
