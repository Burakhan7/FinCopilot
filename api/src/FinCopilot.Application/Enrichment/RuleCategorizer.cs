using FinCopilot.Domain.BankData;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Enrichment;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Enrichment;

/// <param name="Categorized">Bu çalıştırmada kategori alan satırlar (kural, birleştirme, model, bağlı satır).</param>
/// <param name="Remaining">Kategorisiz kalanlar.</param>
/// <param name="ModelSent">Modele gönderilen satır sayısı.</param>
/// <param name="ModelError">Model adımı başarısızsa nedeni (satırlar kategorisiz kalır, sonraki çalıştırmada denenir).</param>
public sealed record RuleCategorizationResult(int Categorized, int Remaining, int ModelSent = 0, string? ModelError = null);

/// <summary>
/// Kullanıcının kategorisiz hesap ve kart hareketlerine kesin kuralları uygular (<see cref="CategoryRules"/>).
/// Kural tutmayanlar kategorisiz kalır (işyeri bulunduysa <c>merchant_id</c> yazılır) ve ML/LLM aşamasına gider.
/// Kategorisi olan işlemlere dokunmaz: kullanıcı düzeltmesi (<c>user</c>) ya da önceki bir aşamanın kararı ezilmez.
/// Önce <see cref="MatchingPipeline"/> çalışmalıdır (işyeri bilgisi değişen ya da bağlanan satırın kategorisini o siler;
/// İP4-4 işi sırayı kurar). İadeye ve sonraki taksitlere kural uygulanmaz: kategori bağlı olduğu alışverişten kopyalanır
/// (kaynak <c>match</c>); o alışverişin kategorisi değişirse (ör. kullanıcı düzeltmesi) bir sonraki çalıştırmada izler.
/// </summary>
public sealed class RuleCategorizer(
    IAppDbContext db, IOptions<EnrichmentOptions> options, IAiCategorizer ai, ILogger<RuleCategorizer> logger)
{
    /// <summary>Hesap hareketinin kural girdisi (kategori düzeltmesi ve kullanıcı kuralı da aynısını kullanır).</summary>
    public static CategorizationInput InputOf(Transaction t) => new()
    {
        Id = t.Id, Kind = "account", Direction = t.Direction, IslTur = t.IslTur, IslAmc = t.IslAmc,
        // Banka kartı harcamasında işyeri adı 09'dan ya da ayrıştırıcıdan (DebitCardMatcher, İP4-3d-9).
        Description = DescriptionNormalizer.Normalize(t.MerchantNameClean ?? t.DescriptionRaw),
        Counterparty = DescriptionNormalizer.Normalize(t.CounterpartyName), Mcc = t.Mcc,
        RawDescription = t.DescriptionRaw, CounterpartyIban = t.CounterpartyIbanMasked,
        MerchantKey = t.MerchantNameClean is { Length: > 0 } clean ? DescriptionNormalizer.Normalize(clean) : null,
    };

    public static CategorizationInput InputOf(CardTransaction t) => new()
    {
        Id = t.Id, Kind = "card", Direction = t.Direction,
        Description = DescriptionNormalizer.Normalize(t.DescriptionRaw), RawDescription = t.DescriptionRaw, Mcc = t.Mcc,
        InstallmentCount = t.InstallmentCount,
    };

    /// <summary>Karar kullanıcı kuralından geldiyse kuralın kimliği (kural silinince satır yeniden kategorize edilir).</summary>
    private static Guid? RuleIdOf(CategoryDecision d, CategorizationInput input, Dictionary<string, Guid> ruleIds, CategorizationContext ctx) =>
        d.Source == CategorySource.User && CategoryRules.MatchedUserRuleKey(input, d.MerchantId, ctx.UserRules) is { } key
            ? ruleIds[key] : null;

    public async Task<RuleCategorizationResult> CategorizeAsync(Guid userId, CancellationToken ct)
    {
        var accounts = await db.Accounts.Where(a => a.UserId == userId)
            .Select(a => new { a.Id, a.HspShb }).ToListAsync(ct);
        var accountIds = accounts.Select(a => a.Id).ToList();
        // Banka kartı 09 satırları ayrı harcama değil (2b): kaydı hesap hareketidir, onu zenginleştirir (İP4-3d-9).
        var cardIds = await db.Cards.Where(c => c.UserId == userId && c.KartTipi != "B").Select(c => c.Id).ToListAsync(ct);

        // Kategorisizler + işyeri sözlüğü büyüdükçe skoru artabilecek fusion kaynaklı eski banka kartı harcamaları (9b 4.5).
        var accountTxs = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.RefundOfTransactionId == null
                && (t.CategoryId == null
                    || (t.CategorySource == CategorySource.Fusion && t.IslTur == DebitCardMatcher.DebitPurchase && t.Mcc == null)))
            .ToListAsync(ct);
        var linkedAccount = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.RefundOfTransactionId != null && t.CategorySource != CategorySource.User)
            .ToListAsync(ct);
        var cardTxs = await db.CardTransactions
            // Provizyon da kategorize edilir (D1); kesinleşmiş/iptal satırlar toplamlara girmediği için atlanır.
            .Where(t => cardIds.Contains(t.CardId) && t.CategoryId == null
                && t.RefundOfCardTransactionId == null && t.InstallmentOfCardTransactionId == null
                && (t.Status == CardTransactionStatus.Posted || t.Status == CardTransactionStatus.Pending))
            .ToListAsync(ct);
        var linked = await db.CardTransactions
            .Where(t => cardIds.Contains(t.CardId) && t.CategorySource != CategorySource.User
                && (t.RefundOfCardTransactionId != null || t.InstallmentOfCardTransactionId != null)
                && (t.Status == CardTransactionStatus.Posted || t.Status == CardTransactionStatus.Pending))
            .ToListAsync(ct);
        if (accountTxs.Count == 0 && cardTxs.Count == 0 && linked.Count == 0 && linkedAccount.Count == 0) return new(0, 0);

        var rules = await db.UserCategoryRules.AsNoTracking().Where(r => r.UserId == userId).ToListAsync(ct);
        var ruleIds = rules.ToDictionary(r => r.MatchKey, r => r.Id, StringComparer.Ordinal);
        var context = new CategorizationContext
        {
            Merchants = await LoadMatcherAsync(ct),
            UserRules = rules.ToDictionary(r => r.MatchKey, r => r.CategoryId, StringComparer.Ordinal),
            OwnNames = accounts.Select(a => DescriptionNormalizer.Normalize(a.HspShb))
                .Where(n => n.Length > 0).ToHashSet(),
            PairedOwnTransfers = await FindOwnTransferPairsAsync(accountIds, accountTxs, ct),
            Mccs = await db.MccCategories.AsNoTracking().ToDictionaryAsync(m => m.Mcc, ct),
            MerchantDictionary = await LoadDictionaryAsync(accountTxs, ct),
            PaymentFacilitators = options.Value.EffectivePaymentFacilitators,
            PurposeKeywords = options.Value.EffectivePurposeKeywords,
            Options = options.Value,
        };

        var categorized = 0;
        var pendingCount = accountTxs.Count(t => t.CategoryId == null);
        var forModel = new List<ModelCandidate>();
        foreach (var t in accountTxs)
        {
            var input = InputOf(t);
            var d = CategoryRules.Decide(input, context);
            if (t.CategoryId is not null)
            {
                // Yeniden değerlendirme: kategori yalnız birleşik skor yükselirse değişir; düşerse eskisi korunur.
                if (!d.IsDecided || d.Confidence <= t.CategoryConfidence) continue;
                (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence) = (d.CategoryId, d.Source, d.Confidence, d.LowConfidence);
                t.MerchantId = d.MerchantId ?? t.MerchantId;
                t.CategoryReason = d.Reason is null ? null : Masking.Truncate(d.Reason, 400);
                t.CategoryRuleId = RuleIdOf(d, input, ruleIds, context);
                continue;
            }
            t.MerchantId = d.MerchantId ?? t.MerchantId;
            t.CategoryReason = d.Reason is null ? null : Masking.Truncate(d.Reason, 400); // Kategorisiz satırda da neden (D12)
            if (!d.IsDecided)
            {
                if (CategoryRules.ModelApplies(d.Type, t.Direction))
                    forModel.Add(new(input, AiItemOf(t), (id, src, conf, low, reason, version) =>
                        (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence, t.CategoryReason, t.CategoryModelVersion) =
                        (id, src, conf, low, reason, version)));
                continue;
            }
            (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence) = (d.CategoryId, d.Source, d.Confidence, d.LowConfidence);
            t.CategoryModelVersion = null;
            t.CategoryRuleId = RuleIdOf(d, input, ruleIds, context);
            categorized++;
        }
        foreach (var t in cardTxs)
        {
            var input = InputOf(t);
            var d = CategoryRules.Decide(input, context);
            t.MerchantId = d.MerchantId ?? t.MerchantId;
            t.CategoryReason = d.Reason is null ? null : Masking.Truncate(d.Reason, 400); // Kategorisiz satırda da neden (D12)
            if (!d.IsDecided)
            {
                if (CategoryRules.ModelApplies(d.Type, t.Direction))
                    forModel.Add(new(input, AiItemOf(t), (id, src, conf, low, reason, version) =>
                        (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence, t.CategoryReason, t.CategoryModelVersion) =
                        (id, src, conf, low, reason, version)));
                continue;
            }
            (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence) = (d.CategoryId, d.Source, d.Confidence, d.LowConfidence);
            t.CategoryModelVersion = null;
            t.CategoryRuleId = RuleIdOf(d, input, ruleIds, context);
            categorized++;
        }
        // Kural sonuçları önce yazılır: model adımı başarısız olsa da kaybolmaz.
        await db.SaveChangesAsync(ct);
        var (byModel, modelError) = await ApplyModelAsync(forModel, context, ct);
        categorized += byModel;

        var (copied, waiting) = await CopyFromLinkedAsync(linked, ct);
        var (copiedDebit, waitingDebit) = await CopyFromLinkedDebitAsync(linkedAccount, ct);
        await db.SaveChangesAsync(ct);
        return new(categorized + copied + copiedDebit, pendingCount + cardTxs.Count - categorized + waiting + waitingDebit,
            forModel.Count, modelError);
    }

    private delegate void Apply(int? categoryId, string? source, decimal? confidence, bool low, string? reason, string? modelVersion);

    private sealed record ModelCandidate(CategorizationInput Input, AiItem Item, Apply Write);

    private static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static AiItem AiItemOf(Domain.BankData.Transaction t) => new(
        t.Id.ToString("N"), "account", t.MerchantNameClean ?? t.DescriptionRaw, t.CounterpartyName, t.IslTur, t.IslAmc,
        t.Direction, t.Kanal, Amount(t.Amount), t.Mcc, null);

    // Kartta işlem türü yok (ÖHVPS 09): islTur gönderilmez; ÖHVPS'te olan tür, yön ve taksit sayısı gönderilir.
    private static AiItem AiItemOf(CardTransaction t) => new(
        t.Id.ToString("N"), "card", t.DescriptionRaw, null, null, null, t.Direction, null, Amount(t.Amount), t.Mcc,
        t.InstallmentCount);

    /// <summary>
    /// Kuralların kategorisiz bıraktığı satırlara model kanıtı eklenip yeniden karar verilir (model = olasılık × 0,8,
    /// birleştirme ve baraj aynı). ai-service ulaşılamazsa satırlar kategorisiz kalır, iş başarısız olmaz.
    /// </summary>
    private async Task<(int Categorized, string? Error)> ApplyModelAsync(
        List<ModelCandidate> candidates, CategorizationContext context, CancellationToken ct)
    {
        if (candidates.Count == 0) return (0, null);
        AiBatchResult result;
        try
        {
            result = await ai.CategorizeAsync(candidates.Select(c => c.Item).ToList(), ct);
        }
        catch (AiUnavailableException e)
        {
            logger.LogWarning("Model adımı atlandı ({Count} satır kategorisiz kaldı, sonraki çalıştırmada denenecek): {Reason}",
                candidates.Count, e.Message);
            return (0, e.Message);
        }
        var predictions = result.Items.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var categorized = 0;
        foreach (var c in candidates)
        {
            if (!predictions.TryGetValue(c.Item.Id, out var p) || CategoryCatalog.All.FirstOrDefault(x => x.Slug == p.Category) is not { } cat)
                continue; // bilinmeyen etiket: model kanıtı yok
            var d = CategoryRules.Decide(c.Input with { ModelCategoryId = cat.Id, ModelProbability = p.Confidence }, context);
            var reason = d.Reason is null ? null : Masking.Truncate(d.Reason, 400);
            if (d.IsDecided)
            {
                c.Write(d.CategoryId, d.Source, d.Confidence, d.LowConfidence, reason, result.ModelVersion);
                categorized++;
            }
            else c.Write(null, null, null, false, reason, null);
        }
        await db.SaveChangesAsync(ct);
        return (categorized, null);
    }

    /// <summary>Banka kartı iadesi (hesap hareketi) orijinal banka kartı harcamasının kategorisini alır.</summary>
    private async Task<(int Copied, int Waiting)> CopyFromLinkedDebitAsync(List<Domain.BankData.Transaction> linked, CancellationToken ct)
    {
        if (linked.Count == 0) return (0, 0);
        var parentIds = linked.Select(t => t.RefundOfTransactionId!.Value).Distinct().ToList();
        var parents = await db.Transactions.Where(t => parentIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        var (copied, waiting) = (0, 0);
        foreach (var t in linked)
        {
            var p = parents[t.RefundOfTransactionId!.Value];
            var reason = $"iade: {DebitCardPairing.DayOf(p.OccurredAt):dd.MM.yyyy} alışverişi";
            if (p.CategoryId is null)
            {
                if (t.CategoryId is not null) { t.CategoryId = null; t.CategorySource = null; t.CategoryConfidence = null; }
                t.CategoryReason = $"{reason} (alışveriş henüz kategorisiz)";
                waiting++;
                continue;
            }
            if (t.CategoryId == p.CategoryId && t.CategorySource == CategorySource.Match && t.MerchantId == p.MerchantId) continue;
            (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence, t.CategoryReason, t.MerchantId) =
                (p.CategoryId, CategorySource.Match, p.CategoryConfidence, p.CategoryLowConfidence, reason, p.MerchantId);
            copied++;
        }
        return (copied, waiting);
    }

    /// <summary>
    /// İade ve sonraki taksitler bağlı olduğu alışverişin kategorisini alır (İP4-3d-10). Alışveriş henüz kategorisizse
    /// satır da kategorisiz kalır (gerekçeyle) ve bir sonraki çalıştırmada yeniden denenir.
    /// </summary>
    private async Task<(int Copied, int Waiting)> CopyFromLinkedAsync(List<CardTransaction> linked, CancellationToken ct)
    {
        if (linked.Count == 0) return (0, 0);
        var parentIds = linked.Select(t => t.RefundOfCardTransactionId ?? t.InstallmentOfCardTransactionId!.Value).Distinct().ToList();
        // Bu çalıştırmada kategorilenen alışverişler takipte: aynı nesne döner, yeni kategori görünür.
        var parents = await db.CardTransactions.Where(t => parentIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        var (copied, waiting) = (0, 0);
        foreach (var t in linked)
        {
            var refund = t.RefundOfCardTransactionId is not null;
            var p = parents[t.RefundOfCardTransactionId ?? t.InstallmentOfCardTransactionId!.Value];
            var reason = refund
                ? $"iade: {DebitCardPairing.DayOf(p.OccurredAt):dd.MM.yyyy} alışverişi"
                : $"taksit {t.InstallmentPeriod}/{t.InstallmentCount}: ilk taksitin kategorisi";
            if (p.CategoryId is null)
            {
                if (t.CategoryId is not null) { t.CategoryId = null; t.CategorySource = null; t.CategoryConfidence = null; }
                t.CategoryReason = $"{reason} (alışveriş henüz kategorisiz)";
                waiting++;
                continue;
            }
            if (t.CategoryId == p.CategoryId && t.CategorySource == CategorySource.Match && t.MerchantId == p.MerchantId) continue;
            (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence, t.CategoryReason, t.MerchantId) =
                (p.CategoryId, CategorySource.Match, p.CategoryConfidence, p.CategoryLowConfidence, reason, p.MerchantId);
            copied++;
        }
        return (copied, waiting);
    }

    /// <summary>
    /// Sözlükten yalnız gerekenler: MCC'siz banka kartı harcamalarının anahtarları ve aynı ilk sözcükle başlayanlar
    /// (bulanık eşleşme adayları). Çakışan anahtarlar yüklenmez.
    /// </summary>
    private async Task<MerchantDictionary> LoadDictionaryAsync(List<Domain.BankData.Transaction> txs, CancellationToken ct)
    {
        var keys = txs.Where(t => t.IslTur == DebitCardMatcher.DebitPurchase && t.Direction == "B" && t.Mcc == null)
            .Select(t => MerchantKey.Of(t.MerchantNameClean ?? t.DescriptionRaw)).Where(k => k.Length > 0).Distinct().ToList();
        if (keys.Count == 0) return MerchantDictionary.Empty;
        var firsts = keys.Select(MerchantKey.FirstToken).Distinct().ToList();
        var entries = new List<(string, string, bool)>();
        foreach (var chunk in firsts.Chunk(200))
        {
            var prefixes = chunk.Select(f => f + " ").ToList();
            var rows = await db.MerchantMccDictionary.AsNoTracking()
                .Where(e => !e.Conflict && (chunk.Contains(e.MerchantKey) || keys.Contains(e.MerchantKey)
                    || prefixes.Any(p => e.MerchantKey.StartsWith(p))))
                .Select(e => new { e.MerchantKey, e.Mcc }).ToListAsync(ct);
            entries.AddRange(rows.Select(r => (r.MerchantKey, r.Mcc, false)));
        }
        return new MerchantDictionary(entries.DistinctBy(e => e.Item1));
    }

    private async Task<MerchantMatcher> LoadMatcherAsync(CancellationToken ct)
    {
        var defaults = await db.Merchants.ToDictionaryAsync(m => m.Id, m => m.DefaultCategoryId, ct);
        var aliases = await db.MerchantAliases.AsNoTracking().ToListAsync(ct);
        return new MerchantMatcher(aliases, defaults);
    }

    /// <summary>
    /// Kategorisiz havale/EFT/FAST hareketlerinin karşı bacağı daha önce kategorilenmiş olabilir: aday küme,
    /// kategorisizlerin zaman aralığındaki (±1 dk) bütün transfer hareketleridir.
    /// </summary>
    private async Task<IReadOnlySet<Guid>> FindOwnTransferPairsAsync(
        List<Guid> accountIds, List<Domain.BankData.Transaction> pending, CancellationToken ct)
    {
        var transfers = pending.Where(t => t.IslTur is not null && CategoryRules.TransferTypes.Contains(t.IslTur)).ToList();
        if (transfers.Count == 0 || accountIds.Count < 2) return new HashSet<Guid>();

        var from = transfers.Min(t => t.OccurredAt) - OwnTransferDetector.Window;
        var to = transfers.Max(t => t.OccurredAt) + OwnTransferDetector.Window;
        var types = CategoryRules.TransferTypes.ToList();
        var legs = await db.Transactions.AsNoTracking()
            .Where(t => accountIds.Contains(t.AccountId) && t.IslTur != null && types.Contains(t.IslTur)
                        && t.OccurredAt >= from && t.OccurredAt <= to)
            .Select(t => new TransferLeg(t.Id, t.AccountId, t.Direction, t.Amount, t.Currency, t.OccurredAt))
            .ToListAsync(ct);
        return OwnTransferDetector.Detect(legs);
    }
}
