using System.Net.Http.Json;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP4-3d-10 gerçek Mock verisiyle: Mock'un iade senaryosu kullanıcısı (Deniz; hesap Anadolu 9001, kredi kartı Ege 9002,
/// kart başka bankadan FAST ile ödenir). Tam, iki parça kısmi, sonraki aya düşen ve taksitli alışverişin 2. ayında tam
/// iade, alışverişi olmayan bir iade.
/// </summary>
[Collection(E2ECollection.Name)]
public class CardMatchingE2ETests(E2EEnvironment env)
{
    private const string Deniz = "10000000528";

    private async Task ConnectAsync(AppUser user, BankUser bank, string hhsKod)
    {
        var started = await user.StartConnectingAsync(hhsKod);
        var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
        Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
        var done = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
            c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, $"ilk yükleme {hhsKod}");
        Assert.Equal(SyncStatus.Succeeded, done.LastSync!.Status);
    }

    [Fact]
    public async Task Payments_refunds_and_installments_are_matched_on_mock_data()
    {
        var user = await AppUser.RegisterAsync(env, "Deniz Arslan", Deniz);
        var bank = new BankUser(env, Deniz);
        await ConnectAsync(user, bank, "9001");
        await ConnectAsync(user, bank, "9002");
        var cards = (await user.Api.GetFromJsonAsync<List<CardDto>>("/cards"))!;
        var cardId = Assert.Single(cards).Id;

        await using var db = env.CreateDbContext();
        var userId = await db.Cards.Where(c => c.Id == cardId).Select(c => c.UserId).SingleAsync();
        MatchingResult result;
        using (var scope = env.Services.CreateScope())
        {
            result = await scope.ServiceProvider.GetRequiredService<MatchingPipeline>().RunAsync(userId, CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<RuleCategorizer>().CategorizeAsync(userId, CancellationToken.None);
        }

        // İadeler: 5 eşleşen, 1 alışverişsiz; taksitli alışverişin kalan 4 taksiti iptal.
        Assert.Equal(new RefundMatchResult(5, 1, 4), result.Refunds);
        var rows = await db.CardTransactions.AsNoTracking().Where(m => m.CardId == cardId).ToListAsync();
        var refunds = rows.Where(m => m.Direction == "A" && m.Mcc != null).ToList();
        foreach (var r in refunds.Where(r => r.RefundOfCardTransactionId is not null))
        {
            var p = rows.Single(m => m.Id == r.RefundOfCardTransactionId);
            Assert.Equal((p.CategoryId, p.OccurredAt), (r.CategoryId, r.SpendingAt)); // orijinalin kategorisi ve dönemi
            Assert.NotNull(p.CategoryId);
        }
        var amazon = Assert.Single(refunds, r => r.RefundOfCardTransactionId is null);
        Assert.Equal(CategoryCatalog.IdOf("iade"), amazon.CategoryId);
        Assert.Equal([amazon.Id], await SpendingScope.UnmatchedRefunds(db, userId).Select(m => m.Id).ToListAsync());

        // KK ödemesi: hesaptan (Anadolu) başka bankanın kartına FAST; kartta görünen her ödeme eşleşir.
        var cardPayments = rows.Where(m => m.Direction == "A" && m.Mcc == null).ToList();
        Assert.NotEmpty(cardPayments);
        Assert.Equal(cardPayments.Count, result.Payments.Matched);
        Assert.All(cardPayments, m => Assert.Equal(CategoryCatalog.IdOf("kredi-karti-odemesi"), m.CategoryId));

        // Harcama: ödemeler yok (transfer), eşleşen iadeler alışverişin döneminden düşer, çift sayım yok.
        var expenses = await SpendingScope.Expenses(db, userId).ToListAsync();
        var matchedRefunds = refunds.Where(r => r.RefundOfCardTransactionId is not null).ToList();
        Assert.Equal(rows.Where(m => m.Direction == "B").Sum(m => m.Amount) - matchedRefunds.Sum(r => r.Amount), expenses.Sum(e => e.Amount));
        Assert.DoesNotContain(expenses, e => e.Source == "account");
        decimal Net(string merchant) => expenses.Where(e => rows.Single(m => m.Id == e.Id).DescriptionRaw == merchant).Sum(e => e.Amount);
        Assert.Equal(0m, Net("LC WAIKIKI ALSANCAK"));
        Assert.Equal(1000m, Net("BOYNER KONAK"));
        Assert.Equal(0m, Net("KOCTAS BORNOVA"));
        Assert.Equal(0m, Net("TEKNOSA KARSIYAKA"));

        // Tahmin: iade edilen taksitli alışverişin kalan taksitleri ne bankanın planında (08) ne türetilen planda.
        var teknosa = rows.Single(m => m.DescriptionRaw == "TEKNOSA KARSIYAKA" && m.InstallmentPeriod == 1);
        var plan = await db.Installments.Where(i => i.CardTransactionId == teknosa.Id).OrderBy(i => i.InstallmentNo).ToListAsync();
        Assert.Equal([false, false, true, true, true, true], plan.Select(i => i.IsCancelled));
        var ikeaPer = rows.First(m => m.DescriptionRaw == "IKEA BORNOVA").Amount;
        var schedule = await db.CardInstallmentSchedules.Where(s => s.CardId == cardId).ToListAsync();
        Assert.NotEmpty(schedule);
        Assert.All(schedule, s => Assert.Equal(ikeaPer, s.Amount));
    }
}
