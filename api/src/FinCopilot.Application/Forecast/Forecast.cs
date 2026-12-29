using System.Globalization;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Common;
using FinCopilot.Application.Recurring;
using FinCopilot.Application.Rules;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Domain.Rules;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Forecast;

/// <summary>Nakit akışı tahmini (İP5-5). Bölüm: <c>Forecast</c>.</summary>
public sealed class ForecastOptions
{
    public const string SectionName = "Forecast";

    /// <summary>Değişken harcamanın geriye bakış süresi (K11, gün).</summary>
    public int VariableDays { get; set; } = 90;

    /// <summary>Simülasyonun günlük ufku (gün).</summary>
    public int SimulationDays { get; set; } = 90;

    /// <summary>Simülasyonun aylık özetinin en uzun süresi (ay).</summary>
    public int SimulationMaxMonths { get; set; } = 12;

    /// <summary>Bu aydan sonraki aylık özet "kaba tahmin" (belirsizlik artar).</summary>
    public int ReliableMonths { get; set; } = 3;

    /// <summary>D21: harcama olmadan da eksiye düşülüyorsa, harcama bu tarihi en az bu kadar gün öne çekmedikçe cevap
    /// "Kaldıramazsın" değil "zaten eksiye düşüyorsun" (already_negative).</summary>
    public int AlreadyNegativeMinDays { get; set; } = 7;
}

/// <summary>Tahminin girdileri: hesaplar, düzenli kalemler, kartlar; ufka göre olaylar üretir.</summary>
internal sealed class CashflowContext
{
    public required DateOnly Today { get; init; }
    public required FinancialParameters Parameters { get; init; }
    public required decimal Buffer { get; init; }
    public required List<CashAccount> Accounts { get; init; }
    public required List<RecurringItem> Items { get; init; }
    public required Dictionary<Guid, Guid> ItemAccounts { get; init; }
    public required HashSet<Guid> ItemsOnCard { get; init; }
    public required List<CardState> Cards { get; init; }
    public required List<CardForecastInput> CardInputs { get; init; }
    public required int? PaydayDay { get; init; }
    /// <summary>Bugünkü değişken harcama: hesap (nakitten çıktı) ve kart.</summary>
    public required decimal SpentTodayAccount { get; init; }
    public required decimal SpentTodayCard { get; init; }
    public required List<string> Notes { get; init; }

    public decimal Cash => Accounts.Sum(a => a.Balance);

    public Guid? AccountOf(RecurringItem r) =>
        ItemAccounts.TryGetValue(r.Id, out var id) && Accounts.Any(a => a.Id == id) ? id : null;

    /// <summary>Düzenli kalem olayları: gider tarihi geçmişse (overdue) bugün bir kez; yalnız kartta görülen gider kart tahmininde.</summary>
    public List<CashEvent> RecurringEvents(DateOnly until)
    {
        var events = new List<CashEvent>();
        foreach (var r in Items)
        {
            var account = AccountOf(r);
            var amount = RecurringForecast.AmountOf(r);
            if (r.Direction == "B")
            {
                if (account is null && ItemsOnCard.Contains(r.Id)) continue;
                if (r.NextExpectedDate < Today) events.Add(new CashEvent(Today, account, -amount, "expense", r.Name + " (gecikmiş)", 0, r.Id, r.Type));
                events.AddRange(AccountSources.Occurrences(r, Today, until).Select(d => new CashEvent(d, account, -amount, "expense", r.Name, 0, r.Id, r.Type)));
            }
            else
                events.AddRange(AccountSources.Occurrences(r, Today, until).Select(d => new CashEvent(d, account, amount, "income", r.Name, 0, r.Id, r.Type)));
        }
        return events;
    }

    public List<CardDue> CardDues(DateOnly until) => CardInputs.SelectMany(c => CardForecaster.Dues(c, Today, until)).ToList();

    public static CashEvent EventOf(CardDue d) => new(d.Due, d.PayerAccountId, -d.Total, "card", d.Text, d.Estimated, d.CardId, "card");

    public Payday Payday() => PaydayResolver.Resolve(PaydayDay, Items
        .Where(r => r.Direction == "A" && r.NextExpectedDate is not null)
        .Select(r => new IncomeItem(r.Type, r.Activity, r.PeriodDays, r.NextExpectedDate!.Value, RecurringForecast.AmountOf(r), r.Name, r.DayOfMonth)).ToList(), Today);

    /// <summary>Günlük limit: maaşa kadar düzenli giderler + son ödemesi maaştan önce gelen kartların bilinen tutarı (gün başına göre).</summary>
    public SafeToSpend SafeToSpend(IEnumerable<CashEvent>? extra = null)
    {
        var payday = Payday();
        var last = payday.Until.AddDays(-1);
        var reserved = RecurringEvents(last).Where(e => e.Kind == "expense").Sum(e => -e.Amount)
                       + CardDues(last).Sum(d => d.Known - d.KnownToday)
                       + (extra ?? []).Where(e => e.Date <= last && e.Amount < 0).Sum(e => -e.Amount);
        return SafeToSpendCalculator.Compute(Today, payday, Cash + SpentTodayAccount, reserved, Buffer, SpentTodayAccount + SpentTodayCard);
    }

    /// <summary>Önleyici aktarımın kaynak penceresi için olaylar ufuktan bu kadar ileriye üretilir (D20).</summary>
    private static DateOnly EventsUntil(DateOnly until) => until.AddDays(PreventiveTransferRule.SourceWindowDays);

    /// <summary>Düzenli gelir kalemi var mı (yoksa gelecek gelir tahmine girmez; not ve simülasyon metni).</summary>
    public bool HasRegularIncome => Items.Any(r => r.Direction == "A");

    /// <summary>Yalnız bilinen olaylarla (düzenli kalemler + kartların bilinen tutarı; değişken harcama ve kart tahmini yok).</summary>
    public CashflowResult ProjectKnown(DateOnly until) =>
        CashflowProjector.Project(new CashflowInput(Today, until, Accounts.Select(a => a with { VariableDaily = 0 }).ToList(),
            KnownEvents(EventsUntil(until)).ToList(), Buffer, Parameters));

    /// <summary>Bilinen olaylar: düzenli kalemler + kartların bilinen tutarı.</summary>
    public IEnumerable<CashEvent> KnownEvents(DateOnly until, bool incomes = true) =>
        RecurringEvents(until).Where(e => incomes || e.Kind != "income")
            .Concat(CardDues(until).Where(d => d.Known > 0).Select(d => new CashEvent(d.Due, d.PayerAccountId, -d.Known, "card", d.Text, 0, d.CardId, "card")));

    /// <summary>Bilinen olaylarla, gelir hariç.</summary>
    public CashflowResult ProjectKnownWithoutIncome(DateOnly until) =>
        CashflowProjector.Project(new CashflowInput(Today, until, Accounts.Select(a => a with { VariableDaily = 0 }).ToList(),
            KnownEvents(EventsUntil(until), incomes: false).ToList(), Buffer, Parameters));

    public CashflowResult Project(DateOnly until, IEnumerable<CashEvent>? extra = null) =>
        CashflowProjector.Project(new CashflowInput(Today, until, Accounts,
            RecurringEvents(EventsUntil(until)).Concat(CardDues(EventsUntil(until)).Select(EventOf)).Concat(extra ?? []).ToList(), Buffer, Parameters));
}

internal static class CashflowData
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static async Task<CashflowContext> LoadAsync(IAppDbContext db, Guid userId, DateOnly today, FinancialParameters p,
        CardsOptions cardsOptions, ForecastOptions o, CancellationToken ct)
    {
        var settings = await db.UserSettings.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.SafetyBuffer, x.PaydayDay }).FirstOrDefaultAsync(ct);
        var todayStart = KmhCalculator.StartOf(today);
        var variableSince = KmhCalculator.StartOf(today.AddDays(-o.VariableDays));
        var notes = new List<string>();

        // Hesaplar: TRY vadesiz, son bakiye (KMH limiti nakit sayılmaz).
        var raw = await (
            from a in db.Accounts.AsNoTracking()
            join b in db.Banks on a.HhsKod equals b.HhsKod
            where a.UserId == userId && a.IsActive && a.ParaBirimi == "TRY" && (a.HspTip == null || AccountSources.AccountTypes.Contains(a.HspTip))
            let last = db.BalanceSnapshots.Where(x => x.AccountId == a.Id).OrderByDescending(x => x.BkyZmn).FirstOrDefault()
            where last != null
            select new
            {
                a.Id, a.HhsKod, Name = a.KisaAd ?? a.UrunAdi ?? "Hesap", BankName = b.Name, last!.BkyTtr,
                First = db.Transactions.Where(t => t.AccountId == a.Id).Min(t => (DateTimeOffset?)t.OccurredAt),
            })
            .ToListAsync(ct);
        var ids = raw.Select(a => a.Id).ToList();

        // Değişken harcama (K11): son 90 gün, düzenli kaleme bağlı olmayan, transfer olmayan giden (iadesi düşülmüş) hesap hareketleri.
        var variable = await (
            from t in SpendingScope.AccountRows(db, userId)
            where ids.Contains(t.AccountId) && t.OccurredAt >= variableSince && t.RecurringItemId == null
                  && (t.Direction == "B" || t.RefundOfTransactionId != null)
            select new { t.AccountId, t.OccurredAt, t.Amount, t.Direction, t.CategoryId })
            .ToListAsync(ct);
        variable = variable.Where(v => !SpendingScope.IsTransferCategory(v.CategoryId)).ToList();

        var kmhAccounts = await Kmh.KmhData.KmhAccountsAsync(db, ids, ct);
        var accounts = new List<CashAccount>();
        foreach (var a in raw)
        {
            var rows = variable.Where(v => v.AccountId == a.Id && v.OccurredAt < todayStart).ToList();
            var span = a.First is { } f ? Math.Clamp(today.DayNumber - KmhCalculator.DayOf(f).DayNumber, 0, o.VariableDays) : 0;
            var daily = span == 0 ? 0 : Math.Round(Math.Max(0, rows.Sum(r => r.Direction == "B" ? r.Amount : -r.Amount)) / span, 2, MidpointRounding.AwayFromZero);
            accounts.Add(new CashAccount(a.Id, a.Name, a.BankName, a.HhsKod, a.BkyTtr, kmhAccounts.Contains(a.Id), daily));
        }
        var spentTodayAccount = Math.Max(0, variable.Where(v => v.OccurredAt >= todayStart).Sum(v => v.Direction == "B" ? v.Amount : -v.Amount));

        var items = (await db.RecurringItems.AsNoTracking().Where(r => r.UserId == userId && r.NextExpectedDate != null).ToListAsync(ct))
            .Where(RecurringForecast.Includes).ToList();
        var bothLegs = await OwnTransferLegs.BothLegsVisibleAsync(db, userId, items, ct);
        items = items.Where(r => !bothLegs.Contains(r.Id)).ToList();
        var (itemAccounts, onCard) = await AccountSources.ItemAccountsAsync(db, items.Select(r => r.Id).ToList(), ct);

        // Kartlar: güncel durum, ödeyen hesap, taksit planı, aylık harcama medyanı.
        var cards = (await CardStates.LoadAsync(db, userId, today, p, ct)).Where(c => c.NextStatementDate is not null && c.NextDueDate is not null).ToList();
        var cardIds = cards.Select(c => c.Card.Id).ToList();
        var payers = await AccountSources.CardPayersAsync(db, cardIds, ct);
        var schedules = (await db.CardInstallmentSchedules.AsNoTracking().Where(x => cardIds.Contains(x.CardId) && x.DonemDegeri >= 1)
                .Select(x => new { x.CardId, x.DonemDegeri, x.Amount }).ToListAsync(ct))
            .GroupBy(x => x.CardId).ToDictionary(g => g.Key, g => g.GroupBy(x => x.DonemDegeri).ToDictionary(k => k.Key, k => k.Sum(x => x.Amount)));
        var spendSince = KmhCalculator.StartOf(today.AddDays(-CardSpendEstimator.Window * CardSpendEstimator.Windows));
        var spend = (await (
                from m in SpendingScope.CardRows(db, userId)
                where cardIds.Contains(m.CardId) && (m.SpendingAt ?? m.OccurredAt) >= spendSince && m.InstallmentCount <= 1
                      && (m.Direction == "B" || m.RefundOfCardTransactionId != null)
                select new { m.CardId, At = m.SpendingAt ?? m.OccurredAt, m.Amount, m.Direction, m.CategoryId })
                .ToListAsync(ct))
            .Where(m => !SpendingScope.IsTransferCategory(m.CategoryId)).ToList();
        var firstCardRow = await db.CardTransactions.AsNoTracking().Where(m => cardIds.Contains(m.CardId))
            .GroupBy(m => m.CardId).Select(g => new { g.Key, First = g.Min(m => m.OccurredAt) }).ToDictionaryAsync(x => x.Key, x => x.First, ct);

        // 08 taksit planı yoksa alışverişlerden türetilen (İP5-6 taksit takvimiyle aynı eşleme).
        var derived = await Obligations.InstallmentMap.LoadAsync(db, cards, ct);
        var inputs = new List<CardForecastInput>();
        foreach (var c in cards)
        {
            var rows = spend.Where(m => m.CardId == c.Card.Id)
                .Select(m => new CardSpend(KmhCalculator.DayOf(m.At), m.Direction == "B" ? m.Amount : -m.Amount)).ToList();
            var est = CardSpendEstimator.Estimate(rows, today,
                firstCardRow.TryGetValue(c.Card.Id, out var first) ? KmhCalculator.DayOf(first) : null);
            if (est.Note is { } n) notes.Add($"{c.Name}: {n}");
            if (est.Excluded > 0) notes.Add(string.Format(Tr, "{0}: {1} tek seferlik büyük alışveriş (aylık medyanın 3 katından büyük) ortalamaya girmedi.", c.Name, est.Excluded));
            inputs.Add(new CardForecastInput(c.Card.Id, c.Name, c.BankName, payers.TryGetValue(c.Card.Id, out var payer) && ids.Contains(payer) ? payer : null,
                c.RemainingDebt, c.Statement?.DueDate, c.NextStatementDate!.Value, c.NextDueDate!.Value, c.OpenKnown, c.OpenKnownToday,
                cardsOptions.CutoffInclusiveFor(c.Card.HhsKod),
                schedules.GetValueOrDefault(c.Card.Id) ?? (derived.ByCard.GetValueOrDefault(c.Card.Id) ?? []).Where(m => m.Period >= 1)
                    .GroupBy(m => m.Period).ToDictionary(g => g.Key, g => g.Sum(m => m.I.Amount)), est));
        }

        return new CashflowContext
        {
            Today = today, Parameters = p, Buffer = settings?.SafetyBuffer ?? UserSettings.DefaultSafetyBuffer, Accounts = accounts, Items = items,
            ItemAccounts = itemAccounts, ItemsOnCard = onCard, Cards = cards, CardInputs = inputs, PaydayDay = settings?.PaydayDay,
            SpentTodayAccount = spentTodayAccount, SpentTodayCard = cards.Sum(c => c.OpenKnownToday), Notes = notes,
        };
    }

    public static DateOnly Today(TimeProvider clock) => KmhCalculator.DayOf(clock.GetUtcNow());
}

// ---------------------------------------------------------------- DTO'lar

public sealed record CashAccountDto(Guid AccountId, string Name, string BankName, decimal Balance, bool HasKmh, decimal VariableDaily);

public sealed record AccountBalanceDto(Guid AccountId, decimal Balance);

public sealed record CashDayDto(DateOnly Date, decimal Total, decimal Unattributed, IReadOnlyList<AccountBalanceDto> Accounts);

/// <param name="Estimated">Olayın ortalama kart harcamasından tahmin edilen kısmı.</param>
public sealed record CashEventDto(DateOnly Date, Guid? AccountId, decimal Amount, string Kind, string Label, decimal Estimated);

public sealed record AccountRiskDto(
    Guid AccountId, string Name, string BankName, string Kind, DateOnly FirstNegative, decimal Lowest, DateOnly LowestDate, decimal KmhInterest,
    string Text);

/// <summary>S9: aktarımdaki bir hesabın bakiyeleri; en düşükler seçilen dönemin tahmininden (günlük harcama dahil).</summary>
/// <param name="Role"><c>target</c> ya da <c>source</c>.</param>
/// <param name="LowestWith">Önerilen aktarımların hepsi bugün yapılırsa dönemin en düşüğü.</param>
public sealed record TransferBalanceDto(
    Guid AccountId, string Name, string BankName, string Role, decimal Today, decimal LowestWithout, DateOnly LowestWithoutDate,
    decimal LowestWith, DateOnly LowestWithDate);

/// <summary>
/// Önleyici aktarım (D20): tutar yalnız bilinen olaylarla, hedefte güvenlik payı kalacak şekilde; seçilen döneme bağlı değil (uyarı ve
/// kart ödeme planıyla aynı). Bakiyeler (<see cref="Balances"/>) seçilen dönemin tahmininden, dönem değişince değişebilir.
/// </summary>
/// <param name="Before">D günü: hedefin bilinen olaylarla eksiye düştüğü ilk gün.</param>
/// <param name="Needed">Eksiyi kapatıp güvenlik payını bırakmak için gereken.</param>
/// <param name="Shortfall">Aktarımdan sonra da 0'ın altında kalan kısım (güvenlik payı eksikliği sayılmaz).</param>
public sealed record PreventiveTransferDto(
    Guid AccountId, string AccountName, DateOnly Before, decimal Needed, decimal Amount, decimal Shortfall, IReadOnlyList<PaymentStepDto> Steps,
    string Text, IReadOnlyList<TransferBalanceDto> Balances);

/// <param name="Unattributed">Hesabı bilinmeyen olayların toplamı (hesaplar + dağıtılmamış = toplam).</param>
/// <param name="KnownRisks">Bilinen olaylarla (düzenli + kartın bilinen tutarı) eksiye düşen hesaplar (D20). <paramref name="Risks"/>'ta
/// olup burada olmayan hesabın riski yalnız harcama hızından (değişken harcama, kart tahmini): aktarım önerilmez (8A).</param>
public sealed record ForecastDto(
    DateOnly From, DateOnly To, decimal StartBalance, IReadOnlyList<CashAccountDto> Accounts, IReadOnlyList<CashDayDto> Days,
    IReadOnlyList<CashEventDto> Events, decimal Lowest, DateOnly LowestDate, DateOnly? FirstNegative, IReadOnlyList<AccountRiskDto> Risks,
    IReadOnlyList<PreventiveTransferDto> Transfers, IReadOnlyList<string> Notes, string Explanation, IReadOnlyList<KnownRiskDto> KnownRisks);

public sealed record SafeToSpendDto(
    DateOnly Until, [property: ValuesFrom(typeof(PaydaySource))] string PaydaySource, int Days, decimal CashStartOfDay, decimal Reserved, decimal SafetyBuffer, decimal DailyLimit,
    decimal SpentToday, decimal RemainingToday, decimal Deficit, string Explanation);

internal static class ForecastMap
{
    public static ForecastDto Forecast(CashflowContext c, DateOnly until, CashflowResult r, IEnumerable<CashEvent> events, string explanation,
        IReadOnlyList<string> notes) =>
        new(c.Today, until, c.Cash,
            c.Accounts.Select(a => new CashAccountDto(a.Id, a.Name, a.BankName, a.Balance, a.HasKmh, a.VariableDaily)).ToList(),
            r.Days.Select(d => new CashDayDto(d.Date, d.Total, d.Unattributed,
                d.Accounts.Select(kv => new AccountBalanceDto(kv.Key, kv.Value)).ToList())).ToList(),
            events.Where(e => e.Date <= until).OrderBy(e => e.Date).ThenBy(e => e.Amount)
                .Select(e => new CashEventDto(e.Date, e.AccountId, e.Amount, e.Kind, e.Label, e.Estimated)).ToList(),
            r.Lowest, r.LowestDate, r.FirstNegative, Risks(r), Transfers(r), notes, explanation,
            (r.KnownRisks ?? []).Select(k => new KnownRiskDto(k.AccountId, k.Name, k.FirstNegative, k.Rescued)).ToList());

    public static List<AccountRiskDto> Risks(CashflowResult r) =>
        r.Risks.Select(x => new AccountRiskDto(x.AccountId, x.Name, x.BankName, x.Kind, x.FirstNegative, x.Lowest, x.LowestDate, x.KmhInterest, x.Text)).ToList();

    public static List<PreventiveTransferDto> Transfers(CashflowResult r) =>
        r.Transfers.Select(t => new PreventiveTransferDto(t.AccountId, t.AccountName, t.Before, t.Needed, t.Amount, t.Shortfall,
            t.Steps.Select(s => new PaymentStepDto(s.AccountId, s.AccountName, s.BankName, s.Amount, s.Transfer, s.Text)).ToList(), t.Text,
            (t.Balances ?? []).Select(b => new TransferBalanceDto(b.AccountId, b.Name, b.BankName, b.Role, b.Today, b.LowestWithout,
                b.LowestWithoutDate, b.LowestWith, b.LowestWithDate)).ToList())).ToList();

    public static SafeToSpendDto Safe(SafeToSpend s, Payday payday) =>
        new(s.Until, payday.Source, s.Days, s.CashStartOfDay, s.Reserved, s.SafetyBuffer, s.DailyLimit, s.SpentToday, s.RemainingToday, s.Deficit,
            s.Explanation);
}

// ---------------------------------------------------------------- GET /forecast

public sealed record GetForecastQuery(Guid UserId, int Days = 30) : IRequest<ForecastDto>;

public sealed class GetForecastValidator : AbstractValidator<GetForecastQuery>
{
    public GetForecastValidator() => RuleFor(x => x.Days).Must(d => d is 30 or 60 or 90).WithMessage("days 30, 60 ya da 90 olmalı.");
}

public sealed class GetForecastHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<CardsOptions> cards, IOptions<ForecastOptions> options)
    : IRequestHandler<GetForecastQuery, ForecastDto>
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Düzenli gelir kalemi yokken (serbest çalışan gibi) gelecek gelir tahmine girmez.</summary>
    public const string NoIncomeNote = "Düzenli gelir bulunamadı; gelecek gelirler tahmine girmedi.";

    public async Task<ForecastDto> Handle(GetForecastQuery request, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var c = await CashflowData.LoadAsync(db, request.UserId, today, p, cards.Value, options.Value, ct);
        var until = today.AddDays(request.Days);
        var r = c.Project(until);
        var events = c.RecurringEvents(until).Concat(c.CardDues(until).Select(CashflowContext.EventOf));

        var explanation = string.Format(Tr,
            "Başlangıç: TL vadesiz hesapların bakiyesi {0:N2} TL (KMH limiti nakit sayılmaz). Düzenli gelir ve giderler beklenen günlerinde; "
            + "kart ekstreleri tam ödenir varsayıldı (kartı son ödeyen hesaptan); değişken harcama son {1} günün günlük ortalaması ({2:N2} TL/gün). "
            + "En düşük toplam {3:N2} TL ({4:dd.MM.yyyy}).", c.Cash, options.Value.VariableDays, c.Accounts.Sum(a => a.VariableDaily), r.Lowest, r.LowestDate);
        if (r.FirstNegative is { } neg) explanation += string.Format(Tr, " Toplam {0:dd.MM.yyyy} tarihinde eksiye düşüyor.", neg);
        IReadOnlyList<string> notes = c.HasRegularIncome ? c.Notes : [NoIncomeNote, .. c.Notes];
        return ForecastMap.Forecast(c, until, r, events, explanation, notes);
    }
}

// ---------------------------------------------------------------- GET /safe-to-spend

public sealed record GetSafeToSpendQuery(Guid UserId) : IRequest<SafeToSpendDto>;

public sealed class GetSafeToSpendHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<CardsOptions> cards, IOptions<ForecastOptions> options)
    : IRequestHandler<GetSafeToSpendQuery, SafeToSpendDto>
{
    public async Task<SafeToSpendDto> Handle(GetSafeToSpendQuery request, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var c = await CashflowData.LoadAsync(db, request.UserId, today, p, cards.Value, options.Value, ct);
        return ForecastMap.Safe(c.SafeToSpend(), c.Payday());
    }
}

// ---------------------------------------------------------------- POST /simulate/expense

public static class SimulationTypes
{
    public const string OneOff = "one_off", Monthly = "monthly", Installment = "installment";
    public static readonly string[] All = [OneOff, Monthly, Installment];
}

/// <param name="Amount">Tek seferlik/aylıkta her ödemenin tutarı; taksitte toplam tutar (vade farkı dahil, kullanıcıdan).</param>
public sealed record SimulateExpenseCommand(
    Guid UserId, decimal Amount, string Type, int? Installments, DateOnly? StartDate, Guid? CardId, Guid? AccountId) : IRequest<SimulationDto>;

public sealed class SimulateExpenseValidator : AbstractValidator<SimulateExpenseCommand>
{
    public SimulateExpenseValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(100_000_000);
        RuleFor(x => x.Type).Must(t => SimulationTypes.All.Contains(t)).WithMessage("type one_off, monthly ya da installment olmalı.");
        RuleFor(x => x.Installments).NotNull().InclusiveBetween(1, 36).When(x => x.Type == SimulationTypes.Installment);
        RuleFor(x => x.Installments).Null().When(x => x.Type != SimulationTypes.Installment).WithMessage("installments yalnız taksitte.");
        RuleFor(x => x).Must(x => x.CardId is null || x.AccountId is null).WithMessage("cardId ve accountId birlikte verilemez.");
    }
}

/// <param name="KnownRisks">Bilinen olaylarla eksiye düşen hesaplar (D20) ve aktarımla kurtarılıp kurtarılamadığı (günlük ufuk içinde).</param>
public sealed record SimulationScenarioDto(
    decimal Lowest, DateOnly LowestDate, DateOnly? FirstNegative, decimal DailyLimit, decimal Deficit, IReadOnlyList<AccountRiskDto> Risks,
    IReadOnlyList<KnownRiskDto> KnownRisks);

/// <param name="Rescued">Başka hesaptan önerilen aktarımla 0'ın altında kalan kısım yok.</param>
public sealed record KnownRiskDto(Guid AccountId, string Name, DateOnly FirstNegative, bool Rescued);

/// <param name="Reliability"><c>estimate</c> (ilk 3 ay) ya da <c>rough</c> (4–12. ay, kaba tahmin).</param>
/// <param name="Risky">Ayın en düşük toplam bakiyesi (harcamayla) güvenli tamponun altında.</param>
/// <param name="RiskyBefore">Harcama olmadan da ayın en düşüğü güvenli tamponun altında.</param>
public sealed record SimulationMonthDto(
    int Year, int Month, string Reliability, decimal LowestBefore, decimal LowestAfter, decimal Expense, bool Risky, bool RiskyBefore);

/// <summary>Simülasyon cevabı (<c>SimulationDto.verdict</c>); öncelik sırası: cannot → strained → already_negative → can.</summary>
public static class SimulationVerdict
{
    public const string Cannot = "cannot", Strained = "strained", AlreadyNegative = "already_negative", Can = "can";
}

/// <summary>Cevabın gerekçesi (<c>SimulationDto.verdictReason</c>).</summary>
public static class SimulationVerdictReason
{
    /// <summary>Kart limiti yetmiyor ya da uygun kart yok (sonuç hesaplanmadı).</summary>
    public const string CardLimit = "card_limit";
    /// <summary>Toplam harcama yüzünden ilk kez eksiye düşüyor.</summary>
    public const string TotalNegative = "total_negative";
    /// <summary>Toplam zaten eksiye düşüyordu; harcama tarihi öne çekiyor.</summary>
    public const string TotalEarlier = "total_earlier";
    /// <summary>Bir hesap eksiye düşüyor, başka hesaptan aktarımla kapatılamıyor.</summary>
    public const string AccountUnrescuable = "account_unrescuable";
    /// <summary>Bir hesap eksiye düşüyor, aktarımla kapatılabilir.</summary>
    public const string AccountTransfer = "account_transfer";
    /// <summary>Yalnız güvenlik payı bozuluyor (tahmin aylarında ya da günlük limitte).</summary>
    public const string Buffer = "buffer";
    /// <summary>Yalnız kaba tahmin aylarında güvenlik payının altı.</summary>
    public const string RoughMonths = "rough_months";
    /// <summary>Harcama olmadan da toplam eksiye düşüyor; harcama tarihi öne çekmiyor.</summary>
    public const string AlreadyNegative = "already_negative";
    public const string None = "none";
}

/// <param name="Status"><c>ok</c> ya da <c>card_limit_insufficient</c> (sonuç hesaplanmadı).</param>
/// <param name="Card">Kullanılan kart (verilen ya da önerilen) ve gerekçe.</param>
/// <param name="Verdict">Cevap: <see cref="SimulationVerdict"/>.</param>
/// <param name="VerdictReason">Gerekçe kodu: <see cref="SimulationVerdictReason"/>.</param>
/// <param name="VerdictText">Cevabın Türkçe cümlesi (aynen gösterilir).</param>
public sealed record SimulationDto(
    string Status, [property: ValuesFrom(typeof(SimulationTypes))] string Type, decimal Amount, int? Installments, DateOnly StartDate, CardChoiceDto? Card, string? CardReason,
    IReadOnlyList<CashEventDto> Payments, SimulationScenarioDto? Before, SimulationScenarioDto? After, decimal LowestChange,
    IReadOnlyList<SimulationMonthDto> Months, IReadOnlyList<string> RiskyMonths, IReadOnlyList<string> Notes, string Explanation,
    [property: ValuesFrom(typeof(SimulationVerdict))] string Verdict, [property: ValuesFrom(typeof(SimulationVerdictReason))] string VerdictReason,
    string VerdictText);

/// <summary>Simülasyon cevabı (W6 kararı 29.12.2026); saf, sınırları birim testli.</summary>
public static class SimulationVerdicts
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="minEarlierDays">D21: zaten eksiye düşülüyorsa "Kaldıramazsın" için harcamanın tarihi öne çekmesi gereken en az gün.</param>
    public static (string Verdict, string Reason, string Text) Decide(SimulationScenarioDto b, SimulationScenarioDto a,
        IReadOnlyList<SimulationMonthDto> months, bool hasRegularIncome, decimal buffer, int minEarlierDays = 7)
    {
        // 1) Kaldıramazsın: toplam harcama yüzünden ilk kez ya da (D21) en az minEarlierDays gün daha erken eksiye düşüyor.
        if (a.FirstNegative is { } an && b.FirstNegative is null)
            return (SimulationVerdict.Cannot, SimulationVerdictReason.TotalNegative,
                string.Format(Tr, "Kaldıramazsın: bu harcamayla toplam bakiyen {0:dd.MM.yyyy} tarihinde eksiye düşüyor.", an));
        if (a.FirstNegative is { } ae && b.FirstNegative is { } be && be.DayNumber - ae.DayNumber >= minEarlierDays)
            return (SimulationVerdict.Cannot, SimulationVerdictReason.TotalEarlier,
                string.Format(Tr, "Kaldıramazsın: toplam bakiyen harcama olmadan {0:dd.MM.yyyy}, bu harcamayla {1:dd.MM.yyyy} tarihinde eksiye düşüyor.", be, ae));
        // Harcamanın getirdiği ya da öne çektiği hesap riski.
        // D21: toplam harcamasız da eksiye düşüyorsa, aynı günkü hesap riskinin yalnız "kurtarılamaz"a dönmesi (aktarım toplamın eksi
        // olduğu güne denk geldiği için) harcamanın getirdiği risk sayılmaz; hesabı daha erken eksiye düşürmesi sayılır.
        var alreadyNegative = b.FirstNegative is not null;
        bool New(KnownRiskDto r) => b.KnownRisks.FirstOrDefault(x => x.AccountId == r.AccountId) is not { } old
                                    || r.FirstNegative < old.FirstNegative || (old.Rescued && !r.Rescued && !alreadyNegative);
        if (a.KnownRisks.FirstOrDefault(r => !r.Rescued && New(r)) is { } u)
            return (SimulationVerdict.Cannot, SimulationVerdictReason.AccountUnrescuable,
                string.Format(Tr, "Kaldıramazsın: {0} {1:dd.MM.yyyy} tarihinde eksiye düşüyor ve başka hesaplarında aktaracak kadar para yok.", u.Name, u.FirstNegative));

        // 2) Zorlanırsın: aktarımla kurtarılan hesap, güvenlik payı, yalnız kaba tahmin ayları.
        if (a.KnownRisks.FirstOrDefault(r => r.Rescued && New(r)) is { } t)
            return (SimulationVerdict.Strained, SimulationVerdictReason.AccountTransfer,
                string.Format(Tr, "Zorlanırsın: {0} {1:dd.MM.yyyy} tarihinde eksiye düşüyor; başka hesabından aktarımla kapatılabilir.", t.Name, t.FirstNegative));
        var newly = months.Where(m => m.Risky && !m.RiskyBefore).ToList();
        if (newly.FirstOrDefault(m => m.Reliability == "estimate") is { } m0)
            return (SimulationVerdict.Strained, SimulationVerdictReason.Buffer,
                string.Format(Tr, "Zorlanırsın: {0} ayında bakiyen güvenlik payının ({1:N2} TL) altına iniyor.", MonthName(m0), buffer));
        if (a.Deficit > 0 && b.Deficit == 0)
            return (SimulationVerdict.Strained, SimulationVerdictReason.Buffer,
                string.Format(Tr, "Zorlanırsın: ödemelerden sonra güvenlik payının {0:N2} TL'si kalmıyor; bugünkü günlük limitin sıfıra iniyor.", a.Deficit));
        if (newly.Count > 0)
            return (SimulationVerdict.Strained, SimulationVerdictReason.RoughMonths,
                string.Format(Tr, "Zorlanırsın: {0} (kaba tahmin) bakiyen güvenlik payının altına inebilir.", string.Join(", ", newly.Select(MonthName))));

        // 3) Zaten eksiye düşüyorsun: harcama tarihi öne çekmiyor ya da (D21) minEarlierDays günden az öne çekiyor.
        if (b.FirstNegative is { } bn)
        {
            var an2 = a.FirstNegative ?? bn;
            var earlier = bn.DayNumber - an2.DayNumber;
            var text = string.Format(Tr, "Bu harcama olmadan da toplam bakiyen {0:dd.MM.yyyy} tarihinde eksiye düşüyor; harcamayla {1:dd.MM.yyyy}. {2}",
                bn, an2, earlier > 0 ? $"Harcama bu tarihi yalnız {earlier} gün öne çekiyor." : "Harcama bu tarihi öne çekmiyor.");
            if (!hasRegularIncome) text += " Düzenli gelir bulunamadığı için gelecek gelirlerin hesaba katılmadı.";
            return (SimulationVerdict.AlreadyNegative, SimulationVerdictReason.AlreadyNegative, text);
        }

        // 4) Kaldırırsın.
        return (SimulationVerdict.Can, SimulationVerdictReason.None,
            string.Format(Tr, "Kaldırırsın: tahmin boyunca bakiyen güvenlik payının ({0:N2} TL) üstünde kalıyor.", buffer));
    }

    private static string MonthName(SimulationMonthDto m) => new DateOnly(m.Year, m.Month, 1).ToString("MMMM yyyy", Tr);
}

/// <summary>
/// Yeni harcamanın etkisi (İP5-5): hiçbir şey kaydetmez, aynı istek aynı sonucu verir. Kartla ödenen harcama nakitten o dönemin son
/// ödeme gününde düşer; taksitte kart verilmemişse İP5-3 önerisinin ilk kartı. Günlük ufuk 90 gün, aylık özet en çok 12 ay.
/// </summary>
public sealed class SimulateExpenseHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<CardsOptions> cards, IOptions<ForecastOptions> options)
    : IRequestHandler<SimulateExpenseCommand, SimulationDto>
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<SimulationDto> Handle(SimulateExpenseCommand r, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var start = r.StartDate ?? today;
        if (start < today || start > today.AddDays(365))
            throw AppProblemException.BadRequest("invalid_date", "Başlangıç tarihi bugün ile bir yıl sonrası arasında olmalı.");
        var o = options.Value;
        var co = cards.Value;
        var p = await parameters.GetForUserAsync(r.UserId, today, ct);
        var c = await CashflowData.LoadAsync(db, r.UserId, today, p, co, o, ct);
        var notes = new List<string>();
        var n = r.Type == SimulationTypes.Installment ? r.Installments!.Value : 1;

        if (r.AccountId is { } aid && c.Accounts.All(a => a.Id != aid))
            throw AppProblemException.NotFound("account_not_found", "Hesap bulunamadı (yalnız TL vadesiz hesaplar).");

        // Ödeme kaynağı: verilen kart, taksitte kart yoksa İP5-3 önerisi, değilse nakit.
        CardState? card = null;
        CardChoiceDto? choice = null;
        string? reason = null;
        var total = r.Amount; // taksitte de limitten toplam düşer
        if (r.CardId is { } cid || r.Type == SimulationTypes.Installment)
        {
            var states = (await CardStates.LoadAsync(db, r.UserId, today, p, ct)).Where(s => s.Card.AltKartTipi != "S").ToList();
            var options2 = states.Select(s => new CardOption(s.Card.Id, s.Name, s.BankName, s.NextStatementDate, s.NextDueDate, s.CreditLimit,
                s.AvailableLimit, s.LimitSource, s.Overdue, co.CutoffInclusiveFor(s.Card.HhsKod))).ToList();
            if (r.CardId is { } given && options2.All(x => x.CardId != given))
                throw AppProblemException.NotFound("card_not_found", "Kredi kartı bulunamadı.");
            var candidates = r.CardId is { } only ? options2.Where(x => x.CardId == only).ToList() : options2;
            var rec = CardRecommender.Recommend(candidates, total, start, co.UtilizationThreshold);
            var picked = rec.Recommended;
            if (picked is null)
            {
                var why = rec.Excluded.FirstOrDefault()?.Reason ?? "uygun kredi kartı yok";
                var cardText = string.Format(Tr, "Kart limiti yetmiyor ya da kart uygun değil: {0}.", why);
                return new SimulationDto("card_limit_insufficient", r.Type, r.Amount, r.Installments, start, null, null, [], null, null, 0, [], [], notes,
                    cardText, SimulationVerdict.Cannot, SimulationVerdictReason.CardLimit, "Kaldıramazsın: " + cardText);
            }
            card = states.Single(s => s.Card.Id == picked.Card.CardId);
            reason = picked.Reason;
            choice = new CardChoiceDto(card.Card.Id, card.BankName, card.Name, card.Card.SonNo, picked.StatementDate, picked.DueDate,
                picked.InterestFreeDays, picked.Card.AvailableLimit!.Value, picked.Card.LimitSource, picked.LimitAfter, picked.UtilizationAfter,
                picked.HighUtilization, picked.Reason, picked.Notes);
            if (r.Type == SimulationTypes.Installment)
                notes.Add("Taksitte toplam tutar girdiğiniz değerdir (vade farkı varsa dahil edin); otomatik vade farkı eklenmez.");
        }

        var months = r.Type switch
        {
            SimulationTypes.OneOff => o.ReliableMonths,
            SimulationTypes.Monthly => o.SimulationMaxMonths,
            _ => Math.Clamp(n, o.ReliableMonths, o.SimulationMaxMonths),
        };
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthlyEnd = monthStart.AddMonths(months).AddDays(-1);
        var dailyEnd = today.AddDays(o.SimulationDays);
        var until = monthlyEnd > dailyEnd ? monthlyEnd : dailyEnd;

        // Liste ve aylar eskisi gibi (aylık harcama ufukta kesilir, taksitlerin hepsi); projeksiyona önleyici aktarımın kaynak
        // penceresine kadar olanlar da girer (D20).
        var payments = Payments(r, start, n, card, co, c, until);
        var allPayments = Payments(r, start, n, card, co, c, until.AddDays(PreventiveTransferRule.SourceWindowDays));
        var before = c.Project(until);
        var after = c.Project(until, allPayments);
        var safeBefore = c.SafeToSpend();
        var safeAfter = c.SafeToSpend(payments);

        SimulationScenarioDto Scenario(CashflowResult x, SafeToSpend s)
        {
            var daily = x.Days.Where(d => d.Date <= dailyEnd).ToList();
            var low = daily.MinBy(d => d.Total)!;
            var risks = ForecastMap.Risks(x).Where(k => k.FirstNegative <= dailyEnd).ToList();
            var known = (x.KnownRisks ?? []).Where(k => k.FirstNegative <= dailyEnd)
                .Select(k => new KnownRiskDto(k.AccountId, k.Name, k.FirstNegative, k.Rescued)).ToList();
            return new SimulationScenarioDto(low.Total, low.Date, daily.FirstOrDefault(d => d.Total < 0)?.Date, s.DailyLimit, s.Deficit, risks, known);
        }

        var b = Scenario(before, safeBefore);
        var a = Scenario(after, safeAfter);
        var monthRows = new List<SimulationMonthDto>();
        var risky = new List<string>();
        for (var k = 0; k < months; k++)
        {
            var m = monthStart.AddMonths(k);
            var end = m.AddMonths(1).AddDays(-1);
            bool In(DateOnly d) => d >= m && d <= end;
            var lowB = before.Days.Where(d => In(d.Date)).Min(d => d.Total);
            var lowA = after.Days.Where(d => In(d.Date)).Min(d => d.Total);
            var expense = payments.Where(e => In(e.Date)).Sum(e => -e.Amount);
            var isRisky = lowA < c.Buffer;
            monthRows.Add(new SimulationMonthDto(m.Year, m.Month, k < o.ReliableMonths ? "estimate" : "rough", lowB, lowA, expense, isRisky,
                lowB < c.Buffer));
            if (isRisky) risky.Add(m.ToString("MMMM yyyy", Tr));
        }
        if (months > o.ReliableMonths)
            notes.Add($"İlk {o.ReliableMonths} ay tahmin, sonraki aylar kaba tahmin: yalnız düzenli kalemler, taksitler ve medyan değişken harcama.");

        var change = a.Lowest - b.Lowest;
        var explanation = string.Format(Tr, "{0} sonrası en düşük bakiye {1:N2} TL → {2:N2} TL; günlük limit {3:N2} TL → {4:N2} TL.",
            Describe(r, n, card), b.Lowest, a.Lowest, b.DailyLimit, a.DailyLimit);
        if (a.FirstNegative is { } neg && b.FirstNegative != neg)
            explanation += string.Format(Tr, " Toplam {0:dd.MM.yyyy} tarihinde eksiye düşüyor.", neg);
        if (risky.Count > 0) explanation += " Riskli aylar: " + string.Join(", ", risky) + ".";
        if (reason is not null) explanation += " Kart: " + reason;

        var (verdict, why2, verdictText) = SimulationVerdicts.Decide(b, a, monthRows, c.HasRegularIncome, c.Buffer, options.Value.AlreadyNegativeMinDays);
        return new SimulationDto("ok", r.Type, r.Amount, r.Installments, start, choice, reason,
            payments.OrderBy(e => e.Date).Select(e => new CashEventDto(e.Date, e.AccountId, e.Amount, e.Kind, e.Label, 0)).ToList(),
            b, a, change, monthRows, risky, notes, explanation, verdict, why2, verdictText);
    }

    private static string Describe(SimulateExpenseCommand r, int n, CardState? card) => r.Type switch
    {
        SimulationTypes.Installment => string.Format(Tr, "{0:N2} TL, {1} taksit ({2})", r.Amount, n, card?.Name),
        SimulationTypes.Monthly => string.Format(Tr, "Aylık {0:N2} TL{1}", r.Amount, card is null ? "" : $" ({card.Name})"),
        _ => string.Format(Tr, "Tek seferlik {0:N2} TL{1}", r.Amount, card is null ? "" : $" ({card.Name})"),
    };

    /// <summary>Nakitten çıkış günleri: kartla ödenirse ilgili dönemin son ödemesinde (kesim günü kuralı İP5-3), değilse harcama günü.</summary>
    private static List<CashEvent> Payments(SimulateExpenseCommand r, DateOnly start, int n, CardState? card, CardsOptions co,
        CashflowContext c, DateOnly until)
    {
        var events = new List<CashEvent>();
        if (card is null)
        {
            var account = r.AccountId;
            if (r.Type == SimulationTypes.Monthly)
                for (var k = 0; ; k++)
                {
                    var d = CardRecommender.AddMonths(start, k, start.Day);
                    if (d > until) break;
                    events.Add(new CashEvent(d, account, -r.Amount, "simulated", "Simülasyon: aylık harcama"));
                }
            else events.Add(new CashEvent(start, account, -r.Amount, "simulated", "Simülasyon: tek seferlik harcama"));
            return events;
        }

        var input = c.CardInputs.First(x => x.CardId == card.Card.Id);
        var inclusive = co.CutoffInclusiveFor(card.Card.HhsKod);
        var gap = input.NextDue.DayNumber - input.NextStatement.DayNumber;
        DateOnly DueOf(int period) => CardRecommender.AddMonths(input.NextStatement, period, input.NextStatement.Day).AddDays(gap);
        if (r.Type == SimulationTypes.Installment)
        {
            var (k0, _) = CardForecaster.PeriodOf(input.NextStatement, input.NextDue, inclusive, start);
            var per = Math.Round(r.Amount / n, 2, MidpointRounding.AwayFromZero);
            for (var j = 0; j < n; j++)
            {
                var x = j == n - 1 ? r.Amount - per * (n - 1) : per;
                events.Add(new CashEvent(DueOf(k0 + j), input.PayerAccountId, -x, "simulated", $"Simülasyon: {card.Name} taksit {j + 1}/{n}"));
            }
        }
        else if (r.Type == SimulationTypes.Monthly)
            for (var k = 0; ; k++)
            {
                var d = CardRecommender.AddMonths(start, k, start.Day);
                if (d > until) break;
                events.Add(new CashEvent(CardForecaster.PeriodOf(input.NextStatement, input.NextDue, inclusive, d).Due, input.PayerAccountId,
                    -r.Amount, "simulated", $"Simülasyon: {card.Name} aylık harcama ({d:dd.MM.yyyy})"));
            }
        else
            events.Add(new CashEvent(CardForecaster.PeriodOf(input.NextStatement, input.NextDue, inclusive, start).Due, input.PayerAccountId,
                -r.Amount, "simulated", $"Simülasyon: {card.Name} ile harcama ({start:dd.MM.yyyy})"));
        return events;
    }
}
