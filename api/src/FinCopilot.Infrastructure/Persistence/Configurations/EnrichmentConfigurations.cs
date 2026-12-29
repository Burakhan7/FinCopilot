using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinCopilot.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.Property(x => x.Slug).HasMaxLength(64);
        b.HasIndex(x => x.Slug).IsUnique();
        b.Property(x => x.NameTr).HasMaxLength(128);
        b.Property(x => x.Icon).HasMaxLength(64);
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.NoAction);

        // Sabit kimlikli birleşik liste (K1); bkz. CategoryCatalog
        b.HasData(CategoryCatalog.All.Select(c => new Category
        {
            Id = c.Id, Slug = c.Slug, NameTr = c.NameTr, ParentId = c.ParentId, Icon = c.Icon,
            IsIncome = c.IsIncome, IsTransfer = c.IsTransfer, SortOrder = c.SortOrder,
        }));
    }
}

internal sealed class MerchantConfiguration : IEntityTypeConfiguration<Merchant>
{
    public void Configure(EntityTypeBuilder<Merchant> b)
    {
        b.Property(x => x.CanonicalName).HasMaxLength(128);
        b.HasIndex(x => x.CanonicalName).IsUnique();
        b.Property(x => x.DisplayName).HasMaxLength(128);
        b.Property(x => x.LogoUrl).HasMaxLength(512);
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.DefaultCategoryId).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x => x.Aliases).WithOne().HasForeignKey(a => a.MerchantId).OnDelete(DeleteBehavior.Cascade);
        b.HasData(MerchantCatalog.Merchants);
    }
}

internal sealed class MerchantAliasConfiguration : IEntityTypeConfiguration<MerchantAlias>
{
    public void Configure(EntityTypeBuilder<MerchantAlias> b)
    {
        b.Property(x => x.Pattern).HasMaxLength(256);
        b.Property(x => x.PatternType).HasMaxLength(16);
        b.Property(x => x.Source).HasMaxLength(16);
        b.HasIndex(x => new { x.PatternType, x.Pattern }).IsUnique();
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        b.HasData(MerchantCatalog.Aliases);
    }
}

internal sealed class UserCategoryRuleConfiguration : IEntityTypeConfiguration<UserCategoryRule>
{
    public void Configure(EntityTypeBuilder<UserCategoryRule> b)
    {
        b.Property(x => x.MatchKey).HasMaxLength(256);
        b.HasIndex(x => new { x.UserId, x.MatchKey }).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class CategoryCorrectionConfiguration : IEntityTypeConfiguration<CategoryCorrection>
{
    public void Configure(EntityTypeBuilder<CategoryCorrection> b)
    {
        b.Property(x => x.TransactionKind).HasMaxLength(16);
        b.Property(x => x.OldSource).HasMaxLength(16);
        b.Property(x => x.OldConfidence).HasPrecision(5, 4);
        b.Property(x => x.ModelVersion).HasMaxLength(64);
        b.Property(x => x.DescriptionNormalized).HasMaxLength(512);
        b.Property(x => x.CounterpartyKey).HasMaxLength(128);
        b.Property(x => x.IslTur).HasMaxLength(16);
        b.Property(x => x.IslAmc).HasMaxLength(16);
        b.Property(x => x.Direction).HasMaxLength(1);
        b.Property(x => x.Kanal).HasMaxLength(16);
        // Federe öğrenmede kullanıcı = istemci: veri kullanıcı bazında, zamana göre okunur.
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.OldCategoryId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.NewCategoryId).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class RecurringItemConfiguration : IEntityTypeConfiguration<RecurringItem>
{
    public void Configure(EntityTypeBuilder<RecurringItem> b)
    {
        b.Property(x => x.Type).HasMaxLength(16);
        b.Property(x => x.Name).HasMaxLength(128);
        b.Property(x => x.CounterpartyKey).HasMaxLength(128);
        b.Property(x => x.Status).HasMaxLength(16);
        b.Property(x => x.Source).HasMaxLength(16);
        b.Property(x => x.Direction).HasMaxLength(1).IsFixedLength().IsUnicode(false);
        b.Property(x => x.Activity).HasMaxLength(16);
        b.Property(x => x.AmountTolerance).HasPrecision(5, 4);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_recurring_items_type", "type IN ('subscription','rent','dues','salary','bill','loan','tax','transfer_in','transfer_out','own_transfer','other')");
            t.HasCheckConstraint("ck_recurring_items_status", "status IN ('suggested','confirmed','rejected','manual')");
            t.HasCheckConstraint("ck_recurring_items_activity", "activity IN ('active','overdue','inactive')");
            t.HasCheckConstraint("ck_recurring_items_direction", "direction IN ('A','B')");
        });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Merchant>().WithMany().HasForeignKey(x => x.MerchantId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => new { x.UserId, x.Status });
        // Reddedilen kalem aynı anahtar + periyotla bir daha önerilmez; farklı periyotla yeni öneri olabilir (İP4-6).
        b.HasIndex(x => new { x.UserId, x.CounterpartyKey, x.PeriodDays }).IsUnique().HasFilter("counterparty_key IS NOT NULL");
    }
}

internal sealed class MerchantMccEntryConfiguration : IEntityTypeConfiguration<MerchantMccEntry>
{
    public void Configure(EntityTypeBuilder<MerchantMccEntry> b)
    {
        b.ToTable("merchant_mcc_dictionary");
        b.Property(x => x.MerchantKey).HasMaxLength(200);
        b.Property(x => x.CleanName).HasMaxLength(200);
        b.Property(x => x.Mcc).HasMaxLength(4).IsFixedLength().IsUnicode(false);
        b.HasIndex(x => x.MerchantKey).IsUnique();
    }
}

internal sealed class EnrichmentRunConfiguration : IEntityTypeConfiguration<EnrichmentRun>
{
    public void Configure(EntityTypeBuilder<EnrichmentRun> b)
    {
        b.ToTable("enrichment_runs", t => t.HasCheckConstraint("ck_enrichment_runs_state", "state IN ('queued', 'running')"));
        b.HasKey(x => x.UserId);
        b.Property(x => x.State).HasMaxLength(16).IsUnicode(false);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MccCategoryConfiguration : IEntityTypeConfiguration<MccCategory>
{
    public void Configure(EntityTypeBuilder<MccCategory> b)
    {
        b.HasKey(x => x.Mcc);
        b.Property(x => x.Mcc).HasMaxLength(4).IsFixedLength().IsUnicode(false);
        b.Property(x => x.Source).HasMaxLength(64);
        b.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        b.HasData(MccCatalog.All);
    }
}
