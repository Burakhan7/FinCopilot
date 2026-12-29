using FinCopilot.Application.Recurring;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>İP4-5: düzenli kalemlerin yazımı, hareket bağlantısı, kullanıcı kararının korunması, dışlananlar.</summary>
[Collection(ApiCollection.Name)]
public class RecurringItemWriterTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly int Kira = CategoryCatalog.IdOf("kira");

    private sealed record Seeded(Guid UserId, Guid Account, Guid Card);

    private async Task<Seeded> SeedUserAsync()
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = Now };
        var consent = new Consent
        {
            Id = Guid.NewGuid(), UserId = user.Id, HhsKod = ApiFactory.TestBankCode, RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = Now, UpdatedAt = Now,
        };
        var account = new Account
        {
            Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, HspRef = "H1",
            ParaBirimi = "TRY", HspShb = "DENIZ ARSLAN",
        };
        var card = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K1", KartTipi = "K" };
        await using var db = factory.CreateDbContext();
        db.AddRange(user, consent, account, card);
        await db.SaveChangesAsync();
        return new(user.Id, account.Id, card.Id);
    }

    /// <summary>Bugünden <paramref name="monthsAgo"/> ay önce başlayan, <paramref name="count"/> aylık hesap hareketi.</summary>
    private static List<Transaction> Monthly(Guid account, string prefix, int monthsAgo, int count, decimal amount, string dir = "B",
        string? islTur = "FAST", string? islAmc = "01", int? category = null, string? counterparty = "SELIM DEMIR", string desc = "kira") =>
        Enumerable.Range(0, count).Select(i => new Transaction
        {
            Id = Guid.NewGuid(), AccountId = account, IslNo = $"{prefix}{i}", Amount = amount, Currency = "TRY", Direction = dir,
            IslTur = islTur, IslAmc = islAmc, DescriptionRaw = desc, CounterpartyName = counterparty,
            OccurredAt = Now.AddMonths(-monthsAgo + i), CategoryId = category,
        }).ToList();

    private async Task<RecurringResult> RunAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RecurringItemWriter>().RunAsync(userId, CancellationToken.None);
    }

    private async Task AddAsync(params IEnumerable<object>[] rows)
    {
        await using var db = factory.CreateDbContext();
        foreach (var r in rows) db.AddRange(r);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Rent_is_written_linked_and_a_second_run_changes_nothing()
    {
        var u = await SeedUserAsync();
        var rent = Monthly(u.Account, "R", 6, 6, 32000, category: Kira);
        await AddAsync(rent);

        var first = await RunAsync(u.UserId);
        Assert.Equal((1, 1, 6), (first.Detected, first.Created, first.Linked));
        await using var db = factory.CreateDbContext();
        var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
        Assert.Equal((RecurringTypes.Rent, RecurringStatus.Suggested, "islAmc", RecurringActivity.Active, "B"),
            (item.Type, item.Status, item.Source, item.Activity, item.Direction));
        Assert.Equal((32000m, 30, 6), (item.ExpectedAmount, item.PeriodDays, item.Occurrences));
        Assert.Equal(6, await db.Transactions.CountAsync(t => t.RecurringItemId == item.Id));

        Assert.Equal((1, 0, 6), (await RunAsync(u.UserId)) is var again ? (again.Detected, again.Created, again.Linked) : default);
        Assert.Equal(1, await db.RecurringItems.CountAsync(r => r.UserId == u.UserId));
    }

    private static RecurringItem Manual(Guid userId, decimal amount, DateOnly next, string type = RecurringTypes.Rent) => new()
    {
        Id = Guid.NewGuid(), UserId = userId, Type = type, Name = "Ev kirası", Status = RecurringStatus.Manual, Source = "manual",
        Direction = "B", ExpectedAmount = amount, ForecastAmount = amount, PeriodDays = 30, DayOfMonth = next.Day,
        NextExpectedDate = next, AmountUserSet = true, NameUserSet = true, TypeUserSet = true,
    };

    [Fact]
    public async Task Detected_rent_joins_the_matching_manual_item_and_is_forecast_once()
    {
        var u = await SeedUserAsync();
        var rent = Monthly(u.Account, "R", 6, 6, 32000, category: Kira);
        var today = DateOnly.FromDateTime(Now.ToOffset(TimeSpan.FromHours(3)).DateTime);
        // Kullanıcı kirayı elle girmiş: tutar %15 içinde (30.000), gün ±5 içinde (3 gün sonra).
        var manual = Manual(u.UserId, 30000, today.AddDays(3));
        await AddAsync(rent, [manual]);

        var r = await RunAsync(u.UserId);

        Assert.Equal((0, 6), (r.Created, r.Linked));
        await using var db = factory.CreateDbContext();
        var item = await db.RecurringItems.SingleAsync(x => x.UserId == u.UserId);
        Assert.Equal((manual.Id, RecurringStatus.Manual, "Ev kirası", 30000m), (item.Id, item.Status, item.Name, item.ExpectedAmount));
        Assert.NotNull(item.CounterpartyKey); // artık gözlenen kalem
        Assert.Equal((6, RecurringActivity.Active), (item.Occurrences, item.Activity));
        Assert.Equal(6, await db.Transactions.CountAsync(t => t.RecurringItemId == manual.Id));
        Assert.Single(await db.RecurringItems.Where(x => x.UserId == u.UserId && x.Type == RecurringTypes.Rent).ToListAsync(),
            RecurringForecast.Includes); // tahminde kira bir kez
        Assert.Equal((0, 6), (await RunAsync(u.UserId)) is var again ? (again.Created, again.Linked) : default);
    }

    [Fact]
    public async Task Manual_item_with_a_different_amount_or_day_stays_separate_and_observed_manual_can_be_overdue()
    {
        var u = await SeedUserAsync();
        var today = DateOnly.FromDateTime(Now.ToOffset(TimeSpan.FromHours(3)).DateTime);
        var farAmount = Manual(u.UserId, 20000, today);         // %37 fark
        var farDay = Manual(u.UserId, 32000, today.AddDays(12)); // 12 gün
        await AddAsync(Monthly(u.Account, "R", 6, 6, 32000, category: Kira), [farAmount, farDay]);

        Assert.Equal(1, (await RunAsync(u.UserId)).Created); // ayrı öneri
        await using (var db = factory.CreateDbContext())
            Assert.Equal(2, await db.RecurringItems.CountAsync(x => x.UserId == u.UserId && x.Status == RecurringStatus.Manual && x.CounterpartyKey == null));

        // Eşleşmiş elle kalemin ödemesi gelmezse overdue gösterilir ama inactive olmaz.
        var v = await SeedUserAsync();
        var old = Monthly(v.Account, "O", 9, 6, 32000, category: Kira); // son ödeme 4 ay önce
        var lastDay = DateOnly.FromDateTime(old[^1].OccurredAt.ToOffset(TimeSpan.FromHours(3)).DateTime);
        await AddAsync(old, [Manual(v.UserId, 32000, lastDay.AddMonths(1))]);
        Assert.Equal(0, (await RunAsync(v.UserId)).Created);
        await using (var db = factory.CreateDbContext())
            Assert.Equal(RecurringActivity.Overdue, (await db.RecurringItems.SingleAsync(x => x.UserId == v.UserId)).Activity);
    }

    [Fact]
    public async Task Rejection_blocks_the_same_key_and_period_only()
    {
        var u = await SeedUserAsync();
        await AddAsync(Monthly(u.Account, "R", 6, 6, 32000, category: Kira));
        await RunAsync(u.UserId);
        await using (var db = factory.CreateDbContext())
        {
            var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
            (item.Status, item.PeriodDays) = (RecurringStatus.Rejected, 7); // aynı anahtar, haftalık olarak reddedilmiş
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, (await RunAsync(u.UserId)).Created); // aylık seri: farklı periyot → yeni öneri
        Assert.Equal(0, (await RunAsync(u.UserId)).Created);
        await using (var db = factory.CreateDbContext())
        {
            var items = await db.RecurringItems.Where(r => r.UserId == u.UserId).OrderBy(r => r.PeriodDays).ToListAsync();
            Assert.Equal([(7, RecurringStatus.Rejected), (30, RecurringStatus.Suggested)], items.Select(r => (r.PeriodDays, r.Status)));
        }
    }

    [Fact]
    public async Task Card_payments_incoming_own_transfers_refunds_and_installments_never_become_recurring()
    {
        var u = await SeedUserAsync();
        var ccPayment = Monthly(u.Account, "KK", 6, 6, 5000, islTur: "KK_ODEMESI", islAmc: "99",
            category: CategoryCatalog.IdOf("kredi-karti-odemesi"), counterparty: null, desc: "KREDI KARTI ODEMESI");
        var ccByFast = Monthly(u.Account, "KF", 6, 6, 4000, islAmc: "99", category: CategoryCatalog.IdOf("kredi-karti-odemesi"),
            counterparty: "EGE BANK A.S.", desc: "KART ODEME");
        // Gelen kendi aktarımı kalem olmaz (D19 yalnız giden)
        var own = Monthly(u.Account, "OW", 6, 6, 1500, dir: "A", islAmc: "99", category: CategoryCatalog.IdOf("kendi-hesaplari-arasi"),
            counterparty: "DENIZ ARSLAN", desc: "HESAPLARIM ARASI");
        var installments = Enumerable.Range(0, 6).Select(i => new CardTransaction
        {
            Id = Guid.NewGuid(), CardId = u.Card, IslemNo = $"T{i}", Amount = 1500, Currency = "TRY", Direction = "B",
            DescriptionRaw = "TEKNOSA KARSIYAKA", OccurredAt = Now.AddMonths(-6 + i), InstallmentCount = 6, InstallmentPeriod = i + 1,
        }).ToList();
        var refunds = Enumerable.Range(0, 6).Select(i => new CardTransaction
        {
            Id = Guid.NewGuid(), CardId = u.Card, IslemNo = $"I{i}", Amount = 99, Currency = "TRY", Direction = "A",
            DescriptionRaw = "ZQX IADE", OccurredAt = Now.AddMonths(-6 + i), CategoryId = CategoryCatalog.IdOf("iade"),
        }).ToList();
        await AddAsync(ccPayment, ccByFast, own, installments, refunds);

        Assert.Equal(0, (await RunAsync(u.UserId)).Detected);
    }

    [Fact]
    public async Task Regular_outgoing_own_transfer_is_an_own_transfer_item_and_keeps_its_category()
    {
        var u = await SeedUserAsync();
        var own = CategoryCatalog.IdOf("kendi-hesaplari-arasi");
        await AddAsync(Monthly(u.Account, "OW", 6, 6, 11_000, islAmc: "99", category: own, counterparty: "DENIZ ARSLAN", desc: "HESAPLARIM ARASI"));

        Assert.Equal(1, (await RunAsync(u.UserId)).Detected);
        await using var db = factory.CreateDbContext();
        var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
        Assert.Equal((RecurringTypes.OwnTransfer, RecurringNames.OwnTransfer, "B", 30), (item.Type, item.Name, item.Direction, item.PeriodDays));
        Assert.All(await db.Transactions.Where(t => t.AccountId == u.Account).ToListAsync(), t =>
            Assert.Equal((item.Id, own), (t.RecurringItemId, t.CategoryId)));
    }

    [Fact]
    public async Task Uncategorized_card_rows_take_part_and_a_fixed_monthly_charge_is_a_subscription()
    {
        var u = await SeedUserAsync();
        var gym = Enumerable.Range(0, 5).Select(i => new CardTransaction
        {
            Id = Guid.NewGuid(), CardId = u.Card, IslemNo = $"G{i}", Amount = 750, Currency = "TRY", Direction = "B",
            DescriptionRaw = "ZQX SPOR SALONU", OccurredAt = Now.AddMonths(-5 + i),
        }).ToList();
        await AddAsync(gym);
        await RunAsync(u.UserId);
        await using var db = factory.CreateDbContext();
        var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
        Assert.Equal((RecurringTypes.Subscription, "d:ZQX SPOR SALONU:B"), (item.Type, item.CounterpartyKey));
        Assert.Equal(5, await db.CardTransactions.CountAsync(m => m.RecurringItemId == item.Id));
    }

    [Fact]
    public async Task Confirmed_item_goes_inactive_keeps_its_status_and_comes_back()
    {
        var u = await SeedUserAsync();
        await AddAsync(Monthly(u.Account, "R", 9, 5, 32000, category: Kira)); // son ödeme 5 ay önce
        await RunAsync(u.UserId);
        await using (var db = factory.CreateDbContext())
        {
            var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
            Assert.Equal(RecurringActivity.Inactive, item.Activity);
            item.Status = RecurringStatus.Confirmed;
            await db.SaveChangesAsync();
        }
        await AddAsync(Monthly(u.Account, "N", 2, 2, 32000, category: Kira)); // yeniden ödenmeye başladı
        await RunAsync(u.UserId);
        await using (var db = factory.CreateDbContext())
        {
            var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
            Assert.Equal((RecurringStatus.Confirmed, RecurringActivity.Active, 7), (item.Status, item.Activity, item.Occurrences));
        }
    }

    [Fact]
    public async Task Rejected_item_is_not_updated_or_linked_and_manual_item_rolls_forward_and_is_never_inactive()
    {
        var u = await SeedUserAsync();
        var rent = Monthly(u.Account, "R", 6, 6, 32000, category: Kira);
        await AddAsync(rent);
        await RunAsync(u.UserId);
        await using (var db = factory.CreateDbContext())
        {
            var item = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId);
            item.Status = RecurringStatus.Rejected;
            item.ExpectedAmount = 1m;
            db.RecurringItems.Add(new RecurringItem
            {
                Id = Guid.NewGuid(), UserId = u.UserId, Type = RecurringTypes.Other, Name = "Elle girilen", Status = RecurringStatus.Manual,
                Source = "manual", PeriodDays = 30, ExpectedAmount = 900, NextExpectedDate = DateOnly.FromDateTime(Now.AddMonths(-6).UtcDateTime),
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(0, (await RunAsync(u.UserId)).Linked);
        await using (var db = factory.CreateDbContext())
        {
            var rejected = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId && r.Status == RecurringStatus.Rejected);
            Assert.Equal(1m, rejected.ExpectedAmount);
            Assert.Equal(0, await db.Transactions.CountAsync(t => t.RecurringItemId != null && rent.Select(r => r.Id).Contains(t.Id)));
            var manual = await db.RecurringItems.SingleAsync(r => r.UserId == u.UserId && r.Status == RecurringStatus.Manual);
            // Hareketle eşleşmeyen elle kalem: ödeme gözlenemez, tarih sonraki döneme kayar; inactive olmaz (İP4-6).
            Assert.Equal(RecurringActivity.Active, manual.Activity);
            Assert.True(manual.NextExpectedDate >= DateOnly.FromDateTime(Now.ToOffset(TimeSpan.FromHours(3)).DateTime));
        }
    }
}
