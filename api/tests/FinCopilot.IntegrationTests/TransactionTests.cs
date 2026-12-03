using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Transactions;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class TransactionTests(ApiFactory factory)
{
    private static async Task<List<TransactionDto>> AllPagesAsync(HttpClient client, string query, int limit)
    {
        var all = new List<TransactionDto>();
        string? cursor = null;
        do
        {
            var url = $"/transactions?limit={limit}{query}{(cursor is null ? "" : $"&cursor={cursor}")}";
            var page = await client.GetFromJsonAsync<TransactionPageDto>(url);
            all.AddRange(page!.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);
        return all;
    }

    [Fact]
    public async Task Lists_account_and_credit_card_transactions_newest_first_without_debit_card()
    {
        var u = await factory.ConnectedWithDataAsync(SyncTests.SampleData(DateTimeOffset.UtcNow));

        var all = await AllPagesAsync(u.Client, "", 100);

        // 133 hesap + 3 kredi kartı; banka kartı (D1) hareketi hesap hareketinde zaten var.
        Assert.Equal(136, all.Count);
        Assert.Equal(all.Count, all.Select(t => t.Id).Distinct().Count());
        Assert.Equal(all.OrderByDescending(t => t.OccurredAt).Select(t => t.OccurredAt), all.Select(t => t.OccurredAt));
        Assert.DoesNotContain(all, t => t.Description == "BIM");

        var salary = all.Single(t => t.Description == "EFT - MAAS ODEMESI");
        Assert.Equal(("account", "in", 35000m, "Anadolu Bank"), (salary.Source, salary.Direction, salary.Amount, salary.BankName));
        Assert.Equal("Vadesiz TL", salary.SourceName);

        var taksit = all.Single(t => t.Description == "VATAN BILGISAYAR");
        Assert.Equal(("card", "out", 6), (taksit.Source, taksit.Direction, taksit.InstallmentCount));
        Assert.Equal("Gold Kart •••• 3307", taksit.SourceName);
        Assert.Equal("in", all.Single(t => t.Description == "IADE - ZARA").Direction);
        Assert.All(all, t => Assert.True(t.Amount > 0));
    }

    [Fact]
    public async Task Cursor_pages_are_stable_even_when_many_transactions_share_a_timestamp()
    {
        var now = DateTimeOffset.UtcNow;
        var data = SyncTests.SampleData(now);
        var same = now.AddDays(-3).AddTicks(-now.Ticks % TimeSpan.TicksPerSecond);
        data.Transactions["A2"].AddRange(Enumerable.Range(1, 7).Select(i =>
            new HhsTransaction($"T-TIE-{i}", $"R{i}", 5m * i, "TRY", same, "D", "B", "UYE_ISYERI_ISLEMLERI", null, $"AYNI AN {i}", null, null, null)));
        var u = await factory.ConnectedWithDataAsync(data);

        var paged = await AllPagesAsync(u.Client, "", 3);
        var single = await AllPagesAsync(u.Client, "", 100);

        Assert.Equal(single.Select(t => t.Id), paged.Select(t => t.Id));
        Assert.Equal(7, paged.Count(t => t.Description.StartsWith("AYNI AN")));
    }

    [Fact]
    public async Task Filters_by_source_date_text_and_category()
    {
        var now = DateTimeOffset.UtcNow;
        var u = await factory.ConnectedWithDataAsync(SyncTests.SampleData(now));
        var all = await AllPagesAsync(u.Client, "", 100);
        var card = all.First(t => t.Source == "card");

        var cardOnly = await AllPagesAsync(u.Client, $"&source=card&sourceId={card.SourceId}", 100);
        Assert.Equal(3, cardOnly.Count);

        var search = await AllPagesAsync(u.Client, "&q=maas", 100);
        Assert.Equal("EFT - MAAS ODEMESI", Assert.Single(search).Description);

        var day = DateOnly.FromDateTime(now.AddDays(-10).ToOffset(TimeSpan.FromHours(3)).DateTime);
        var dated = await AllPagesAsync(u.Client, $"&from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}", 100);
        Assert.Contains(dated, t => t.Amount == 99.90m);
        Assert.All(dated, t => Assert.Equal(day, DateOnly.FromDateTime(t.OccurredAt.ToOffset(TimeSpan.FromHours(3)).DateTime)));

        (await u.Client.PutAsJsonAsync($"/transactions/{card.Id}/category", new { categoryId = 2, applyToMerchant = false })).EnsureSuccessStatusCode();
        var byCategory = await AllPagesAsync(u.Client, "&categoryId=2", 100);
        Assert.Equal(card.Id, Assert.Single(byCategory).Id);
    }

    [Fact]
    public async Task Category_correction_is_marked_as_user_and_can_apply_to_the_same_merchant()
    {
        var u = await factory.ConnectedWithDataAsync(SyncTests.SampleData(DateTimeOffset.UtcNow));
        Guid first, second;
        await using (var db = factory.CreateDbContext())
        {
            var merchant = new Merchant { Id = Guid.NewGuid(), CanonicalName = $"TEST-{Guid.NewGuid():N}", DisplayName = "Test Market" };
            db.Merchants.Add(merchant);
            var txs = await db.Transactions
                .Where(t => db.Accounts.Any(a => a.Id == t.AccountId && a.ConsentId == u.ConsentId) && t.IslNo.StartsWith("T-BULK-"))
                .OrderBy(t => t.IslNo).Take(2).ToListAsync();
            txs.ForEach(t => t.MerchantId = merchant.Id);
            await db.SaveChangesAsync();
            (first, second) = (txs[0].Id, txs[1].Id);
        }

        var res = await u.Client.PutAsJsonAsync($"/transactions/{first}/category", new { categoryId = 1, applyToMerchant = true });
        res.EnsureSuccessStatusCode();
        var dto = await res.Content.ReadFromJsonAsync<TransactionDto>();

        Assert.Equal(("market", "user", "Test Market"), (dto!.Category!.Slug, dto.CategorySource, dto.MerchantName));
        await using var check = factory.CreateDbContext();
        var other = await check.Transactions.SingleAsync(t => t.Id == second);
        Assert.Equal((1, "user"), (other.CategoryId, other.CategorySource));
    }

    [Fact]
    public async Task Another_users_transactions_are_neither_listed_nor_editable()
    {
        var owner = await factory.ConnectedWithDataAsync(SyncTests.SampleData(DateTimeOffset.UtcNow));
        var foreignId = (await owner.Client.GetFromJsonAsync<TransactionPageDto>("/transactions?limit=1"))!.Items[0].Id;
        var stranger = await factory.RegisteredClientAsync();

        var page = await stranger.GetFromJsonAsync<TransactionPageDto>("/transactions");
        Assert.Empty(page!.Items);
        Assert.Null(page.NextCursor);

        var res = await stranger.PutAsJsonAsync($"/transactions/{foreignId}/category", new { categoryId = 1, applyToMerchant = false });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("transaction_not_found", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Bad_inputs_are_rejected()
    {
        var client = await factory.RegisteredClientAsync();

        var cursor = await client.GetAsync("/transactions?cursor=bozuk!");
        Assert.Equal(HttpStatusCode.BadRequest, cursor.StatusCode);
        Assert.Equal("invalid_cursor", (await cursor.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/transactions?limit=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/transactions?source=bilinmeyen")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/transactions?from=2026-12-10&to=2026-12-01")).StatusCode);

        var category = await client.PutAsJsonAsync($"/transactions/{Guid.NewGuid()}/category", new { categoryId = 999, applyToMerchant = false });
        Assert.Equal("category_not_found", (await category.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Categories_are_listed_in_seed_order()
    {
        var client = await factory.RegisteredClientAsync();

        var list = await client.GetFromJsonAsync<List<CategoryDto>>("/categories");

        Assert.Equal(14, list!.Count);
        Assert.Equal(("market", "Market", false), (list[0].Slug, list[0].Name, list[0].IsIncome));
        Assert.True(list.Single(c => c.Slug == "maas").IsIncome);
    }
}
