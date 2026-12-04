using FinCopilot.Application.Rules;
using FinCopilot.Domain.Identity;
using FinCopilot.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class FinancialParameterTests(ApiFactory factory)
{
    [Fact]
    public async Task Seeded_parameters_resolve_for_today()
    {
        using var scope = factory.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IFinancialParameterProvider>();

        var p = await provider.GetAsync(new DateOnly(2026, 12, 4), CancellationToken.None);

        Assert.False(p.IsApproximate);
        Assert.Equal(0.0425m, p.KmhRate);
        Assert.Equal(0.0375m, p.CardInterestRate(30_000m));
        Assert.Equal(0.40m, p.MinPaymentRate(150_000m));
        Assert.Equal(1.30m, p.KmhTaxFactor);
    }

    [Fact]
    public async Task User_settings_take_priority_and_safety_buffer_defaults()
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = DateTimeOffset.UtcNow };
        await using (var db = factory.CreateDbContext())
        {
            db.Add(user);
            db.Add(new UserSettings { UserId = user.Id, KmhRate = 0.0389m });
            await db.SaveChangesAsync();
        }

        using var scope = factory.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IFinancialParameterProvider>();
        var p = await provider.GetForUserAsync(user.Id, new DateOnly(2026, 12, 4), CancellationToken.None);
        var other = await provider.GetForUserAsync(Guid.NewGuid(), new DateOnly(2026, 12, 4), CancellationToken.None);

        Assert.Equal(0.0389m, p.KmhRate);
        Assert.Equal(0.0325m, p.CardInterestRate(1_000m));
        Assert.Equal(0.0425m, other.KmhRate);
        await using (var db = factory.CreateDbContext())
        {
            var settings = await db.UserSettings.SingleAsync(s => s.UserId == user.Id);
            Assert.Equal(1000m, settings.SafetyBuffer);
        }
    }

    [Fact]
    public async Task Key_and_effective_date_are_unique()
    {
        await using var db = factory.CreateDbContext();
        db.Add(new FinancialParameter { Key = FinancialParameterKeys.KmhRate, Value = 0.05m, EffectiveFrom = new DateOnly(2026, 10, 1), Source = "test" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
