using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace FinCopilot.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<UserDevice> UserDevices { get; }
    DbSet<UserSettings> UserSettings { get; }
    DbSet<OtpChallenge> OtpChallenges { get; }
    DbSet<UserSession> UserSessions { get; }

    DbSet<Bank> Banks { get; }
    DbSet<Consent> Consents { get; }
    DbSet<ConsentToken> ConsentTokens { get; }
    DbSet<SyncJob> SyncJobs { get; }
    DbSet<EventInboxItem> EventInbox { get; }

    DbSet<Account> Accounts { get; }
    DbSet<BalanceSnapshot> BalanceSnapshots { get; }
    DbSet<Transaction> Transactions { get; }
    DbSet<Card> Cards { get; }
    DbSet<CardStatement> CardStatements { get; }
    DbSet<CardTransaction> CardTransactions { get; }
    DbSet<Installment> Installments { get; }
    DbSet<CardInstallmentSchedule> CardInstallmentSchedules { get; }

    DbSet<Category> Categories { get; }
    DbSet<Merchant> Merchants { get; }
    DbSet<MerchantAlias> MerchantAliases { get; }
    DbSet<UserCategoryRule> UserCategoryRules { get; }
    DbSet<CategoryCorrection> CategoryCorrections { get; }
    DbSet<RecurringItem> RecurringItems { get; }
    DbSet<MccCategory> MccCategories { get; }
    DbSet<MerchantMccEntry> MerchantMccDictionary { get; }
    DbSet<EnrichmentRun> EnrichmentRuns { get; }

    DbSet<Alert> Alerts { get; }
    DbSet<SavingsEvent> SavingsEvents { get; }
    DbSet<KmhRecommendation> KmhRecommendations { get; }
    DbSet<Goal> Goals { get; }

    DbSet<FinancialParameter> FinancialParameters { get; }

    /// <summary>Birden çok yazmanın tek transaction'da olması gereken yerler için (izin devralma, D23).</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
