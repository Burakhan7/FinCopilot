using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Recurring;
using FinCopilot.Application.Rules;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Cards;

/// <summary>Kart önerisi ve ödeme planı (İP5-3). Bölüm: <c>Cards</c>.</summary>
public sealed class CardsOptions
{
    public const string SectionName = "Cards";

    /// <summary>Kesim günü yapılan harcama bu döneme girer mi (22.12.2026: evet; bankaya göre değişebilir, doğrulanmalı).</summary>
    public bool CutoffInclusive { get; set; } = true;

    /// <summary>Banka koduna göre istisna (ör. <c>"9002": false</c>).</summary>
    public Dictionary<string, bool> CutoffInclusiveByBank { get; set; } = [];

    /// <summary>Harcamadan sonra bu kullanım oranını aşan kart elenmez, sona konur.</summary>
    public decimal UtilizationThreshold { get; set; } = CardRecommender.DefaultUtilizationThreshold;

    public bool CutoffInclusiveFor(string hhsKod) => CutoffInclusiveByBank.TryGetValue(hhsKod, out var v) ? v : CutoffInclusive;
}

/// <summary>
/// Bir kredi kartının güncel durumu; kart döngüleri (<c>/cards/cycles</c>), öneri, ödeme planı, nakit akışı ve uyarılar
/// bunu okur (kalan borç, limit ve faiz tek yerde).
/// </summary>
/// <param name="RemainingDebt">Kalan ekstre borcu: 08 <c>kalanEkstreBorcu</c>, yoksa ekstre borcu − ekstreden sonra karta gelen ödemeler.</param>
/// <param name="RemainingDebtSource"><c>bank</c> / <c>calculated</c>; ekstre yoksa null.</param>
/// <param name="RemainingMinPaymentSource"><c>bank</c> / <c>calculated</c>; ekstre yoksa null.</param>
/// <param name="NextDatesSource"><c>bank</c> (kartın güncel 08 tarihleri) / <c>calculated</c> (son ekstreden); ikisi de yoksa null.</param>
/// <param name="UpcomingDueDate">Son ekstrenin son ödemesi (bugün ya da sonra ve kalan borç varsa), değilse sıradaki dönemin.</param>
/// <param name="InterestIfMinPaid">Yalnız asgari ödenirse tahmini faiz: (kalan borç − kalan asgari) üzerinden.</param>
/// <param name="OpenKnown">Açık dönemin bilinen borcu: dönem içi hareket (08, yoksa satırlar; kart ödemeleri hariç) + bekleyen provizyon.</param>
/// <param name="OpenKnownToday">Bunun bugünkü (TR) harcaması.</param>
internal sealed record CardState(
    Card Card, string BankName, string Name, CardStatement? Statement, CardCycle? Cycle, decimal RemainingDebt, decimal RemainingMinPayment,
    bool Overdue, DateOnly? NextStatementDate, DateOnly? NextDueDate, decimal? CreditLimit, decimal? AvailableLimit, string LimitSource,
    decimal OpenKnown = 0, decimal OpenKnownToday = 0, string? RemainingDebtSource = null, string? RemainingMinPaymentSource = null,
    string? NextDatesSource = null, DateOnly? UpcomingDueDate = null, InterestEstimate? InterestIfMinPaid = null)
{
    public bool IsVirtual => Card.AltKartTipi == "S";
}

internal static class CardStates
{
    public static async Task<List<CardState>> LoadAsync(IAppDbContext db, Guid userId, DateOnly today, FinancialParameters p, CancellationToken ct)
    {
        var cards = await (
            from c in db.Cards.AsNoTracking()
            join b in db.Banks on c.HhsKod equals b.HhsKod
            where c.UserId == userId && c.IsActive && c.KartTipi == "K"
            select new { Card = c, BankName = b.Name })
            .ToListAsync(ct);
        if (cards.Count == 0) return [];
        var ids = cards.Select(c => c.Card.Id).ToList();

        var statements = (await db.CardStatements.AsNoTracking().Where(s => ids.Contains(s.CardId)).ToListAsync(ct))
            .GroupBy(s => s.CardId).ToDictionary(g => g.Key, g => g.MaxBy(s => s.StatementDate)!);
        var since = TurkeyTime.StartOfDay(new DateTimeOffset(today.AddDays(-62).ToDateTime(TimeOnly.MinValue), TurkeyTime.Offset));
        var rows = await db.CardTransactions.AsNoTracking()
            .Where(m => ids.Contains(m.CardId) && m.OccurredAt >= since && m.Status != CardTransactionStatus.Cancelled
                        && m.Status != CardTransactionStatus.Settled)
            .Select(m => new { m.CardId, m.OccurredAt, m.Amount, m.Direction, m.Mcc, m.DescriptionRaw, m.IsProvisional, m.Status, m.RefundOfCardTransactionId, m.InstallmentCount })
            .ToListAsync(ct);

        var schedules = (await db.CardInstallmentSchedules.AsNoTracking().Where(x => ids.Contains(x.CardId) && x.DonemDegeri >= 1)
                .Select(x => new { x.CardId, x.Amount }).ToListAsync(ct))
            .GroupBy(x => x.CardId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        var result = new List<CardState>();
        foreach (var x in cards)
        {
            var c = x.Card;
            statements.TryGetValue(c.Id, out var s);
            var mine = rows.Where(r => r.CardId == c.Id).ToList();
            var pending = mine.Where(r => r.IsProvisional && r.Status == CardTransactionStatus.Pending && r.Direction == "B").Sum(r => r.Amount);

            CardCycle? cycle = null;
            decimal remainingDebt = 0, remainingMin = 0;
            var overdue = false;
            string? debtSource = null, minSource = null;
            if (s is not null)
            {
                cycle = CardCycleCalculator.Calculate(new StatementInfo(s.StatementDate, s.DueDate, s.PeriodDebt, s.MinPayment, s.CreditLimit,
                    s.UsedLimit, s.NextStatementDate, s.NextDueDate, s.RemainingDebt, s.RemainingMinPayment), p, today);
                var statementEnd = new DateTimeOffset(s.StatementDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TurkeyTime.Offset);
                // Bankanın kalan değerleri yoksa: ekstreden sonra karta gelen ödemeler (MCC'siz, iade olmayan A) düşülür.
                var paid = mine.Where(r => r.OccurredAt >= statementEnd && r.RefundOfCardTransactionId is null
                                           && CardPaymentRules.CardRowMayBePayment(r.Direction, r.Mcc, r.DescriptionRaw)).Sum(r => r.Amount);
                var debt = Math.Max(0, s.PeriodDebt);
                remainingDebt = s.RemainingDebt is { } rd ? Math.Clamp(rd, 0, debt) : Math.Max(0, debt - paid);
                remainingMin = Math.Min(remainingDebt, s.RemainingMinPayment is { } rm ? Math.Max(0, rm) : Math.Max(0, cycle.MinPayment - paid));
                overdue = s.DueDate < today && remainingMin > 0;
                debtSource = s.RemainingDebt is null ? "calculated" : "bank";
                minSource = s.RemainingMinPayment is null ? "calculated" : "bank";
            }

            // Sıradaki kesim: kartın güncel 08 değeri tutarlıysa o, değilse son ekstreden hesaplanan.
            var bankDates = c.NextStatementDate is { } ns && c.NextDueDate is { } nd && nd > ns && (s is null || ns > s.StatementDate);
            var nextStatement = bankDates ? c.NextStatementDate : cycle?.NextStatementDate;
            var nextDue = bankDates ? c.NextDueDate : cycle?.NextDueDate;
            var datesSource = bankDates ? "bank" : cycle is null ? null : "calculated";
            DateOnly? upcoming = s is not null && s.DueDate >= today && remainingDebt > 0 ? s.DueDate : nextDue;
            var interestIfMinPaid = s is null || cycle is null ? null
                : CardCycleCalculator.Interest(remainingDebt - remainingMin, s.PeriodDebt, s.StatementDate, cycle.NextStatementDate, p);

            var limit = c.CreditLimit ?? s?.CreditLimit;
            // Dönem içi: son kesimden sonraki kesin hareketler (kart ödemeleri kalan ekstre borcunu düşer, buraya girmez).
            // Dönem içi hareketin kalan borcu, kalanToplamTaksitTutari'nın bu dönemin taksitini içerip içermediği
            // spesifikasyonda yazmıyor (doğrulanmalı; Mock: dönem içi yalnız son kesimden sonraki, taksit toplamı bu dönem dahil).
            var periodStart = s is null ? DateTimeOffset.MinValue
                : new DateTimeOffset(s.StatementDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TurkeyTime.Offset);
            var periodRows = mine.Where(r => r.OccurredAt >= periodStart && !r.IsProvisional && r.Status == CardTransactionStatus.Posted
                                             && !(r.RefundOfCardTransactionId is null && CardPaymentRules.CardRowMayBePayment(r.Direction, r.Mcc, r.DescriptionRaw)))
                .ToList();
            var movement = Math.Max(0, c.PeriodMovementTotal is { } pm ? -pm : periodRows.Sum(r => r.Direction == "B" ? r.Amount : -r.Amount));
            var todayStart = TurkeyTime.StartOfDay(new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TurkeyTime.Offset));
            var spentToday = mine.Where(r => r.OccurredAt >= todayStart && r.Direction == "B" && r.OccurredAt >= periodStart
                                             && (r.Status == CardTransactionStatus.Posted || r.IsProvisional)).Sum(r => r.Amount);
            decimal? available;
            string source;
            if (c.AvailableLimit is { } bankAvailable)
                (available, source) = (bankAvailable, "bank"); // provizyonlar dahil; ayrıca düşülmez (22.12.2026)
            else if (limit is { } l)
            {
                // Yedek: toplam limit − (kalan ekstre borcu + dönem içi hareket + bekleyen provizyon + ileriki dönem taksitleri).
                var currentInstallments = periodRows.Where(r => r.InstallmentCount > 1 && r.Direction == "B").Sum(r => r.Amount);
                var futureInstallments = s?.RemainingInstallments is { } ri
                    ? Math.Max(0, ri - currentInstallments)
                    : schedules.GetValueOrDefault(c.Id);
                (available, source) = (l - (remainingDebt + movement + pending + futureInstallments), "calculated");
            }
            else (available, source) = (null, "calculated");

            result.Add(new CardState(c, x.BankName, c.UrunAdi ?? "Kredi kartı", s, cycle, remainingDebt, remainingMin, overdue,
                nextStatement, nextDue, limit, available, source, movement + pending, Math.Min(movement + pending, spentToday),
                debtSource, minSource, datesSource, upcoming, interestIfMinPaid));
        }
        return result;
    }
}

// ---------------------------------------------------------------- kart önerisi

public sealed record CardChoiceDto(
    Guid CardId, string BankName, string CardName, string? SonNo, DateOnly StatementDate, DateOnly DueDate, int InterestFreeDays,
    decimal AvailableLimit, string LimitSource, decimal LimitAfter, decimal UtilizationAfter, bool HighUtilization,
    string Reason, IReadOnlyList<string> Notes);

public sealed record CardExclusionDto(Guid CardId, string BankName, string CardName, string? SonNo, string Reason);

public sealed record CardRecommendationDto(
    decimal Amount, DateOnly Date, int? Installments, CardChoiceDto? Recommended, IReadOnlyList<CardChoiceDto> Alternatives,
    IReadOnlyList<CardExclusionDto> Excluded, string Explanation);

/// <param name="Amount">Harcamanın toplam tutarı (taksitlide de; limitten toplam düşer).</param>
public sealed record RecommendCardQuery(Guid UserId, decimal Amount, DateOnly? Date, int? Installments) : IRequest<CardRecommendationDto>;

public sealed class RecommendCardValidator : AbstractValidator<RecommendCardQuery>
{
    public RecommendCardValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(100_000_000);
        RuleFor(x => x.Installments).InclusiveBetween(1, 36).When(x => x.Installments is not null);
    }
}

public sealed class RecommendCardHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<CardsOptions> options)
    : IRequestHandler<RecommendCardQuery, CardRecommendationDto>
{
    public async Task<CardRecommendationDto> Handle(RecommendCardQuery request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TurkeyTime.StartOfDay(clock.GetUtcNow()).DateTime);
        var date = request.Date ?? today;
        if (date < today || date > today.AddDays(365))
            throw AppProblemException.BadRequest("invalid_date", "Harcama tarihi bugün ile bir yıl sonrası arasında olmalı.");

        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var states = (await CardStates.LoadAsync(db, request.UserId, today, p, ct))
            .Where(s => s.Card.AltKartTipi != "S") // sanal kart aday değil
            .ToList();
        var o = options.Value;
        var byId = states.ToDictionary(s => s.Card.Id);
        var rec = CardRecommender.Recommend(
            states.Select(s => new CardOption(s.Card.Id, s.Name, s.BankName, s.NextStatementDate, s.NextDueDate, s.CreditLimit,
                s.AvailableLimit, s.LimitSource, s.Overdue, o.CutoffInclusiveFor(s.Card.HhsKod))).ToList(),
            request.Amount, date, o.UtilizationThreshold);

        CardChoiceDto Map(CardChoice c)
        {
            var s = byId[c.Card.CardId];
            var notes = c.Notes.ToList();
            if (request.Installments > 1) notes.Add($"{request.Installments} taksit: limitten toplam tutar düşer, taksitler her ay ekstreye yansır.");
            return new CardChoiceDto(s.Card.Id, s.BankName, s.Name, s.Card.SonNo, c.StatementDate, c.DueDate, c.InterestFreeDays,
                c.Card.AvailableLimit!.Value, c.Card.LimitSource, c.LimitAfter, c.UtilizationAfter, c.HighUtilization, c.Reason, notes);
        }

        return new CardRecommendationDto(request.Amount, date, request.Installments,
            rec.Recommended is null ? null : Map(rec.Recommended), rec.Alternatives.Select(Map).ToList(),
            rec.Excluded.Select(e => new CardExclusionDto(e.Card.CardId, e.Card.BankName, e.Card.Name, byId[e.Card.CardId].Card.SonNo, e.Reason)).ToList(),
            rec.Explanation);
    }
}

// ---------------------------------------------------------------- kart ödeme planı

public sealed record PaymentStepDto(Guid AccountId, string AccountName, string BankName, decimal Amount, bool Transfer, string Text);

/// <param name="Status"><see cref="PaymentPlanStatus"/></param>
/// <param name="PeriodDebt">Son ekstrenin borcu (ekstre günündeki; fazla ödemede eksi olabilir).</param>
/// <param name="RemainingDebt">Kalan ekstre borcu (güncel; <c>/cards/cycles</c> ile aynı kaynak).</param>
/// <param name="InterestIfMinPaid">Yalnız asgari ödenirse tahmini faiz, (kalan borç − kalan asgari) üzerinden; <c>/cards/cycles</c> ile aynı.
/// Kalan borç 0 ise null.</param>
/// <param name="Interest">Kısmi ödemede kalan borcun tahmini faizi.</param>
/// <param name="LateInterest">Yalnız <c>shortfall</c>'da: asgarinin ödenemeyen kısmına tahmini gecikme faizi.</param>
/// <param name="NextStatementDate">Açık dönemin kesimi (sıradaki ekstre); bilinmiyorsa null.</param>
/// <param name="OpenPeriodKnown">Açık dönemin bilinen tutarı, bekleyenler dahil (<see cref="CardCycleDto.OpenPeriodKnown"/>).</param>
public sealed record PaymentPlanDto(
    Guid CardId, string BankName, string CardName, string? SonNo, DateOnly? StatementDate, DateOnly? DueDate, decimal PeriodDebt,
    decimal RemainingDebt, decimal MinPayment, decimal RemainingMinPayment, bool Overdue,
    [property: ValuesFrom(typeof(PaymentPlanStatus))] string Status, [property: ValuesFrom(typeof(AlertSeverity))] string Severity, decimal PayAmount, decimal Shortfall, decimal RemainingAfter, DateOnly PayFrom,
    IReadOnlyList<PaymentStepDto> Steps, InterestEstimateDto? InterestIfMinPaid, InterestEstimateDto? Interest, decimal? LateInterest,
    decimal SafetyBuffer, IReadOnlyList<string> Notes, string Explanation, DateOnly? NextStatementDate, decimal OpenPeriodKnown);

/// <summary>Kartın ödeme planı; kart kullanıcının değilse null (404).</summary>
public sealed record GetCardPaymentPlanQuery(Guid UserId, Guid CardId) : IRequest<PaymentPlanDto?>;

public sealed partial class GetCardPaymentPlanHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<CardsOptions> cardsOptions,
    IOptions<Forecast.ForecastOptions> forecastOptions)
    : IRequestHandler<GetCardPaymentPlanQuery, PaymentPlanDto?>
{
    private static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    public async Task<PaymentPlanDto?> Handle(GetCardPaymentPlanQuery request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TurkeyTime.StartOfDay(clock.GetUtcNow()).DateTime);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var states = await CardStates.LoadAsync(db, request.UserId, today, p, ct);
        var card = states.FirstOrDefault(s => s.Card.Id == request.CardId);
        if (card is null) return null;
        var buffer = await db.UserSettings.AsNoTracking().Where(x => x.UserId == request.UserId).Select(x => (decimal?)x.SafetyBuffer)
            .FirstOrDefaultAsync(ct) ?? UserSettings.DefaultSafetyBuffer;

        if (card.Statement is not { } s || card.Cycle is not { } cycle)
            return new PaymentPlanDto(card.Card.Id, card.BankName, card.Name, card.Card.SonNo, null, null, 0, 0, 0, 0, false,
                PaymentPlanStatus.Paid, AlertSeverity.Info, 0, 0, 0, today, [], null, null, null, buffer, [], "Bu kartın henüz kesilmiş ekstresi yok.",
                card.NextStatementDate, card.OpenKnown);

        var notes = new List<string>();
        var due = s.DueDate;
        if (due < today && card.RemainingDebt > 0)
        {
            notes.Add($"Son ödeme günü ({s.DueDate:dd.MM.yyyy}) geçti; borç hemen ödenmeli.");
            due = today;
        }

        var (accounts, unattributed) = await AccountSources.LoadAsync(db, request.UserId, states, card.Card.Id, today, due,
            due.AddDays(-CardPaymentPlanner.IncomeLeadDays), ct);
        var plan = CardPaymentPlanner.Plan(new PaymentPlanInput(
            card.Card.HhsKod, card.BankName, s.StatementDate, cycle.NextStatementDate, due, s.PeriodDebt, card.RemainingDebt,
            card.RemainingMinPayment, buffer, unattributed, accounts, today), p);
        if (plan.Status == PaymentPlanStatus.Full
            && await ViaCardBankAsync(request.UserId, card, accounts, due, buffer, today, p, plan, ct) is { } via)
            plan = via;

        return new PaymentPlanDto(card.Card.Id, card.BankName, card.Name, card.Card.SonNo, s.StatementDate, s.DueDate, s.PeriodDebt,
            card.RemainingDebt, cycle.MinPayment, card.RemainingMinPayment, card.Overdue,
            plan.Status, plan.Severity, plan.PayAmount, plan.Shortfall, plan.RemainingAfter, plan.PayFrom,
            plan.Steps.Select(x => new PaymentStepDto(x.AccountId, x.AccountName, x.BankName, x.Amount, x.Transfer, x.Text)).ToList(),
            card.RemainingDebt > 0 && card.InterestIfMinPaid is { } i ? InterestEstimateDto.Of(i) : null,
            plan.Interest is { } pi ? InterestEstimateDto.Of(pi) : null, plan.LateInterest, buffer,
            notes.Concat(plan.Notes).ToList(), plan.Explanation, card.NextStatementDate, card.OpenKnown);
    }
}

public sealed partial class GetCardPaymentPlanHandler
{
    /// <summary>
    /// D20 (2A): tamamı bugünkü bakiyelerle ödenebiliyorsa ve kartın bankasında bir hesap varsa (önce kartı ödeyen hesap, yoksa o bankadaki
    /// en büyük bakiyeli hesap) eksik o hesaba tek aktarım kuralıyla aktarılır, kart oradan ödenir; tutar uyarı ve nakit akışıyla aynı.
    /// Hesap şu an KMH'deyse (aktarılan para önce KMH'yi kapatır), kartı ödeyen hesap başka bankadaysa, o bankada hesap yoksa ya da
    /// kural eksiyi kapatamıyorsa null: doğrudan ödeme planı kalır.
    /// </summary>
    private async Task<PaymentPlan?> ViaCardBankAsync(Guid userId, CardState card, List<SourceAccount> sources, DateOnly due,
        decimal buffer, DateOnly today, FinancialParameters p, PaymentPlan plan, CancellationToken ct)
    {
        var c = await Forecast.CashflowData.LoadAsync(db, userId, today, p, cardsOptions.Value, forecastOptions.Value, ct);
        var payers = await AccountSources.CardPayersAsync(db, [card.Card.Id], ct);
        CashAccount? target;
        if (payers.TryGetValue(card.Card.Id, out var payerId) && c.Accounts.FirstOrDefault(a => a.Id == payerId) is { } payer)
            target = payer.HhsKod == card.Card.HhsKod ? payer : null;
        else
            target = c.Accounts.Where(a => a.HhsKod == card.Card.HhsKod).OrderByDescending(a => a.Balance).FirstOrDefault();
        if (target is null) return null;
        if (target.Balance < 0 || sources.FirstOrDefault(a => a.AccountId == target.Id) is { KmhUsed: > 0 }) return null;

        // Bu kartın ödemeleri hedeften (kartı son ödeyen hesap bilinmese de).
        var events = c.KnownEvents(due.AddDays(PreventiveTransferRule.SourceWindowDays))
            .Select(e => e.SourceId == card.Card.Id && e.Kind == "card" ? e with { AccountId = target.Id } : e).ToList();
        var input = new CashflowInput(today, due, c.Accounts.Select(a => a with { VariableDaily = 0 }).ToList(), events, buffer, p);
        var rule = PreventiveTransferRule.Plan(input, due, new HashSet<Guid> { target.Id });
        if (rule.Transfers.Any(t => t.Shortfall > 0) || rule.KnownRisks.Any(r => !r.Rescued)) return null;

        var debt = card.RemainingDebt;
        var moved = rule.Transfers.Sum(t => t.Amount);
        var steps = rule.Transfers.SelectMany(t => t.Steps).ToList();
        steps.Add(new PaymentStep(target.Id, target.Name, target.BankName, debt, false,
            string.Format(Tr, "{0} {1} hesabından {2:N2} TL kart borcunu öde.", target.BankName, target.Name, debt)));
        var explanation = moved > 0
            ? string.Format(Tr, "{0:N2} TL kart borcu {1} {2} hesabından ödenir: önce {3:N2} TL aktar, {4}",
                debt, target.BankName, target.Name, moved, rule.Transfers.All(t => t.Amount >= t.Needed)
                    ? string.Format(Tr, "ödemeden sonra hesapta güvenlik payı ({0:N2} TL) kalır.", buffer)
                    : "hesap eksiye düşmez; başka hesaplarındaki para güvenlik payının tamamına yetmiyor.")
            : string.Format(Tr, "{0:N2} TL kart borcu {1} {2} hesabından son ödeme günü {3:dd.MM.yyyy} tarihine kadar ödenebilir; güvenli tampon ({4:N2} TL) korunur.",
                debt, target.BankName, target.Name, due, buffer);
        return plan with { Steps = steps, Explanation = explanation };
    }
}

/// <summary>Kaynak hesaplar (TRY vadesiz) ve yükümlülükleri; kart ödeme planı ve KMH kurtarma ortak kullanır.</summary>
internal static class AccountSources
{
    public static readonly string[] AccountTypes = ["VADESIZ", "KREDILI_MEVDUAT_HESABI"];

    /// <summary>
    /// TRY vadesiz hesaplar; her birine verilen güne kadar o hesaptan çıkacak düzenli giderler ve o hesaptan ödenen diğer kartların
    /// son ödemeleri, gelecek güvenilir gelirler. Hesabı bilinmeyen yükümlülük ayrıca toplanır.
    /// </summary>
    /// <param name="excludeCardId">Planı yapılan kart (kendi ödemesi yükümlülük sayılmaz).</param>
    /// <param name="until">Yükümlülüklerin son günü.</param>
    /// <param name="incomeUntil">Gelirlerin son günü.</param>
    public static async Task<(List<SourceAccount> Accounts, decimal Unattributed)> LoadAsync(IAppDbContext db, Guid userId,
        List<CardState> states, Guid? excludeCardId, DateOnly today, DateOnly until, DateOnly incomeUntil, CancellationToken ct)
    {
        var accounts = await (
            from a in db.Accounts.AsNoTracking()
            join b in db.Banks on a.HhsKod equals b.HhsKod
            where a.UserId == userId && a.IsActive && a.ParaBirimi == "TRY" && (a.HspTip == null || AccountTypes.Contains(a.HspTip))
            let last = db.BalanceSnapshots.Where(x => x.AccountId == a.Id).OrderByDescending(x => x.BkyZmn).FirstOrDefault()
            where last != null
            select new { a.Id, a.HhsKod, Name = a.KisaAd ?? a.UrunAdi ?? "Hesap", BankName = b.Name, last!.BkyTtr, last.KulKrdTtr })
            .ToListAsync(ct);

        var items = (await db.RecurringItems.AsNoTracking().Where(r => r.UserId == userId && r.NextExpectedDate != null).ToListAsync(ct))
            .Where(RecurringForecast.Includes).ToList();
        var bothLegs = await OwnTransferLegs.BothLegsVisibleAsync(db, userId, items, ct);
        items = items.Where(r => !bothLegs.Contains(r.Id)).ToList();
        var itemIds = items.Select(r => r.Id).ToList();
        // Kalemin hesabı: bağlı en son hesap hareketi. Yalnız kart satırına bağlı kalem kartın ödemesine girer, hesaptan düşülmez.
        var (itemAccount, onCard) = await ItemAccountsAsync(db, itemIds, ct);

        var obligations = accounts.ToDictionary(a => a.Id, _ => 0m);
        var incomes = accounts.ToDictionary(a => a.Id, _ => new List<ExpectedIncome>());
        decimal unattributed = 0;
        foreach (var r in items)
        {
            var known = itemAccount.TryGetValue(r.Id, out var accountId) && obligations.ContainsKey(accountId);
            if (r.Direction == "B")
            {
                if (!known && onCard.Contains(r.Id)) continue;
                // Tarihi geçmiş (overdue) gider henüz ödenmemiş sayılır, bir kez düşülür.
                var count = Occurrences(r, today, until).Count() + (r.NextExpectedDate < today ? 1 : 0);
                var total = count * RecurringForecast.AmountOf(r);
                if (known) obligations[accountId] += total; else unattributed += total;
            }
            else if (known && r.Activity == RecurringActivity.Active && r.Type is RecurringTypes.Salary or RecurringTypes.TransferIn)
                incomes[accountId].AddRange(Occurrences(r, today.AddDays(1), incomeUntil)
                    .Select(d => new ExpectedIncome(d, RecurringForecast.AmountOf(r), IncomeName(r))));
        }

        // Diğer kartların o güne kadarki ödemeleri: kartı en son ödeyen hesaptan.
        var others = states.Where(o => o.Card.Id != excludeCardId && o.Statement is { } os && o.RemainingDebt > 0 && os.DueDate <= until
                                       && os.DueDate >= today).ToList();
        if (others.Count > 0)
        {
            var payer = await CardPayersAsync(db, others.Select(o => o.Card.Id).ToList(), ct);
            foreach (var o in others)
                if (payer.TryGetValue(o.Card.Id, out var acc) && obligations.ContainsKey(acc)) obligations[acc] += o.RemainingDebt;
                else unattributed += o.RemainingDebt;
        }

        return (accounts.Select(a => new SourceAccount(a.Id, a.Name, a.BankName, a.HhsKod, a.BkyTtr, a.KulKrdTtr ?? 0,
            obligations[a.Id], incomes[a.Id])).ToList(), unattributed);
    }

    /// <summary>Kartı en son ödeyen hesap (eşleşen KK ödemesi satırından).</summary>
    public static async Task<Dictionary<Guid, Guid>> CardPayersAsync(IAppDbContext db, List<Guid> cardIds, CancellationToken ct) =>
        (await (
            from m in db.CardTransactions.AsNoTracking()
            join t in db.Transactions on m.MatchedTransactionId equals t.Id
            where cardIds.Contains(m.CardId) && m.Direction == "A" && t.Direction == "B"
            select new { m.CardId, t.AccountId, t.OccurredAt }).ToListAsync(ct))
        .GroupBy(x => x.CardId).ToDictionary(g => g.Key, g => g.MaxBy(x => x.OccurredAt)!.AccountId);

    /// <summary>Kalemin hesabı: bağlı en son hesap hareketi. Yalnız kart satırına bağlı kalemler ayrıca döner (kartın ödemesine girer).</summary>
    public static async Task<(Dictionary<Guid, Guid> Accounts, HashSet<Guid> OnCard)> ItemAccountsAsync(IAppDbContext db, List<Guid> itemIds, CancellationToken ct)
    {
        var accounts = (await db.Transactions.AsNoTracking()
                .Where(t => t.RecurringItemId != null && itemIds.Contains(t.RecurringItemId.Value))
                .Select(t => new { Item = t.RecurringItemId!.Value, t.AccountId, t.OccurredAt }).ToListAsync(ct))
            .GroupBy(t => t.Item).ToDictionary(g => g.Key, g => g.MaxBy(t => t.OccurredAt)!.AccountId);
        var onCard = (await db.CardTransactions.AsNoTracking()
                .Where(m => m.RecurringItemId != null && itemIds.Contains(m.RecurringItemId.Value))
                .Select(m => m.RecurringItemId!.Value).Distinct().ToListAsync(ct)).ToHashSet();
        return (accounts, onCard);
    }

    private static string IncomeName(RecurringItem r) => r.Type == RecurringTypes.Salary ? "Maaş" : r.Name;

    /// <summary>Kalemin [from, to] aralığındaki beklenen günleri (aylıkta ay sonu kırpmalı).</summary>
    internal static IEnumerable<DateOnly> Occurrences(RecurringItem r, DateOnly from, DateOnly to)
    {
        if (r.NextExpectedDate is not { } next || r.PeriodDays <= 0) yield break;
        for (var k = 0; k < 400; k++)
        {
            var d = r.PeriodDays switch
            {
                30 => next.AddMonths(k),
                90 => next.AddMonths(3 * k),
                365 => next.AddYears(k),
                _ => next.AddDays(r.PeriodDays * k),
            };
            if (d > to) yield break;
            if (d >= from) yield return d;
        }
    }
}
