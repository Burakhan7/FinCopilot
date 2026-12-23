using FinCopilot.Application.Auth;
using FinCopilot.Application.Behaviors;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Events;
using FinCopilot.Application.Rules;
using FinCopilot.Application.Sync;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssembly(assembly);

        services.AddScoped<OtpService>();
        services.AddScoped<SessionIssuer>();
        services.AddScoped<PinGuard>();
        services.AddScoped<ConsentService>();
        services.AddScoped<BankDataWriter>();
        services.AddScoped<ProvisionSettler>();
        services.AddScoped<SyncService>();
        services.AddScoped<SubscriptionService>();
        services.AddScoped<EventProcessor>();
        services.AddScoped<ConsentMaintenance>();
        services.AddScoped<IFinancialParameterProvider, FinancialParameterProvider>();
        services.AddScoped<RuleCategorizer>();
        services.AddScoped<DebitCardMatcher>();
        services.AddScoped<MerchantDictionaryLearner>();
        services.AddScoped<InstallmentLinker>();
        services.AddScoped<RefundMatcher>();
        services.AddScoped<CardPaymentMatcher>();
        services.AddScoped<MatchingPipeline>();
        services.AddScoped<Recurring.RecurringItemWriter>();
        services.AddScoped<Kmh.KmhSavingsEvaluator>();
        services.AddScoped<Alerts.AlertEvaluator>();
        services.AddScoped<EnrichmentPipeline>();

        return services;
    }
}
