using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Rules;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// İP5-3 uçları. Örnek veri (SyncTests.SampleData): Gold Kart (limit 60.000, 08 kalan limit 31.245,89, dönem içi −1.017,93,
/// borç 27.182,54, asgari 5.436,51), kesim 5 gün önce, son ödeme 5 gün sonra; A1 vadesiz 1.000,50 TL, A2 KMH'de (−250).
/// </summary>
[Collection(ApiCollection.Name)]
public class CardAdviceTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TurkeyTime.Offset).DateTime);

    private async Task<(HttpClient Client, Guid UserId, Guid CardId)> ConnectedUserAsync(Func<HhsCardDetail, HhsCardDetail>? detail = null)
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        var data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        data.CardDetails["K1"] = data.CardDetails["K1"] with { HesapKesimTarihi = Today.AddDays(-5), SonOdemeTarihi = Today.AddDays(5) };
        if (detail is not null) data.CardDetails["K1"] = detail(data.CardDetails["K1"]);
        factory.Hhs.Consents[rizaNo].Data = data;
        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);

        await using var db = factory.CreateDbContext();
        var userId = (await db.Consents.SingleAsync(c => c.Id == created.ConsentId)).UserId;
        var cardId = await db.Cards.Where(c => c.UserId == userId && c.KartRef == "K1").Select(c => c.Id).SingleAsync();
        return (client, userId, cardId);
    }

    private static async Task<CardRecommendationDto> RecommendAsync(HttpClient client, decimal amount, int? installments = null)
    {
        var r = await client.PostAsJsonAsync("/cards/recommend", new { amount, installments });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<CardRecommendationDto>())!;
    }

    [Fact]
    public async Task Bank_available_limit_already_holds_pending_provision_and_fallback_subtracts_it_once()
    {
        var (client, _, cardId) = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            db.Add(new CardTransaction
            {
                Id = Guid.NewGuid(), CardId = cardId, IslemNo = "P-1", OccurredAt = DateTimeOffset.UtcNow.AddHours(-3), Amount = 5_000m,
                Currency = "TRY", Direction = "B", DescriptionRaw = "OTEL", IsProvisional = true, Status = CardTransactionStatus.Pending,
            });
            await db.SaveChangesAsync();
        }

        var bank = (await RecommendAsync(client, 1_000m)).Recommended!;
        Assert.Equal((cardId, 31_245.89m, "bank", 30_245.89m), (bank.CardId, bank.AvailableLimit, bank.LimitSource, bank.LimitAfter));
        // Son ödeme bu dönemin: kesim 5 gün önce geçti → sonraki kesim (hesaplanan, 08'deki eski tarih tutarsız) + 10 gün
        Assert.Equal(Today.AddDays(-5).AddMonths(1).AddDays(10), bank.DueDate);

        await using (var db = factory.CreateDbContext())
            await db.Cards.Where(c => c.Id == cardId).ExecuteUpdateAsync(u => u.SetProperty(c => c.AvailableLimit, (decimal?)null));
        var calc = (await RecommendAsync(client, 1_000m)).Recommended!;
        // 60.000 − (27.182,54 kalan ekstre + 1.017,93 dönem içi + 5.000 bekleyen provizyon) = 26.799,53
        Assert.Equal((26_799.53m, "calculated"), (calc.AvailableLimit, calc.LimitSource));
        Assert.Contains("hesaplandı", calc.Reason);
    }

    [Fact]
    public async Task Overdue_card_and_insufficient_limit_are_excluded_and_installments_use_the_total()
    {
        var (client, _, _) = await ConnectedUserAsync(d => d with { HesapKesimTarihi = Today.AddDays(-15), SonOdemeTarihi = Today.AddDays(-1) });

        var overdue = await RecommendAsync(client, 1_000m);
        Assert.Null(overdue.Recommended);
        Assert.Contains("gecikmede", Assert.Single(overdue.Excluded).Reason);

        var (client2, _, _) = await ConnectedUserAsync();
        var tooBig = await RecommendAsync(client2, 6 * 6_000m, installments: 6); // 36.000 > 31.245,89
        Assert.Null(tooBig.Recommended);
        Assert.Contains("yetmiyor", Assert.Single(tooBig.Excluded).Reason);
        var ok = await RecommendAsync(client2, 6 * 5_000m, installments: 6);
        Assert.Contains(ok.Recommended!.Notes, n => n.Contains("6 taksit"));
    }

    [Fact]
    public async Task Payment_plan_skips_kmh_account_and_uses_expected_salary()
    {
        var (client, userId, cardId) = await ConnectedUserAsync();

        var shortfall = (await client.GetFromJsonAsync<PaymentPlanDto>($"/cards/{cardId}/payment-plan"))!;
        // A1 1.000,50 − tampon 1.000 = 0,50; A2 KMH'de (aday değil) → asgari 5.436,51'in 5.436,01'i eksik
        Assert.Equal((PaymentPlanStatus.Shortfall, 0.50m, 5_436.01m), (shortfall.Status, shortfall.PayAmount, shortfall.Shortfall));
        Assert.Equal("Vadesiz TL", Assert.Single(shortfall.Steps).AccountName);
        Assert.NotNull(shortfall.LateInterest);
        Assert.NotNull(shortfall.InterestIfMinPaid);

        await using (var db = factory.CreateDbContext())
        {
            var item = new RecurringItem
            {
                Id = Guid.NewGuid(), UserId = userId, Type = RecurringTypes.Salary, Name = "Maaş", Direction = "A", ExpectedAmount = 35_000m,
                ForecastAmount = 35_000m, PeriodDays = 30, NextExpectedDate = Today.AddDays(2), Status = RecurringStatus.Suggested,
                Activity = RecurringActivity.Active, Source = "detected", CounterpartyKey = "test:maas",
            };
            db.Add(item);
            await db.SaveChangesAsync();
            await db.Transactions.Where(t => t.IslNo == "T-SALARY" && db.Accounts.Any(a => a.Id == t.AccountId && a.UserId == userId))
                .ExecuteUpdateAsync(u => u.SetProperty(t => t.RecurringItemId, item.Id));
        }

        var salary = (await client.GetFromJsonAsync<PaymentPlanDto>($"/cards/{cardId}/payment-plan"))!;
        Assert.Equal((PaymentPlanStatus.FullAfterIncome, "info", Today.AddDays(2)), (salary.Status, salary.Severity, salary.PayFrom));
        Assert.Equal(27_182.54m, Assert.Single(salary.Steps).Amount);
        Assert.Contains("Maaş", salary.Explanation);
    }

    [Fact]
    public async Task Other_users_card_is_404_and_bad_input_is_400()
    {
        var (_, _, cardId) = await ConnectedUserAsync();
        var other = await factory.RegisteredClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/cards/{cardId}/payment-plan")).StatusCode);
        Assert.Null((await RecommendAsync(other, 100m)).Recommended);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/cards/recommend", new { amount = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await other.PostAsJsonAsync("/cards/recommend", new { amount = 10, date = Today.AddDays(-1) })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/cards/{cardId}/payment-plan")).StatusCode);
    }
}
