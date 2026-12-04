using FinCopilot.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using static FinCopilot.Domain.Rules.FinancialParameterKeys;

namespace FinCopilot.Infrastructure.Persistence.Configurations;

internal sealed class FinancialParameterConfiguration : IEntityTypeConfiguration<FinancialParameter>
{
    public void Configure(EntityTypeBuilder<FinancialParameter> b)
    {
        b.Property(x => x.Key).HasMaxLength(64);
        b.Property(x => x.Value).HasPrecision(19, 6);
        b.Property(x => x.Source).HasMaxLength(256);
        b.HasIndex(x => new { x.Key, x.EffectiveFrom }).IsUnique();

        // docs/mock-veri-parametreleri.md Bölüm 1 (araştırma 14.10.2026). Oranlar aylık kesir (K9).
        var from = new DateOnly(2026, 10, 1);
        const string tcmb = "TCMB azami faiz oranları, 01.10.2026";
        const string bddk = "BDDK asgari ödeme kararı, Ekim 2026 (eşik 50.000 → 100.000)";
        const string tax = "Vergi mevzuatı: faiz tutarı üzerinden BSMV %15 + KKDF %15";
        var id = 0;
        FinancialParameter P(string key, decimal value, string source) =>
            new() { Id = ++id, Key = key, Value = value, EffectiveFrom = from, Source = source };

        b.HasData(
            P(CardInterestTier1, 0.0325m, tcmb),
            P(CardInterestTier2, 0.0375m, tcmb),
            P(CardInterestTier3, 0.0425m, tcmb),
            P(CardInterestTier1Limit, 30_000m, tcmb),
            P(CardInterestTier2Limit, 180_000m, tcmb),
            P(CardLateTier1, 0.0355m, tcmb),
            P(CardLateTier2, 0.0405m, tcmb),
            P(CardLateTier3, 0.0455m, tcmb),
            P(KmhRate, 0.0425m, tcmb),
            P(KmhLateRate, 0.0455m, tcmb),
            P(MinPaymentRateLow, 0.20m, bddk),
            P(MinPaymentRateHigh, 0.40m, bddk),
            P(MinPaymentLimitThreshold, 100_000m, bddk),
            P(KmhBsmv, 0.15m, tax + "; KMH: Yapı Kredi ürün ücretleri, DenizBank Taksitli KMH formu"),
            P(KmhKkdf, 0.15m, tax + "; KMH: Yapı Kredi ürün ücretleri, DenizBank Taksitli KMH formu"),
            P(CardBsmv, 0.15m, tax),
            P(CardKkdf, 0.15m, tax));
    }
}
