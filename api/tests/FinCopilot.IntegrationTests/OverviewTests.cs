using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OverviewTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TurkeyTime.Offset).DateTime);

    /// <summary>Örnek veri (SyncTests.SampleData) + USD hesabı + son ödemesi 5 gün sonra olan ekstre.</summary>
    private async Task<HttpClient> ConnectedUserAsync()
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();

        var now = DateTimeOffset.UtcNow;
        var data = SyncTests.SampleData(now);
        data.Accounts.Add(new HhsAccount("A3", "TR120006400000112345678901", "AYSE", "KADIKOY", "Döviz Hesabı", "USD", "B", "VADESIZ", "Döviz", "AKTIF", null));
        data.Balances.Add(new HhsBalance("A3", 1850m, 0m, "USD", now.AddMinutes(-5), null, null));
        data.CardDetails["K1"] = data.CardDetails["K1"] with { HesapKesimTarihi = Today.AddDays(-5), SonOdemeTarihi = Today.AddDays(5) };
        factory.Hhs.Consents[rizaNo].Data = data;

        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);
        return client;
    }

    [Fact]
    public async Task Overview_summarises_cash_per_currency_debt_payments_and_recent_activity()
    {
        var client = await ConnectedUserAsync();

        var o = (await client.GetFromJsonAsync<OverviewDto>("/overview"))!;

        Assert.Equal(1, o.ConnectedBanks);
        // TL: 1000,50 + (-250 KMH'de) ; USD ayrı (kur dönüşümü yok)
        Assert.Equal([new CashTotalDto("TRY", 750.50m), new CashTotalDto("USD", 1850m)], o.Cash);
        Assert.Equal(250m, o.KmhUsed);
        // Kalan ekstre borcu + yeni dönem harcaması (bekleyenler dahil), gelecek taksitler hariç (S39; eskiden kullanılan limit 28.754,11).
        Assert.Equal(28200.47m, o.CardDebt);
        Assert.True(o.CardFutureInstallments > 0);

        var payment = Assert.Single(o.UpcomingPayments);
        Assert.Equal((Today.AddDays(5), 27182.54m, 5436.51m, "Gold Kart"), (payment.DueDate, payment.PeriodDebt, payment.MinPayment, payment.CardName));

        // Hesap ve kart hareketleri birlikte, en yeni önce: maaş (2 saat önce), iade (5 gün), A2 (10 gün), döviz (20 gün)...
        Assert.Equal(10, o.RecentTransactions.Count);
        Assert.Equal(("EFT - MAAS ODEMESI", 35000m, "A", "account"),
            (o.RecentTransactions[0].Description, o.RecentTransactions[0].Amount, o.RecentTransactions[0].Direction, o.RecentTransactions[0].Source));
        Assert.Equal(("ZARA", "A", "card"), (o.RecentTransactions[1].Description, o.RecentTransactions[1].Direction, o.RecentTransactions[1].Source));
        Assert.Equal(o.RecentTransactions.OrderByDescending(t => t.OccurredAt), o.RecentTransactions);
    }

    [Fact]
    public async Task Overview_is_empty_without_banks_and_requires_login()
    {
        var client = await factory.RegisteredClientAsync();

        var o = (await client.GetFromJsonAsync<OverviewDto>("/overview"))!;

        Assert.Equal((0, 0m, 0m), (o.ConnectedBanks, o.KmhUsed, o.CardDebt));
        Assert.Empty(o.Cash);
        Assert.Empty(o.UpcomingPayments);
        Assert.Empty(o.RecentTransactions);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/overview")).StatusCode);
    }
}
