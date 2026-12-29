using System.Globalization;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Common;
using FinCopilot.Application.Forecast;
using FinCopilot.Application.Rules;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Rules;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Obligations;

// ---------------------------------------------------------------- taksit takvimi

/// <param name="No">Bu dönemdeki taksidin sırası (3/6 → 3).</param>
/// <param name="Remaining">Bundan sonra kalan taksit sayısı.</param>
/// <param name="RemainingAmount">Bundan sonra kalan taksitlerin toplamı.</param>
public sealed record InstallmentLineDto(
    Guid PurchaseId, string Merchant, int No, int Count, decimal Amount, int Remaining, decimal RemainingAmount, DateOnly LastDueDate);

/// <param name="Period">0 açık dönem, k sonraki dönemler.</param>
/// <param name="Source"><c>bank</c> (08 dönem toplamı) ya da <c>calculated</c> (alışverişlerden türetilen).</param>
/// <param name="Unexplained">08 toplamı ile türetilen 1 TL'den fazla farklıysa fark (08 − türetilen).</param>
public sealed record InstallmentPeriodDto(
    Guid CardId, string CardName, string BankName, int Period, DateOnly StatementDate, DateOnly DueDate, decimal Total, string Source,
    decimal DerivedTotal, decimal? Unexplained, string? UnexplainedNote, IReadOnlyList<InstallmentLineDto> Lines);

public sealed record InstallmentMonthDto(int Year, int Month, decimal Total, IReadOnlyList<InstallmentPeriodDto> Cards);

public sealed record InstallmentScheduleDto(
    DateOnly From, DateOnly To, decimal Total, int UnexplainedCount, IReadOnlyList<InstallmentMonthDto> Months, IReadOnlyList<string> Notes);

public sealed record GetInstallmentScheduleQuery(Guid UserId, int Months = 12) : IRequest<InstallmentScheduleDto>;

public sealed class GetInstallmentScheduleValidator : AbstractValidator<GetInstallmentScheduleQuery>
{
    public GetInstallmentScheduleValidator() => RuleFor(x => x.Months).InclusiveBetween(1, 24);
}

/// <summary>
/// Taksit takvimi (İP5-6): dönem toplamı bankanın 08 değeri (<c>donemTaksitTutarBilgisi</c>), yoksa türetilen; alışveriş kırılımı
/// <c>installments</c>'tan (iptaller hariç). Taksit dönemi: alışverişin en son görülen satırı açık dönemdeyse sıradaki taksit bir
/// sonraki döneme, değilse açık döneme düşer. Ay = dönemin son ödeme ayı (nakitten çıkış).
/// </summary>
public sealed class GetInstallmentScheduleHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, ILogger<GetInstallmentScheduleHandler> logger)
    : IRequestHandler<GetInstallmentScheduleQuery, InstallmentScheduleDto>
{
    public const decimal Tolerance = 1m;

    /// <summary>k. dönemin kesim tarihi: açık dönemin kesim gününden, ay sonu kırpmalı (31 → Şubat 28/29, sonra yine 31).</summary>
    public static DateOnly PeriodStatement(DateOnly next, int k) => k == 0 ? next : CardRecommender.AddMonths(next, k, next.Day);
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<InstallmentScheduleDto> Handle(GetInstallmentScheduleQuery request, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var until = monthStart.AddMonths(request.Months).AddDays(-1);
        var cards = (await CardStates.LoadAsync(db, request.UserId, today, p, ct)).Where(c => c.NextStatementDate is not null && c.NextDueDate is not null).ToList();
        var ids = cards.Select(c => c.Card.Id).ToList();

        var map = await InstallmentMap.LoadAsync(db, cards, ct);
        var installments = map.Installments;
        var schedules = await db.CardInstallmentSchedules.AsNoTracking().Where(x => ids.Contains(x.CardId) && x.DonemDegeri >= 1)
            .Select(x => new { x.CardId, x.DonemDegeri, x.Amount }).ToListAsync(ct);

        var periods = new List<InstallmentPeriodDto>();
        var notes = new List<string>();
        foreach (var c in cards)
        {
            var next = c.NextStatementDate!.Value;
            var gap = c.NextDueDate!.Value.DayNumber - next.DayNumber;
            DateOnly StatementOf(int k) => PeriodStatement(next, k);
            var mapped = map.ByCard.GetValueOrDefault(c.Card.Id) ?? [];

            var bank = schedules.Where(x => x.CardId == c.Card.Id).GroupBy(x => x.DonemDegeri).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
            var maxK = Math.Max(mapped.Count == 0 ? -1 : mapped.Max(m => m.Period), bank.Count == 0 ? -1 : bank.Keys.Max());
            for (var k = 0; k <= maxK; k++)
            {
                var statement = StatementOf(k);
                var due = statement.AddDays(gap);
                if (due > until) break;
                if (due < today) continue;
                var mine = mapped.Where(m => m.Period == k).ToList();
                var derived = mine.Sum(m => m.I.Amount);
                var hasBank = k >= 1 && bank.ContainsKey(k);
                var total = hasBank ? bank[k] : derived;
                if (total <= 0 && derived <= 0) continue;

                decimal? diff = null;
                string? note = null;
                if (hasBank && Math.Abs(bank[k] - derived) > Tolerance)
                {
                    diff = bank[k] - derived;
                    var cancelled = installments.Where(i => i.CardId == c.Card.Id && i.IsCancelled).ToList();
                    note = diff > 0 && cancelled.Count > 0
                        ? string.Format(Tr, "Bankanın taksit toplamı alışverişlerden {0:N2} TL fazla; iade edilmiş olabilir (banka kalan taksitleri düşmemiş).", diff)
                        : diff > 0
                            ? string.Format(Tr, "Bankanın taksit toplamı alışverişlerden {0:N2} TL fazla: hareketlerde görünmeyen taksit olabilir.", diff)
                            : string.Format(Tr, "Bankanın taksit toplamı alışverişlerden {0:N2} TL az.", -diff);
                    logger.LogWarning("Taksit farkı (unexplained): kart {CardId} dönem {Period} banka {Bank} türetilen {Derived}", c.Card.Id, k, bank[k], derived);
                }

                var dtoLines = mine.OrderBy(m => m.Merchant).Select(m =>
                {
                    var after = installments.Where(i => i.CardTransactionId == m.I.CardTransactionId && !i.IsCancelled && i.InstallmentNo > m.I.InstallmentNo).ToList();
                    var lastK = m.Period + after.Count;
                    return new InstallmentLineDto(m.I.CardTransactionId, m.Merchant, m.I.InstallmentNo, m.I.TotalInstallments, m.I.Amount, after.Count,
                        after.Sum(i => i.Amount), StatementOf(lastK).AddDays(gap));
                }).ToList();
                periods.Add(new InstallmentPeriodDto(c.Card.Id, c.Name, c.BankName, k, statement, due, total, hasBank ? "bank" : "calculated",
                    derived, diff, note, dtoLines));
            }
        }

        var unexplained = periods.Count(x => x.Unexplained is not null);
        if (unexplained > 0)
        {
            notes.Add($"{unexplained} dönemde bankanın taksit toplamı alışverişlerden türetilenden farklı; toplamda bankanınki kullanıldı.");
            logger.LogInformation("Taksit takvimi: {UserId} {Count} açıklanamayan fark satırı", request.UserId, unexplained);
        }
        var months = periods.GroupBy(x => new DateOnly(x.DueDate.Year, x.DueDate.Month, 1)).OrderBy(g => g.Key)
            .Select(g => new InstallmentMonthDto(g.Key.Year, g.Key.Month, g.Sum(x => x.Total), g.OrderBy(x => x.DueDate).ToList())).ToList();
        return new InstallmentScheduleDto(today, until, months.Sum(m => m.Total), unexplained, months, notes);
    }
}

/// <summary>
/// Türetilen taksitlerin kart dönemlerine eşlenmesi (İP5-6; nakit akışı tahmini de kullanır): alışverişin en son görülen satırı
/// açık dönemdeyse sıradaki taksit bir sonraki döneme (1), değilse açık döneme (0) düşer; görülmüş taksit yalnız açık dönemdeyse.
/// İptal edilenler (iade) girmez.
/// </summary>
internal sealed record InstallmentMap(
    List<Installment> Installments, Dictionary<Guid, List<(int Period, Installment I, string Merchant)>> ByCard)
{
    /// <summary>
    /// Kartın gelecek dönemlerinin taksit toplamları (dönem ≥ 1): bankanın 08 planı varsa o, yoksa türetilen. Nakit akışı tahmini
    /// ve ana sayfanın "gelecek taksitler" bilgisi aynı tanımı kullanır.
    /// </summary>
    public Dictionary<int, decimal> FuturePeriods(Guid cardId, Dictionary<int, decimal>? bank) =>
        bank ?? (ByCard.GetValueOrDefault(cardId) ?? []).Where(m => m.Period >= 1)
            .GroupBy(m => m.Period).ToDictionary(g => g.Key, g => g.Sum(m => m.I.Amount));

    public static async Task<InstallmentMap> LoadAsync(IAppDbContext db, List<CardState> cards, CancellationToken ct)
    {
        var ids = cards.Select(c => c.Card.Id).ToList();
        var installments = await db.Installments.AsNoTracking().Where(i => ids.Contains(i.CardId)).ToListAsync(ct);
        var parents = installments.Select(i => i.CardTransactionId).Distinct().ToList();
        var lines = await db.CardTransactions.AsNoTracking()
            .Where(m => parents.Contains(m.Id) || (m.InstallmentOfCardTransactionId != null && parents.Contains(m.InstallmentOfCardTransactionId.Value)))
            .Select(m => new { m.Id, Parent = m.InstallmentOfCardTransactionId ?? m.Id, m.InstallmentPeriod, m.OccurredAt, m.DescriptionRaw })
            .ToListAsync(ct);

        var byCard = new Dictionary<Guid, List<(int, Installment, string)>>();
        foreach (var c in cards)
        {
            var openStart = c.Statement is { } s ? KmhCalculator.StartOf(s.StatementDate.AddDays(1)) : DateTimeOffset.MinValue;
            var mapped = new List<(int, Installment, string)>();
            foreach (var g in installments.Where(i => i.CardId == c.Card.Id).GroupBy(i => i.CardTransactionId))
            {
                var seen = lines.Where(l => l.Parent == g.Key).ToList();
                var merchant = seen.FirstOrDefault(l => l.Id == g.Key)?.DescriptionRaw ?? "Taksitli alışveriş";
                var last = seen.Where(l => l.InstallmentPeriod is not null).MaxBy(l => l.InstallmentPeriod);
                var lastNo = last?.InstallmentPeriod ?? 0;
                var lastInOpen = last is not null && last.OccurredAt >= openStart;
                foreach (var i in g.Where(i => !i.IsCancelled))
                {
                    int k;
                    if (i.InstallmentNo <= lastNo)
                    {
                        var row = seen.FirstOrDefault(l => l.InstallmentPeriod == i.InstallmentNo);
                        if (row is null || row.OccurredAt < openStart) continue;
                        k = 0;
                    }
                    else k = (lastInOpen ? 1 : 0) + (i.InstallmentNo - lastNo - 1);
                    mapped.Add((k, i, merchant));
                }
            }
            byCard[c.Card.Id] = mapped;
        }
        return new InstallmentMap(installments, byCard);
    }
}

// ---------------------------------------------------------------- gelecek yükümlülükler

public static class CoverageStatus
{
    public const string Covered = "covered", CoveredAfterIncome = "covered_after_income", Kmh = "kmh", Short = "short",
        UnknownAccount = "unknown_account";
}

/// <param name="Known">Kesin bilinen tutar (ekstre, dönem içi, taksit, düzenli kalem).</param>
/// <param name="Estimated">Kart harcaması tahmini (yalnız <c>includeEstimates=true</c>).</param>
/// <param name="Balance">Ödeyen hesabın o günün sonundaki bakiyesi (bilinen olaylarla, gelir dahil).</param>
/// <param name="ShortAmount">Karşılanamayan tutar (kmh/short).</param>
/// <param name="KmhInterest">KMH'ye düşerek ödenirse ufuk boyunca tahmini faiz.</param>
public sealed record ObligationDto(
    DateOnly Date, string Kind, [property: ValuesFrom(typeof(RecurringTypes))] string? Type, string Label, decimal Known, decimal Estimated, Guid? AccountId, string? AccountName,
    Guid? CardId, Guid? RecurringItemId, [property: ValuesFrom(typeof(CoverageStatus))] string Coverage, decimal? Balance, decimal ShortAmount, decimal? KmhInterest, string? Note);

/// <param name="TotalLowest">Hesabı bilinmeyenler için genel toplamın ufuktaki en düşük değeri (bilinen olaylarla).</param>
public sealed record ObligationsDto(
    DateOnly From, DateOnly To, decimal TotalKnown, decimal TotalEstimated, DateOnly? PeakDay, decimal PeakAmount,
    decimal TotalLowest, DateOnly TotalLowestDate, IReadOnlyList<ObligationDto> Items);

public sealed record GetObligationsQuery(Guid UserId, int Days = 30, bool IncludeEstimates = false) : IRequest<ObligationsDto>;

public sealed class GetObligationsValidator : AbstractValidator<GetObligationsQuery>
{
    public GetObligationsValidator() => RuleFor(x => x.Days).InclusiveBetween(0, 90); // 0: yalnız bugün (maaşa 1 gün kala günlük limitin ödemeleri)
}

/// <summary>
/// Gelecek yükümlülükler (İP5-6), İP5-5 ile tek tanım: kart son ödemeleri ve düzenli giderler. Karşılama İP5-5'in bilinen
/// projeksiyonundan (uyarılarla aynı kaynak): o günün sonunda ödeyen hesap artıdaysa karşılanır — gelir olmadan da artıdaysa
/// <c>covered</c>, gelirle <c>covered_after_income</c> (gelir son ödemeden 2 günden az önceyse not); eksideyse KMH'li hesapta
/// <c>kmh</c>, değilse <c>short</c>.
/// </summary>
public sealed class GetObligationsHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<CardsOptions> cards, IOptions<ForecastOptions> options)
    : IRequestHandler<GetObligationsQuery, ObligationsDto>
{
    public async Task<ObligationsDto> Handle(GetObligationsQuery request, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var c = await CashflowData.LoadAsync(db, request.UserId, today, p, cards.Value, options.Value, ct);
        var until = today.AddDays(request.Days);
        var known = c.ProjectKnown(until);
        var noIncome = c.ProjectKnownWithoutIncome(until);
        var incomes = c.RecurringEvents(until).Where(e => e.Kind == "income").ToList();
        var names = c.Accounts.ToDictionary(a => a.Id, a => a.Name);

        var raw = c.RecurringEvents(until).Where(e => e.Kind == "expense")
            .Select(e => (Event: e, Known: -e.Amount, Estimated: 0m))
            .Concat(c.CardDues(until).Select(d => (Event: CashflowContext.EventOf(d), d.Known, Estimated: request.IncludeEstimates ? d.Estimated : 0m)))
            .Where(x => x.Known + x.Estimated > 0)
            .OrderBy(x => x.Event.Date).ThenByDescending(x => x.Known + x.Estimated).ToList();

        var items = new List<ObligationDto>();
        foreach (var (e, k, est) in raw)
        {
            string coverage;
            decimal? balance = null, interest = null;
            decimal shortAmount = 0;
            string? note = null;
            if (e.AccountId is not { } aid || !names.ContainsKey(aid))
                coverage = CoverageStatus.UnknownAccount;
            else
            {
                var day = known.Days.Single(x => x.Date == e.Date);
                balance = day.Accounts[aid];
                if (balance >= 0)
                {
                    var without = noIncome.Days.Single(x => x.Date == e.Date).Accounts[aid];
                    coverage = without >= 0 ? CoverageStatus.Covered : CoverageStatus.CoveredAfterIncome;
                    if (coverage == CoverageStatus.CoveredAfterIncome)
                    {
                        var early = incomes.Where(i => i.AccountId == aid && i.Date <= e.Date.AddDays(-CardPaymentPlanner.IncomeLeadDays)).Sum(i => i.Amount);
                        if (without + early < 0) note = "Gelir son ödemeye 2 günden az kala geliyor; gecikirse yetmeyebilir.";
                    }
                }
                else
                {
                    shortAmount = -balance.Value;
                    var risk = known.Risks.FirstOrDefault(r => r.AccountId == aid);
                    coverage = c.Accounts.First(a => a.Id == aid).HasKmh ? CoverageStatus.Kmh : CoverageStatus.Short;
                    if (coverage == CoverageStatus.Kmh)
                    {
                        interest = risk?.KmhInterest;
                        note = interest is { } x ? CashflowProjector.KmhLimitText(x) : "KMH limitin yetmezse ödeme gerçekleşmeyebilir.";
                    }
                }
            }
            items.Add(new ObligationDto(e.Date, e.Kind, e.SourceType == "card" ? null : e.SourceType, e.Label, k, est, e.AccountId,
                e.AccountId is { } id && names.TryGetValue(id, out var n) ? n : null, e.SourceType == "card" ? e.SourceId : null,
                e.SourceType == "card" ? null : e.SourceId, coverage, balance, shortAmount, interest, note));
        }

        var peak = items.GroupBy(i => i.Date).Select(g => (Date: g.Key, Amount: g.Sum(i => i.Known + i.Estimated))).OrderByDescending(x => x.Amount).FirstOrDefault();
        return new ObligationsDto(today, until, items.Sum(i => i.Known), items.Sum(i => i.Estimated), items.Count == 0 ? null : peak.Date,
            items.Count == 0 ? 0 : peak.Amount, known.Lowest, known.LowestDate, items);
    }
}
