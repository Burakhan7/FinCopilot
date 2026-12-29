using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Domain.Outputs;
using Microsoft.EntityFrameworkCore;
using FinCopilot.Infrastructure.Persistence.Seed;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SchemaTests(ApiFactory factory)
{
    private static User NewUser() => new()
    {
        Id = Guid.NewGuid(),
        Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999),
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static Consent NewConsent(Guid userId, string drm) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        HhsKod = ApiFactory.TestBankCode,
        RizaDrm = drm,
        IzinTurleri = ["01", "03"],
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static UserCategoryRule NewRule(Guid userId, string key) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        MatchKey = key,
        CategoryId = CategoryCatalog.IdOf("market"),
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    [Fact]
    public async Task Categories_are_seeded()
    {
        await using var db = factory.CreateDbContext();

        var categories = await db.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        Assert.Equal(CategoryCatalog.All.Count, categories.Count);
        Assert.All(CategoryCatalog.All, expected =>
        {
            var c = Assert.Single(categories, x => x.Id == expected.Id);
            Assert.Equal((expected.Slug, expected.ParentId, expected.IsIncome, expected.IsTransfer),
                (c.Slug, c.ParentId, c.IsIncome, c.IsTransfer));
        });
    }

    [Fact]
    public async Task Merchants_and_aliases_are_seeded()
    {
        await using var db = factory.CreateDbContext();

        Assert.Equal(MerchantCatalog.Merchants.Count(), await db.Merchants.CountAsync());
        var getirYemek = await db.MerchantAliases.SingleAsync(a => a.Pattern == "GETIR YEMEK");
        Assert.Equal(CategoryCatalog.IdOf("yeme-icme"), getirYemek.CategoryId);
        Assert.Equal("seed", getirYemek.Source);
    }

    [Fact]
    public async Task User_category_rule_is_unique_per_key()
    {
        var user = NewUser();
        await using var db = factory.CreateDbContext();
        db.Add(user);
        db.Add(NewRule(user.Id, "m:1"));
        db.Add(NewRule(user.Id, "m:1"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task User_cannot_have_two_connected_or_two_pending_consents_for_same_bank()
    {
        // D23: bağlı (K) izin yenilenirken yanında bir bekleyen (B/Y) olabilir; iki K ya da iki bekleyen olamaz.
        await using var db = factory.CreateDbContext();
        var user = NewUser();
        db.Users.Add(user);
        db.Consents.Add(NewConsent(user.Id, RizaDurumu.YetkiKullanildi));
        db.Consents.Add(NewConsent(user.Id, RizaDurumu.YetkiBekleniyor));
        await db.SaveChangesAsync();

        db.Consents.Add(NewConsent(user.Id, RizaDurumu.YetkiKullanildi));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        db.Consents.Add(NewConsent(user.Id, RizaDurumu.Yetkilendirildi));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Ended_consents_do_not_block_a_new_one()
    {
        await using var db = factory.CreateDbContext();
        var user = NewUser();
        db.Users.Add(user);
        db.Consents.Add(NewConsent(user.Id, RizaDurumu.YetkiSonlandirildi));
        db.Consents.Add(NewConsent(user.Id, RizaDurumu.YetkiIptal));
        db.Consents.Add(NewConsent(user.Id, RizaDurumu.YetkiBekleniyor));

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Json_columns_reject_invalid_json()
    {
        await using var db = factory.CreateDbContext();
        var user = NewUser();
        db.Users.Add(user);
        db.Alerts.Add(new Alert
        {
            UserId = user.Id, Type = "test", Severity = "info", Title = "t",
            Payload = "bu json değil", DedupeKey = "k", CreatedAt = DateTimeOffset.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deleting_user_removes_all_their_bank_data()
    {
        var user = NewUser();
        var consent = NewConsent(user.Id, RizaDurumu.YetkiKullanildi);
        var account = new Account { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, HspRef = "H1", ParaBirimi = "TRY" };
        var card = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K1", KartTipi = "K" };
        var cardTx = new CardTransaction { Id = Guid.NewGuid(), CardId = card.Id, IslemNo = "C1", Amount = 1200m, Currency = "TRY", Direction = "B", InstallmentCount = 3, OccurredAt = DateTimeOffset.UtcNow };

        await using (var db = factory.CreateDbContext())
        {
            var device = new UserDevice { Id = Guid.NewGuid(), UserId = user.Id, DeviceId = "d1", Platform = "android" };
            db.AddRange(user, consent, account, card, cardTx, device);
            db.Add(new UserSession { UserId = user.Id, UserDeviceId = device.Id, RefreshTokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = DateTimeOffset.UtcNow.AddDays(1) });
            db.Add(new ConsentToken { ConsentId = consent.Id, AccessTokenEnc = [1, 2, 3], AccessExpiresAt = DateTimeOffset.UtcNow });
            var tx = new Transaction { Id = Guid.NewGuid(), AccountId = account.Id, IslNo = "T1", Amount = 99.90m, Currency = "TRY", Direction = "B", OccurredAt = DateTimeOffset.UtcNow };
            db.Add(tx);
            // İki cascade yolu arasında NO ACTION bağlar: provizyon → kesin satır (aynı tablo), banka kartı → hesap hareketi (2b).
            var debit = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "D1", KartTipi = "B" };
            db.Add(debit);
            db.Add(new CardTransaction { CardId = debit.Id, IslemNo = "D-1", Amount = 99.90m, Currency = "TRY", Direction = "B", OccurredAt = DateTimeOffset.UtcNow, MatchedTransactionId = tx.Id, Mcc = "5411" });
            db.Add(new CardTransaction
            {
                CardId = card.Id, IslemNo = "P-1", Amount = 1200m, Currency = "TRY", Direction = "B", OccurredAt = DateTimeOffset.UtcNow,
                IsProvisional = true, Status = CardTransactionStatus.Settled, SettledByCardTransactionId = cardTx.Id, DonemDegeri = 99,
            });
            db.Add(new CardInstallmentSchedule { CardId = card.Id, DonemDegeri = 1, Amount = 400m, Currency = "TRY", FetchedAt = DateTimeOffset.UtcNow });
            db.Add(new BalanceSnapshot { AccountId = account.Id, BkyTtr = 1234.50m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow, Source = "sync" });
            db.Add(new Installment { CardTransactionId = cardTx.Id, CardId = card.Id, InstallmentNo = 1, TotalInstallments = 3, Amount = 400m, DueMonth = new DateOnly(2026, 11, 1) });
            db.Add(NewRule(user.Id, "MIGROS"));
            db.Add(new CategoryCorrection
            {
                Id = Guid.NewGuid(), UserId = user.Id, TransactionKind = "card", TransactionId = cardTx.Id,
                OldCategoryId = CategoryCatalog.IdOf("diger"), OldSource = CategorySource.Ml, OldConfidence = 0.41m, ModelVersion = "v1",
                NewCategoryId = CategoryCatalog.IdOf("market"), DescriptionNormalized = "MIGROS", Direction = "B", Amount = 1200m,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        await using (var db = factory.CreateDbContext())
        {
            await db.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync();

            Assert.False(await db.UserCategoryRules.AnyAsync(r => r.UserId == user.Id));
            Assert.False(await db.CategoryCorrections.AnyAsync(c => c.UserId == user.Id));

            Assert.False(await db.UserSessions.AnyAsync(s => s.UserId == user.Id));
            Assert.False(await db.UserDevices.AnyAsync(d => d.UserId == user.Id));
            Assert.False(await db.Consents.AnyAsync(c => c.UserId == user.Id));
            Assert.False(await db.ConsentTokens.AnyAsync(t => t.ConsentId == consent.Id));
            Assert.False(await db.Accounts.AnyAsync(a => a.UserId == user.Id));
            Assert.False(await db.Transactions.AnyAsync(t => t.AccountId == account.Id));
            Assert.False(await db.BalanceSnapshots.AnyAsync(b => b.AccountId == account.Id));
            Assert.False(await db.Cards.AnyAsync(c => c.UserId == user.Id));
            Assert.False(await db.CardTransactions.AnyAsync(t => t.CardId == card.Id));
            Assert.False(await db.Installments.AnyAsync(i => i.CardId == card.Id));
            Assert.False(await db.CardInstallmentSchedules.AnyAsync(i => i.CardId == card.Id));
        }
    }

    [Theory]
    [InlineData(false, "pending")]   // provizyon olmayan satır bekleyemez
    [InlineData(true, "bilinmiyor")]
    public async Task Card_transaction_status_is_constrained(bool provisional, string status)
    {
        var user = NewUser();
        var consent = NewConsent(user.Id, RizaDurumu.YetkiKullanildi);
        var card = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K1", KartTipi = "K" };
        await using var db = factory.CreateDbContext();
        db.AddRange(user, consent, card);
        db.Add(new CardTransaction { CardId = card.Id, IslemNo = "X", Amount = 1m, Currency = "TRY", Direction = "B", OccurredAt = DateTimeOffset.UtcNow, IsProvisional = provisional, Status = status });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Secrets_are_protected_with_keys_stored_in_database()
    {
        var protector = factory.Services.GetRequiredService<ISecretProtector>();

        var cipher = protector.Protect("erisim-belirteci", SecretPurpose.BankToken);

        Assert.Equal("erisim-belirteci", protector.Unprotect(cipher, SecretPurpose.BankToken));
        await using var db = factory.CreateDbContext();
        Assert.True(await db.DataProtectionKeys.AnyAsync());
    }
}
