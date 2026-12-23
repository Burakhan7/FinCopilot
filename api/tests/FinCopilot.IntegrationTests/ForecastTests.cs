using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Forecast;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// İP5-5 uçları. Örnek veri (SyncTests.SampleData): A1 vadesiz (testte güncel 40.000 TL), A2 KMH'de (−250); Gold Kart kesim
/// 5 gün önce, kalan ekstre 27.182,54 son ödeme 5 gün sonra (ödeyen hesap bilinmiyor → dağıtılmamış), 08 dönem içi 1.017,93.
/// Düzenli kalemler testte elle eklenir.
/// </summary>
[Collection(ApiCollection.Name)]
public class ForecastTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TurkeyTime.Offset).DateTime);

    private sealed record User(HttpClient Client, Guid UserId, Guid A1, Guid A2, Guid CardId);

    private async Task<User> ConnectedUserAsync(decimal a1Balance = 40_000m)
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        var data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        data.CardDetails["K1"] = data.CardDetails["K1"] with { HesapKesimTarihi = Today.AddDays(-5), SonOdemeTarihi = Today.AddDays(5) };
        factory.Hhs.Consents[rizaNo].Data = data;
        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);

        await using var db = factory.CreateDbContext();
        var userId = (await db.Consents.SingleAsync(c => c.Id == created.ConsentId)).UserId;
        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.HspRef, a => a.Id);
        db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = accounts["A1"], BkyTtr = a1Balance, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow, Source = "sync" });
        await db.SaveChangesAsync();
        await db.RecurringItems.Where(r => r.UserId == userId).ExecuteDeleteAsync();
        var card = await db.Cards.Where(c => c.UserId == userId && c.KartRef == "K1").Select(c => c.Id).SingleAsync();
        return new User(client, userId, accounts["A1"], accounts["A2"], card);
    }

    /// <summary>Düzenli kalem; <paramref name="account"/> verilirse o hesapta bağlı bir hareketle (kalemin hesabı).</summary>
    private async Task<Guid> AddItemAsync(Guid userId, string type, string direction, decimal amount, DateOnly next, Guid? account = null,
        string activity = RecurringActivity.Active, string name = "Kalem")
    {
        await using var db = factory.CreateDbContext();
        var item = new RecurringItem
        {
            Id = Guid.NewGuid(), UserId = userId, Type = type, Name = name, Direction = direction, ExpectedAmount = amount, ForecastAmount = amount,
            PeriodDays = 30, NextExpectedDate = next, Status = RecurringStatus.Confirmed, Activity = activity, Source = "detected", Occurrences = 3,
            CounterpartyKey = "test:" + Guid.NewGuid().ToString("N")[..8],
        };
        db.Add(item);
        if (account is { } a)
            db.Add(new Transaction
            {
                Id = Guid.NewGuid(), AccountId = a, IslNo = "R-" + Guid.NewGuid().ToString("N")[..8], Amount = amount, Currency = "TRY",
                Direction = direction, OccurredAt = DateTimeOffset.UtcNow.AddDays(-30), DescriptionRaw = name, RecurringItemId = item.Id,
            });
        await db.SaveChangesAsync();
        return item.Id;
    }

    private static async Task<T> GetAsync<T>(HttpClient c, string url)
    {
        var r = await c.GetAsync(url);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<SimulationDto> SimulateAsync(HttpClient c, object body)
    {
        var r = await c.PostAsJsonAsync("/simulate/expense", body);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<SimulationDto>())!;
    }

    [Fact]
    public async Task Forecast_reconciles_accounts_and_unattributed_and_places_the_card_statement()
    {
        var u = await ConnectedUserAsync();
        var f = await GetAsync<ForecastDto>(u.Client, "/forecast?days=30");

        Assert.Equal((Today, Today.AddDays(30), 31, 39_750m), (f.From, f.To, f.Days.Count, f.StartBalance));
        Assert.All(f.Days, d => Assert.Equal(d.Total, d.Accounts.Sum(a => a.Balance) + d.Unattributed));
        // Kesinleşmiş ekstre son ödeme gününde, ödeyen hesap bilinmiyor → dağıtılmamış.
        var closed = Assert.Single(f.Events, e => e.Kind == "card" && e.Date == Today.AddDays(5));
        Assert.Equal((-27_182.54m, (Guid?)null), (closed.Amount, closed.AccountId));
        Assert.Contains("kesinleşmiş ekstrenin kalan borcu", closed.Label);
        Assert.Equal(-27_182.54m, f.Days.Single(d => d.Date == Today.AddDays(5)).Unattributed);
        // A2 KMH'de: bugünden eksi, faiz tahmini.
        var risk = Assert.Single(f.Risks, r => r.AccountId == u.A2);
        Assert.Equal(("kmh_risk", Today), (risk.Kind, risk.FirstNegative));
        Assert.True(risk.KmhInterest > 0);
    }

    [Fact]
    public async Task Account_counts_as_kmh_from_type_balance_fields_or_history()
    {
        var u = await ConnectedUserAsync();
        async Task<bool> Kmh(Guid id) => (await GetAsync<ForecastDto>(u.Client, "/forecast?days=30")).Accounts.Single(a => a.AccountId == id).HasKmh;
        Assert.True(await Kmh(u.A2));  // hspTip=KREDILI_MEVDUAT_HESABI + krdHsp
        Assert.False(await Kmh(u.A1)); // vadesiz, krdHsp yok, hiç eksiye düşmemiş

        // Geçmişte bankanın KMH faiz satırı → KMH'li
        await using (var db = factory.CreateDbContext())
        {
            db.Add(new Transaction
            {
                Id = Guid.NewGuid(), AccountId = u.A1, IslNo = "F-1", Amount = 12m, Currency = "TRY", Direction = "B",
                OccurredAt = DateTimeOffset.UtcNow.AddMonths(-3), DescriptionRaw = "KMH FAIZ TAHAKKUKU", IslTur = "UCRET_KOMISYON_FAIZ",
            });
            await db.SaveChangesAsync();
        }
        Assert.True(await Kmh(u.A1));

        // Geçmişte eksi bakiye görüntüsü → KMH'li
        var v = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = v.A1, BkyTtr = -40m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow.AddMonths(-2), Source = "sync" });
            await db.SaveChangesAsync();
        }
        Assert.True((await GetAsync<ForecastDto>(v.Client, "/forecast?days=30")).Accounts.Single(a => a.AccountId == v.A1).HasKmh);
    }

    [Fact]
    public async Task Rent_account_going_negative_while_total_is_positive_gets_a_preventive_transfer()
    {
        var u = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = u.A2, BkyTtr = 500m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow, Source = "sync" });
            await db.SaveChangesAsync();
        }
        await AddItemAsync(u.UserId, RecurringTypes.Rent, "B", 3_000m, Today.AddDays(3), u.A2, name: "Kira");

        var f = await GetAsync<ForecastDto>(u.Client, "/forecast?days=30");
        var risk = Assert.Single(f.Risks, r => r.AccountId == u.A2);
        Assert.Equal(Today.AddDays(3), risk.FirstNegative);
        Assert.Contains("Kira", risk.Text);
        Assert.True(f.Days.Single(d => d.Date == risk.FirstNegative).Total > 0);

        var t = Assert.Single(f.Transfers);
        Assert.Equal((u.A2, Today.AddDays(3), -risk.Lowest, 0m), (t.AccountId, t.Before, t.Needed, t.Shortfall));
        var step = Assert.Single(t.Steps);
        Assert.Equal((u.A1, t.Amount, false), (step.AccountId, step.Amount, step.Transfer));
        Assert.Contains($"{Today.AddDays(3):dd.MM.yyyy}'den önce", step.Text);
    }

    [Fact]
    public async Task Safe_to_spend_reserves_obligations_before_payday_and_overview_shows_it()
    {
        var u = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
            await db.UserSettings.Where(x => x.UserId == u.UserId).ExecuteUpdateAsync(x => x.SetProperty(v => v.PaydayDay, Today.AddDays(10).Day));

        var s = await GetAsync<SafeToSpendDto>(u.Client, "/safe-to-spend");
        // (39.750 − 27.182,54 kart son ödemesi (maaştan önce) − 1.000 tampon) / 10 gün; açık dönem maaştan sonra, ayrılmaz.
        Assert.Equal((Today.AddDays(10), "setting", 10, 39_750m, 27_182.54m, 1_156.74m), (s.Until, s.PaydaySource, s.Days, s.CashStartOfDay, s.Reserved, s.DailyLimit));
        Assert.Contains("ayarınızdan", s.Explanation);

        var o = await GetAsync<OverviewDto>(u.Client, "/overview");
        Assert.Equal((1_156.74m, Today.AddDays(10)), (o.DailyLimit!.DailyLimit, o.DailyLimit.Until));
    }

    [Fact]
    public async Task Payday_comes_from_allowance_when_salary_is_overdue_and_from_month_end_without_income()
    {
        var u = await ConnectedUserAsync();
        var none = await GetAsync<SafeToSpendDto>(u.Client, "/safe-to-spend");
        Assert.Equal(("month_end", new DateOnly(Today.Year, Today.Month, 1).AddMonths(1)), (none.PaydaySource, none.Until));
        Assert.Contains("Düzenli gelir bulunamadı", none.Explanation);

        await AddItemAsync(u.UserId, RecurringTypes.Salary, "A", 30_000m, Today.AddDays(-3), u.A1, RecurringActivity.Overdue, "Maaş");
        await AddItemAsync(u.UserId, RecurringTypes.TransferIn, "A", 4_000m, Today.AddDays(4), u.A1, name: "Harçlık");
        var allowance = await GetAsync<SafeToSpendDto>(u.Client, "/safe-to-spend");
        Assert.Equal(("transfer_in", Today.AddDays(4), 4), (allowance.PaydaySource, allowance.Until, allowance.Days));
        Assert.Contains("Harçlık kaleminden", allowance.Explanation);
    }

    [Fact]
    public async Task One_off_card_expense_leaves_cash_on_the_due_date_and_one_installment_equals_it()
    {
        var u = await ConnectedUserAsync();
        var one = await SimulateAsync(u.Client, new { amount = 5_000m, type = "one_off", cardId = u.CardId });
        var due = one.Card!.DueDate;
        Assert.True(due > Today);
        var pay = Assert.Single(one.Payments);
        Assert.Equal((due, -5_000m), (pay.Date, pay.Amount));
        Assert.Equal(3, one.Months.Count);

        var inst = await SimulateAsync(u.Client, new { amount = 5_000m, type = "installment", installments = 1, cardId = u.CardId });
        Assert.Equal((pay.Date, pay.Amount), (Assert.Single(inst.Payments).Date, inst.Payments[0].Amount));
        Assert.Equal(one.After!.Lowest, inst.After!.Lowest);
        Assert.Equal(one.After.DailyLimit, inst.After.DailyLimit);

        // Kaydetmez: aynı istek aynı sonuç.
        var again = await SimulateAsync(u.Client, new { amount = 5_000m, type = "one_off", cardId = u.CardId });
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(one), System.Text.Json.JsonSerializer.Serialize(again));
    }

    [Fact]
    public async Task Twelve_installments_give_a_twelve_month_summary_with_risky_months()
    {
        var u = await ConnectedUserAsync(a1Balance: 5_000m);
        var s = await SimulateAsync(u.Client, new { amount = 24_000m, type = "installment", installments = 12 });

        Assert.Equal("ok", s.Status);
        Assert.Equal(u.CardId, s.Card!.CardId); // önerilen kart
        Assert.False(string.IsNullOrEmpty(s.CardReason));
        Assert.Equal(12, s.Payments.Count);
        Assert.Equal(-24_000m, s.Payments.Sum(p => p.Amount));
        Assert.Equal(12, s.Months.Count);
        Assert.Equal(["estimate", "estimate", "estimate"], s.Months.Take(3).Select(m => m.Reliability));
        Assert.All(s.Months.Skip(3), m => Assert.Equal("rough", m.Reliability));
        Assert.NotEmpty(s.RiskyMonths);
        Assert.Contains("vade farkı", string.Join(" ", s.Notes));
    }

    [Fact]
    public async Task Insufficient_card_limit_is_a_result_and_bad_input_is_400()
    {
        var u = await ConnectedUserAsync();
        var s = await SimulateAsync(u.Client, new { amount = 100_000m, type = "installment", installments = 6 });
        Assert.Equal(("card_limit_insufficient", (SimulationScenarioDto?)null), (s.Status, s.After));
        Assert.Contains("limit", s.Explanation);

        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync("/forecast?days=45")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.PostAsJsonAsync("/simulate/expense", new { amount = 100m, type = "weekly" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.PostAsJsonAsync("/simulate/expense", new { amount = 100m, type = "installment" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await u.Client.PostAsJsonAsync("/simulate/expense", new { amount = 100m, type = "one_off", cardId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/forecast")).StatusCode);
    }
}
