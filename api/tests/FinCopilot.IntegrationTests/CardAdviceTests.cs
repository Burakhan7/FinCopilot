using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinCopilot.Application.Alerts;
using FinCopilot.Application.Forecast;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;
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

    private async Task<(HttpClient Client, Guid UserId, Guid CardId)> ConnectedUserAsync(Func<HhsCardDetail, HhsCardDetail>? detail = null,
        Action<FakeHhsClient.BankData>? edit = null)
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        var data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        data.CardDetails["K1"] = data.CardDetails["K1"] with { HesapKesimTarihi = Today.AddDays(-5), SonOdemeTarihi = Today.AddDays(5) };
        if (detail is not null) data.CardDetails["K1"] = detail(data.CardDetails["K1"]);
        edit?.Invoke(data);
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
        // 60.000 − (27.182,54 kalan ekstre + 1.017,93 dönem içi + 5.000 bekleyen provizyon + 6.000 ileriki taksit) = 20.799,53
        // (08 kalanToplamTaksitTutari 6.000; bu dönemde taksit satırı yok)
        Assert.Equal((20_799.53m, "calculated"), (calc.AvailableLimit, calc.LimitSource));
        Assert.Contains("hesaplandı", calc.Reason);
    }

    private async Task<decimal> FallbackLimitAsync(HttpClient client, Guid cardId)
    {
        await using (var db = factory.CreateDbContext())
            await db.Cards.Where(c => c.Id == cardId).ExecuteUpdateAsync(u => u.SetProperty(c => c.AvailableLimit, (decimal?)null));
        var r = (await RecommendAsync(client, 100m)).Recommended!;
        Assert.Equal("calculated", r.LimitSource);
        return r.AvailableLimit;
    }

    [Fact]
    public async Task Installment_purchase_is_held_once_in_fallback_limit()
    {
        // 6 × 1.000 taksitli alışveriş, 2. dönem: bu dönemin 1.000'i dönem içinde, ileriki 4.000 ayrıca → toplam 5.000
        var (client, _, cardId) = await ConnectedUserAsync(
            d => d with { DonemIciHareketToplami = -1_000m, KalanToplamTaksitTutari = 5_000m, DonemTaksitleri = [new(1, 1_000m), new(2, 1_000m), new(3, 1_000m), new(4, 1_000m)] },
            data => data.CardTransactions["K1"] =
            [
                new HhsCardTransaction("C-T2", DateTimeOffset.UtcNow.AddDays(-1), 1_000m, "TRY", "B", "TEKNOSA", "5732", 0,
                    ToplamTaksitTutari: 6_000m, ToplamTaksitSayisi: 6, TaksitDonemi: 2),
            ]);

        // 60.000 − 27.182,54 − 1.000 − 4.000 = 27.817,46
        Assert.Equal(27_817.46m, await FallbackLimitAsync(client, cardId));
    }

    [Fact]
    public async Task Fully_refunded_installment_purchase_holds_no_future_limit()
    {
        // Tam iade: banka kalan taksitleri iptal eder (08 kalanToplamTaksitTutari 0, plan boş); iade dönem içini sıfırlar
        var (client, _, cardId) = await ConnectedUserAsync(
            d => d with { DonemIciHareketToplami = 0m, KalanToplamTaksitTutari = 0m, DonemTaksitleri = [] },
            data => data.CardTransactions["K1"] =
            [
                new HhsCardTransaction("C-T2", DateTimeOffset.UtcNow.AddDays(-3), 1_000m, "TRY", "B", "TEKNOSA", "5732", 0,
                    ToplamTaksitTutari: 6_000m, ToplamTaksitSayisi: 6, TaksitDonemi: 2),
                new HhsCardTransaction("C-IADE-T", DateTimeOffset.UtcNow.AddDays(-1), 1_000m, "TRY", "A", "TEKNOSA", "5732", 0),
            ]);

        // 60.000 − 27.182,54 kalan ekstre; bu dönemin taksiti 08 toplamından düşülmez (toplam 0, eksiye inmez)
        Assert.Equal(32_817.46m, await FallbackLimitAsync(client, cardId));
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

    /// <summary>Kartı <paramref name="payerRef"/> hesabının son ödediğini kaydeder (eşleşmiş KK ödemesi, önceki dönemde).</summary>
    private async Task<Guid> SetPayerAsync(Guid userId, Guid cardId, string payerRef)
    {
        await using var db = factory.CreateDbContext();
        var account = await db.Accounts.SingleAsync(a => a.UserId == userId && a.HspRef == payerRef);
        var at = DateTimeOffset.UtcNow.AddDays(-40);
        var tx = new Transaction
        {
            Id = Guid.NewGuid(), AccountId = account.Id, IslNo = "KK-" + Guid.NewGuid().ToString("N")[..8], Amount = 5_000m, Currency = "TRY",
            Direction = "B", IslTur = "KK_ODEMESI", DescriptionRaw = "KREDI KARTI ODEMESI", OccurredAt = at,
            CategoryId = CategoryCatalog.IdOf("kredi-karti-odemesi"),
        };
        db.Add(tx);
        db.Add(new CardTransaction
        {
            Id = Guid.NewGuid(), CardId = cardId, IslemNo = "P-" + Guid.NewGuid().ToString("N")[..8], Amount = 5_000m, Currency = "TRY",
            Direction = "A", DescriptionRaw = "ODEME", OccurredAt = at, MatchedTransactionId = tx.Id,
        });
        await db.SaveChangesAsync();
        return account.Id;
    }

    /// <summary>
    /// D20 (1e): uyarı, /forecast (30, 60, 90) ve ödeme planı aynı aktarım tutarını verir. Kartı ödeyen A3 2.000 TL, son ödemede 27.182,54:
    /// bilinen olaylarla −25.182,54, güvenlik payıyla 26.182,54 A1'den (aynı banka) A3'e; kart A3'ten ödenir.
    /// </summary>
    [Fact]
    public async Task Alert_forecast_and_payment_plan_give_the_same_transfer_amount()
    {
        var (client, userId, cardId) = await ConnectedUserAsync(edit: d =>
        {
            d.Accounts.Add(new HhsAccount("A3", "TR120006100519786457841399", "AYSE YILMAZ", "KADIKOY", "Esnek", "TRY", "B", "VADESIZ",
                "Esnek Hesap", "AKTIF", DateTimeOffset.UtcNow.AddYears(-2)));
            d.Balances.Clear();
            d.Balances.AddRange([
                new HhsBalance("A1", 60_000m, 0m, "TRY", DateTimeOffset.UtcNow.AddMinutes(-5), null, null),
                new HhsBalance("A2", 3_000m, 0m, "TRY", DateTimeOffset.UtcNow.AddMinutes(-5), 250m, "0"),
                new HhsBalance("A3", 2_000m, 0m, "TRY", DateTimeOffset.UtcNow.AddMinutes(-5), null, null),
            ]);
            d.Transactions["A3"] = [];
        });
        var a3 = await SetPayerAsync(userId, cardId, "A3");
        const decimal expected = 26_182.54m;
        var due = Today.AddDays(5);

        var plan = (await client.GetFromJsonAsync<PaymentPlanDto>($"/cards/{cardId}/payment-plan"))!;
        Assert.Equal(PaymentPlanStatus.Full, plan.Status);
        Assert.Equal([expected, 27_182.54m], plan.Steps.Select(x => x.Amount));
        Assert.Equal((false, a3), (plan.Steps[0].AccountId == a3, plan.Steps[^1].AccountId));
        Assert.Contains("kart borcunu öde", plan.Steps[^1].Text);

        foreach (var days in new[] { 30, 60, 90 })
        {
            var f = (await client.GetFromJsonAsync<ForecastDto>($"/forecast?days={days}"))!;
            var t = f.Transfers.First(x => x.AccountId == a3);
            Assert.Equal((due, expected, 0m), (t.Before, t.Amount, t.Shortfall));
        }

        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AlertEvaluator>().RunAsync(userId, default);
        await using var db = factory.CreateDbContext();
        var alert = await db.Alerts.SingleAsync(a => a.UserId == userId && a.GroupKey == $"{AlertType.NegativeForecast}:{a3}" && a.ResolvedAt == null);
        using var payload = JsonDocument.Parse(alert.Payload!);
        Assert.Equal(a3, payload.RootElement.GetProperty("accountId").GetGuid());
        var transfer = Assert.Single(payload.RootElement.GetProperty("transfers").EnumerateArray());
        Assert.Equal(expected, transfer.GetProperty("amount").GetDecimal());
    }

    /// <summary>D20 (1d): kartın bankasındaki ödeyen hesap şu an KMH'de → aktarılan para önce KMH'yi kapatır; doğrudan ödeme önerisi kalır.</summary>
    [Fact]
    public async Task Payer_in_kmh_keeps_the_direct_payment_plan()
    {
        var (client, userId, cardId) = await ConnectedUserAsync(edit: d =>
            d.Balances[0] = d.Balances[0] with { BkyTtr = 60_000m });
        await SetPayerAsync(userId, cardId, "A2");

        var plan = (await client.GetFromJsonAsync<PaymentPlanDto>($"/cards/{cardId}/payment-plan"))!;
        Assert.Equal(PaymentPlanStatus.Full, plan.Status);
        var step = Assert.Single(plan.Steps);
        Assert.Equal(("Vadesiz TL", 27_182.54m), (step.AccountName, step.Amount));
        Assert.DoesNotContain("kart borcunu öde", step.Text);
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
