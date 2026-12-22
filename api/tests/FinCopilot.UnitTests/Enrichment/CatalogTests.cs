using System.Security.Cryptography;
using System.Text;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence.Seed;

namespace FinCopilot.UnitTests.Enrichment;

public class CatalogTests
{
    [Fact]
    public void Category_ids_and_slugs_are_unique_and_parents_exist()
    {
        var all = CategoryCatalog.All;

        Assert.Equal(33, all.Count);
        Assert.Equal(all.Count, all.Select(c => c.SortOrder).Distinct().Count());
        Assert.Equal(all.Count, all.Select(c => c.Id).Distinct().Count());
        Assert.Equal(all.Count, all.Select(c => c.Slug).Distinct().Count());
        Assert.All(all.Where(c => c.ParentId is not null), c =>
        {
            var parent = Assert.Single(all, p => p.Id == c.ParentId);
            Assert.Null(parent.ParentId); // en fazla iki seviye
            Assert.Equal(parent.IsIncome, c.IsIncome);
        });
    }

    [Fact]
    public void Transfer_categories_are_marked()
    {
        string[] transfers = ["kredi-karti-odemesi", "transfer-giden", "transfer-gelen", "kendi-hesaplari-arasi"];

        Assert.Equal(transfers.Order(), CategoryCatalog.All.Where(c => c.IsTransfer).Select(c => c.Slug).Order());
        Assert.Throws<ArgumentException>(() => CategoryCatalog.IdOf("yok-boyle"));
    }

    [Fact]
    public void Merchant_seed_is_consistent()
    {
        var merchants = MerchantCatalog.Merchants.ToList();
        var aliases = MerchantCatalog.Aliases.ToList();
        var categoryIds = CategoryCatalog.All.Select(c => c.Id).ToHashSet();

        Assert.Equal(merchants.Count, merchants.Select(m => m.CanonicalName).Distinct().Count());
        Assert.Equal(merchants.Count, merchants.Select(m => m.Id).Distinct().Count());
        Assert.Equal(aliases.Count, aliases.Select(a => (a.PatternType, a.Pattern)).Distinct().Count());
        Assert.All(aliases, a => Assert.Contains(merchants, m => m.Id == a.MerchantId));
        Assert.All(merchants, m => Assert.Contains(aliases, a => a.MerchantId == m.Id));
        Assert.All(merchants.Where(m => m.DefaultCategoryId is not null), m => Assert.Contains(m.DefaultCategoryId!.Value, categoryIds));
        Assert.All(aliases.Where(a => a.CategoryId is not null), a => Assert.Contains(a.CategoryId!.Value, categoryIds));
        // Kalıplar normalize biçimde: büyük harf, Türkçe karakter yok.
        Assert.All(aliases.Where(a => a.PatternType != "regex"), a =>
            Assert.Matches(@"^[A-Z0-9][A-Z0-9 .*/&-]*$", a.Pattern));
    }

    /// <summary>
    /// Katalog 14.12.2026'da donduruldu: bağımsız test seti (ai-service/data/test_real.csv) bundan sonra toplanır.
    /// Bu test kırıldıysa listeye ekleme/çıkarma yapılmıştır; toplanmış test seti artık bağımsız sayılmaz.
    /// </summary>
    [Fact]
    public void Catalog_is_frozen()
    {
        var merchants = MerchantCatalog.Merchants.ToDictionary(m => m.Id);
        var lines = MerchantCatalog.Aliases
            .Select(a => $"{a.PatternType}|{a.Pattern}|{a.CategoryId ?? merchants[a.MerchantId].DefaultCategoryId}")
            .Order(StringComparer.Ordinal);

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));

        Assert.Equal("565FF9D42DFB8EE2FBFE8A8A4C0A3C703AB0895AE5EB0104C45A7AFE55F7C82F", hash);
    }

    [Fact]
    public void Osm_brands_extend_the_curated_list_without_overriding_it()
    {
        var merchants = MerchantCatalog.Merchants.ToDictionary(m => m.CanonicalName);

        Assert.Equal(CategoryCatalog.IdOf("akaryakit"), merchants["LUKOIL"].DefaultCategoryId); // yalnız OSM'de
        Assert.Equal(CategoryCatalog.IdOf("telefon-internet"), merchants["TURKCELL"].DefaultCategoryId); // OSM: elektronik
        Assert.DoesNotContain("MIGROS JET", merchants.Keys); // MIGROS kalıbı zaten tanıyor
    }

    [Fact]
    public void Marketplaces_have_no_default_category_but_their_arms_do()
    {
        var merchants = MerchantCatalog.Merchants.ToDictionary(m => m.CanonicalName);
        var aliases = MerchantCatalog.Aliases.ToDictionary(a => a.Pattern);

        Assert.Null(merchants["TRENDYOL"].DefaultCategoryId);
        Assert.Null(merchants["HEPSIBURADA"].DefaultCategoryId);
        Assert.Equal(CategoryCatalog.IdOf("market"), aliases["TRENDYOL GO"].CategoryId);
        Assert.Equal(CategoryCatalog.IdOf("yeme-icme"), aliases["GETIR YEMEK"].CategoryId);
        Assert.Equal(CategoryCatalog.IdOf("ulasim"), aliases["BILETIX * ULASIM"].CategoryId);
        Assert.Null(aliases["BILETIX"].CategoryId);
        Assert.Equal(CategoryCatalog.IdOf("eglence"), merchants["BILETIX"].DefaultCategoryId);
    }

    [Fact]
    public void Stable_ids_do_not_change_between_runs()
    {
        Assert.Equal(MerchantCatalog.StableId("merchant", "MIGROS"), MerchantCatalog.StableId("merchant", "MIGROS"));
        Assert.NotEqual(MerchantCatalog.StableId("merchant", "MIGROS"), MerchantCatalog.StableId("alias", "MIGROS"));
    }
}
