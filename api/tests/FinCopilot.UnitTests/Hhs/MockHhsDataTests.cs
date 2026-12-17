using System.Net;
using System.Text;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Consents;
using FinCopilot.Infrastructure.Hhs;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FinCopilot.UnitTests.Hhs;

/// <summary>Veri uçlarının sözleşmesi: gerçek Mock HHS yanıtları (Fixtures/) doğru çözülüyor mu, istek doğru kuruluyor mu.</summary>
public class MockHhsDataTests
{
    private static readonly HhsAccess UserAccess = new("9002", "erisim-belirteci", PsuInitiated: true);
    private static readonly HhsAccess SystemAccess = UserAccess with { PsuInitiated = false };
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    private sealed class StubHandler(HttpStatusCode status, string body, Dictionary<string, string>? headers = null) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            var res = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            foreach (var (k, v) in headers ?? [])
                res.Headers.Add(k, v);
            return Task.FromResult(res);
        }
    }

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Hhs", "Fixtures", name + ".json"));

    private static (MockHhsClient, StubHandler) Client(string fixture, HttpStatusCode status = HttpStatusCode.OK, Dictionary<string, string>? headers = null)
    {
        var handler = new StubHandler(status, Fixture(fixture), headers);
        var options = Options.Create(new HhsOptions
        {
            YosKod = "8001",
            Banks = [new HhsBankOptions { HhsKod = "9002", Name = "Ege Bank", ApiBaseUrl = "http://hhs.test" }],
        });
        return (new MockHhsClient(new HttpClient(handler), options), handler);
    }

    private static void AssertDataHeaders(HttpRequestMessage req, string psu)
    {
        Assert.Equal("erisim-belirteci", req.Headers.GetValues("X-Access-Token").Single());
        Assert.Equal(psu, req.Headers.GetValues("PSU-Initiated").Single());
        Assert.Equal("9002", req.Headers.GetValues("X-ASPSP-Code").Single());
        Assert.Equal("8001", req.Headers.GetValues("X-TPP-Code").Single());
    }

    [Fact]
    public async Task Accounts()
    {
        var (sut, handler) = Client("hesaplar");

        var a = Assert.Single(await sut.GetAccountsAsync(UserAccess, default));

        Assert.Equal("http://hhs.test/hesaplar", handler.Request!.RequestUri!.ToString());
        AssertDataHeaders(handler.Request, "E");
        Assert.Equal("A9002-ZD-01", a.HspRef);
        Assert.Equal("TR250900205202796328220556", a.HspNo);
        Assert.Equal("ZEYNEP DEMIR", a.HspShb);
        Assert.Equal("ALSANCAK/IZMIR", a.SubeAdi);
        Assert.Equal("TRY", a.ParaBirimi);
        Assert.Equal("VADESIZ", a.HspTip);
        Assert.Equal("AKTIF", a.HspDrm);
        Assert.Equal(new DateTimeOffset(2018, 6, 11, 0, 0, 0, Tr), a.AcilisTrh);
    }

    [Fact]
    public async Task Balances_parse_string_amounts()
    {
        var (sut, handler) = Client("bakiye");

        var b = Assert.Single(await sut.GetBalancesAsync(SystemAccess, default));

        AssertDataHeaders(handler.Request!, "H");
        Assert.Equal("A9002-ZD-01", b.HspRef);
        Assert.Equal(128994.80m, b.BkyTtr);
        Assert.Equal(0m, b.BlkTtr);
        Assert.Equal("TRY", b.ParaBirimi);
        Assert.Null(b.KulKrdTtr);
    }

    [Fact]
    public async Task Balance_with_overdraft_and_negative_amount()
    {
        // mock-hhs store.map_balance biçimi: KMH'li hesapta krdHsp eklenir, bkyTtr negatif olabilir.
        var handler = new StubHandler(HttpStatusCode.OK, """
            [{"hspRef":"A1","bky":{"bkyTtr":"-1250.75","blkTtr":"0.00","prBrm":"TRY","bkyZmn":"2026-10-18T09:00:00+03:00"},
              "krdHsp":{"kulKrdTtr":"1250.75","krdDhlGstr":"0"}}]
            """);
        var sut = new MockHhsClient(new HttpClient(handler), Options.Create(new HhsOptions
        {
            Banks = [new HhsBankOptions { HhsKod = "9002", ApiBaseUrl = "http://hhs.test" }],
        }));

        var b = Assert.Single(await sut.GetBalancesAsync(UserAccess, default));

        Assert.Equal(-1250.75m, b.BkyTtr);
        Assert.Equal(1250.75m, b.KulKrdTtr);
        Assert.Equal("0", b.KrdDhlGstr);
    }

    [Fact]
    public async Task Transactions_send_window_and_paging_and_read_totals()
    {
        var (sut, handler) = Client("islemler", headers: new() { ["X-Total-Count"] = "9", ["X-Total-Pages"] = "1" });
        var window = new HhsWindow(new DateTimeOffset(2026, 9, 18, 0, 0, 0, Tr), new DateTimeOffset(2026, 10, 18, 12, 30, 0, Tr));

        var page = await sut.GetTransactionsAsync(UserAccess, "A9002-ZD-01", window, page: 1, pageSize: 100, default);

        var uri = handler.Request!.RequestUri!;
        Assert.Equal("/hesaplar/A9002-ZD-01/islemler", uri.AbsolutePath);
        var q = QueryHelpers.ParseQuery(uri.Query);
        Assert.Equal("2026-09-18T00:00:00+03:00", q["hesapIslemBslTrh"]);
        Assert.Equal("2026-10-18T12:30:00+03:00", q["hesapIslemBtsTrh"]);
        Assert.Equal("1", q["syfNo"]);
        Assert.Equal("100", q["syfKytSayi"]);

        Assert.Equal(9, page.TotalCount);
        Assert.Equal(1, page.TotalPages);
        Assert.Equal(9, page.Items.Count);
        var t = page.Items[0];
        Assert.Equal("20261016DEMO00001", t.IslNo);
        Assert.Equal(35000.00m, t.Tutar);
        Assert.Equal("A", t.BrcAlc);
        Assert.Equal("EFT", t.IslTur);
        Assert.Equal("06", t.IslAmc);
        Assert.Equal("EFT - ATLAS REKLAM AJANSI LTD STI - fatura", t.Aciklama);
        Assert.Equal("DORUK YAZILIM TEKNOLOJI AS", t.KarsiUnvan);
        Assert.Equal(new DateTimeOffset(2026, 10, 16, 17, 28, 9, Tr), t.Zaman);
        Assert.All(page.Items, i => Assert.True(i.Tutar > 0));
        Assert.All(page.Items, i => Assert.Contains(i.BrcAlc, new[] { "A", "B" }));
    }

    [Fact]
    public async Task Cards()
    {
        var (sut, _) = Client("kartlar");

        var k = Assert.Single(await sut.GetCardsAsync(UserAccess, default));

        Assert.Equal("K9002-ZD-01", k.KartRef);
        Assert.Equal("3307", k.SonNo);
        Assert.Equal("K", k.KartTipi);
        Assert.Equal("A", k.AltKartTipi);
        Assert.Equal("M", k.KartSema);
        Assert.Equal("Gold Kart", k.UrunAdi);
    }

    [Fact]
    public async Task Card_detail_follows_table_23_with_positive_debts()
    {
        var (sut, handler) = Client("kart-detay");

        var d = await sut.GetCardDetailAsync(UserAccess, "K9002-ZD-01", default);

        Assert.Equal("/kartlar/K9002-ZD-01/kart-detay", handler.Request!.RequestUri!.AbsolutePath);
        Assert.Equal(new DateOnly(2026, 12, 10), d.HesapKesimTarihi);
        Assert.Equal(new DateOnly(2027, 1, 10), d.SonrakiHesapKesimTarihi);
        Assert.Equal(new DateOnly(2026, 12, 20), d.SonOdemeTarihi);
        Assert.Equal(new DateOnly(2027, 1, 20), d.SonrakiSonOdemeTarihi);
        Assert.Equal(15415.16m, d.EkstreBorcu);          // bankada -15415.16
        Assert.Equal(15415.16m, d.KalanEkstreBorcu);
        Assert.Equal(3083.03m, d.AsgariOdemeTutari);
        Assert.Equal(3083.03m, d.KalanAsgariOdemeTutari);
        Assert.Equal(60000.00m, d.ToplamLimit);
        Assert.Equal(42690.25m, d.KullanilabilirLimit);
        Assert.Equal(-17309.75m, d.DonemIciHareketToplami); // işaret korunur: eksi = net harcama
        Assert.Equal(24000.00m, d.NakitCekimLimiti);
        Assert.Equal(0m, d.KalanToplamTaksitTutari);
        Assert.Null(d.DonemTaksitleri);
        Assert.Equal("TRY", d.ParaBirimi);
    }

    [Fact]
    public async Task Card_detail_lists_future_installment_periods()
    {
        var (sut, _) = Client("kart-detay-taksit");

        var d = await sut.GetCardDetailAsync(UserAccess, "K9003-MK-01", default);

        Assert.Equal(6000.00m, d.KalanToplamTaksitTutari);
        Assert.Equal([new HhsInstallmentPeriod(1, 3000.00m)], d.DonemTaksitleri);
    }

    [Fact]
    public async Task Debit_card_detail_has_no_limit_or_statement_fields()
    {
        var (sut, _) = Client("kart-detay-banka");

        var d = await sut.GetCardDetailAsync(UserAccess, "K9003-MK-02", default);

        Assert.Equal(-1512.91m, d.DonemIciHareketToplami);
        Assert.Equal(new DateOnly(2026, 12, 31), d.HesapKesimTarihi); // ayın son günü
        Assert.Equal(new DateOnly(2027, 1, 31), d.SonrakiHesapKesimTarihi);
        Assert.Null(d.ToplamLimit);
        Assert.Null(d.EkstreBorcu);
        Assert.Null(d.AsgariOdemeTutari);
        Assert.Null(d.SonOdemeTarihi);
        Assert.Null(d.NakitCekimLimiti);
    }

    [Fact]
    public async Task Card_transactions_use_period_query_and_table_25_fields()
    {
        var (sut, handler) = Client("kart-hareketleri", headers: new() { ["X-Total-Count"] = "20", ["X-Total-Pages"] = "1" });

        var page = await sut.GetCardTransactionsAsync(UserAccess, "K9002-ZD-01", -1, 1, 100, default);

        var q = QueryHelpers.ParseQuery(handler.Request!.RequestUri!.Query);
        Assert.Equal("-1", q["donemDegeri"]);
        Assert.Equal("Y", q["srlmYon"]); // artan: sayfalar arasında kayma olmaz
        Assert.Equal("100", q["syfKytSayi"]);
        Assert.False(q.ContainsKey("hesapIslemBslTrh"));

        Assert.Equal(20, page.TotalCount);
        Assert.Equal(20, page.Items.Count);
        Assert.Equal(new HhsCardPeriod(-1, new DateOnly(2026, 11, 11), new DateOnly(2026, 12, 10), 15415.16m, 3083.03m,
            4333.33m, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20)), page.Period);
        Assert.All(page.Items, m => Assert.Equal(-1, m.DonemDegeri));
        Assert.All(page.Items, m => Assert.True(m.Tutar > 0));

        var burger = page.Items.Single(m => m.IslemNo == "20261208330700294");
        Assert.Equal((410.18m, "B", "BURGER KING 1663 BORNOVA", "5814"), (burger.Tutar, burger.BrcAlc, burger.Aciklama, burger.Mcc));
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 22, 54, 28, Tr), burger.Tarih);
        Assert.Null(burger.ToplamTaksitSayisi);

        var taksit = page.Items.First(m => m.ToplamTaksitSayisi > 1);
        Assert.NotNull(taksit.TaksitDonemi);
        Assert.True(taksit.ToplamTaksitTutari > taksit.Tutar);

        var fx = page.Items.First(m => m.Doviz is not null);
        Assert.True(fx.Doviz!.OrijinalTutar > 0);
        Assert.NotEqual("TRY", fx.Doviz.OrijinalParaBirimi);
    }

    [Fact]
    public async Task Debit_card_transactions_have_period_envelope_without_statement()
    {
        var (sut, _) = Client("kart-hareketleri-banka", headers: new() { ["X-Total-Count"] = "2", ["X-Total-Pages"] = "1" });

        var page = await sut.GetCardTransactionsAsync(UserAccess, "K9003-MK-02", 0, 1, 100, default);

        Assert.Equal(new HhsCardPeriod(0, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), page.Period);
        var m = page.Items.Single(x => x.IslemNo == "202612115580D00036");
        Assert.Equal((396.68m, "B", "ECZANE ATASEHIR 9367", "5912"), (m.Tutar, m.BrcAlc, m.Aciklama, m.Mcc));
    }

    [Fact]
    public async Task Missing_statement_is_recognisable()
    {
        var (sut, _) = Client("hata-ekstre-yok", HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<HhsException>(() => sut.GetCardTransactionsAsync(UserAccess, "K9002-ZD-01", -12, 1, 100, default));

        Assert.True(ex.IsStatementNotCreated);
        Assert.False(ex.IsRateExceeded);
    }

    [Fact]
    public async Task Window_violation_maps_to_hhs_exception()
    {
        var (sut, _) = Client("hata-pencere", HttpStatusCode.BadRequest);
        var window = new HhsWindow(DateTimeOffset.Now.AddDays(-40), DateTimeOffset.Now);

        var ex = await Assert.ThrowsAsync<HhsException>(() => sut.GetTransactionsAsync(UserAccess, "A9002-ZD-01", window, 1, 50, default));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("TR.OHVPS.Business.InvalidStartEndTime", ex.ErrorCode);
    }

    [Fact]
    public async Task Quota_exceeded_is_recognisable()
    {
        var handler = new StubHandler((HttpStatusCode)429,
            """{"httpCode":429,"errorCode":"TR.OHVPS.Connection.ExceededRate","moreInformationTr":"Sistem tetikli sorgu kotası aşıldı."}""");
        var sut = new MockHhsClient(new HttpClient(handler), Options.Create(new HhsOptions
        {
            Banks = [new HhsBankOptions { HhsKod = "9002", ApiBaseUrl = "http://hhs.test" }],
        }));

        var ex = await Assert.ThrowsAsync<HhsException>(() => sut.GetBalancesAsync(SystemAccess, default));

        Assert.True(ex.IsRateExceeded);
    }
}
