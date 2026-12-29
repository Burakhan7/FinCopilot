using System.Text.Json.Nodes;
using FinCopilot.Application.Common;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FinCopilot.Api.Infrastructure;

/// <summary>
/// <c>/openapi/v1.json</c> düzeltmeleri. Yalnız belge değişir: çalışma davranışı, JSON biçimi ve sayı okuma kuralları aynıdır.
/// Belge repoda <c>api/openapi.json</c> olarak durur (OpenApiDocumentTests), web istemcisinin tipleri ondan üretilir.
/// </summary>
internal static class OpenApiDocumentation
{
    public const string ProblemSchema = "ProblemDetails";
    public const string ValidationProblemSchema = "ValidationProblemDetails";
    private const string ProblemJson = "application/problem+json";

    public static void Configure(OpenApiOptions options)
    {
        options.AddSchemaTransformer(NumbersAndValues);
        options.AddDocumentTransformer(ServersAndErrors);
    }

    /// <summary>
    /// Sayılar: web JSON varsayılanındaki <c>AllowReadingFromString</c> belgeye <c>integer|string</c> + pattern yazdırıyor. API sayıyı
    /// string olarak da okumaya devam eder, ama her zaman sayı yazar; istemci sayı göndermeli. Enum: <see cref="ValuesFromAttribute"/>.
    /// </summary>
    private static Task NumbersAndValues(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        if (schema.Type is { } type && (type & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0 && type.HasFlag(JsonSchemaType.String))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }

        var values = context.JsonPropertyInfo?.AttributeProvider?.GetCustomAttributes(typeof(ValuesFromAttribute), inherit: false)
            .OfType<ValuesFromAttribute>().SingleOrDefault();
        // Dizi alanda (ör. categoryEvidence) değerler öğenin şemasına yazılır.
        if (values is not null && schema.Type is { } arr && (arr & ~JsonSchemaType.Null) == JsonSchemaType.Array && schema.Items is OpenApiSchema items)
            schema = items;
        if (values is not null)
        {
            if (schema.Type is not { } t || (t & ~JsonSchemaType.Null) != JsonSchemaType.String)
                throw new InvalidOperationException($"{context.JsonPropertyInfo!.Name}: ValuesFrom yalnız string alanda kullanılır.");
            var list = values.Values();
            if (list.Count == 0)
                throw new InvalidOperationException($"{values.Constants.Name}: public const string alanı yok.");
            schema.Enum = list.Select(v => (JsonNode)JsonValue.Create(v)).ToList();
            if (t.HasFlag(JsonSchemaType.Null)) schema.Enum.Add(null!);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Sunucu adresi isteğe göre değiştiği için yazılmaz. Hata yanıtları: her uçta 4XX/5XX ProblemDetails; parametre ya da gövde alan
    /// uçta 400 ayrıca doğrulama hatası (ValidationProblemDetails: FluentValidation ya da model bağlama).
    /// </summary>
    private static Task ServersAndErrors(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Servers = [];
        document.Components ??= new OpenApiComponents();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        document.Components.Schemas[ProblemSchema] = Problem();
        document.Components.Schemas[ValidationProblemSchema] = new OpenApiSchema
        {
            Description = "Doğrulama hatası: alan adı → mesajlar. code alanı yoktur.",
            AllOf =
            [
                new OpenApiSchemaReference(ProblemSchema, document),
                new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["errors"] = new OpenApiSchema
                        {
                            Type = JsonSchemaType.Object,
                            AdditionalProperties = new OpenApiSchema
                            {
                                Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.String },
                            },
                        },
                    },
                    Required = new HashSet<string> { "errors" },
                },
            ],
        };

        foreach (var path in document.Paths.Values)
        foreach (var operation in path.Operations?.Values ?? Enumerable.Empty<OpenApiOperation>())
        {
            operation.Responses ??= new OpenApiResponses();
            if (operation.RequestBody is not null || operation.Parameters is { Count: > 0 })
                operation.Responses["400"] = ProblemResponse(
                    "Doğrulama hatası (errors) ya da iş kuralı hatası (code).",
                    new OpenApiSchema { OneOf = [new OpenApiSchemaReference(ValidationProblemSchema, document), new OpenApiSchemaReference(ProblemSchema, document)] });
            operation.Responses["4XX"] = ProblemResponse(
                "İş kuralı hatası (code ile) ya da yetki/bulunamadı hatası (code'suz; ör. süresi dolmuş erişim token'ı 401).",
                new OpenApiSchemaReference(ProblemSchema, document));
            operation.Responses["5XX"] = ProblemResponse(
                "Sunucu ya da banka hatası (bankaya ulaşılamadıysa 502, code bank_error).", new OpenApiSchemaReference(ProblemSchema, document));
        }
        return Task.CompletedTask;
    }

    private static OpenApiSchema Problem()
    {
        static OpenApiSchema Text(string? description = null) =>
            new() { Type = JsonSchemaType.String | JsonSchemaType.Null, Description = description };
        return new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Description = "RFC 9457 hata yanıtı (application/problem+json).",
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["type"] = Text(),
                ["title"] = new OpenApiSchema { Type = JsonSchemaType.String },
                ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32" },
                ["detail"] = Text(),
                ["instance"] = Text(),
                ["code"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Description = "İş kuralı hatasının sabit anahtarı (ör. invalid_pin, account_locked, concurrent_request, bank_error); " +
                                  "istemci buna göre dallanır, başlık metni değişebilir. Yetki, bulunamadı ve model bağlama hatalarında yoktur.",
                },
                ["bankErrorCode"] = Text("Yalnız bank_error: bankanın döndürdüğü hata kodu."),
                ["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String },
            },
            Required = new HashSet<string> { "title", "status" },
        };
    }

    private static OpenApiResponse ProblemResponse(string description, IOpenApiSchema schema) => new()
    {
        Description = description,
        Content = new Dictionary<string, OpenApiMediaType> { [ProblemJson] = new() { Schema = schema } },
    };
}
