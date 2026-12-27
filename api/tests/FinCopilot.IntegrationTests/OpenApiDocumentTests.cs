using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinCopilot.Application.Common;
using FinCopilot.Application.Obligations;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// Repodaki <c>api/openapi.json</c> gerçek <c>/openapi/v1.json</c> çıktısıyla aynı olmalı; web istemcisinin tipleri
/// (<c>npm run api:tipler</c>) bu dosyadan üretilir. Güncellemek: <c>$env:OPENAPI_GUNCELLE="1"; dotnet test --filter OpenApiDocumentTests</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public class OpenApiDocumentTests(ApiFactory factory)
{
    [Fact]
    public async Task Committed_document_matches_generated_document()
    {
        var actual = Normalize(await factory.CreateClient().GetStringAsync("/openapi/v1.json"));
        var path = Path.Combine(ApiDirectory(), "openapi.json");

        if (Environment.GetEnvironmentVariable("OPENAPI_GUNCELLE") == "1")
        {
            await File.WriteAllTextAsync(path, actual, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return;
        }

        Assert.True(File.Exists(path), $"{path} yok. Üretmek için: $env:OPENAPI_GUNCELLE=\"1\"; dotnet test --filter OpenApiDocumentTests");
        Assert.True(Normalize(await File.ReadAllTextAsync(path)) == actual,
            "api/openapi.json güncel değil. Güncelle: $env:OPENAPI_GUNCELLE=\"1\"; dotnet test --filter OpenApiDocumentTests, sonra web'de npm run api:tipler");
    }

    [Fact]
    public async Task Numbers_are_documented_as_numbers_including_query_parameters()
    {
        var doc = await DocumentAsync();
        var mixed = new List<string>();
        Walk(doc.RootElement, "", (path, e) =>
        {
            if (e.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.Array)
            {
                var types = t.EnumerateArray().Select(x => x.GetString()).ToList();
                if (types.Contains("string") && (types.Contains("integer") || types.Contains("number"))) mixed.Add(path);
            }
        });
        Assert.Empty(mixed);

        var limit = doc.RootElement.GetProperty("paths").GetProperty("/transactions").GetProperty("get").GetProperty("parameters")
            .EnumerateArray().Single(p => p.GetProperty("name").GetString() == "limit").GetProperty("schema");
        Assert.Equal("integer", limit.GetProperty("type").GetString());
        Assert.False(limit.TryGetProperty("pattern", out _));
    }

    [Fact]
    public async Task Enum_values_are_read_from_domain_constants()
    {
        var schemas = (await DocumentAsync()).RootElement.GetProperty("components").GetProperty("schemas");
        // JSON null değeri "(null)" olarak.
        IReadOnlyList<string> Enum(string schema, string property) => schemas.GetProperty(schema).GetProperty("properties").GetProperty(property)
            .GetProperty("enum").EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Null ? "(null)" : v.GetString()!).ToList();

        Assert.Equal<IReadOnlyList<string>>([AlertSeverity.Info, AlertSeverity.Warning, AlertSeverity.Critical], Enum("AlertDto", "severity"));
        Assert.Equal(new ValuesFromAttribute(typeof(AlertType)).Values(), Enum("AlertDto", "type"));
        Assert.Equal(new ValuesFromAttribute(typeof(CoverageStatus)).Values(), Enum("ObligationDto", "coverage"));
        // Nullable alanda null da değerlerden biri.
        Assert.Equal<IReadOnlyList<string>>([.. RecurringTypes.All, "(null)"], Enum("ObligationDto", "type"));
        Assert.Contains(CategorySource.User, Enum("TransactionDto", "categorySource"));
    }

    [Fact]
    public async Task Status_codes_match_what_endpoints_return()
    {
        var paths = (await DocumentAsync()).RootElement.GetProperty("paths");
        string Success(string path, string method) => paths.GetProperty(path).GetProperty(method).GetProperty("responses")
            .EnumerateObject().Select(r => r.Name).Single(n => n.StartsWith('2'));

        Assert.Equal("204", Success("/alerts/{id}/read", "put"));
        Assert.Equal("204", Success("/auth/logout", "post"));
        Assert.Equal("204", Success("/consents/{id}", "delete"));
        Assert.Equal("204", Success("/me/tckn", "put"));
        Assert.Equal("204", Success("/recurring/{id}", "delete"));
        Assert.Equal("201", Success("/consents", "post"));
        Assert.Equal("201", Success("/recurring", "post"));
        Assert.Equal("202", Success("/sync", "post"));
        Assert.Equal("202", Success("/olay-dinleme", "post"));
        Assert.Equal("202", Success("/sistem-olay-dinleme", "post"));
        Assert.Equal("200", Success("/transactions", "get"));
    }

    [Fact]
    public async Task Every_operation_documents_problem_details_and_inputs_document_validation_errors()
    {
        var root = (await DocumentAsync()).RootElement;
        foreach (var path in root.GetProperty("paths").EnumerateObject())
        foreach (var op in path.Value.EnumerateObject())
        {
            var responses = op.Value.GetProperty("responses");
            foreach (var range in new[] { "4XX", "5XX" })
                Assert.Equal("#/components/schemas/ProblemDetails",
                    responses.GetProperty(range).GetProperty("content").GetProperty("application/problem+json").GetProperty("schema")
                        .GetProperty("$ref").GetString());
            var hasInput = op.Value.TryGetProperty("requestBody", out _) || op.Value.TryGetProperty("parameters", out _);
            Assert.Equal(hasInput, responses.TryGetProperty("400", out _));
        }

        var problem = root.GetProperty("components").GetProperty("schemas").GetProperty("ProblemDetails");
        Assert.True(problem.GetProperty("properties").TryGetProperty("code", out _));
        Assert.False(root.TryGetProperty("servers", out _));
    }

    /// <summary>Belge sayı dese de API'nin okuma kuralı değişmedi: string sayı kabul, sayı olmayan string → doğrulama hatası.</summary>
    [Fact]
    public async Task Runtime_still_reads_numbers_from_strings_and_returns_validation_problem()
    {
        var c = await factory.RegisteredClientAsync();

        var ok = await c.PostAsync("/simulate/expense",
            new StringContent("""{"amount":"1250.50","type":"one_off"}""", Encoding.UTF8, "application/json"));
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        using (var body = JsonDocument.Parse(await ok.Content.ReadAsStringAsync()))
            Assert.Equal(JsonValueKind.Number, body.RootElement.GetProperty("amount").ValueKind);

        var bad = await c.PostAsync("/simulate/expense",
            new StringContent("""{"amount":"bin","type":"one_off"}""", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("application/problem+json", bad.Content.Headers.ContentType?.MediaType);
        var problem = await bad.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.TryGetProperty("errors", out _));
        Assert.False(problem.TryGetProperty("code", out _));
    }

    private async Task<JsonDocument> DocumentAsync() =>
        JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/openapi/v1.json"));

    private static void Walk(JsonElement e, string path, Action<string, JsonElement> visit)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            visit(path, e);
            foreach (var p in e.EnumerateObject()) Walk(p.Value, $"{path}/{p.Name}", visit);
        }
        else if (e.ValueKind == JsonValueKind.Array)
        {
            var i = 0;
            foreach (var x in e.EnumerateArray()) Walk(x, $"{path}[{i++}]", visit);
        }
    }

    private static string Normalize(string json) => json.Replace("\r\n", "\n").TrimEnd() + "\n";

    /// <summary>Test çıktısından yukarı çıkarak <c>FinCopilot.sln</c>'in olduğu <c>api/</c> klasörü.</summary>
    private static string ApiDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FinCopilot.sln")))
                return dir.FullName;
        throw new InvalidOperationException("FinCopilot.sln bulunamadı.");
    }
}
