using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinCopilot.Application.Enrichment;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;

namespace FinCopilot.Infrastructure.Ai;

public sealed class AiServiceOptions
{
    public const string SectionName = "AiService";

    /// <summary>ai-service adresi (ör. http://localhost:8070). Boşsa model adımı atlanır.</summary>
    public string? BaseUrl { get; set; }
    /// <summary><c>X-Service-Key</c>; ai-service'teki <c>AI_SERVICE_KEY</c> ile aynı. Ortam değişkeniyle verilir.</summary>
    public string? Key { get; set; }
    /// <summary>İstek başına kalem (servis en fazla 500 alır). BERTurk işlemcide 500 kalemi ~13 sn'de bitiriyor.</summary>
    public int BatchSize { get; set; } = 100;
    /// <summary>Tek deneme zaman aşımı.</summary>
    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(60);
}

/// <summary>
/// ai-service <c>POST /categorize</c> istemcisi. Partilere böler; yeniden deneme ve zaman aşımı
/// Microsoft.Extensions.Http.Resilience'ta (2 deneme; istek idempotent). Her türlü erişim hatası
/// <see cref="AiUnavailableException"/> olur: model adımı atlanır, senkron etkilenmez.
/// </summary>
internal sealed class AiServiceCategorizer(HttpClient http, IOptions<AiServiceOptions> options) : IAiCategorizer
{
    public const string HttpClientName = "ai-service";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<AiBatchResult> CategorizeAsync(IReadOnlyList<AiItem> items, CancellationToken ct)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.BaseUrl) || string.IsNullOrWhiteSpace(o.Key))
            throw new AiUnavailableException("ai-service yapılandırılmamış (AiService:BaseUrl / AiService:Key)");
        var all = new List<AiPrediction>(items.Count);
        string? version = null;
        foreach (var batch in items.Chunk(Math.Clamp(o.BatchSize, 1, 500)))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(o.BaseUrl), "categorize"))
            {
                Content = JsonContent.Create(new Request(batch), options: Json),
            };
            request.Headers.Add("X-Service-Key", o.Key);
            Response body;
            try
            {
                using var response = await http.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                    throw new AiUnavailableException($"ai-service {(int)response.StatusCode} döndü");
                body = await response.Content.ReadFromJsonAsync<Response>(Json, ct)
                       ?? throw new AiUnavailableException("ai-service boş yanıt döndü");
            }
            catch (Exception e) when (e is HttpRequestException or TimeoutException or BrokenCircuitException or JsonException
                                          or TaskCanceledException && !ct.IsCancellationRequested)
            {
                throw new AiUnavailableException($"ai-service'e ulaşılamadı: {e.GetType().Name}", e);
            }
            version ??= body.ModelVersion;
            all.AddRange(body.Items.Select(i => new AiPrediction(i.Id, i.Category, (decimal)i.Confidence)));
        }
        return new(version ?? "-", all);
    }

    private sealed record Request(IReadOnlyList<AiItem> Items);

    private sealed record Response(string ModelVersion, List<ResponseItem> Items);

    private sealed record ResponseItem(string Id, string Category, double Confidence, bool LowConfidence);
}
