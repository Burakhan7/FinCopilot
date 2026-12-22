
namespace FinCopilot.Domain.Enrichment;

/// <summary>
/// Kategori listesi (karar K1: birleşik, iki seviyeli; Mock HHS üreteç etiketleriyle birebir eşlenir).
/// Kimlikler sabittir: kurallar, ai-service etiketleri ve kullanıcı düzeltmeleri slug ile konuşur, id değişmez.
/// Simgeler Material Icons adlarıdır (mobil).
/// </summary>
public static class CategoryCatalog
{
    public static readonly IReadOnlyList<Category> All =
    [
        // Gider
        C(1, "market", "Market", "shopping_cart"),
        C(2, "yeme-icme", "Yeme-İçme", "restaurant"),
        C(3, "akaryakit", "Akaryakıt", "local_gas_station"),
        C(4, "ulasim", "Ulaşım", "directions_bus"),
        C(5, "giyim", "Giyim", "checkroom"),
        C(6, "elektronik", "Elektronik", "devices"),
        C(7, "saglik-kozmetik", "Sağlık ve Kozmetik", "local_pharmacy"),
        C(8, "eglence", "Eğlence", "theaters"),
        C(9, "ev-yasam", "Ev ve Yaşam", "chair"),
        C(10, "seyahat", "Seyahat", "flight"),
        C(11, "abonelik", "Abonelik", "subscriptions"),
        C(12, "fatura", "Fatura", "receipt_long"),
        C(13, "kira", "Kira", "home"),
        C(14, "aidat", "Aidat", "apartment"),
        C(15, "egitim", "Eğitim", "school"),
        C(16, "vergi-sgk", "Vergi ve SGK", "account_balance"),
        C(17, "banka-masrafi", "Banka Masrafı", "request_quote"),
        C(18, "kredi-karti-odemesi", "Kredi Kartı Ödemesi", "credit_card", transfer: true),
        C(19, "nakit-cekim", "Nakit Çekim", "local_atm"),
        C(20, "transfer-giden", "Giden Transfer", "call_made", transfer: true),
        C(21, "diger", "Diğer", "more_horiz"),

        // Fatura alt kategorileri
        C(22, "elektrik", "Elektrik", "bolt", parent: 12),
        C(23, "dogalgaz", "Doğalgaz", "local_fire_department", parent: 12),
        C(24, "su", "Su", "water_drop", parent: 12),
        C(25, "telefon-internet", "Telefon ve İnternet", "wifi", parent: 12),

        // Gelir
        C(26, "maas", "Maaş", "payments", income: true),
        C(27, "burs-harclik", "Burs ve Harçlık", "volunteer_activism", income: true),
        C(28, "serbest-gelir", "Serbest Gelir", "work", income: true),
        C(29, "transfer-gelen", "Gelen Transfer", "call_received", income: true, transfer: true),
        C(30, "iade", "İade", "undo", income: true),
        C(31, "diger-gelir", "Diğer Gelir", "add_circle", income: true),

        // Nötr
        C(32, "kendi-hesaplari-arasi", "Hesaplarım Arası", "swap_horiz", transfer: true),

        // Sonradan eklenen gider (22.12.2026): kimlikler değişmez, sıra SortOrder'la
        C(33, "kredi-odemesi", "Kredi Ödemesi", "account_balance_wallet", sort: 175),
    ];

    private static Category C(int id, string slug, string name, string icon,
        int? parent = null, bool income = false, bool transfer = false, int? sort = null) => new()
    {
        Id = id,
        Slug = slug,
        NameTr = name,
        Icon = icon,
        ParentId = parent,
        IsIncome = income,
        IsTransfer = transfer,
        SortOrder = sort ?? id * 10,
    };

    public static int IdOf(string slug) =>
        All.FirstOrDefault(c => c.Slug == slug)?.Id ?? throw new ArgumentException($"Bilinmeyen kategori: {slug}", nameof(slug));
}
