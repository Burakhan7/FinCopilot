using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Alerts;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Forecast;
using FinCopilot.Application.Obligations;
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
/// İP5-6 uçları. Örnek veri (SyncTests.SampleData): A1 vadesiz (testte ayarlanır), A2 KMH'de (−250); Gold Kart kesim 5 gün önce,
/// kalan ekstre 27.182,54 son ödeme 5 gün sonra (ödeyen hesap bilinmiyor). Taksitli alışveriş ve 08 planı testte elle kurulur.
/// </summary>
[Collection(ApiCollection.Name)]
public class ObligationsTests(ApiFactory factory)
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
        await db.Installments.Where(i => i.CardId == card).ExecuteDeleteAsync();
        await db.CardInstallmentSchedules.Where(x => x.CardId == card).ExecuteDeleteAsync();
        return new User(client, userId, accounts["A1"], accounts["A2"], card);
    }

    private async Task SnapshotAsync(Guid account, decimal balance)
    {
        await using var db = factory.CreateDbContext();
        db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = account, BkyTtr = balance, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow, Source = "sync" });
        await db.SaveChangesAsync();
    }

    /// <summary>6 × 1.000 TL taksitli alışveriş; ilk taksit açık dönemde görüldü (2 gün önce) → 2. taksit 1. dönemde.</summary>
    private async Task<Guid> PurchaseAsync(Guid card)
    {
        await using var db = factory.CreateDbContext();
        var p = new CardTransaction
        {
            Id = Guid.NewGuid(), CardId = card, IslemNo = "P-" + Guid.NewGuid().ToString("N")[..8], Amount = 1_000m, Currency = "TRY", Direction = "B",
            OccurredAt = DateTimeOffset.UtcNow.AddDays(-2), DescriptionRaw = "TEKNOSA", InstallmentCount = 6, InstallmentPeriod = 1, TotalInstallmentAmount = 6_000m,
        };
        db.Add(p);
        for (var n = 1; n <= 6; n++)
            db.Add(new Installment
            {
                Id = Guid.NewGuid(), CardTransactionId = p.Id, CardId = card, InstallmentNo = n, TotalInstallments = 6, Amount = 1_000m,
                DueMonth = new DateOnly(Today.Year, Today.Month, 1).AddMonths(n),
            });
        await db.SaveChangesAsync();
        return p.Id;
    }

    private async Task BankPlanAsync(Guid card, params decimal[] amounts)
    {
        await using var db = factory.CreateDbContext();
        await db.CardInstallmentSchedules.Where(x => x.CardId == card).ExecuteDeleteAsync();
        for (var k = 0; k < amounts.Length; k++)
            db.Add(new CardInstallmentSchedule { Id = Guid.NewGuid(), CardId = card, DonemDegeri = k + 1, Amount = amounts[k], Currency = "TRY", FetchedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> AddItemAsync(Guid userId, string type, string direction, decimal amount, DateOnly next, Guid? account = null,
        string activity = RecurringActivity.Active, string status = RecurringStatus.Confirmed, string name = "Kalem", decimal? forecast = null, bool variable = false)
    {
        await using var db = factory.CreateDbContext();
        var item = new RecurringItem
        {
            Id = Guid.NewGuid(), UserId = userId, Type = type, Name = name, Direction = direction, ExpectedAmount = amount, ForecastAmount = forecast ?? amount,
            AmountVariable = variable, PeriodDays = 30, NextExpectedDate = next, Status = status, Activity = activity, Source = "detected", Occurrences = 3,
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

    private static List<InstallmentPeriodDto> Periods(InstallmentScheduleDto s, Guid card) =>
        s.Months.SelectMany(m => m.Cards).Where(x => x.CardId == card).OrderBy(x => x.Period).ToList();

    // ------------------------------------------------------------ taksit takvimi

    [Fact]
    public async Task Schedule_matching_the_bank_has_no_difference_rows_and_partial_refund_keeps_the_bank_plan()
    {
        var u = await ConnectedUserAsync();
        var purchase = await PurchaseAsync(u.CardId);
        await BankPlanAsync(u.CardId, 1_000m, 1_000m, 1_000m, 1_000m, 1_000m);
        await using (var db = factory.CreateDbContext())
        {
            // Kısmi iade: taksitler iptal edilmez, 08 planı geçerli.
            db.Add(new CardTransaction
            {
                Id = Guid.NewGuid(), CardId = u.CardId, IslemNo = "IADE-1", Amount = 300m, Currency = "TRY", Direction = "A",
                OccurredAt = DateTimeOffset.UtcNow.AddDays(-1), DescriptionRaw = "TEKNOSA", RefundOfCardTransactionId = purchase,
            });
            await db.SaveChangesAsync();
        }

        var s = await GetAsync<InstallmentScheduleDto>(u.Client, "/installments/schedule?months=12");
        var p = Periods(s, u.CardId);
        Assert.Equal([0, 1, 2, 3, 4, 5], p.Select(x => x.Period));
        Assert.Equal(["calculated", "bank", "bank", "bank", "bank", "bank"], p.Select(x => x.Source));
        Assert.All(p, x => Assert.Equal((1_000m, (decimal?)null), (x.Total, x.Unexplained)));
        Assert.Equal((0, 6_000m), (s.UnexplainedCount, s.Total));
        Assert.Empty(s.Notes);

        var line = Assert.Single(p[1].Lines);
        Assert.Equal(("TEKNOSA", 2, 6, 4, 4_000m, p[5].DueDate), (line.Merchant, line.No, line.Count, line.Remaining, line.RemainingAmount, line.LastDueDate));
        // Ay = dönemin son ödeme ayı.
        Assert.All(s.Months, m => Assert.All(m.Cards, x => Assert.Equal((m.Year, m.Month), (x.DueDate.Year, x.DueDate.Month))));
        Assert.Equal(p[1].StatementDate, GetInstallmentScheduleHandler.PeriodStatement(p[0].StatementDate, 1));
    }

    [Fact]
    public async Task Schedule_without_bank_plan_is_calculated_and_matches_the_forecast()
    {
        var u = await ConnectedUserAsync();
        await PurchaseAsync(u.CardId);

        var s = await GetAsync<InstallmentScheduleDto>(u.Client, "/installments/schedule");
        var p = Periods(s, u.CardId);
        Assert.Equal(6, p.Count);
        Assert.All(p, x => Assert.Equal(("calculated", 1_000m), (x.Source, x.Total)));

        // Nakit akışı tahmini de 08 yokken türetilen taksitleri kullanır: 1. dönemin kart olayı taksidi içerir.
        var f = await GetAsync<ForecastDto>(u.Client, "/forecast?days=90");
        var e = Assert.Single(f.Events, x => x.Kind == "card" && x.Date == p[1].DueDate);
        Assert.True(-e.Amount - e.Estimated >= 1_000m, $"{e.Amount} {e.Estimated} {e.Label}");
    }

    [Fact]
    public async Task Bank_plan_differing_by_more_than_1_tl_is_unexplained_and_cancelled_installments_are_not_listed()
    {
        var u = await ConnectedUserAsync();
        var purchase = await PurchaseAsync(u.CardId);
        await BankPlanAsync(u.CardId, 1_500m, 1_000m, 1_000.50m, 1_000m, 1_000m);

        var s = await GetAsync<InstallmentScheduleDto>(u.Client, "/installments/schedule");
        var p = Periods(s, u.CardId);
        Assert.Equal((1_500m, 1_000m, 500m), (p[1].Total, p[1].DerivedTotal, p[1].Unexplained));
        Assert.Contains("görünmeyen taksit", p[1].UnexplainedNote);
        Assert.Null(p[3].Unexplained); // 0,50 TL tolerans içinde
        Assert.Equal(1, s.UnexplainedCount);
        Assert.Single(s.Notes);

        // Taksitliye tam iade sonrası 5. ve 6. taksit iptal; banka 4. dönemi düşürmemiş → "iade edilmiş olabilir".
        await using (var db = factory.CreateDbContext())
            await db.Installments.Where(i => i.CardTransactionId == purchase && i.InstallmentNo >= 5)
                .ExecuteUpdateAsync(x => x.SetProperty(i => i.IsCancelled, true));
        await BankPlanAsync(u.CardId, 1_000m, 1_000m, 1_000m, 1_000m);
        p = Periods(await GetAsync<InstallmentScheduleDto>(u.Client, "/installments/schedule"), u.CardId);
        Assert.Equal([0, 1, 2, 3, 4], p.Select(x => x.Period));
        Assert.Empty(p[4].Lines);
        Assert.Equal((1_000m, 0m, 1_000m), (p[4].Total, p[4].DerivedTotal, p[4].Unexplained));
        Assert.Contains("iade edilmiş olabilir", p[4].UnexplainedNote);
        Assert.Equal((3, 1, 1_000m), (p[2].Lines[0].No, p[2].Lines[0].Remaining, p[2].Lines[0].RemainingAmount)); // iptaller kalana girmez
    }

    // ------------------------------------------------------------ yükümlülükler

    [Fact]
    public async Task Obligations_with_estimates_equal_the_forecast_expense_events_and_respect_item_states()
    {
        var u = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
        {
            // Son 3 ayda kart harcaması → açık dönem ve sonraki dönemler için tahmin.
            foreach (var d in new[] { -8, -38, -68 })
                db.Add(new CardTransaction
                {
                    Id = Guid.NewGuid(), CardId = u.CardId, IslemNo = $"S{d}", Amount = 900m, Currency = "TRY", Direction = "B",
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(d), DescriptionRaw = "MIGROS", Mcc = "5411",
                });
            await db.SaveChangesAsync();
        }
        await AddItemAsync(u.UserId, RecurringTypes.Rent, "B", 3_000m, Today.AddDays(3), u.A1, name: "Kira");
        var variable = await AddItemAsync(u.UserId, RecurringTypes.Bill, "B", 100m, Today.AddDays(8), u.A1, name: "Fatura", forecast: 130m, variable: true);
        var overdue = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 50m, Today.AddDays(-3), u.A1, RecurringActivity.Overdue, name: "Dijital");
        var inactive = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 999m, Today.AddDays(2), u.A1, RecurringActivity.Inactive, name: "Eski");
        var suggested = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 200m, Today.AddDays(4), u.A1, status: RecurringStatus.Suggested, name: "Öneri");
        var rejected = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 777m, Today.AddDays(6), u.A1, status: RecurringStatus.Rejected, name: "Red");
        await AddItemAsync(u.UserId, RecurringTypes.Salary, "A", 30_000m, Today.AddDays(10), u.A1, name: "Maaş");

        var o = await GetAsync<ObligationsDto>(u.Client, "/obligations?days=60&includeEstimates=true");
        var f = await GetAsync<ForecastDto>(u.Client, "/forecast?days=60");
        Assert.Equal(-f.Events.Where(e => e.Kind is "expense" or "card").Sum(e => e.Amount), o.TotalKnown + o.TotalEstimated);
        Assert.Equal(f.Events.Count(e => e.Kind is "expense" or "card"), o.Items.Count);
        Assert.True(o.TotalEstimated > 0); // açık dönem (~28 gün sonra kesim + 10 gün) ufukta
        Assert.DoesNotContain(o.Items, i => i.Kind == "income");

        Assert.Equal(130m, o.Items.First(i => i.RecurringItemId == variable).Known);
        Assert.Equal(Today, Assert.Single(o.Items, i => i.RecurringItemId == overdue && i.Date <= Today.AddDays(1)).Date);
        Assert.DoesNotContain(o.Items, i => i.RecurringItemId == inactive || i.RecurringItemId == rejected);
        Assert.Contains(o.Items, i => i.RecurringItemId == suggested);
        Assert.Equal(o.Items.OrderBy(i => i.Date).Select(i => i.Date), o.Items.Select(i => i.Date));

        var card = Assert.Single(o.Items, i => i.CardId == u.CardId && i.Date == Today.AddDays(5));
        Assert.Equal((27_182.54m, CoverageStatus.UnknownAccount, (Guid?)null), (card.Known, card.Coverage, card.AccountId));
        Assert.Equal((Today.AddDays(5), o.Items.Where(i => i.Date == Today.AddDays(5)).Sum(i => i.Known + i.Estimated)), (o.PeakDay, o.PeakAmount));
        Assert.Equal(CoverageStatus.Covered, o.Items.First(i => i.Label == "Kira").Coverage);

        // Varsayılan: tahmin yok, bilinen aynı.
        var plain = await GetAsync<ObligationsDto>(u.Client, "/obligations?days=60");
        Assert.Equal((o.TotalKnown, 0m), (plain.TotalKnown, plain.TotalEstimated));
    }

    [Fact]
    public async Task Coverage_agrees_with_alerts_for_kmh_and_payment_failure()
    {
        var u = await ConnectedUserAsync(a1Balance: 2_000m);
        await SnapshotAsync(u.A2, 500m);
        await AddItemAsync(u.UserId, RecurringTypes.Rent, "B", 3_000m, Today.AddDays(3), u.A2, name: "Kira");
        await AddItemAsync(u.UserId, RecurringTypes.Bill, "B", 5_000m, Today.AddDays(4), u.A1, name: "Okul");

        var o = await GetAsync<ObligationsDto>(u.Client, "/obligations?days=30");
        var rent = o.Items.First(i => i.Label == "Kira");
        Assert.Equal((CoverageStatus.Kmh, 2_500m, u.A2), (rent.Coverage, rent.ShortAmount, rent.AccountId));
        Assert.True(rent.KmhInterest > 0);
        Assert.Equal(CashflowProjector.KmhLimitText(rent.KmhInterest!.Value), rent.Note);
        var school = o.Items.First(i => i.Label == "Okul");
        Assert.Equal((CoverageStatus.Short, 3_000m, (decimal?)null), (school.Coverage, school.ShortAmount, school.KmhInterest));

        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AlertEvaluator>().RunAsync(u.UserId, default);
        await using var db = factory.CreateDbContext();
        var alerts = await db.Alerts.Where(a => a.UserId == u.UserId && a.Type == AlertType.NegativeForecast && a.ResolvedAt == null).ToListAsync();
        Assert.Equal("kmh_risk", alerts.Single(a => a.GroupKey == $"negative_forecast:{u.A2}").Subtype);
        var fail = alerts.Single(a => a.GroupKey == $"negative_forecast:{u.A1}");
        Assert.Equal(("payment_failure", AlertSeverity.Critical), (fail.Subtype, fail.Severity));
    }

    [Fact]
    public async Task Coverage_after_income_notes_income_arriving_less_than_two_days_before()
    {
        var u = await ConnectedUserAsync(a1Balance: 1_000m);
        await AddItemAsync(u.UserId, RecurringTypes.Salary, "A", 10_000m, Today.AddDays(3), u.A1, name: "Maaş");
        await AddItemAsync(u.UserId, RecurringTypes.Rent, "B", 3_000m, Today.AddDays(4), u.A1, name: "Kira");
        await AddItemAsync(u.UserId, RecurringTypes.Bill, "B", 1_000m, Today.AddDays(10), u.A1, name: "Fatura");

        var o = await GetAsync<ObligationsDto>(u.Client, "/obligations?days=30");
        var rent = o.Items.First(i => i.Label == "Kira");
        Assert.Equal((CoverageStatus.CoveredAfterIncome, 8_000m), (rent.Coverage, rent.Balance));
        Assert.Contains("2 günden az", rent.Note);
        var bill = o.Items.First(i => i.Label == "Fatura");
        Assert.Equal((CoverageStatus.CoveredAfterIncome, (string?)null), (bill.Coverage, bill.Note));
    }

    [Fact]
    public async Task Zero_and_one_day_horizons_include_only_today_and_tomorrow()
    {
        // Maaşa 1–2 gün kala günlük limitin ödemeleri: days = maaştan önceki son gün − bugün.
        var u = await ConnectedUserAsync();
        var overdue = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 50m, Today.AddDays(-3), u.A1, RecurringActivity.Overdue, name: "Dijital");
        var rent = await AddItemAsync(u.UserId, RecurringTypes.Rent, "B", 3_000m, Today.AddDays(1), u.A1, name: "Kira");
        await AddItemAsync(u.UserId, RecurringTypes.Bill, "B", 400m, Today.AddDays(2), u.A1, name: "Fatura");

        var zero = await GetAsync<ObligationsDto>(u.Client, "/obligations?days=0");
        Assert.Equal((Today, Today), (zero.From, zero.To));
        Assert.Equal(overdue, Assert.Single(zero.Items).RecurringItemId);
        Assert.Equal(50m, zero.TotalKnown);

        var one = await GetAsync<ObligationsDto>(u.Client, "/obligations?days=1");
        Assert.Equal(Today.AddDays(1), one.To);
        Assert.Equal(new Guid?[] { overdue, rent }, one.Items.Select(i => i.RecurringItemId));
        Assert.Equal(one.Items.Sum(i => i.Known), one.TotalKnown);
        Assert.Equal(3_050m, one.TotalKnown);
    }

    [Fact]
    public async Task Bad_horizon_is_400_and_anonymous_is_401()
    {
        var u = await ConnectedUserAsync();
        foreach (var url in new[] { "/obligations?days=-1", "/obligations?days=91", "/installments/schedule?months=0", "/installments/schedule?months=25" })
            Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/obligations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/installments/schedule")).StatusCode);
    }
}
