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
    public async Task Returns_every_active_credit_card_with_statement_fields_only_when_there_is_one()
    {
        var (client, consentId) = await ConnectedUserAsync();
        // Ekstresi olmayan kredi kartı da döner (ekstre alanları boş); banka kartı D1 kredi kartı değil.
        await using (var db = factory.CreateDbContext())
        {
            var consent = await db.Consents.SingleAsync(c => c.Id == consentId);
            db.Add(new Card
            {
                Id = Guid.NewGuid(), UserId = consent.UserId, ConsentId = consentId, HhsKod = consent.HhsKod, KartRef = "K9", KartTipi = "K",
                UrunAdi = "Yeni Kart", CreditLimit = 10000m, AvailableLimit = 10000m,
            });
            await db.SaveChangesAsync();
        }

        var cycles = (await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!;

        Assert.Equal(2, cycles.Count);
        var c = cycles[0];
        Assert.Equal(("Gold Kart", "3307", true, false), (c.CardName, c.SonNo, c.HasStatement, c.IsVirtual));
        Assert.Equal((Today.AddDays(-5), Today.AddDays(5), Today.AddDays(5), 5), (c.StatementDate, c.DueDate, c.UpcomingDueDate, c.DaysUntilDue));
        Assert.Equal((Today.AddDays(-5).AddMonths(1), Today.AddDays(-5).AddMonths(1).AddDays(10)), (c.NextStatementDate, c.NextDueDate));
        Assert.Equal((27182.54m, 5436.51m, "statement"), (c.PeriodDebt, c.MinPayment, c.MinPaymentSource));
        // Güncel 08 kullanılabilir limiti (ekstredeki 60.000 − 28.754,11 ile bu örnekte aynı).
        Assert.Equal((31245.89m, "bank"), (c.AvailableLimit, c.LimitSource));
        Assert.False(c.Overdue);

        // Kalan 21.746,03 → 1. kademe (%3,25), bir dönem
        var i = c.InterestIfMinPaid!;
        var days = Today.AddDays(-5).AddMonths(1).DayNumber - Today.AddDays(-5).DayNumber;
        var interest = Math.Round(21746.03m * 0.0325m * days / 30, 2, MidpointRounding.AwayFromZero);
        Assert.Equal((21746.03m, 0.0325m, days, interest), (i.CarriedAmount, i.MonthlyRate, i.Days, i.Interest));
        Assert.Equal(i.Interest + i.Taxes, i.Total);
        Assert.False(c.ParametersApproximate);

        var n = cycles[1];
        Assert.Equal(("Yeni Kart", false), (n.CardName, n.HasStatement));
        Assert.Null(n.StatementDate);
        Assert.Null(n.PeriodDebt);
        Assert.Null(n.MinPayment);
        Assert.Null(n.InterestIfMinPaid);
        Assert.Null(n.UpcomingDueDate);
        Assert.Equal((0m, false, 10000m, 10000m, "bank"), (n.RemainingDebt, n.Overdue, n.CreditLimit, n.AvailableLimit, n.LimitSource));
        Assert.Contains("henüz kesilmiş ekstresi yok", n.Explanation);
    }

    [Fact]
    public async Task Cycles_recommendation_and_payment_plan_read_the_same_limit_debt_and_interest()
    {
        // 08 kalan değerleri yok: kalan borç ekstreden sonraki ödemelerle hesaplanır; üç uç aynı sayıyı verir.
        var (client, _) = await ConnectedUserAsync(d => d with { KalanEkstreBorcu = null, KalanAsgariOdemeTutari = null, KullanilabilirLimit = null });

        var c = Assert.Single((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);
        var r = await (await client.PostAsJsonAsync("/cards/recommend", new { amount = 100 })).Content.ReadFromJsonAsync<FinCopilot.Application.Cards.CardRecommendationDto>();
        var plan = await client.GetFromJsonAsync<FinCopilot.Application.Cards.PaymentPlanDto>($"/cards/{c.CardId}/payment-plan");

        Assert.Equal("calculated", c.LimitSource);
        Assert.Equal((c.AvailableLimit, c.LimitSource), (r!.Recommended!.AvailableLimit, r.Recommended.LimitSource));
        Assert.Equal((c.RemainingDebt, c.RemainingMinPayment, c.Overdue), (plan!.RemainingDebt, plan.RemainingMinPayment, plan.Overdue));
        Assert.Equal(c.InterestIfMinPaid, plan.InterestIfMinPaid);
        Assert.Equal((c.NextStatementDate, c.OpenPeriodKnown), (plan.NextStatementDate, plan.OpenPeriodKnown));
        Assert.True(c.OpenPeriodKnown >= 0);
    }

    [Theory]
    [InlineData(500, true)] // kalan asgari ödenmemiş → gecikmede
    [InlineData(0, false)]  // asgari ödenmiş, borç kalmış → gecikme değil, kalan borca faiz işler
    public async Task Overdue_only_while_remaining_minimum_is_unpaid(int remainingMin, bool overdue)
    {
        var (client, _) = await ConnectedUserAsync(d => d with
        {
            HesapKesimTarihi = Today.AddDays(-12), SonOdemeTarihi = Today.AddDays(-2),
            SonrakiHesapKesimTarihi = Today.AddDays(18), SonrakiSonOdemeTarihi = Today.AddDays(28),
            KalanEkstreBorcu = 20000m, KalanAsgariOdemeTutari = remainingMin,
        });

        var c = Assert.Single((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);

        Assert.Equal((overdue, 20000m, Today.AddDays(-2)), (c.Overdue, c.RemainingDebt, c.DueDate));
        Assert.Equal((Today.AddDays(28), 28), (c.UpcomingDueDate, c.DaysUntilDue));
    }

    [Fact]
    public async Task Virtual_card_is_listed_and_marked_but_not_recommended()
    {
        var (client, consentId) = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            var card = await db.Cards.SingleAsync(c => c.ConsentId == consentId && c.KartTipi == "K");
            card.AltKartTipi = "S";
            await db.SaveChangesAsync();
        }

        var c = Assert.Single((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);
        var r = await (await client.PostAsJsonAsync("/cards/recommend", new { amount = 100 })).Content.ReadFromJsonAsync<FinCopilot.Application.Cards.CardRecommendationDto>();

        Assert.True(c.IsVirtual);
        Assert.Null(r!.Recommended);
        Assert.Empty(r.Excluded);
    }

    [Fact]
    public async Task Overview_card_debt_is_the_cards_screen_total_without_virtual_cards_and_future_installments()
    {
        var (client, consentId) = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            // Asıl kartın limitini ve borcunu paylaşan sanal kart: aynı ekstre ve taksit planı (S39).
            var card = await db.Cards.AsNoTracking().SingleAsync(c => c.ConsentId == consentId && c.KartTipi == "K");
            var statement = await db.CardStatements.AsNoTracking().Where(s => s.CardId == card.Id).OrderByDescending(s => s.StatementDate).FirstAsync();
            var virtualId = Guid.NewGuid();
            card.Id = virtualId;
            (card.KartRef, card.AltKartTipi, card.SonNo) = ("S1", "S", "9999");
            db.Cards.Add(card);
            statement.Id = Guid.NewGuid();
            statement.CardId = virtualId;
            db.CardStatements.Add(statement);
            var realId = (await db.Cards.SingleAsync(c => c.ConsentId == consentId && c.KartRef != "S1" && c.KartTipi == "K")).Id;
            await db.CardInstallmentSchedules.Where(x => x.CardId == realId).ExecuteDeleteAsync();
            foreach (var id in new[] { virtualId, realId })
            {
                db.CardInstallmentSchedules.Add(new CardInstallmentSchedule { CardId = id, DonemDegeri = 1, Amount = 300m, Currency = "TRY" });
                db.CardInstallmentSchedules.Add(new CardInstallmentSchedule { CardId = id, DonemDegeri = 2, Amount = 200m, Currency = "TRY" });
            }
            await db.SaveChangesAsync();
        }

        var cycles = (await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!;
        var o = (await client.GetFromJsonAsync<OverviewDto>("/overview"))!;

        Assert.Equal(2, cycles.Count);
        var real = Assert.Single(cycles, c => !c.IsVirtual);
        Assert.True(real.RemainingDebt + real.OpenPeriodKnown > 0);
        // Kartlar ekranı: kart başına "Kalan borç" + "Yeni dönem harcaması (bekleyenler dahil)"; sanal kart toplama girmez.
        Assert.Equal(cycles.Where(c => !c.IsVirtual).Sum(c => c.RemainingDebt + c.OpenPeriodKnown), o.CardDebt);
        Assert.Equal(500m, o.CardFutureInstallments);
        Assert.DoesNotContain(o.UpcomingPayments, u => u.SonNo == "9999");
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
        Assert.Equal(20000m, c.InterestIfMinPaid!.CarriedAmount);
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

        Assert.Equal(0.03m, c.InterestIfMinPaid!.MonthlyRate);
    }

    [Fact]
    public async Task Empty_without_cards_and_requires_login()
    {
        var client = await factory.RegisteredClientAsync();

        Assert.Empty((await client.GetFromJsonAsync<List<CardCycleDto>>("/cards/cycles"))!);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/cards/cycles")).StatusCode);
    }
}
