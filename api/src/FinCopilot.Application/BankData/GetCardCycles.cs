using System.Globalization;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Rules;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Rules;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FinCopilot.Application.BankData;

public sealed record InterestEstimateDto(
    decimal CarriedAmount, decimal MonthlyRate, int Days, decimal Interest, decimal Taxes, decimal Total, string Explanation)
{
    internal static InterestEstimateDto Of(InterestEstimate i) => new(i.CarriedAmount, i.MonthlyRate, i.Days, i.Interest, i.Taxes, i.Total, i.Explanation);
}

/// <summary>
/// Kredi kartının döngüsü ve güncel durumu. Kalan borç, limit ve faiz tahmini öneri (<c>/cards/recommend</c>) ve ödeme planıyla
/// (<c>/cards/{id}/payment-plan</c>) aynı kaynaktan. Ekstresi olmayan kartta ekstre alanları null.
/// <para><b>Ekstre günündeki değerler:</b> <c>StatementDate</c>, <c>DueDate</c>, <c>PeriodDebt</c>, <c>MinPayment</c>, <c>UsedLimit</c>.
/// <b>Güncel:</b> <c>CreditLimit</c>, <c>AvailableLimit</c>, <c>RemainingDebt</c>, <c>RemainingMinPayment</c>, <c>Overdue</c>,
/// <c>NextStatementDate</c>, <c>NextDueDate</c>, <c>UpcomingDueDate</c>, <c>InterestIfMinPaid</c>, <c>OpenPeriodKnown</c>.</para>
/// </summary>
/// <param name="IsVirtual">Sanal kart (<c>altKartTipi</c> S); asıl kartla limiti ve borcu paylaşabilir.</param>
/// <param name="HasStatement">Kesilmiş ekstre var.</param>
/// <param name="PeriodDebt">Son ekstrenin borcu (ekstre günündeki; fazla ödemede eksi olabilir).</param>
/// <param name="MinPaymentSource"><c>statement</c>: ekstredeki tutar · <c>calculated</c>: BDDK oranıyla hesaplandı.</param>
/// <param name="CreditLimit">Toplam limit: kartın güncel 08 değeri, yoksa son ekstredeki.</param>
/// <param name="UsedLimit">Ekstre günündeki kullanılan limit (güncel değil).</param>
/// <param name="AvailableLimit">Güncel kullanılabilir limit: 08 <c>kullanilabilirLimit</c> (provizyonlar dahil), yoksa toplam limit −
/// (kalan ekstre borcu + dönem içi hareket + bekleyen provizyon + ileriki taksitler); limit bilinmiyorsa null.</param>
/// <param name="LimitSource"><c>bank</c> / <c>calculated</c>; kullanılabilir limit bilinmiyorsa null.</param>
/// <param name="NextDatesSource"><c>bank</c>: kartın güncel 08 tarihleri · <c>calculated</c>: son ekstreden; ikisi de yoksa null.</param>
/// <param name="UpcomingDueDate">Son ekstrenin son ödemesi (bugün ya da sonra ve kalan borç varsa), değilse sıradaki dönemin.</param>
/// <param name="Overdue">Son ödeme günü geçti ve kalan asgari ödeme > 0 (gecikmede). Asgari ödenip borç kalmışsa false.</param>
/// <param name="InterestIfMinPaid">Yalnız asgari ödenirse tahmini faiz, (kalan borç − kalan asgari) üzerinden; ekstre yoksa null.</param>
/// <param name="ParametersApproximate">Bugün için yürürlükte parametre bulunamadı, en eski değerler kullanıldı.</param>
/// <param name="RemainingDebt">Kalan ekstre borcu: 08 <c>kalanEkstreBorcu</c>, yoksa ekstre borcu − ekstreden sonra karta gelen ödemeler; en az 0.</param>
/// <param name="RemainingDebtSource"><c>bank</c> / <c>calculated</c>; ekstre yoksa null.</param>
/// <param name="RemainingMinPaymentSource"><c>bank</c>: 08 <c>kalanAsgariOdemeTutari</c> · <c>calculated</c>: asgari − ödenen; ekstre yoksa null.</param>
/// <param name="OpenPeriodKnown">
/// Açık dönemin (son kesimden sonra; ekstre yoksa son 62 gün) bilinen tutarı, bekleyenler dahil, en az 0: 08 <c>donemIciHareketToplami</c>,
/// yoksa kesinleşmiş satırlar (harcama artı; iade ve diğer alacak satırları eksi; kart ödemesi sayılmaz) + bekleyen provizyonlar
/// (yalnız harcama; iptal edilen ve kesinleşen sayılmaz). Taksitli alışverişte o döneme düşen taksit girer.
/// </param>
public sealed record CardCycleDto(
    Guid CardId,
    string BankName,
    string CardName,
    string? SonNo,
    bool IsVirtual,
    bool HasStatement,
    DateOnly? StatementDate,
    DateOnly? DueDate,
    decimal? PeriodDebt,
    decimal? MinPayment,
    string? MinPaymentSource,
    decimal? CreditLimit,
    decimal? UsedLimit,
    decimal? AvailableLimit,
    string? LimitSource,
    DateOnly? NextStatementDate,
    DateOnly? NextDueDate,
    DateOnly? UpcomingDueDate,
    int? DaysUntilDue,
    bool Overdue,
    InterestEstimateDto? InterestIfMinPaid,
    bool ParametersApproximate,
    string? NextDatesSource,
    decimal RemainingDebt,
    string? RemainingDebtSource,
    decimal RemainingMinPayment,
    string? RemainingMinPaymentSource,
    decimal OpenPeriodKnown,
    string Explanation);

/// <summary>Aktif kredi kartlarının döngüleri (ekstresi olmayan ve sanal kartlar dahil), en yakın son ödemeden başlayarak.</summary>
public sealed record GetCardCyclesQuery(Guid UserId) : IRequest<IReadOnlyList<CardCycleDto>>;

public sealed class GetCardCyclesHandler(
    IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock, ILogger<GetCardCyclesHandler> logger)
    : IRequestHandler<GetCardCyclesQuery, IReadOnlyList<CardCycleDto>>
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<IReadOnlyList<CardCycleDto>> Handle(GetCardCyclesQuery request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TurkeyTime.StartOfDay(clock.GetUtcNow()).DateTime);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);
        var states = await CardStates.LoadAsync(db, request.UserId, today, p, ct);

        return states
            .Select(x =>
            {
                var s = x.Statement;
                var c = x.Cycle;
                if (c?.BankDatesInconsistent == true)
                    logger.LogWarning(
                        "Kart {CardId}: 08 sonraki kesim/son ödeme tutarsız (kesim {StatementDate}, sonraki kesim {Next}, sonraki son ödeme {NextDue}); hesaplandı",
                        x.Card.Id, s!.StatementDate, s.NextStatementDate, s.NextDueDate);
                return new CardCycleDto(
                    x.Card.Id, x.BankName, x.Name, x.Card.SonNo, x.IsVirtual, s is not null,
                    s?.StatementDate, s?.DueDate, s?.PeriodDebt, c?.MinPayment, c?.MinPaymentSource,
                    x.CreditLimit, s?.UsedLimit, x.AvailableLimit, x.AvailableLimit is null ? null : x.LimitSource,
                    x.NextStatementDate, x.NextDueDate, x.UpcomingDueDate,
                    x.UpcomingDueDate is { } u ? u.DayNumber - today.DayNumber : null, x.Overdue,
                    x.InterestIfMinPaid is { } i ? InterestEstimateDto.Of(i) : null,
                    p.IsApproximate, x.NextDatesSource, x.RemainingDebt, x.RemainingDebtSource, x.RemainingMinPayment,
                    x.RemainingMinPaymentSource, x.OpenKnown, Explanation(x));
            })
            .OrderBy(c => c.UpcomingDueDate is null).ThenBy(c => c.UpcomingDueDate).ThenBy(c => c.BankName).ThenBy(c => c.CardName)
            .ToList();
    }

    private static string Explanation(CardState x)
    {
        if (x.Statement is null)
            return x.NextStatementDate is { } ns
                ? string.Format(Tr, "Bu kartın henüz kesilmiş ekstresi yok. İlk kesim {0:dd.MM.yyyy} (bankadan).", ns)
                : "Bu kartın henüz kesilmiş ekstresi yok.";
        var c = x.Cycle!;
        return string.Format(Tr,
            "Sonraki kesim ve son ödeme tarihi {0}. Asgari ödeme {1}. Kalan ekstre borcu {2}, kalan asgari ödeme {3}. Kullanılabilir limit {4}.",
            x.NextDatesSource == "bank" ? "bankadan" : c.BankDatesInconsistent ? "bankanın değeri tutarsızdı, hesaplandı" : "hesaplandı",
            c.MinPaymentSource == "statement" ? "bankadan" : "hesaplandı (BDDK oranı)",
            x.RemainingDebtSource == "bank" ? "bankadan" : "hesaplandı (ekstreden sonraki kart ödemeleri düşüldü)",
            x.RemainingMinPaymentSource == "bank" ? "bankadan" : "hesaplandı",
            x.AvailableLimit is null ? "bilinmiyor" : x.LimitSource == "bank" ? "bankadan" : "hesaplandı");
    }
}
