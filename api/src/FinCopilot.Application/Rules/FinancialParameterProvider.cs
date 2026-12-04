using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Rules;

public interface IFinancialParameterProvider
{
    /// <summary>Verilen tarihte yürürlükteki düzenleyici değerler.</summary>
    Task<FinancialParameters> GetAsync(DateOnly date, CancellationToken ct);

    /// <summary>Aynısı; kullanıcının <c>user_settings</c> oranları varsa onlar geçerli.</summary>
    Task<FinancialParameters> GetForUserAsync(Guid userId, DateOnly date, CancellationToken ct);
}

public sealed class FinancialParameterProvider(IAppDbContext db) : IFinancialParameterProvider
{
    public async Task<FinancialParameters> GetAsync(DateOnly date, CancellationToken ct)
    {
        // Tablo küçük (anahtar başına birkaç satır): tamamı okunup bellekte seçilir.
        var rows = await db.FinancialParameters.AsNoTracking().ToListAsync(ct);
        return Resolve(rows, date);
    }

    public async Task<FinancialParameters> GetForUserAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        var parameters = await GetAsync(date, ct);
        var settings = await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        return settings is null
            ? parameters
            : parameters.WithUserRates(settings.KmhRate, settings.CardInterestRate, settings.LateInterestRate);
    }

    /// <summary>
    /// Anahtar başına yürürlük tarihi ≤ <paramref name="date"/> olan en yeni satır; hiç yoksa en eski satır
    /// (sonuç <see cref="FinancialParameters.IsApproximate"/> işaretlenir).
    /// </summary>
    public static FinancialParameters Resolve(IEnumerable<FinancialParameter> rows, DateOnly date)
    {
        var approximate = false;
        var values = new Dictionary<string, decimal>();
        foreach (var group in rows.GroupBy(r => r.Key))
        {
            var effective = group.Where(r => r.EffectiveFrom <= date).MaxBy(r => r.EffectiveFrom);
            if (effective is null)
            {
                effective = group.MinBy(r => r.EffectiveFrom)!;
                approximate = true;
            }
            values[group.Key] = effective.Value;
        }
        return FinancialParameters.From(values, date, approximate);
    }
}
