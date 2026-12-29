using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Recurring;
using FinCopilot.Application.Sync;
using FinCopilot.Application.Transactions;
using FinCopilot.Application.Users;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>İP4-6: işlem listesi, kategori düzeltme ve kuralları, harcama dağılımı, düzenli kalem uçları.</summary>
[Collection(ApiCollection.Name)]
public class TransactionsApiTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static int Id(string slug) => CategoryCatalog.IdOf(slug);

    private sealed record U(HttpClient Client, Guid UserId, Guid Account, Guid UsdAccount, Guid Card, Guid DebitCard);

    private async Task<U> UserAsync()
    {
        var client = await factory.RegisteredClientAsync();
        var me = (await client.GetFromJsonAsync<MeDto>("/me"))!;
        var consent = new Consent
        {
            Id = Guid.NewGuid(), UserId = me.Id, HhsKod = ApiFactory.TestBankCode, RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = Now, UpdatedAt = Now,
        };
        Account Acc(string r, string cur) => new()
        {
            Id = Guid.NewGuid(), UserId = me.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, HspRef = r,
            ParaBirimi = cur, HspShb = "DENIZ ARSLAN",
        };
        var (tl, usd) = (Acc("H1", "TRY"), Acc("H2", "USD"));
        var card = new Card { Id = Guid.NewGuid(), UserId = me.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K1", KartTipi = "K" };
        var debit = new Card { Id = Guid.NewGuid(), UserId = me.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K2", KartTipi = "B" };
        await using var db = factory.CreateDbContext();
        db.AddRange(consent, tl, usd, card, debit);
        await db.SaveChangesAsync();
        return new(client, me.Id, tl.Id, usd.Id, card.Id, debit.Id);
    }

    private static Transaction Acc(Guid account, string no, decimal amount, DateTimeOffset at, string desc, int? category = null,
        string dir = "B", string? islTur = "FAST", string? counterparty = null, string currency = "TRY", bool low = false) => new()
    {
        Id = Guid.NewGuid(), AccountId = account, IslNo = no, Amount = amount, Currency = currency, Direction = dir, IslTur = islTur,
        DescriptionRaw = desc, CounterpartyName = counterparty, OccurredAt = at, CategoryId = category,
        CategorySource = category is null ? null : CategorySource.Fusion, CategoryConfidence = category is null ? null : 0.85m,
        CategoryLowConfidence = low,
    };

    private static CardTransaction Card(Guid card, string no, decimal amount, DateTimeOffset at, string desc, int? category = null,
        string dir = "B", string status = CardTransactionStatus.Posted, bool low = false) => new()
    {
        Id = Guid.NewGuid(), CardId = card, IslemNo = no, Amount = amount, Currency = "TRY", Direction = dir, DescriptionRaw = desc,
        OccurredAt = at, CategoryId = category, CategorySource = category is null ? null : CategorySource.Fusion,
        CategoryConfidence = category is null ? null : 0.85m, Status = status, IsProvisional = status != CardTransactionStatus.Posted,
        CategoryLowConfidence = low,
    };

    private async Task AddAsync(params object[] rows)
    {
        await using var db = factory.CreateDbContext();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    private static async Task<List<TransactionDto>> AllAsync(HttpClient client, string query = "")
    {
        var items = new List<TransactionDto>();
        string? cursor = null;
        do
        {
            var sep = query.Length == 0 ? "?" : "&";
            var page = (await client.GetFromJsonAsync<TransactionPageDto>($"/transactions{query}{(cursor is null ? "" : $"{sep}cursor={cursor}")}"))!;
            items.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);
        return items;
    }

    // ---------------------------------------------------------------- işlem listesi

    [Fact]
    public async Task List_has_the_same_rows_as_totals_with_flags_and_marks_transfers()
    {
        var u = await UserAsync();
        var grocery = Acc(u.Account, "1", 250, Now.AddDays(-1), "POS MIGROS", Id("market"));
        grocery.MerchantNameClean = "MIGROS 4521";
        var ccPayment = Acc(u.Account, "2", 5000, Now.AddDays(-2), "KREDI KARTI ODEMESI", Id("kredi-karti-odemesi"), islTur: "KK_ODEMESI");
        var installment = Card(u.Card, "3", 1000, Now.AddDays(-3), "TEKNOSA", Id("elektronik"));
        (installment.InstallmentCount, installment.InstallmentPeriod, installment.TotalInstallmentAmount) = (6, 2, 6000);
        var pending = Card(u.Card, "4", 300, Now.AddDays(-4), "ZARA", Id("giyim"), status: CardTransactionStatus.Pending);
        var settled = Card(u.Card, "5", 300, Now.AddDays(-5), "ZARA", Id("giyim"), status: CardTransactionStatus.Settled);
        var cancelled = Card(u.Card, "6", 300, Now.AddDays(-6), "ZARA", Id("giyim"), status: CardTransactionStatus.Cancelled);
        var debit09 = Card(u.DebitCard, "7", 250, Now.AddDays(-1), "MIGROS 4521", Id("market"));
        var refund = Card(u.Card, "8", 100, Now.AddDays(-2).AddHours(-1), "TEKNOSA", Id("elektronik"), dir: "A");
        refund.RefundOfCardTransactionId = installment.Id;
        await AddAsync(grocery, ccPayment, installment, pending, settled, cancelled, debit09, refund);

        var items = await AllAsync(u.Client);

        Assert.Equal(new[] { grocery.Id, ccPayment.Id, refund.Id, installment.Id, pending.Id }, items.Select(i => i.Id));
        var g = items[0];
        Assert.Equal(("account", "MIGROS 4521", "MIGROS 4521", "market", false, 250m), (g.Kind, g.MerchantName, g.Title, g.Category!.Slug, g.IsTransfer, g.SpendingAmount));
        Assert.Equal((true, (decimal?)null), (items[1].IsTransfer, items[1].SpendingAmount)); // KK ödemesi listede ama harcamada değil
        Assert.Equal((true, -100m, "card", installment.Id), (items[2].IsRefund, items[2].SpendingAmount, items[2].RefundOf!.Kind, items[2].RefundOf!.Id));
        Assert.Equal(("2/6", 6000m), (items[3].Installment!.Label, items[3].Installment!.Total));
        Assert.True(items[4].IsProvisional);
    }

    [Fact]
    public async Task Cursor_page_does_not_shift_when_new_rows_arrive_during_sync()
    {
        var u = await UserAsync();
        var rows = Enumerable.Range(0, 5).Select(i => Acc(u.Account, $"P{i}", 10 + i, Now.AddHours(-i - 1), $"SATIR {i}")).ToArray<object>();
        // Aynı anda iki satır: sıralama kimlikle de kesinleşir, sayfa sınırında satır kaybolmaz.
        var twin = Acc(u.Account, "PT", 99, Now.AddHours(-3), "SATIR IKIZ");
        await AddAsync([.. rows, twin]);

        var first = (await u.Client.GetFromJsonAsync<TransactionPageDto>("/transactions?limit=2"))!;
        await AddAsync(Acc(u.Account, "NEW", 1, Now, "YENI SATIR")); // senkron yeni satır getirdi
        var rest = new List<TransactionDto>();
        var cursor = first.NextCursor;
        while (cursor is not null)
        {
            var page = (await u.Client.GetFromJsonAsync<TransactionPageDto>($"/transactions?limit=2&cursor={cursor}"))!;
            rest.AddRange(page.Items);
            cursor = page.NextCursor;
        }

        var seen = first.Items.Concat(rest).Select(i => i.Id).ToList();
        Assert.Equal(6, seen.Count);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.DoesNotContain(rest, r => r.Description == "YENI SATIR"); // imleçten yeniye gidilmez
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync("/transactions?cursor=bozuk!")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync("/transactions?limit=201")).StatusCode);
    }

    [Fact]
    public async Task Filters_low_confidence_uncategorized_category_tree_text_and_source()
    {
        var u = await UserAsync();
        var low = Acc(u.Account, "1", 40, Now.AddDays(-1), "KAFE LATTE", Id("yeme-icme"), low: true);
        var none = Acc(u.Account, "2", 50, Now.AddDays(-2), "ZQX ISLEM");
        var power = Acc(u.Account, "3", 300, Now.AddDays(-3), "GEDIZ ELEKTRIK", Id("elektrik"), islTur: "KURUM_FATURA_ODEMESI");
        var card = Card(u.Card, "4", 70, Now.AddDays(-4), "KAFE LATTE KADIKOY", Id("yeme-icme"));
        await AddAsync(low, none, power, card);

        Assert.Equal([low.Id], (await AllAsync(u.Client, "?lowConfidence=true")).Select(i => i.Id));
        Assert.Equal([none.Id], (await AllAsync(u.Client, "?uncategorized=true")).Select(i => i.Id));
        Assert.Equal([power.Id], (await AllAsync(u.Client, $"?category={Id("fatura")}")).Select(i => i.Id)); // üst kategori alt kategorileri kapsar
        Assert.Equal([low.Id, card.Id], (await AllAsync(u.Client, "?q=latte")).Select(i => i.Id));
        Assert.Equal([card.Id], (await AllAsync(u.Client, $"?cardId={u.Card}")).Select(i => i.Id));
        Assert.Equal(3, (await AllAsync(u.Client, $"?accountId={u.Account}")).Count);
        var day = DateOnly.FromDateTime(Now.AddDays(-3).ToOffset(TurkeyTime.Offset).DateTime);
        Assert.Equal([power.Id], (await AllAsync(u.Client, $"?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).Select(i => i.Id));
    }

    // ---------------------------------------------------------------- harcama dağılımı

    /// <summary>Bugünden bağımsız: geçen ay "bu dönem", ondan önceki ay "önceki dönem".</summary>
    private static (DateOnly From, DateOnly To, DateTimeOffset Day10, DateTimeOffset PrevDay10) LastMonth()
    {
        var today = DateOnly.FromDateTime(Now.ToOffset(TurkeyTime.Offset).DateTime);
        var from = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        DateTimeOffset At(DateOnly d) => new(d.Year, d.Month, d.Day, 12, 0, 0, TurkeyTime.Offset);
        return (from, from.AddMonths(1).AddDays(-1), At(from.AddDays(9)), At(from.AddMonths(-1).AddDays(9)));
    }

    [Fact]
    public async Task Breakdown_parent_children_pending_refunds_uncategorized_currencies_and_previous_period()
    {
        var u = await UserAsync();
        var (from, to, day, prevDay) = LastMonth();
        var shirt = Card(u.Card, "S", 500, prevDay, "ZARA", Id("giyim")); // önceki ay
        var shirtRefund = Card(u.Card, "SR", 150, day.AddDays(-5), "ZARA", Id("giyim"), dir: "A"); // bu ay gelen iade
        (shirtRefund.RefundOfCardTransactionId, shirtRefund.SpendingAt) = (shirt.Id, shirt.OccurredAt);
        var foreign = Card(u.Card, "F", 900, day, "AMAZON US", Id("elektronik"));
        (foreign.OrigAmount, foreign.OrigCurrency) = (30m, "USD");
        await AddAsync(
            Acc(u.Account, "1", 1000, day, "MARKET", Id("market"), low: true),
            Acc(u.Account, "2", 300, day, "GEDIZ ELEKTRIK", Id("elektrik"), islTur: "KURUM_FATURA_ODEMESI"),
            Acc(u.Account, "3", 100, day, "FATURA", Id("fatura"), islTur: "KURUM_FATURA_ODEMESI"),
            Acc(u.Account, "4", 50, day, "ZQX ISLEM"),
            Acc(u.Account, "5", 5000, day, "KREDI KARTI ODEMESI", Id("kredi-karti-odemesi"), islTur: "KK_ODEMESI"),
            Acc(u.Account, "6", 2000, day, "KENDI HESABIMA", Id("kendi-hesaplari-arasi")),
            Acc(u.UsdAccount, "7", 40, day, "USD HARCAMA", Id("diger"), currency: "USD"),
            Card(u.Card, "P", 200, day, "MANGO", Id("giyim"), status: CardTransactionStatus.Pending),
            shirt, shirtRefund, foreign);

        var b = (await u.Client.GetFromJsonAsync<SpendingBreakdownDto>($"/spending/breakdown?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"))!;

        Assert.Equal((2550m, 200m, 0m), (b.Total, b.PendingTotal, b.RefundTotal)); // iade önceki ayda düştü, bu ayda değil
        Assert.Equal((from.AddMonths(-1), 350m), (b.Previous.From, b.Previous.Total)); // 500 − 150 iade
        Assert.Equal(Math.Round((2550m - 350m) / 350m * 100, 1), b.ChangePercent);
        Assert.Equal([new CurrencyTotalDto("USD", 40m, 1)], b.OtherCurrencies);

        var bill = Assert.Single(b.Groups, g => g.Key == "fatura");
        Assert.Equal((400m, 2), (bill.Amount, bill.Count));
        Assert.Equal(("elektrik", 300m), (Assert.Single(bill.Children).Key, bill.Children[0].Amount));
        var market = Assert.Single(b.Groups, g => g.Key == "market");
        Assert.Equal((1m, Math.Round(1000m / 2550m * 100, 1)), (market.LowConfidenceShare, market.Percent));
        Assert.Equal(200m, Assert.Single(b.Groups, g => g.Key == "giyim").PendingAmount);
        Assert.Equal(900m, Assert.Single(b.Groups, g => g.Key == "elektronik").Amount); // dövizli kart satırı TL karşılığıyla
        Assert.Equal((GetSpendingBreakdownHandler.Uncategorized, 50m), (b.Groups[^1].Key, b.Groups[^1].Amount));
        Assert.DoesNotContain(b.Groups, g => g.Key is "kredi-karti-odemesi" or "kendi-hesaplari-arasi");

        var prev = (await u.Client.GetFromJsonAsync<SpendingBreakdownDto>(
            $"/spending/breakdown?from={from.AddMonths(-1):yyyy-MM-dd}&to={from.AddDays(-1):yyyy-MM-dd}"))!;
        var giyim = Assert.Single(prev.Groups, g => g.Key == "giyim");
        Assert.Equal((350m, 150m, 1), (giyim.Amount, giyim.RefundAmount, giyim.Count));

        var banks = (await u.Client.GetFromJsonAsync<SpendingBreakdownDto>($"/spending/breakdown?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&groupBy=bank"))!;
        Assert.Equal(2550m, Assert.Single(banks.Groups).Amount);
        var merchants = (await u.Client.GetFromJsonAsync<SpendingBreakdownDto>($"/spending/breakdown?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&groupBy=merchant"))!;
        Assert.Equal(2550m, merchants.Groups.Sum(g => g.Amount));
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync("/spending/breakdown?groupBy=renk")).StatusCode);
    }

    [Fact]
    public async Task List_spending_total_equals_breakdown_total()
    {
        var u = await UserAsync();
        var (from, to, day, _) = LastMonth();
        var purchase = Card(u.Card, "A", 800, day, "BOYNER", Id("giyim"));
        var refund = Card(u.Card, "B", 300, day.AddDays(2), "BOYNER", Id("giyim"), dir: "A");
        refund.RefundOfCardTransactionId = purchase.Id;
        await AddAsync(purchase, refund,
            Acc(u.Account, "1", 120, day, "MARKET", Id("market")),
            Acc(u.Account, "2", 60, day, "ZQX ISLEM"),
            Acc(u.Account, "3", 5000, day, "KREDI KARTI ODEMESI", Id("kredi-karti-odemesi"), islTur: "KK_ODEMESI"),
            Acc(u.Account, "4", 9000, day, "MAAS", Id("maas"), dir: "A"),
            Card(u.Card, "C", 75, day, "MANGO", Id("giyim"), status: CardTransactionStatus.Pending));

        var list = await AllAsync(u.Client, $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        var b = (await u.Client.GetFromJsonAsync<SpendingBreakdownDto>($"/spending/breakdown?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"))!;

        Assert.Equal(b.Total, list.Where(i => i.Currency == "TRY").Sum(i => i.SpendingAmount ?? 0));
        Assert.Equal(755m, b.Total);
    }

    // ---------------------------------------------------------------- kategori düzeltme ve kural

    private async Task CategorizeAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RuleCategorizer>().CategorizeAsync(userId, CancellationToken.None);
    }

    [Fact]
    public async Task Merchant_rule_updates_past_rows_keeps_manual_ones_links_follow_and_delete_restores()
    {
        var u = await UserAsync();
        var other = await UserAsync();
        const string Migros = "MIGROS 4521 KADIKOY TR";
        var past = Enumerable.Range(0, 5).Select(i => Card(u.Card, $"M{i}", 100 + i, Now.AddDays(-10 - i), Migros)).ToList();
        var target = Card(u.Card, "T", 99, Now.AddDays(-1), Migros);
        var manual = Card(u.Card, "MAN", 98, Now.AddDays(-2), Migros);
        var first = Card(u.Card, "I1", 300, Now.AddDays(-30), Migros);
        (first.InstallmentCount, first.InstallmentPeriod) = (3, 1);
        var second = Card(u.Card, "I2", 300, Now.AddDays(-3), Migros);
        (second.InstallmentCount, second.InstallmentPeriod, second.InstallmentOfCardTransactionId) = (3, 2, first.Id);
        var refund = Card(u.Card, "R", 50, Now.AddDays(-4), Migros, dir: "A");
        refund.RefundOfCardTransactionId = past[0].Id;
        var foreignUser = Card(other.Card, "O", 77, Now.AddDays(-1), Migros);
        await AddAsync([.. past, target, manual, first, second, refund, foreignUser]);
        await CategorizeAsync(u.UserId);
        await CategorizeAsync(other.UserId);

        // Önce bir satıra tek tek kategori verilir (kural yok).
        var single = await u.Client.PutAsJsonAsync($"/transactions/card/{manual.Id}/category", new { categoryId = Id("eglence") });
        Assert.Equal((HttpStatusCode.OK, 0), (single.StatusCode, (await single.Content.ReadFromJsonAsync<CategoryCorrectionResult>())!.Updated));

        var res = await u.Client.PutAsJsonAsync($"/transactions/card/{target.Id}/category", new { categoryId = Id("ev-yasam"), applyToMerchant = true });
        var result = (await res.Content.ReadFromJsonAsync<CategoryCorrectionResult>())!;
        Assert.Equal(8, result.Updated); // 5 geçmiş + ilk taksit + (2. taksit, iade) bağlılar

        await using (var db = factory.CreateDbContext())
        {
            var rows = await db.CardTransactions.Where(t => t.CardId == u.Card).ToDictionaryAsync(t => t.IslemNo);
            Assert.All(past.Select(p => rows[p.IslemNo]).Append(rows["I1"]), t => Assert.Equal((Id("ev-yasam"), CategorySource.User, result.RuleId), (t.CategoryId!.Value, t.CategorySource, t.CategoryRuleId)));
            Assert.Equal((Id("ev-yasam"), CategorySource.User, (Guid?)null), (rows["T"].CategoryId!.Value, rows["T"].CategorySource, rows["T"].CategoryRuleId));
            Assert.Equal((Id("eglence"), CategorySource.User), (rows["MAN"].CategoryId!.Value, rows["MAN"].CategorySource));
            Assert.All(new[] { rows["I2"], rows["R"] }, t => Assert.Equal((Id("ev-yasam"), CategorySource.Match), (t.CategoryId!.Value, t.CategorySource)));
            Assert.Equal(Id("market"), (await db.CardTransactions.SingleAsync(t => t.Id == foreignUser.Id)).CategoryId); // başka kullanıcı etkilenmez

            var corrections = await db.CategoryCorrections.Where(c => c.UserId == u.UserId).OrderBy(c => c.CreatedAt).ToListAsync();
            Assert.Equal([(false, Id("eglence")), (true, Id("ev-yasam"))], corrections.Select(c => (c.AppliedToMerchant, c.NewCategoryId)));
            Assert.Equal(Id("market"), corrections[1].OldCategoryId);
            var rule = await db.UserCategoryRules.SingleAsync(r => r.UserId == u.UserId);
            Assert.StartsWith("m:", rule.MatchKey);
            Assert.EndsWith(":B", rule.MatchKey);
            Assert.False(await db.MerchantMccDictionary.AnyAsync(d => d.MerchantKey == "MIGROS")); // kişisel kural global sözlüğe yazılmaz
        }
        Assert.Contains(u.UserId, factory.Jobs.Enrichments); // düzenli kalemler yeniden hesaplanır

        var rules = (await u.Client.GetFromJsonAsync<List<CategoryRuleDto>>("/category-rules"))!;
        Assert.Equal(("merchant", "B", "ev-yasam", 6), (rules[0].KeyType, rules[0].Direction, rules[0].Category.Slug, rules[0].Rows));
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.DeleteAsync($"/category-rules/{result.RuleId}")).StatusCode);

        var deleted = await u.Client.DeleteAsync($"/category-rules/{result.RuleId}");
        Assert.Equal(8, (await deleted.Content.ReadFromJsonAsync<CategoryRuleDeleteResult>())!.Reset);
        await CategorizeAsync(u.UserId); // kategorizasyon işi
        await using (var db = factory.CreateDbContext())
        {
            var rows = await db.CardTransactions.Where(t => t.CardId == u.Card).ToDictionaryAsync(t => t.IslemNo);
            Assert.All(past.Select(p => rows[p.IslemNo]).Concat([rows["I1"], rows["I2"], rows["R"]]), t => Assert.Equal(Id("market"), t.CategoryId));
            Assert.Equal((Id("ev-yasam"), Id("eglence")), (rows["T"].CategoryId!.Value, rows["MAN"].CategoryId!.Value)); // tek tek verilenler korunur
            Assert.False(await db.UserCategoryRules.AnyAsync(r => r.UserId == u.UserId));
        }
    }

    [Fact]
    public async Task Correcting_a_person_transfer_to_rent_turns_the_recurring_item_into_rent()
    {
        var u = await UserAsync();
        var rows = Enumerable.Range(0, 6).Select(i =>
        {
            var t = Acc(u.Account, $"K{i}", 18000, Now.AddMonths(-6 + i), "FAST GIDEN - SELIM DEMIR", counterparty: "SELIM DEMIR");
            t.IslAmc = "99";
            t.CounterpartyIbanMasked = "TR12***5678";
            return t;
        }).ToList();
        await AddAsync([.. rows]);
        await CategorizeAsync(u.UserId);
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<RecurringItemWriter>().RunAsync(u.UserId, CancellationToken.None);
        Assert.Equal(RecurringTypes.TransferOut, Assert.Single((await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring"))!).Type);

        var res = await u.Client.PutAsJsonAsync($"/transactions/account/{rows[^1].Id}/category", new { categoryId = Id("kira"), applyToMerchant = true });
        Assert.Equal(5, (await res.Content.ReadFromJsonAsync<CategoryCorrectionResult>())!.Updated);
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<RecurringItemWriter>().RunAsync(u.UserId, CancellationToken.None);

        Assert.Equal(RecurringTypes.Rent, Assert.Single((await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring"))!).Type);
        await using var db = factory.CreateDbContext();
        var correction = await db.CategoryCorrections.SingleAsync(c => c.UserId == u.UserId);
        Assert.Equal("iban:TR12***5678", correction.CounterpartyKey); // kişi adı değil maskeli IBAN
        Assert.DoesNotContain("SELIM", correction.DescriptionNormalized);
        Assert.StartsWith("iban:", (await db.UserCategoryRules.SingleAsync(r => r.UserId == u.UserId)).MatchKey);
    }

    [Fact]
    public async Task Single_transaction_is_the_list_row_and_only_for_its_owner()
    {
        var u = await UserAsync();
        var other = await UserAsync();
        var grocery = Acc(u.Account, "1", 250, Now.AddDays(-1), "POS MIGROS", Id("market"));
        (grocery.MerchantNameClean, grocery.CategoryReason) = ("MIGROS 4521", "liste: MIGROS + MCC 5411");
        var installment = Card(u.Card, "3", 1000, Now.AddDays(-3), "TEKNOSA", Id("elektronik"));
        (installment.InstallmentCount, installment.InstallmentPeriod, installment.TotalInstallmentAmount) = (6, 2, 6000);
        var refund = Card(u.Card, "8", 100, Now.AddDays(-2), "TEKNOSA", Id("elektronik"), dir: "A");
        refund.RefundOfCardTransactionId = installment.Id;
        var pending = Card(u.Card, "4", 300, Now.AddDays(-4), "ZARA", Id("giyim"), status: CardTransactionStatus.Pending);
        var settled = Card(u.Card, "5", 300, Now.AddDays(-5), "ZARA", Id("giyim"), status: CardTransactionStatus.Settled);
        var cancelled = Card(u.Card, "6", 300, Now.AddDays(-6), "ZARA", Id("giyim"), status: CardTransactionStatus.Cancelled);
        var debit09 = Card(u.DebitCard, "7", 250, Now.AddDays(-1), "MIGROS 4521", Id("market"));
        await AddAsync(grocery, installment, refund, pending, settled, cancelled, debit09);

        // Listedeki satırla birebir aynı DTO (kanıt türleri dahil).
        var list = await AllAsync(u.Client);
        foreach (var x in list)
        {
            var one = (await u.Client.GetFromJsonAsync<TransactionDto>($"/transactions/{x.Kind}/{x.Id}"))!;
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(x), System.Text.Json.JsonSerializer.Serialize(one));
        }
        var g = (await u.Client.GetFromJsonAsync<TransactionDto>($"/transactions/account/{grocery.Id}"))!;
        Assert.Equal([CategoryEvidence.MerchantList, CategoryEvidence.Mcc], g.CategoryEvidence!);
        var r = (await u.Client.GetFromJsonAsync<TransactionDto>($"/transactions/card/{refund.Id}"))!;
        Assert.Equal(("card", installment.Id), (r.RefundOf!.Kind, r.RefundOf.Id)); // iadeden asıl alışverişe
        Assert.Equal("2/6", (await u.Client.GetFromJsonAsync<TransactionDto>($"/transactions/card/{installment.Id}"))!.Installment!.Label);
        Assert.True((await u.Client.GetFromJsonAsync<TransactionDto>($"/transactions/card/{pending.Id}"))!.IsProvisional);

        // Listede görünmeyen satırlar (kesinleşmiş/iptal provizyon, banka kartı 09), yanlış tür ve başkasının satırı: 404.
        foreach (var path in new[]
                 {
                     $"/transactions/card/{settled.Id}", $"/transactions/card/{cancelled.Id}", $"/transactions/card/{debit09.Id}",
                     $"/transactions/card/{grocery.Id}", $"/transactions/account/{installment.Id}", $"/transactions/other/{grocery.Id}",
                     $"/transactions/account/{Guid.NewGuid()}",
                 })
        {
            var res = await u.Client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
            Assert.Contains("transaction_not_found", await res.Content.ReadAsStringAsync());
        }
        foreach (var x in list)
            Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"/transactions/{x.Kind}/{x.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/transactions/account/{grocery.Id}")).StatusCode);
    }

    [Fact]
    public async Task Other_users_rows_and_items_are_not_found()
    {
        var u = await UserAsync();
        var other = await UserAsync();
        var row = Acc(u.Account, "1", 10, Now, "MARKET", Id("market"));
        var item = new RecurringItem
        {
            Id = Guid.NewGuid(), UserId = u.UserId, Type = RecurringTypes.Rent, Name = "KIRA", Status = RecurringStatus.Suggested,
            Source = "pattern", PeriodDays = 30,
        };
        await AddAsync(row, item);

        Assert.Equal(HttpStatusCode.NotFound,
            (await other.Client.PutAsJsonAsync($"/transactions/account/{row.Id}/category", new { categoryId = Id("giyim") })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PutAsJsonAsync($"/recurring/{item.Id}", new { action = "confirm" })).StatusCode);
        Assert.Empty((await other.Client.GetFromJsonAsync<TransactionPageDto>("/transactions"))!.Items);
        Assert.Empty((await other.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring"))!);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await u.Client.PutAsJsonAsync($"/transactions/account/{row.Id}/category", new { categoryId = 999 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/transactions")).StatusCode);
    }

    // ---------------------------------------------------------------- düzenli kalem uçları

    private async Task RunRecurringAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RecurringItemWriter>().RunAsync(userId, CancellationToken.None);
    }

    [Fact]
    public async Task Suggested_is_forecast_rejected_is_not_resuggested_edited_amount_is_kept_and_manual_items()
    {
        var u = await UserAsync();
        Transaction Rent(string no, decimal amount, int monthsAgo)
        {
            var t = Acc(u.Account, no, amount, Now.AddMonths(-monthsAgo), "FAST - SELIM DEMIR - kira", Id("kira"), counterparty: "SELIM DEMIR");
            t.IslAmc = "01";
            return t;
        }
        CardTransaction Sub(string no, decimal amount, int monthsAgo) =>
            Card(u.Card, no, amount, Now.AddMonths(-monthsAgo), "NETFLIX.COM", Id("abonelik"));
        // 7–2 ay önce: son ödeme 2 ay önce → kalem gecikmiş (overdue) ama listede ve (gider) tahminde.
        await AddAsync([.. Enumerable.Range(0, 6).Select(i => (object)Rent($"R{i}", 30000, 7 - i)),
            .. Enumerable.Range(0, 6).Select(i => (object)Sub($"S{i}", 230, 7 - i))]);
        await RunRecurringAsync(u.UserId);

        var items = (await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring"))!;
        var rent = Assert.Single(items, i => i.Type == RecurringTypes.Rent);
        var sub = Assert.Single(items, i => i.Type == RecurringTypes.Subscription);
        Assert.All(items, i => Assert.True(i.AutoDetected && i.InForecast)); // onay beklemeden tahminde

        var edited = (await (await u.Client.PutAsJsonAsync($"/recurring/{rent.Id}", new { expectedAmount = 31000m, name = "Ev kirası" }))
            .Content.ReadFromJsonAsync<RecurringItemDto>())!;
        Assert.Equal((31000m, "Ev kirası", true, true), (edited.ExpectedAmount, edited.Name, edited.AmountUserSet, edited.NameUserSet));
        var rejected = await u.Client.PutAsJsonAsync($"/recurring/{sub.Id}", new { action = "reject" });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        // Yeni seviye: kira 2 kez 36.000, abonelik 2 kez 260 (fiyat artışı). Tespit kullanıcı tutarını ve reddi ezmez.
        await AddAsync(Rent("R6", 36000, 1), Rent("R7", 36000, 0), Sub("S6", 260, 1), Sub("S7", 260, 0));
        await RunRecurringAsync(u.UserId);

        var after = (await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring?includeRejected=true"))!;
        var rentAfter = Assert.Single(after, i => i.Id == rent.Id);
        Assert.Equal((31000m, 31000m, "Ev kirası", (decimal?)null), (rentAfter.ExpectedAmount, rentAfter.ForecastAmount, rentAfter.Name, rentAfter.PreviousAmount));
        Assert.Equal(8, rentAfter.Occurrences); // tarihler ve sayım güncellenir
        var subAfter = Assert.Single(after, i => i.Id == sub.Id);
        Assert.Equal((RecurringStatus.Rejected, false), (subAfter.Status, subAfter.InForecast));
        Assert.Equal(2, after.Count); // reddedilen yeniden önerilmedi
        Assert.DoesNotContain((await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring"))!, i => i.Id == sub.Id);
        await using (var db = factory.CreateDbContext())
            Assert.False(await db.CardTransactions.AnyAsync(t => t.RecurringItemId == sub.Id));

        var next = DateOnly.FromDateTime(Now.ToOffset(TurkeyTime.Offset).DateTime).AddDays(5);
        var created = await u.Client.PostAsJsonAsync("/recurring", new { name = "Spor salonu", type = "subscription", amount = 900m, periodDays = 30, nextExpectedDate = next });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var manual = (await created.Content.ReadFromJsonAsync<RecurringItemDto>())!;
        Assert.Equal((RecurringStatus.Manual, true, "B", false), (manual.Status, manual.InForecast, manual.Direction, manual.AutoDetected));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await u.Client.PostAsJsonAsync("/recurring", new { name = "X", type = "subscription", amount = 1m, periodDays = 11, nextExpectedDate = next })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.PutAsJsonAsync($"/recurring/{manual.Id}", new { action = "confirm" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await u.Client.DeleteAsync($"/recurring/{rent.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await u.Client.DeleteAsync($"/recurring/{manual.Id}")).StatusCode);
    }

    [Fact]
    public async Task Rejected_item_is_restored_as_suggested_and_relinked_manual_monthly_keeps_its_day()
    {
        var u = await UserAsync();
        CardTransaction Sub(string no, int monthsAgo) => Card(u.Card, no, 230, Now.AddMonths(-monthsAgo), "NETFLIX.COM", Id("abonelik"));
        await AddAsync([.. Enumerable.Range(0, 6).Select(i => (object)Sub($"S{i}", 5 - i))]);
        await RunRecurringAsync(u.UserId);
        var sub = Assert.Single((await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring"))!);

        // Reddedilmemiş kalem geri alınmaz.
        Assert.Equal(HttpStatusCode.Conflict, (await u.Client.PutAsJsonAsync($"/recurring/{sub.Id}", new { action = "restore" })).StatusCode);
        await u.Client.PutAsJsonAsync($"/recurring/{sub.Id}", new { action = "reject" });
        var restored = (await (await u.Client.PutAsJsonAsync($"/recurring/{sub.Id}", new { action = "restore" }))
            .Content.ReadFromJsonAsync<RecurringItemDto>())!;
        Assert.Equal((RecurringStatus.Suggested, true, true), (restored.Status, restored.AutoDetected, restored.InForecast));

        // Kategorizasyon işi (burada doğrudan yazıcı) hareketleri yeniden bağlar; yeni kalem açılmaz.
        await RunRecurringAsync(u.UserId);
        var items = (await u.Client.GetFromJsonAsync<List<RecurringItemDto>>("/recurring?includeRejected=true"))!;
        Assert.Equal(sub.Id, Assert.Single(items).Id);
        await using (var db = factory.CreateDbContext())
            Assert.Equal(6, await db.CardTransactions.CountAsync(t => t.RecurringItemId == sub.Id));

        // Elle eklenen 3 aylık kalemin ay günü saklanır (takvim ayıyla ilerler).
        var next = new DateOnly(2027, 1, 31);
        var created = (await (await u.Client.PostAsJsonAsync("/recurring", new { name = "Sigorta", type = "other", amount = 1200m, periodDays = 90, nextExpectedDate = next }))
            .Content.ReadFromJsonAsync<RecurringItemDto>())!;
        Assert.Equal((90, (int?)31), (created.PeriodDays, created.DayOfMonth));
    }

    [Fact]
    public async Task Categories_are_two_levels_in_sort_order()
    {
        var u = await UserAsync();
        var tree = (await u.Client.GetFromJsonAsync<List<CategoryNodeDto>>("/categories"))!;
        Assert.Equal(CategoryCatalog.All.Count(c => c.ParentId is null), tree.Count);
        Assert.Equal(["elektrik", "dogalgaz", "su", "telefon-internet"], tree.Single(c => c.Slug == "fatura").Children.Select(c => c.Slug));
        var slugs = tree.Select(c => c.Slug).ToList();
        Assert.Equal(slugs.IndexOf("banka-masrafi") + 1, slugs.IndexOf("kredi-odemesi"));
    }
}
