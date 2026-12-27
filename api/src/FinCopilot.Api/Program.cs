using FinCopilot.Api.Infrastructure;
using FinCopilot.Application;
using FinCopilot.Application.Auth;
using FinCopilot.Infrastructure;
using FinCopilot.Infrastructure.Auth;
using FinCopilot.Infrastructure.Hhs;
using FinCopilot.Infrastructure.Persistence;
using Hangfire;

var builder = WebApplication.CreateBuilder(args);

// Sabit SMS kodu sadece geliştirme ve testte kabul edilir.
var fixedOtp = builder.Configuration[$"{AuthOptions.SectionName}:{nameof(AuthOptions.OtpFixedCode)}"];
if (!string.IsNullOrEmpty(fixedOtp) && !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
    throw new InvalidOperationException("Auth:OtpFixedCode sadece Development/Testing ortamında kullanılabilir.");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddExceptionHandler<AppProblemExceptionHandler>();
builder.Services.AddExceptionHandler<HhsExceptionHandler>();
builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
builder.Services.AddOpenApi(OpenApiDocumentation.Configure);

// Flutter web (flutter run -d chrome) farklı portta çalışır: sadece geliştirmede, sadece localhost kökenlerine izin.
const string DevCorsPolicy = "dev-localhost";
if (builder.Environment.IsDevelopment())
    builder.Services.AddCors(o => o.AddPolicy(DevCorsPolicy, p => p
        .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var u) && u.IsLoopback)
        .AllowAnyHeader()
        .AllowAnyMethod()));
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

await BankCatalog.SyncAsync(app.Services);

app.UseExceptionHandler();
app.UseStatusCodePages();

// API belgesi: geliştirmede istemci tipleri için, Testing'de repodaki api/openapi.json ile karşılaştırma için (OpenApiDocumentTests).
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
    app.MapOpenApi();

if (app.Environment.IsDevelopment())
{
    // İş kuyruğunu izlemek için; varsayılan yetki kuralı sadece yerel isteklere izin verir.
    app.UseHangfireDashboard("/hangfire");
}

if (app.Environment.IsDevelopment())
    app.UseCors(DevCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
