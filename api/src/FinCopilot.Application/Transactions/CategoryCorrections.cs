using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Transactions;

/// <param name="Kind">account / card</param>
/// <param name="ApplyToMerchant">"Bu işyerinin hepsine uygula": kullanıcı kuralı (<c>user_category_rules</c>) + geçmiş satırlar.</param>
public sealed record CorrectCategoryCommand(Guid UserId, string Kind, Guid TransactionId, int CategoryId, bool ApplyToMerchant)
    : IRequest<CategoryCorrectionResult>;

/// <param name="Updated">Düzeltilen satır dışında güncellenen satır sayısı (kuralla değişen geçmiş satırlar + bağlı taksit/iade).</param>
/// <param name="RuleId">Kural oluşturulduysa ya da güncellendiyse kimliği.</param>
public sealed record CategoryCorrectionResult(int Updated, Guid? RuleId);

public sealed class CorrectCategoryValidator : AbstractValidator<CorrectCategoryCommand>
{
    public CorrectCategoryValidator()
    {
        RuleFor(x => x.Kind).Must(k => k is "account" or "card").WithMessage("kind account ya da card olmalı.");
        RuleFor(x => x.CategoryId).Must(c => CategoryCatalog.All.Any(k => k.Id == c)).WithMessage("Bilinmeyen kategori.");
    }
}

/// <summary>
/// Kategori düzeltmesi (K6, İP4-6). Satır <c>user</c> olur, düzeltme <c>category_corrections</c>'a yazılır (İP7 verisi).
/// <c>applyToMerchant</c>: satırın ilk kural anahtarıyla (<see cref="CategoryRules.UserRuleKeys"/>) kişisel kural kaydedilir
/// (global sözlüğe ve <c>merchant_aliases</c>'a yazılmaz) ve o anahtarı taşıyan geçmiş satırlara uygulanır; kullanıcının
/// tek tek verdiği kategoriler korunur. Bağlı taksit ve iade satırları alışverişi izler. Ardından kategorizasyon işi
/// istenir: düzenli kalemler yeniden hesaplanır.
/// </summary>
public sealed class CorrectCategoryHandler(IAppDbContext db, IEnrichmentRequester enrichment, TimeProvider clock)
    : IRequestHandler<CorrectCategoryCommand, CategoryCorrectionResult>
{
    public async Task<CategoryCorrectionResult> Handle(CorrectCategoryCommand r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var rows = await CategoryRowSet.LoadAsync(db, r.UserId, ct);
        var target = rows.Find(r.Kind, r.TransactionId)
                     ?? throw AppProblemException.NotFound("transaction_not_found", "İşlem bulunamadı.");

        db.CategoryCorrections.Add(CorrectionOf(r, target, now));
        target.SetUser(r.CategoryId, ruleId: null, reason: "kullanıcı düzeltmesi");
        var changed = new List<CategoryRow> { target };

        Guid? ruleId = null;
        var updated = 0;
        if (r.ApplyToMerchant)
        {
            var key = CategoryRules.UserRuleKeys(target.Input, target.MerchantId).FirstOrDefault()
                      ?? throw AppProblemException.BadRequest("no_rule_key", "Bu işlem için işyeri ya da açıklama anahtarı yok.");
            var rule = await db.UserCategoryRules.FirstOrDefaultAsync(x => x.UserId == r.UserId && x.MatchKey == key, ct);
            if (rule is null)
            {
                rule = new UserCategoryRule { Id = Guid.NewGuid(), UserId = r.UserId, MatchKey = key, CreatedAt = now };
                db.UserCategoryRules.Add(rule);
            }
            rule.CategoryId = r.CategoryId;
            rule.UpdatedAt = now;
            ruleId = rule.Id;

            var rules = await db.UserCategoryRules.Where(x => x.UserId == r.UserId && x.Id != rule.Id)
                .ToDictionaryAsync(x => x.MatchKey, x => x.CategoryId, StringComparer.Ordinal, ct);
            rules[key] = r.CategoryId;
            foreach (var row in rows.All)
            {
                if (row == target || row.IsLinkedChild || row.IsManual) continue;
                if (CategoryRules.MatchedUserRuleKey(row.Input, row.MerchantId, rules) != key) continue;
                if (row.CategoryId == r.CategoryId && row.RuleId == rule.Id) continue;
                row.SetUser(r.CategoryId, rule.Id, "kullanıcı kuralı");
                changed.Add(row);
                updated++;
            }
        }
        updated += rows.CopyToChildren(changed);

        await db.SaveChangesAsync(ct);
        await enrichment.RequestAsync(r.UserId, CancellationToken.None);
        return new CategoryCorrectionResult(updated, ruleId);
    }

    /// <summary>
    /// Federe öğrenme satırı: modelin girdileri ve düzeltme anındaki tahmin. Veri minimizasyonu: kişi transferinde
    /// karşı taraf adı açıklamadan çıkarılır ve anahtar olarak yalnız maskeli IBAN tutulur.
    /// </summary>
    private static CategoryCorrection CorrectionOf(CorrectCategoryCommand r, CategoryRow row, DateTimeOffset now)
    {
        var input = row.Input;
        var person = input.Counterparty is { Length: > 0 } cp && OrganizationRules.KindOf(cp, input.Description) == OrganizationKind.None;
        var description = input.Description;
        if (person)
        {
            var names = input.Counterparty!.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            description = string.Join(' ', description.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => names.Contains(w) ? "*" : w));
        }
        return new CategoryCorrection
        {
            Id = Guid.NewGuid(), UserId = r.UserId, TransactionKind = r.Kind, TransactionId = r.TransactionId,
            OldCategoryId = row.CategoryId, OldSource = row.Source, OldConfidence = row.Confidence, ModelVersion = row.ModelVersion,
            NewCategoryId = r.CategoryId, AppliedToMerchant = r.ApplyToMerchant,
            DescriptionNormalized = Masking.Truncate(description, 512)!,
            CounterpartyKey = input.CounterpartyIban is { Length: > 0 } iban ? $"iban:{iban}"
                : person ? null : Masking.Truncate(input.Counterparty, 128),
            IslTur = input.IslTur, IslAmc = input.IslAmc, Direction = input.Direction, Kanal = row.Kanal, Amount = row.Amount,
            CreatedAt = now,
        };
    }
}

public sealed record ListCategoryRulesQuery(Guid UserId) : IRequest<IReadOnlyList<CategoryRuleDto>>;

/// <param name="KeyType">merchant / merchantName / iban / counterparty / description</param>
/// <param name="Label">Gösterim: işyeri adı ya da anahtar metni.</param>
/// <param name="Rows">Kuralın şu an kategori verdiği satır sayısı.</param>
public sealed record CategoryRuleDto(Guid Id, string KeyType, string Label, string Direction, CategoryRefDto Category, int Rows,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed class ListCategoryRulesHandler(IAppDbContext db) : IRequestHandler<ListCategoryRulesQuery, IReadOnlyList<CategoryRuleDto>>
{
    public async Task<IReadOnlyList<CategoryRuleDto>> Handle(ListCategoryRulesQuery r, CancellationToken ct)
    {
        var rules = await db.UserCategoryRules.AsNoTracking().Where(x => x.UserId == r.UserId)
            .OrderByDescending(x => x.UpdatedAt).ToListAsync(ct);
        var ids = rules.Select(x => x.Id).ToList();
        var counts = (await SpendingScope.AccountRows(db, r.UserId).Where(t => t.CategoryRuleId != null && ids.Contains(t.CategoryRuleId.Value))
                .GroupBy(t => t.CategoryRuleId!.Value).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct))
            .Concat(await SpendingScope.CardRows(db, r.UserId).Where(t => t.CategoryRuleId != null && ids.Contains(t.CategoryRuleId.Value))
                .GroupBy(t => t.CategoryRuleId!.Value).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct))
            .GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.N));
        var merchantIds = rules.Select(x => ParseKey(x.MatchKey)).Where(k => k.Type == "merchant")
            .Select(k => Guid.TryParse(k.Text, out var g) ? g : Guid.Empty).ToList();
        var merchants = await db.Merchants.Where(m => merchantIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id.ToString(), m => m.DisplayName, ct);

        return rules.Select(x =>
        {
            var k = ParseKey(x.MatchKey);
            var c = CategoryCatalog.All.First(c => c.Id == x.CategoryId);
            return new CategoryRuleDto(x.Id, k.Type, merchants.GetValueOrDefault(k.Text) ?? k.Text, k.Direction,
                new CategoryRefDto(c.Id, c.Slug, c.NameTr, c.Icon, c.ParentId), counts.GetValueOrDefault(x.Id), x.CreatedAt, x.UpdatedAt);
        }).ToList();
    }

    /// <summary>"m:{id}:B" → (merchant, id, B). Biçim: <see cref="CategoryRules.UserRuleKeys"/>.</summary>
    internal static (string Type, string Text, string Direction) ParseKey(string key)
    {
        var colon = key.IndexOf(':');
        var last = key.LastIndexOf(':');
        var prefix = colon > 0 ? key[..colon] : "";
        var text = colon > 0 && last > colon ? key[(colon + 1)..last] : key;
        var direction = last > colon ? key[(last + 1)..] : "";
        var type = prefix switch
        {
            "m" => "merchant", "k" => "merchantName", "iban" => "iban", "cp" => "counterparty", _ => "description",
        };
        return (type, text, direction);
    }
}

public sealed record DeleteCategoryRuleCommand(Guid UserId, Guid RuleId) : IRequest<CategoryRuleDeleteResult>;

/// <param name="Reset">Kuralın kategori verdiği ve yeniden kategorize edilmek üzere sıfırlanan satırlar (bağlılar dahil).</param>
public sealed record CategoryRuleDeleteResult(int Reset);

/// <summary>
/// Kural silinir; kuralın değiştirdiği satırlar ve onları izleyen bağlı satırlar kategorisiz yapılır ve kategorizasyon işi
/// istenir (kurallar + model yeniden karar verir, eski hâline döner). Kullanıcının tek tek verdiği kategoriler korunur.
/// </summary>
public sealed class DeleteCategoryRuleHandler(IAppDbContext db, IEnrichmentRequester enrichment)
    : IRequestHandler<DeleteCategoryRuleCommand, CategoryRuleDeleteResult>
{
    public async Task<CategoryRuleDeleteResult> Handle(DeleteCategoryRuleCommand r, CancellationToken ct)
    {
        var rule = await db.UserCategoryRules.FirstOrDefaultAsync(x => x.Id == r.RuleId && x.UserId == r.UserId, ct)
                   ?? throw AppProblemException.NotFound("rule_not_found", "Kural bulunamadı.");
        var rows = await CategoryRowSet.LoadAsync(db, r.UserId, ct);
        var reset = rows.All.Where(x => x.RuleId == rule.Id).ToList();
        foreach (var row in reset) row.Clear();
        var children = rows.ResetChildren(reset);

        // Kural yalnız satır sayılmayan (09, iptal) kayıtlarda da kalmış olabilir: FK NoAction, bağ önce temizlenir.
        await db.Transactions.Where(t => t.CategoryRuleId == rule.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoryRuleId, (Guid?)null), ct);
        await db.CardTransactions.Where(t => t.CategoryRuleId == rule.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoryRuleId, (Guid?)null), ct);
        db.UserCategoryRules.Remove(rule);
        await db.SaveChangesAsync(ct);
        await enrichment.RequestAsync(r.UserId, CancellationToken.None);
        return new CategoryRuleDeleteResult(reset.Count + children);
    }
}

/// <summary>Kullanıcının listede görünen satırları (hesap + kart), kategori alanları üzerinde ortak işlemlerle.</summary>
internal sealed class CategoryRowSet
{
    public required List<CategoryRow> All { get; init; }

    public static async Task<CategoryRowSet> LoadAsync(IAppDbContext db, Guid userId, CancellationToken ct)
    {
        var accounts = await SpendingScope.AccountRows(db, userId).ToListAsync(ct);
        var cards = await SpendingScope.CardRows(db, userId).ToListAsync(ct);
        return new CategoryRowSet { All = [.. accounts.Select(CategoryRow.Of), .. cards.Select(CategoryRow.Of)] };
    }

    public CategoryRow? Find(string kind, Guid id) => All.FirstOrDefault(x => x.Kind == kind && x.Id == id);

    /// <summary>Değişen alışverişleri izleyen taksit/iade satırları (kullanıcının kendi verdiği hariç) aynı kategoriyi alır.</summary>
    public int CopyToChildren(IEnumerable<CategoryRow> parents)
    {
        var byId = parents.ToDictionary(p => (p.Kind, p.Id));
        var n = 0;
        foreach (var c in All.Where(x => x.ParentId is not null && !x.IsManual && x.Source != CategorySource.User))
        {
            if (!byId.TryGetValue((c.Kind, c.ParentId!.Value), out var p)) continue;
            if (c.CategoryId == p.CategoryId && c.Source == CategorySource.Match) continue;
            c.SetMatch(p);
            n++;
        }
        return n;
    }

    /// <summary>Sıfırlanan alışverişleri izleyen bağlı satırlar da kategorisiz olur (sonraki çalışmada yeniden kopyalanır).</summary>
    public int ResetChildren(IEnumerable<CategoryRow> parents)
    {
        var ids = parents.Select(p => (p.Kind, p.Id)).ToHashSet();
        var n = 0;
        foreach (var c in All.Where(x => x.ParentId is not null && x.Source == CategorySource.Match && ids.Contains((x.Kind, x.ParentId!.Value))))
        {
            c.Clear();
            n++;
        }
        return n;
    }
}

/// <summary>Hesap ya da kart hareketinin kategori alanlarına ortak erişim.</summary>
internal sealed class CategoryRow
{
    private readonly Transaction? _t;
    private readonly CardTransaction? _m;

    private CategoryRow(Transaction? t, CardTransaction? m, CategorizationInput input) => (_t, _m, Input) = (t, m, input);

    public static CategoryRow Of(Transaction t) => new(t, null, RuleCategorizer.InputOf(t));
    public static CategoryRow Of(CardTransaction m) => new(null, m, RuleCategorizer.InputOf(m));

    public CategorizationInput Input { get; }
    public string Kind => _t is not null ? "account" : "card";
    public Guid Id => _t?.Id ?? _m!.Id;
    public Guid? MerchantId => _t?.MerchantId ?? _m?.MerchantId;
    public int? CategoryId => _t is not null ? _t.CategoryId : _m!.CategoryId;
    public string? Source => _t is not null ? _t.CategorySource : _m!.CategorySource;
    public decimal? Confidence => _t is not null ? _t.CategoryConfidence : _m!.CategoryConfidence;
    public bool LowConfidence => _t?.CategoryLowConfidence ?? _m!.CategoryLowConfidence;
    public string? ModelVersion => _t is not null ? _t.CategoryModelVersion : _m!.CategoryModelVersion;
    public Guid? RuleId => _t is not null ? _t.CategoryRuleId : _m!.CategoryRuleId;
    public string? Kanal => _t?.Kanal;
    public decimal Amount => _t?.Amount ?? _m!.Amount;
    /// <summary>Bağlı olduğu alışveriş (iade ya da 2. ve sonraki taksit).</summary>
    public Guid? ParentId => _t is not null ? _t.RefundOfTransactionId : _m!.RefundOfCardTransactionId ?? _m.InstallmentOfCardTransactionId;
    public bool IsLinkedChild => ParentId is not null;
    /// <summary>Kullanıcının tek tek verdiği kategori (kural değil): hiçbir kural ve düzeltme dışı adım ezmez.</summary>
    public bool IsManual => Source == CategorySource.User && RuleId is null;

    public void SetUser(int categoryId, Guid? ruleId, string reason) =>
        Set(categoryId, CategorySource.User, 1.00m, false, reason, ruleId, null);

    public void SetMatch(CategoryRow parent) =>
        Set(parent.CategoryId, CategorySource.Match, parent.Confidence, parent.LowConfidence,
            _t is not null || _m!.RefundOfCardTransactionId is not null ? "iade: alışverişin kategorisi" : "taksit: ilk taksitin kategorisi",
            null, null);

    public void Clear() => Set(null, null, null, false, null, null, null);

    private void Set(int? categoryId, string? source, decimal? confidence, bool low, string? reason, Guid? ruleId, string? modelVersion)
    {
        if (_t is not null)
            (_t.CategoryId, _t.CategorySource, _t.CategoryConfidence, _t.CategoryLowConfidence, _t.CategoryReason, _t.CategoryRuleId, _t.CategoryModelVersion) =
                (categoryId, source, confidence, low, reason, ruleId, modelVersion);
        else
            (_m!.CategoryId, _m.CategorySource, _m.CategoryConfidence, _m.CategoryLowConfidence, _m.CategoryReason, _m.CategoryRuleId, _m.CategoryModelVersion) =
                (categoryId, source, confidence, low, reason, ruleId, modelVersion);
    }
}
