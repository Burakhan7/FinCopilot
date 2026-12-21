using System.Net.Http.Json;
using FinCopilot.Application.BankData;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP4-4: senkron sonrası kategorizasyon işi gerçek ai-service container'ıyla (TF-IDF, sözleşme BERTurk'le aynı).
/// Oran model kalitesini göstermez; kalite eval/evaluate.py ile ölçülür.
/// </summary>
[Collection(E2ECollection.Name)]
public class EnrichmentE2ETests(E2EEnvironment env, ITestOutputHelper output)
{
    // Yoğun banka kartı senaryosu (Marmara 9003): son 2 ayda 2b + sözlük, eski aylarda yayılım; listede olmayan yerel
    // işyerleri modele gider.
    private const string Ece = "10000000696";

    [Fact]
    public async Task After_sync_at_least_95_percent_of_movements_are_categorized()
    {
        using (var ai = new HttpClient { BaseAddress = env.AiBase })
        {
            var health = await ai.GetFromJsonAsync<Dictionary<string, object?>>("/health");
            output.WriteLine($"ai-service modelVersion: {health!["modelVersion"]}");
            Assert.StartsWith("tfidf-ci-", health["modelVersion"]!.ToString());
        }

        var user = await AppUser.RegisterAsync(env, "Ece Kurt", Ece);
        var bank = new BankUser(env, Ece);
        var started = await user.StartConnectingAsync("9003");
        var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
        Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
        var loaded = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
            c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, "ilk yükleme");
        Assert.Equal(SyncStatus.Succeeded, loaded.LastSync!.Status);

        Guid userId;
        await using (var db = env.CreateDbContext())
            userId = await db.Consents.Where(c => c.Id == started.ConsentId).Select(c => c.UserId).SingleAsync();

        // İş Hangfire'da (senkron bitince istendi).
        await env.WaitForEnrichmentAsync(userId);
        var (share, total, byModel, version) = await ShareAsync(userId);
        output.WriteLine($"{total} hareket, kategorili %{share * 100:0.0}, modelle karar {byModel}, model {version}");
        Assert.True(share >= 0.95, $"kategorili oran %{share * 100:0.0} < %95");
        Assert.True(byModel > 0, "model adımı hiç karar vermedi");
        Assert.StartsWith("tfidf-ci-", version);

        // 2b (İP4-3d-9): banka kartı 09 satırlarının (0 ve -1) çoğu hesaptaki harcamaya bağlanır, kalan banka kartı
        // harcamaları Marmara'nın banka metninden ayrıştırılır; 09 satırı toplamlarda yok (çift sayım yok).
        await using (var db = env.CreateDbContext())
        {
            var debitCard = await db.Cards.Where(c => c.ConsentId == started.ConsentId && c.KartTipi == "B").Select(c => c.Id).SingleAsync();
            var debitSpent = await db.CardTransactions.Where(m => m.CardId == debitCard && m.Direction == "B").ToListAsync();
            Assert.NotEmpty(debitSpent);
            var matched = debitSpent.Count(m => m.MatchedTransactionId != null);
            Assert.True(matched >= 0.9 * debitSpent.Count - 2, $"eşleşen {matched} / 09 {debitSpent.Count}");
            var sources = await db.Transactions.Where(t => t.IslTur == "UYE_ISYERI_ISLEMLERI" && t.Direction == "B"
                && db.Accounts.Any(a => a.Id == t.AccountId && a.ConsentId == started.ConsentId)).Select(t => t.MatchSource).ToListAsync();
            Assert.Equal(matched, sources.Count(s => s == TransactionMatchSource.Card09));
            Assert.All(sources, s => Assert.Contains(s, new[] { TransactionMatchSource.Card09, TransactionMatchSource.Parser }));
            Assert.False(await SpendingScope.CardRows(db, userId).AnyAsync(m => m.CardId == debitCard));
        }
    }

    private async Task<(double Share, int Total, int ByModel, string? Version)> ShareAsync(Guid userId)
    {
        await using var db = env.CreateDbContext();
        var accounts = db.Accounts.Where(a => a.UserId == userId).Select(a => a.Id);
        var cards = db.Cards.Where(c => c.UserId == userId && c.KartTipi != "B").Select(c => c.Id);
        var acc = await db.Transactions.Where(t => accounts.Contains(t.AccountId))
            .Select(t => new { t.CategoryId, t.CategoryModelVersion }).ToListAsync();
        var card = await db.CardTransactions
            .Where(t => cards.Contains(t.CardId) && (t.Status == CardTransactionStatus.Posted || t.Status == CardTransactionStatus.Pending))
            .Select(t => new { t.CategoryId, t.CategoryModelVersion }).ToListAsync();
        var all = acc.Concat(card).ToList();
        var model = all.Where(x => x.CategoryModelVersion is not null).ToList();
        return (all.Count == 0 ? 0 : (double)all.Count(x => x.CategoryId is not null) / all.Count, all.Count, model.Count,
            model.Select(x => x.CategoryModelVersion).FirstOrDefault());
    }
}
