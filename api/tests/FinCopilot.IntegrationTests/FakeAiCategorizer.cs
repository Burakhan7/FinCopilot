using System.Collections.Concurrent;
using FinCopilot.Application.Enrichment;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// Testlerde ai-service yerine: açıklamaya göre önceden verilmiş tahmini döner; tanımsız açıklamaya tahmin yok.
/// <see cref="Down"/> açıkken ulaşılamaz (gerçek istemcinin attığı <see cref="AiUnavailableException"/>).
/// Koleksiyondaki testler sırayla çalışır; ayar yapan test sonunda <see cref="Reset"/> çağırır.
/// </summary>
public sealed class FakeAiCategorizer : IAiCategorizer
{
    public const string Version = "fake-test";

    public ConcurrentDictionary<string, (string Category, decimal Confidence)> ByDescription { get; } = new();
    public bool Down { get; set; }
    public ConcurrentQueue<AiItem> Received { get; } = new();

    public Task<AiBatchResult> CategorizeAsync(IReadOnlyList<AiItem> items, CancellationToken ct)
    {
        if (Down) throw new AiUnavailableException("test: ai-service kapalı");
        foreach (var i in items) Received.Enqueue(i);
        var predictions = items
            .Where(i => i.Description is not null && ByDescription.ContainsKey(i.Description))
            .Select(i => new AiPrediction(i.Id, ByDescription[i.Description!].Category, ByDescription[i.Description!].Confidence))
            .ToList();
        return Task.FromResult(new AiBatchResult(Version, predictions));
    }

    public void Reset()
    {
        ByDescription.Clear();
        Received.Clear();
        Down = false;
    }
}
