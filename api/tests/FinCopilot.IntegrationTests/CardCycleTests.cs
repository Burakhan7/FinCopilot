using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class CardCycleTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TurkeyTime.Offset).DateTime);

    /// <summary>Örnek veri (SyncTests.SampleData): Gold Kart, kesim 5 gün önce, son ödeme 5 gün sonra.</summary>
    private async Task<(HttpClient Client, Guid ConsentId)> ConnectedUserAsync(Func<HhsCardDetail, HhsCardDetail>? detail = null)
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
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);
        return (client, created.ConsentId);
    }

    [Fact]
    public async Task Returns_cycle_of_each_credit_card_with_a_statement()
    {
        var (client, consentId) = await ConnectedUserAsync();
        // Ekstresi olmayan kredi kartı atlanır (banka kartı D1 zaten kredi kartı değil).
        await using (var db = factory.CreateDbContext())
        {
            var consent = await db.Consents.SingleAsync(c => c.Id == consentId);
            db.Add(new Card { Id = Guid.NewGuid(), UserId = consent.UserId, ConsentId = consentId, HhsKod = consent.HhsKod, KartRef = "K9", KartTipi = "K" });
            await db.SaveChangesAsync();
        }

        var cycles = (await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!;

        var c = Assert.Single(cycles);
        Assert.Equal(("Gold Kart", "3307"), (c.CardName, c.SonNo));
        Assert.Equal((Today.AddDays(-5), Today.AddDays(5), Today.AddDays(5), 5), (c.StatementDate, c.DueDate, c.UpcomingDueDate, c.DaysUntilDue));
        Assert.Equal((Today.AddDays(-5).AddMonths(1), Today.AddDays(-5).AddMonths(1).AddDays(10)), (c.NextStatementDate, c.NextDueDate));
        Assert.Equal((27182.54m, 5436.51m, "statement"), (c.PeriodDebt, c.MinPayment, c.MinPaymentSource));
        Assert.Equal(60000m - 28754.11m, c.AvailableLimit);

        // Kalan 21.746,03 → 1. kademe (%3,25), bir dönem
        var i = c.InterestIfMinPaid;
        var days = Today.AddDays(-5).AddMonths(1).DayNumber - Today.AddDays(-5).DayNumber;
        var interest = Math.Round(21746.03m * 0.0325m * days / 30, 2, MidpointRounding.AwayFromZero);
        Assert.Equal((21746.03m, 0.0325m, days, interest), (i.CarriedAmount, i.MonthlyRate, i.Days, i.Interest));
        Assert.Equal(i.Interest + i.Taxes, i.Total);
        Assert.False(c.ParametersApproximate);
    }

    [Fact]
    public async Task Prefers_bank_dates_and_partial_payment_from_card_detail()
    {
        var (client, _) = await ConnectedUserAsync(d => d with
        {
            SonrakiHesapKesimTarihi = Today.AddDays(24), SonrakiSonOdemeTarihi = Today.AddDays(34),
            KalanEkstreBorcu = 20000m, KalanAsgariOdemeTutari = 0m,
        });

        var c = Assert.Single((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);

        Assert.Equal((Today.AddDays(24), Today.AddDays(34), "bank"), (c.NextStatementDate, c.NextDueDate, c.NextDatesSource));
        Assert.Equal((20000m, 0m, "bank"), (c.RemainingDebt, c.RemainingMinPayment, c.RemainingMinPaymentSource));
        Assert.Equal(20000m, c.InterestIfMinPaid.CarriedAmount);
        Assert.Equal(29, c.InterestIfMinPaid.Days);
        Assert.DoesNotContain("hesaplandı", c.Explanation);
    }

    [Fact]
    public async Task User_card_rate_overrides_regulatory_maximum()
    {
        var (client, consentId) = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            var userId = (await db.Consents.SingleAsync(c => c.Id == consentId)).UserId;
            // Kayıtta oluşan ayar satırı güncellenir.
            var settings = await db.UserSettings.SingleAsync(x => x.UserId == userId);
            settings.CardInterestRate = 0.03m;
            await db.SaveChangesAsync();
        }

        var c = Assert.Single((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);

        Assert.Equal(0.03m, c.InterestIfMinPaid.MonthlyRate);
    }

    [Fact]
    public async Task Empty_without_cards_and_requires_login()
    {
        var client = await factory.RegisteredClientAsync();

        Assert.Empty((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/cards/cycles")).StatusCode);
    }
}
