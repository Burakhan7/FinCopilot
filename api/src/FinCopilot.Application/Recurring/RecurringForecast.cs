using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.Recurring;

/// <summary>
/// Düzenli kalemin nakit akışı tahminine (İP5-5) girişi (İP4-5 kararı, 21.12.2026): reddedilen ve inactive girmez;
/// overdue gider temkinli olarak kalır, overdue gelir (ör. gelmeyen maaş) çıkar. Tutar <see cref="RecurringItem.ForecastAmount"/>
/// (değişken tutarda gelir son 3'ün en düşüğü, gider en yükseği).
/// </summary>
public static class RecurringForecast
{
    public static bool Includes(RecurringItem item) =>
        item.Status != RecurringStatus.Rejected && item.Activity switch
        {
            RecurringActivity.Active => true,
            RecurringActivity.Overdue => item.Direction == "B",
            _ => false,
        };

    public static decimal AmountOf(RecurringItem item) => item.ForecastAmount > 0 ? item.ForecastAmount : item.ExpectedAmount;
}
