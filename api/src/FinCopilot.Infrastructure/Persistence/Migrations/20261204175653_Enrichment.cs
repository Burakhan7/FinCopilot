using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Enrichment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "category_id",
                table: "merchant_aliases",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_transfer",
                table: "categories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "category_corrections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    transaction_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    transaction_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    old_category_id = table.Column<int>(type: "int", nullable: true),
                    old_source = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    old_confidence = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true),
                    model_version = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    new_category_id = table.Column<int>(type: "int", nullable: false),
                    applied_to_merchant = table.Column<bool>(type: "bit", nullable: false),
                    description_normalized = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    counterparty_key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    isl_tur = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    isl_amc = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    direction = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    kanal = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_category_corrections", x => x.id);
                    table.ForeignKey(
                        name: "fk_category_corrections_categories_new_category_id",
                        column: x => x.new_category_id,
                        principalTable: "categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_category_corrections_categories_old_category_id",
                        column: x => x.old_category_id,
                        principalTable: "categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_category_corrections_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_category_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    match_key = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    category_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_category_rules", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_category_rules_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_user_category_rules_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Kimlikler sabit kalırken slug'lar yer değiştiriyor (örn. 9 eglence → 8): güncelleme sırasında
            // benzersiz indeks çakışmasın diye indeks kaldırılıp sonda yeniden kurulur.
            migrationBuilder.DropIndex(
                name: "ix_categories_slug",
                table: "categories");

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "icon", "is_transfer" },
                values: new object[] { "shopping_cart", false });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 2,
                columns: new[] { "icon", "is_transfer" },
                values: new object[] { "restaurant", false });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 3,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "local_gas_station", false, "Akaryakıt", "akaryakit" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 4,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "directions_bus", false, "Ulaşım", "ulasim" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 5,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "checkroom", false, "Giyim", "giyim" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 6,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "devices", false, "Elektronik", "elektronik" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 7,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "local_pharmacy", false, "Sağlık ve Kozmetik", "saglik-kozmetik" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 8,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "theaters", false, "Eğlence", "eglence" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 9,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "chair", false, "Ev ve Yaşam", "ev-yasam" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 10,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "flight", false, "Seyahat", "seyahat" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 11,
                columns: new[] { "icon", "is_income", "is_transfer", "name_tr", "slug" },
                values: new object[] { "subscriptions", false, false, "Abonelik", "abonelik" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 12,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "receipt_long", false, "Fatura", "fatura" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 13,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "home", false, "Kira", "kira" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 14,
                columns: new[] { "icon", "is_transfer", "name_tr", "slug" },
                values: new object[] { "apartment", false, "Aidat", "aidat" });

            migrationBuilder.InsertData(
                table: "categories",
                columns: new[] { "id", "icon", "is_income", "is_transfer", "name_tr", "parent_id", "slug", "sort_order" },
                values: new object[,]
                {
                    { 15, "school", false, false, "Eğitim", null, "egitim", 15 },
                    { 16, "account_balance", false, false, "Vergi ve SGK", null, "vergi-sgk", 16 },
                    { 17, "request_quote", false, false, "Banka Masrafı", null, "banka-masrafi", 17 },
                    { 18, "credit_card", false, true, "Kredi Kartı Ödemesi", null, "kredi-karti-odemesi", 18 },
                    { 19, "local_atm", false, false, "Nakit Çekim", null, "nakit-cekim", 19 },
                    { 20, "call_made", false, true, "Giden Transfer", null, "transfer-giden", 20 },
                    { 21, "more_horiz", false, false, "Diğer", null, "diger", 21 },
                    { 22, "bolt", false, false, "Elektrik", 12, "elektrik", 22 },
                    { 23, "local_fire_department", false, false, "Doğalgaz", 12, "dogalgaz", 23 },
                    { 24, "water_drop", false, false, "Su", 12, "su", 24 },
                    { 25, "wifi", false, false, "Telefon ve İnternet", 12, "telefon-internet", 25 },
                    { 26, "payments", true, false, "Maaş", null, "maas", 26 },
                    { 27, "volunteer_activism", true, false, "Burs ve Harçlık", null, "burs-harclik", 27 },
                    { 28, "work", true, false, "Serbest Gelir", null, "serbest-gelir", 28 },
                    { 29, "call_received", true, true, "Gelen Transfer", null, "transfer-gelen", 29 },
                    { 30, "undo", true, false, "İade", null, "iade", 30 },
                    { 31, "add_circle", true, false, "Diğer Gelir", null, "diger-gelir", 31 },
                    { 32, "swap_horiz", false, true, "Hesaplarım Arası", null, "kendi-hesaplari-arasi", 32 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_categories_slug",
                table: "categories",
                column: "slug",
                unique: true);

            migrationBuilder.InsertData(
                table: "merchants",
                columns: new[] { "id", "canonical_name", "default_category_id", "display_name", "logo_url" },
                values: new object[,]
                {
                    { new Guid("01c2edfe-5fb2-8b33-3030-1cf92340fc7e"), "AVIS", 10, "Avis", null },
                    { new Guid("05e59b64-7864-3e17-5f20-bb2db9d9ffe3"), "MACFIT", 11, "MACFit", null },
                    { new Guid("0d5491a1-8ab1-925a-2e74-35cb61b7b91e"), "TEKNOSA", 6, "Teknosa", null },
                    { new Guid("0e39c08e-a7ee-a7a5-4a7b-6d8be0ac501f"), "UBER", 4, "Uber", null },
                    { new Guid("145264f1-b2e9-a1ad-bb93-05992068bf6f"), "PEGASUS", null, "Pegasus", null },
                    { new Guid("1539640d-4c7f-9a26-465e-d7062db57ff0"), "MCDONALDS", 2, "McDonald's", null },
                    { new Guid("1b6f9137-3638-3363-34b8-a4ea7735b0f3"), "MEDIAMARKT", 6, "MediaMarkt", null },
                    { new Guid("1ccead4e-6445-d99d-caeb-53caabb99a84"), "FLO", 5, "FLO", null },
                    { new Guid("22b3422d-6afb-62c8-d15d-123ed82d89a1"), "AMAZON", null, "Amazon", null },
                    { new Guid("2ee906dc-386d-9baf-d227-4c1458052fe5"), "GETIR", 1, "Getir", null },
                    { new Guid("33c2dbef-7dc1-1ee6-6445-7285421e2614"), "OBILET", 4, "obilet", null },
                    { new Guid("357c4170-d39a-8c19-1949-ffe253d9a7e8"), "HEPSIBURADA", null, "Hepsiburada", null },
                    { new Guid("3e520acf-844d-44e4-8975-9f13cd82bdb8"), "OPET", 3, "Opet", null },
                    { new Guid("4131084d-c8ba-be5b-6862-74c4ef0c5ffd"), "WATSONS", 7, "Watsons", null },
                    { new Guid("47ee7afe-9f06-10d0-9cf0-0c79c727c6e6"), "THY", 4, "Türk Hava Yolları", null },
                    { new Guid("49226fe5-6c69-894c-e136-b701a1a5646b"), "OPENAI", 11, "OpenAI", null },
                    { new Guid("4bb07c92-f46e-654e-181c-8185d23103cd"), "BIM", 1, "BİM", null },
                    { new Guid("4c4f1586-3476-87bf-0486-4e565fe4ec3d"), "NETFLIX", 11, "Netflix", null },
                    { new Guid("5424c99b-507b-e969-98d2-1d8099845309"), "FILE", 1, "File", null },
                    { new Guid("558a3ef0-dc3f-7c29-5ad4-9b8e58abcc76"), "CARREFOURSA", 1, "CarrefourSA", null },
                    { new Guid("64d0c94b-b762-81e1-2081-302d55cd05f1"), "SHELL", 3, "Shell", null },
                    { new Guid("65b91af6-d574-9a02-7ba0-318691387503"), "LC WAIKIKI", 5, "LC Waikiki", null },
                    { new Guid("6aabe5cd-d72e-5a9a-9473-bcd717d4dc45"), "IKEA", 9, "IKEA", null },
                    { new Guid("7371f0cf-7cd6-8967-ec00-ec5d8516b55a"), "KAHVE DUNYASI", 2, "Kahve Dünyası", null },
                    { new Guid("754b848e-515a-33ed-e87e-ee2f269801d5"), "PETROL OFISI", 3, "Petrol Ofisi", null },
                    { new Guid("7d9c2004-fdf9-096e-8a4a-147b3b285613"), "KFC", 2, "KFC", null },
                    { new Guid("800ca01c-c9f8-fb67-1430-c593d39180b3"), "MARTI", 4, "Martı", null },
                    { new Guid("84b61e15-7013-169a-59cb-96a95b3233ca"), "ROSSMANN", 7, "Rossmann", null },
                    { new Guid("873eac08-6602-4300-b624-f9f821464bc1"), "AYTEMIZ", 3, "Aytemiz", null },
                    { new Guid("8d971acc-7624-e608-3d5b-521056864dfc"), "EASYCEP", 6, "Easycep", null },
                    { new Guid("92e74c9c-5ed3-9949-a8d1-d0ce24c3dba7"), "MADO", 2, "Mado", null },
                    { new Guid("96dec5e8-c878-e902-9c41-c9a3ad35d1f4"), "AIRBNB", 10, "Airbnb", null },
                    { new Guid("98bffabb-9fb1-5533-de54-cb7689a36365"), "SPOTIFY", 11, "Spotify", null },
                    { new Guid("9d58173f-a427-20d3-b530-919c8b18f53d"), "MIGROS", 1, "Migros", null },
                    { new Guid("9e3f7a6e-c830-2e56-37e4-cd66728911b6"), "DEFACTO", 5, "DeFacto", null },
                    { new Guid("9f30ab65-37d1-0e53-1b3d-094f1dec434b"), "ADOBE", 11, "Adobe", null },
                    { new Guid("a9e1967a-7968-67b0-7f65-01860c990ee3"), "VATAN BILGISAYAR", 6, "Vatan Bilgisayar", null },
                    { new Guid("aacc77d4-5227-b9b0-12bc-101b276d6931"), "YOUTUBE PREMIUM", 11, "YouTube Premium", null },
                    { new Guid("b3f156cf-d95a-d91d-4684-a677c9843e85"), "STARBUCKS", 2, "Starbucks", null },
                    { new Guid("b3fedc42-8770-051a-6a01-6dea3d2ac271"), "BOOKING.COM", 10, "Booking.com", null },
                    { new Guid("b4824186-932d-4edb-1a4c-f758ca5571f5"), "FIGMA", 11, "Figma", null },
                    { new Guid("b4a4795b-c169-6413-d460-942065c64894"), "BP", 3, "BP", null },
                    { new Guid("b6aa52d8-5a42-207f-b22f-473778a4d523"), "POPEYES", 2, "Popeyes", null },
                    { new Guid("bcbe9154-301a-2177-ce80-ed31e1de9e7a"), "APPLE", 11, "Apple", null },
                    { new Guid("c180e534-4f3f-6d52-fc3d-278ee2995977"), "GRATIS", 7, "Gratis", null },
                    { new Guid("c3c28755-599d-ac56-da36-a5869a303965"), "TOTAL", 3, "TotalEnergies", null },
                    { new Guid("c58dad38-91d6-eb45-1336-7aa46916825b"), "CINEMAXIMUM", 8, "Cinemaximum", null },
                    { new Guid("c71b2106-5c8b-c729-2857-0013ea653094"), "METRO", 1, "Metro", null },
                    { new Guid("cc1e1d62-2fb2-4003-cd55-c7c8b9ed2da4"), "ZARA", 5, "Zara", null },
                    { new Guid("d199750e-8a17-ccd3-b84f-660d71f68b9e"), "BILETIX", 8, "Biletix", null },
                    { new Guid("d1f81bef-8c80-c01f-de51-c17cb92063c5"), "AMAZON PRIME", 11, "Amazon Prime", null },
                    { new Guid("ddd5dbed-34d6-60af-b4c1-8e013440ed9d"), "KOTON", 5, "Koton", null },
                    { new Guid("de3ccc71-13e5-7d69-51fb-79c518eba56a"), "YEMEKSEPETI", 2, "Yemeksepeti", null },
                    { new Guid("de78bb72-61c6-6102-d5fc-e5f66e254463"), "A101", 1, "A101", null },
                    { new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "TRENDYOL", null, "Trendyol", null },
                    { new Guid("e21a0b28-f9ab-b990-cab5-6b5f96a7a2fc"), "ENGLISH HOME", 9, "English Home", null },
                    { new Guid("e245c4c3-531e-e5f7-ed5b-226c7004a62c"), "DISNEY PLUS", 11, "Disney+", null },
                    { new Guid("e68fb678-b1ac-d962-88b1-cc15aaceaa8b"), "ISTANBULKART", 4, "İstanbulkart", null },
                    { new Guid("e6ad6489-9fa9-4fda-2c07-1b3ef49d457f"), "STEAM", 8, "Steam", null },
                    { new Guid("e7c362e7-5705-2f1c-f0cd-8da4ec035e74"), "PLAYSTATION NETWORK", 8, "PlayStation Network", null },
                    { new Guid("eb8b5249-70ac-e0fd-62d0-8fd98e7eea06"), "TARIM KREDI", 1, "Tarım Kredi", null },
                    { new Guid("f35a74c1-ba23-5614-abc8-99174205cb4d"), "BURGER KING", 2, "Burger King", null },
                    { new Guid("f40217b0-c9a2-cb98-335a-c545e12e0a63"), "KOCTAS", 9, "Koçtaş", null },
                    { new Guid("f83302e7-3501-2f39-294d-8587a12fd46f"), "SOK", 1, "ŞOK", null },
                    { new Guid("f8860617-424c-3f23-d0cd-f346961c7334"), "MAVI", 5, "Mavi", null },
                    { new Guid("fc136846-7b3d-c44b-f2c5-83537ffd334f"), "DOMINOS", 2, "Domino's", null },
                    { new Guid("fc1e44db-0f60-e235-3aa8-42d6f31d5bb7"), "SIMIT SARAYI", 2, "Simit Sarayı", null },
                    { new Guid("fc29d1e0-1067-ccb0-32a3-6ece9b94fbf5"), "BITAKSI", 4, "BiTaksi", null },
                    { new Guid("fd37c4f3-33b2-19a3-3075-83e51c1bbc42"), "N11", null, "n11", null },
                    { new Guid("ff80171d-856b-0734-7d58-1a0c41b810d8"), "HAKMAR", 1, "Hakmar", null }
                });

            migrationBuilder.InsertData(
                table: "merchant_aliases",
                columns: new[] { "id", "category_id", "merchant_id", "pattern", "pattern_type", "source" },
                values: new object[,]
                {
                    { new Guid("00bd3ea2-4f24-dc48-9fec-611796d0e576"), null, new Guid("9d58173f-a427-20d3-b530-919c8b18f53d"), "MIGROS", "prefix", "seed" },
                    { new Guid("02395a2c-9d53-e927-e04e-6a0dca9c1668"), null, new Guid("2ee906dc-386d-9baf-d227-4c1458052fe5"), "GETIR", "prefix", "seed" },
                    { new Guid("044d48e4-9ce0-efac-1e3b-98f5d2075a76"), null, new Guid("de78bb72-61c6-6102-d5fc-e5f66e254463"), "A101", "prefix", "seed" },
                    { new Guid("053fb4e8-f172-1882-aa34-3da3bda4bd03"), null, new Guid("b4a4795b-c169-6413-d460-942065c64894"), "BP", "prefix", "seed" },
                    { new Guid("06a68fac-251d-2bbd-2739-7fbfc1d0cac9"), null, new Guid("aacc77d4-5227-b9b0-12bc-101b276d6931"), "YOUTUBEPREMIUM", "prefix", "seed" },
                    { new Guid("076d028b-2298-03d5-196f-f128bc510adb"), null, new Guid("4c4f1586-3476-87bf-0486-4e565fe4ec3d"), "NETFLIX", "prefix", "seed" },
                    { new Guid("08510f8e-dcb2-ef6d-17a3-84770fd2ec22"), null, new Guid("7371f0cf-7cd6-8967-ec00-ec5d8516b55a"), "KAHVE DUNYASI", "prefix", "seed" },
                    { new Guid("09688b50-df82-7bb0-c893-9e6f97d1bf22"), null, new Guid("1b6f9137-3638-3363-34b8-a4ea7735b0f3"), "MEDIAMARKT", "prefix", "seed" },
                    { new Guid("0a43e087-f107-d151-b828-2dd4a14bcc68"), null, new Guid("f83302e7-3501-2f39-294d-8587a12fd46f"), "SOK MARKET", "prefix", "seed" },
                    { new Guid("0a54939c-0a52-840f-4804-dd80c4dc33e9"), null, new Guid("754b848e-515a-33ed-e87e-ee2f269801d5"), "PETROL OFISI", "prefix", "seed" },
                    { new Guid("0cb88da9-c15c-32dc-72a5-0bbe9a87beaf"), null, new Guid("e7c362e7-5705-2f1c-f0cd-8da4ec035e74"), "PLAYSTATION", "prefix", "seed" },
                    { new Guid("0d876f92-55a5-0b51-1adc-360b1f7b3f48"), null, new Guid("0e39c08e-a7ee-a7a5-4a7b-6d8be0ac501f"), "UBER * TRIP", "prefix", "seed" },
                    { new Guid("19e52d35-2295-6649-7e54-0df0adc01cab"), null, new Guid("fc136846-7b3d-c44b-f2c5-83537ffd334f"), "DOMINOS", "prefix", "seed" },
                    { new Guid("21b44faa-07a0-6690-d534-0f181ac9f41e"), null, new Guid("47ee7afe-9f06-10d0-9cf0-0c79c727c6e6"), "THY", "prefix", "seed" },
                    { new Guid("29a1453e-535d-f587-d709-d118f0423099"), null, new Guid("754b848e-515a-33ed-e87e-ee2f269801d5"), "PO PETROL", "prefix", "seed" },
                    { new Guid("2a361bc5-5e86-98f0-9069-bd7ef1866059"), null, new Guid("f8860617-424c-3f23-d0cd-f346961c7334"), "MAVI GIYIM", "prefix", "seed" },
                    { new Guid("2c3199e1-404f-42f0-503c-e0accf850ca1"), null, new Guid("4c4f1586-3476-87bf-0486-4e565fe4ec3d"), "NETFLIX.COM", "prefix", "seed" },
                    { new Guid("2f5d89e4-011c-ccf3-8b0c-8bf8cde4f41a"), null, new Guid("aacc77d4-5227-b9b0-12bc-101b276d6931"), "GOOGLE * YOUTUBE", "prefix", "seed" },
                    { new Guid("306b504b-b4a5-6dc2-2265-683583b70005"), null, new Guid("84b61e15-7013-169a-59cb-96a95b3233ca"), "ROSSMANN", "prefix", "seed" },
                    { new Guid("30b7e409-6118-1181-51d8-866d1d006937"), 4, new Guid("d199750e-8a17-ccd3-b84f-660d71f68b9e"), "BILETIX * ULASIM", "prefix", "seed" },
                    { new Guid("33f2db76-6d1c-f833-2eaa-50f0a6e014f4"), null, new Guid("22b3422d-6afb-62c8-d15d-123ed82d89a1"), "AMAZON", "prefix", "seed" },
                    { new Guid("3432c7aa-1fdc-0bc4-2baf-074a7e5edc5e"), null, new Guid("fc29d1e0-1067-ccb0-32a3-6ece9b94fbf5"), "BITAKSI", "prefix", "seed" },
                    { new Guid("379ff080-c24e-006d-8391-8c7bed4c854f"), null, new Guid("7d9c2004-fdf9-096e-8a4a-147b3b285613"), "KFC", "prefix", "seed" },
                    { new Guid("3b53d42c-f2c6-61cc-269e-ef14451c5d94"), null, new Guid("b3fedc42-8770-051a-6a01-6dea3d2ac271"), "BOOKING", "prefix", "seed" },
                    { new Guid("3b96abf4-4864-ca9b-19c4-5ea57927dbc8"), null, new Guid("e7c362e7-5705-2f1c-f0cd-8da4ec035e74"), "PLAYSTATION NETWORK", "prefix", "seed" },
                    { new Guid("3ef5776f-ab1b-ef9a-8811-16911cc21a0f"), null, new Guid("c180e534-4f3f-6d52-fc3d-278ee2995977"), "GRATIS", "prefix", "seed" },
                    { new Guid("407cea6e-fe7a-7997-44a9-5391bf44551b"), null, new Guid("b3f156cf-d95a-d91d-4684-a677c9843e85"), "STARBUCKS", "prefix", "seed" },
                    { new Guid("42710dc9-ac13-06a8-8e87-067d7c2108a2"), null, new Guid("33c2dbef-7dc1-1ee6-6445-7285421e2614"), "OBILET", "prefix", "seed" },
                    { new Guid("46ce07c6-7881-bcf2-10fe-5e0ddb8cee01"), null, new Guid("de3ccc71-13e5-7d69-51fb-79c518eba56a"), "YEMEKSEPETI", "prefix", "seed" },
                    { new Guid("48fb2e3b-4d98-1379-5343-3f9228602b5b"), null, new Guid("cc1e1d62-2fb2-4003-cd55-c7c8b9ed2da4"), "ZARA", "prefix", "seed" },
                    { new Guid("52e5ebd8-f482-3496-dae1-6a8fcae9fc61"), null, new Guid("1539640d-4c7f-9a26-465e-d7062db57ff0"), "MC DONALDS", "prefix", "seed" },
                    { new Guid("55219a87-ae08-7b03-2ab7-a9e929d5cf2f"), null, new Guid("e245c4c3-531e-e5f7-ed5b-226c7004a62c"), "DISNEY PLUS", "prefix", "seed" },
                    { new Guid("55da1b15-61f9-79fa-66e7-1cabd625104f"), null, new Guid("f35a74c1-ba23-5614-abc8-99174205cb4d"), "BURGER KING", "prefix", "seed" },
                    { new Guid("56ef4c9f-e101-cbe8-82f2-63090d2b66cc"), 1, new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "TRENDYOL GO * MARKET", "prefix", "seed" },
                    { new Guid("575f7555-297f-83f5-9410-3552007260eb"), null, new Guid("b4824186-932d-4edb-1a4c-f758ca5571f5"), "FIGMA", "prefix", "seed" },
                    { new Guid("59afe6eb-94a9-58bd-6103-e8a20f5b3559"), null, new Guid("b6aa52d8-5a42-207f-b22f-473778a4d523"), "POPEYES", "prefix", "seed" },
                    { new Guid("5c0d37fa-b0cd-51e3-b38e-91b0976bcf43"), null, new Guid("49226fe5-6c69-894c-e136-b701a1a5646b"), "OPENAI", "prefix", "seed" },
                    { new Guid("5c5eee70-c032-d789-739c-b80cc629be90"), null, new Guid("145264f1-b2e9-a1ad-bb93-05992068bf6f"), "PEGASUS", "prefix", "seed" },
                    { new Guid("5d68513b-17e9-cd89-d45e-d28d3df0f145"), null, new Guid("9f30ab65-37d1-0e53-1b3d-094f1dec434b"), "ADOBE", "prefix", "seed" },
                    { new Guid("5de0f109-ab04-4a8a-f028-10888a5aa9ff"), null, new Guid("0d5491a1-8ab1-925a-2e74-35cb61b7b91e"), "TEKNOSA", "prefix", "seed" },
                    { new Guid("5df53a3a-17bf-52a2-dcbf-3a1fff402b6d"), null, new Guid("c3c28755-599d-ac56-da36-a5869a303965"), "TOTAL ISTASYON", "prefix", "seed" },
                    { new Guid("60c2176a-8cd9-18c3-ee54-5613b18f82d1"), null, new Guid("800ca01c-c9f8-fb67-1430-c593d39180b3"), "MARTI SCOOTER", "prefix", "seed" },
                    { new Guid("653fb24b-b194-04cc-c3e5-54ca82e19309"), null, new Guid("873eac08-6602-4300-b624-f9f821464bc1"), "AYTEMIZ", "prefix", "seed" },
                    { new Guid("65ad8420-4ef6-0a08-6134-5e6ba7192665"), null, new Guid("c71b2106-5c8b-c729-2857-0013ea653094"), "METRO GROSMARKET", "prefix", "seed" },
                    { new Guid("65cd0115-bead-feaf-0375-4a7d7faa43f3"), null, new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "IYZICO * TRENDYOL", "prefix", "seed" },
                    { new Guid("67971869-d722-b074-5c48-cb77f15213cb"), null, new Guid("1539640d-4c7f-9a26-465e-d7062db57ff0"), "MCDONALDS", "prefix", "seed" },
                    { new Guid("689fc0b8-a767-9706-0231-41c320fbebc2"), null, new Guid("fc1e44db-0f60-e235-3aa8-42d6f31d5bb7"), "SIMIT SARAYI", "prefix", "seed" },
                    { new Guid("69261b6e-3068-c79c-5c73-151c55ea17b9"), null, new Guid("4131084d-c8ba-be5b-6862-74c4ef0c5ffd"), "WATSONS", "prefix", "seed" },
                    { new Guid("6da4e3fe-e815-55d1-9304-ae52d8c0eb6d"), null, new Guid("b3fedc42-8770-051a-6a01-6dea3d2ac271"), "BOOKING.COM", "prefix", "seed" },
                    { new Guid("76b4bddb-f00a-47d7-395d-3446b9765c74"), null, new Guid("22b3422d-6afb-62c8-d15d-123ed82d89a1"), "AMAZON MKTPLACE", "prefix", "seed" },
                    { new Guid("7b476dc4-b286-86f7-bdae-4d273253a5ab"), null, new Guid("1ccead4e-6445-d99d-caeb-53caabb99a84"), "FLO MAGAZACILIK", "prefix", "seed" },
                    { new Guid("7f0248e7-76c2-d269-e6cc-4c548c3976c6"), 2, new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "TRENDYOL YEMEK", "prefix", "seed" },
                    { new Guid("80afe686-6252-5d60-82df-cebf75d3fd72"), null, new Guid("92e74c9c-5ed3-9949-a8d1-d0ce24c3dba7"), "MADO", "prefix", "seed" },
                    { new Guid("834310af-a415-8e8e-fd71-f178600358b2"), null, new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "TRENDYOL.COM", "prefix", "seed" },
                    { new Guid("8699bc3d-a90c-7499-bc31-799ef44f1b8d"), null, new Guid("c3c28755-599d-ac56-da36-a5869a303965"), "TOTALENERGIES", "prefix", "seed" },
                    { new Guid("880506c1-8c13-83e3-5bd7-1bc78a670906"), null, new Guid("65b91af6-d574-9a02-7ba0-318691387503"), "LC WAIKIKI", "prefix", "seed" },
                    { new Guid("89c10251-56c4-bd08-2516-9d22997113de"), null, new Guid("1b6f9137-3638-3363-34b8-a4ea7735b0f3"), "MEDIA MARKT", "prefix", "seed" },
                    { new Guid("8e39e7d3-bfae-79bd-88ce-afac623dca81"), null, new Guid("9e3f7a6e-c830-2e56-37e4-cd66728911b6"), "DEFACTO", "prefix", "seed" },
                    { new Guid("970e5126-5479-b049-96eb-f981587b1495"), null, new Guid("ddd5dbed-34d6-60af-b4c1-8e013440ed9d"), "KOTON", "prefix", "seed" },
                    { new Guid("99099f30-9ff4-c8b5-8ba6-0f466488718f"), null, new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "TRENDYOL", "prefix", "seed" },
                    { new Guid("a0d91a9e-84cb-00ee-13cc-61b0c7d93d87"), null, new Guid("01c2edfe-5fb2-8b33-3030-1cf92340fc7e"), "AVIS RENT A CAR", "prefix", "seed" },
                    { new Guid("a15b2664-5a06-024e-c8d4-7c5bb46eb573"), null, new Guid("f83302e7-3501-2f39-294d-8587a12fd46f"), "SOK MARKETLER", "prefix", "seed" },
                    { new Guid("a23dc10e-7281-75da-e541-34e52d28a9ec"), null, new Guid("357c4170-d39a-8c19-1949-ffe253d9a7e8"), "HEPSIBURADA", "prefix", "seed" },
                    { new Guid("a6812c9a-cb24-7129-df63-7d138c994640"), null, new Guid("01c2edfe-5fb2-8b33-3030-1cf92340fc7e"), "AVIS", "prefix", "seed" },
                    { new Guid("a93138a1-d89d-637d-7cfe-4426b89338a1"), null, new Guid("558a3ef0-dc3f-7c29-5ad4-9b8e58abcc76"), "CARREFOUR", "prefix", "seed" },
                    { new Guid("a931f1e0-13e6-8851-d643-9c4c8f8dfa6d"), null, new Guid("c71b2106-5c8b-c729-2857-0013ea653094"), "METRO TOPTAN", "prefix", "seed" },
                    { new Guid("a981941f-4f24-2058-2800-4a17c350aa50"), null, new Guid("fd37c4f3-33b2-19a3-3075-83e51c1bbc42"), "N11", "prefix", "seed" },
                    { new Guid("aa8c7862-c478-291e-f9ec-b7cdf3400eb5"), null, new Guid("bcbe9154-301a-2177-ce80-ed31e1de9e7a"), "APPLE.COM", "prefix", "seed" },
                    { new Guid("adcc81b0-5c5a-dc83-c71a-db5d5ef20e37"), null, new Guid("e21a0b28-f9ab-b990-cab5-6b5f96a7a2fc"), "ENGLISH HOME", "prefix", "seed" },
                    { new Guid("add9d64f-eb1b-1a4d-d102-de7ec11f1a80"), null, new Guid("3e520acf-844d-44e4-8975-9f13cd82bdb8"), "OPET", "prefix", "seed" },
                    { new Guid("ae2bb6f2-2417-251d-c410-ffe0a0e157be"), null, new Guid("a9e1967a-7968-67b0-7f65-01860c990ee3"), "VATAN BILGISAYAR", "prefix", "seed" },
                    { new Guid("ae618a19-920d-cc22-e40b-859607f9a7e9"), null, new Guid("8d971acc-7624-e608-3d5b-521056864dfc"), "\\bEASYCEP\\b", "regex", "seed" },
                    { new Guid("aed0f5a9-1009-b456-a11f-a8385a2e0028"), null, new Guid("64d0c94b-b762-81e1-2081-302d55cd05f1"), "SHELL", "prefix", "seed" },
                    { new Guid("af2655bf-f2be-f12c-3bb2-a4878121f59b"), null, new Guid("e68fb678-b1ac-d962-88b1-cc15aaceaa8b"), "ISTANBULKART", "prefix", "seed" },
                    { new Guid("b0b117c1-7547-d43d-3f2d-d6291b4ccc09"), null, new Guid("33c2dbef-7dc1-1ee6-6445-7285421e2614"), "OBILET.COM", "prefix", "seed" },
                    { new Guid("b35dcea3-6f07-2426-17f9-909f1dfa76e7"), null, new Guid("1ccead4e-6445-d99d-caeb-53caabb99a84"), "FLO * ONLINE", "prefix", "seed" },
                    { new Guid("b4bde3e6-c2e8-8fe0-c137-37d4d3540db4"), null, new Guid("e6ad6489-9fa9-4fda-2c07-1b3ef49d457f"), "STEAM", "prefix", "seed" },
                    { new Guid("b5a4d540-b54f-6fb8-4aab-b405cff78636"), null, new Guid("65b91af6-d574-9a02-7ba0-318691387503"), "LCW", "prefix", "seed" },
                    { new Guid("bb86387b-276d-e303-482e-aeaac9298bbe"), null, new Guid("ff80171d-856b-0734-7d58-1a0c41b810d8"), "HAKMAR", "prefix", "seed" },
                    { new Guid("c930339d-3340-bc94-7d66-2c7838945d5e"), null, new Guid("558a3ef0-dc3f-7c29-5ad4-9b8e58abcc76"), "CARREFOURSA", "prefix", "seed" },
                    { new Guid("cc20327a-595a-303b-b5c3-0b8dc995816b"), null, new Guid("9d58173f-a427-20d3-b530-919c8b18f53d"), "MACROCENTER", "prefix", "seed" },
                    { new Guid("ccb33488-b663-dd84-f4c9-7a2a66839668"), null, new Guid("47ee7afe-9f06-10d0-9cf0-0c79c727c6e6"), "TURK HAVA YOLLARI", "prefix", "seed" },
                    { new Guid("cfb69490-454f-a32d-1e19-24a3067125db"), null, new Guid("6aabe5cd-d72e-5a9a-9473-bcd717d4dc45"), "IKEA", "prefix", "seed" },
                    { new Guid("d7ec3c55-ea74-8b47-ae52-a6201d309b67"), null, new Guid("357c4170-d39a-8c19-1949-ffe253d9a7e8"), "HEPSIBURADA.COM", "prefix", "seed" },
                    { new Guid("d8419b2c-5f57-4292-5980-612fa88e6cfa"), null, new Guid("bcbe9154-301a-2177-ce80-ed31e1de9e7a"), "APPLE.COM/BILL", "prefix", "seed" },
                    { new Guid("dbf462b2-5cae-f331-9d11-4d6f25fe9b8d"), null, new Guid("c58dad38-91d6-eb45-1336-7aa46916825b"), "CINEMAXIMUM", "prefix", "seed" },
                    { new Guid("e5a5066f-9566-de5b-dd7d-ed55cc26f9a3"), null, new Guid("fd37c4f3-33b2-19a3-3075-83e51c1bbc42"), "N11.COM", "prefix", "seed" },
                    { new Guid("e6e9527e-b782-9533-e185-56bae76b2240"), null, new Guid("5424c99b-507b-e969-98d2-1d8099845309"), "FILE MARKET", "prefix", "seed" },
                    { new Guid("e95b1569-fefa-e223-3d6c-537a7115624f"), null, new Guid("d1f81bef-8c80-c01f-de51-c17cb92063c5"), "AMAZON PRIME", "prefix", "seed" },
                    { new Guid("e9aff4af-d1b0-c100-e2ec-69cd78eb5cd7"), null, new Guid("d199750e-8a17-ccd3-b84f-660d71f68b9e"), "BILETIX", "prefix", "seed" },
                    { new Guid("ed0ef1f8-4120-4822-1a7c-9e25d08365f1"), null, new Guid("22b3422d-6afb-62c8-d15d-123ed82d89a1"), "AMAZON.COM.TR", "prefix", "seed" },
                    { new Guid("ed67e524-8f44-4036-4061-641df0d5e17d"), null, new Guid("2ee906dc-386d-9baf-d227-4c1458052fe5"), "GETIR * BUYUK", "prefix", "seed" },
                    { new Guid("ef142d5a-2307-4bdc-7d61-e63cfcbaadb5"), 1, new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"), "TRENDYOL GO", "prefix", "seed" },
                    { new Guid("ef7f1fc8-edb8-3b3b-006b-7741e7e7a21a"), null, new Guid("4bb07c92-f46e-654e-181c-8185d23103cd"), "BIM BIRLESIK MAGAZALAR", "prefix", "seed" },
                    { new Guid("f2390d21-5aa9-54d9-59ef-7d6d4136cea5"), null, new Guid("aacc77d4-5227-b9b0-12bc-101b276d6931"), "GOOGLE * YOUTUBEPREMIUM", "prefix", "seed" },
                    { new Guid("f2576fd5-2584-7eeb-4d8c-4902ad2668b5"), null, new Guid("800ca01c-c9f8-fb67-1430-c593d39180b3"), "MARTI TEKNOLOJI", "prefix", "seed" },
                    { new Guid("f428e81c-ce95-690b-78f8-a90e330d27c0"), null, new Guid("0e39c08e-a7ee-a7a5-4a7b-6d8be0ac501f"), "UBER", "prefix", "seed" },
                    { new Guid("f4643878-6197-3109-9177-71a0b027befb"), null, new Guid("96dec5e8-c878-e902-9c41-c9a3ad35d1f4"), "AIRBNB", "prefix", "seed" },
                    { new Guid("f87fce62-5b3f-e990-e8c3-c46d68ac4f15"), null, new Guid("eb8b5249-70ac-e0fd-62d0-8fd98e7eea06"), "TARIM KREDI", "prefix", "seed" },
                    { new Guid("f8cf953c-f404-1f86-61a7-53ee0b6b7832"), null, new Guid("f40217b0-c9a2-cb98-335a-c545e12e0a63"), "KOCTAS", "prefix", "seed" },
                    { new Guid("fa093f84-ad78-bb1b-2427-d33f3d4d8505"), null, new Guid("e245c4c3-531e-e5f7-ed5b-226c7004a62c"), "DISNEYPLUS", "prefix", "seed" },
                    { new Guid("fc410f9f-0776-17e0-3d97-cd05d9219038"), null, new Guid("4bb07c92-f46e-654e-181c-8185d23103cd"), "BIM", "prefix", "seed" },
                    { new Guid("fc7c927a-2900-19ce-fd34-fb380373db18"), null, new Guid("05e59b64-7864-3e17-5f20-bb2db9d9ffe3"), "MACFIT", "prefix", "seed" },
                    { new Guid("fcb300c0-eb26-d3d8-6a73-268467eafc89"), null, new Guid("1ccead4e-6445-d99d-caeb-53caabb99a84"), "FLO", "prefix", "seed" },
                    { new Guid("feaf95e3-9375-57b0-0532-106c32425de2"), 2, new Guid("2ee906dc-386d-9baf-d227-4c1458052fe5"), "GETIR YEMEK", "prefix", "seed" },
                    { new Guid("ff829176-0a66-e192-7c58-5e25a86d4030"), null, new Guid("98bffabb-9fb1-5533-de54-cb7689a36365"), "SPOTIFY", "prefix", "seed" }
                });

            migrationBuilder.InsertData(
                table: "merchants",
                columns: new[] { "id", "canonical_name", "default_category_id", "display_name", "logo_url" },
                values: new object[,]
                {
                    { new Guid("12af06df-5f9a-0595-808f-1590674c7e81"), "TURK TELEKOM", 25, "Türk Telekom", null },
                    { new Guid("1698aaf9-fa62-dd40-26a0-575508eaf46f"), "IZMIRGAZ", 23, "İzmirgaz", null },
                    { new Guid("35c9a144-5c8f-88fa-44d5-50c32cabc87d"), "VODAFONE", 25, "Vodafone", null },
                    { new Guid("37c6d1c2-3727-a46f-923f-ac21d3c0a736"), "BASKENTGAZ", 23, "Başkentgaz", null },
                    { new Guid("50a9f1e1-bc12-da0a-6cf6-ee4e7428b887"), "CK BOGAZICI ELEKTRIK", 22, "CK Boğaziçi Elektrik", null },
                    { new Guid("6827d586-49f6-128e-47fb-8e576b3968f6"), "ISKI", 24, "İSKİ", null },
                    { new Guid("86a0b82d-c9bb-50a9-6f22-f46414a5dae6"), "IZSU", 24, "İZSU", null },
                    { new Guid("91c4405b-bade-a4cb-90f6-517c48e24447"), "IGDAS", 23, "İGDAŞ", null },
                    { new Guid("a5b110da-0227-fe62-abe0-580ff3b166db"), "ENERJISA", 22, "Enerjisa", null },
                    { new Guid("d3ff85a1-506e-d3c5-7bbf-bdc5bbb99829"), "GEDIZ ELEKTRIK", 22, "Gediz Elektrik", null },
                    { new Guid("d98b850d-3f0c-8785-7198-b443cb96bc90"), "TURKCELL", 25, "Turkcell", null },
                    { new Guid("e3dd4883-abcc-7d70-fdee-7a56024c6596"), "ASKI", 24, "ASKİ", null }
                });

            migrationBuilder.InsertData(
                table: "merchant_aliases",
                columns: new[] { "id", "category_id", "merchant_id", "pattern", "pattern_type", "source" },
                values: new object[,]
                {
                    { new Guid("08bd27ec-18e8-1697-4a30-8d9f7c4de632"), null, new Guid("50a9f1e1-bc12-da0a-6cf6-ee4e7428b887"), "CK BOGAZICI ELEKTRIK", "prefix", "seed" },
                    { new Guid("0b79016d-f1c5-a449-841f-146b1387c84f"), null, new Guid("e3dd4883-abcc-7d70-fdee-7a56024c6596"), "ASKI", "prefix", "seed" },
                    { new Guid("14333d15-8eac-eff3-c58a-2bec07b50ad8"), null, new Guid("91c4405b-bade-a4cb-90f6-517c48e24447"), "IGDAS", "prefix", "seed" },
                    { new Guid("2c0e4b46-1d7a-710e-c212-4dcbece72126"), null, new Guid("1698aaf9-fa62-dd40-26a0-575508eaf46f"), "IZMIRGAZ", "prefix", "seed" },
                    { new Guid("79949837-9b72-4238-3756-e966a3cad35b"), null, new Guid("12af06df-5f9a-0595-808f-1590674c7e81"), "TURK TELEKOM", "prefix", "seed" },
                    { new Guid("962ae420-477d-d39f-7677-03f777c2f8dd"), null, new Guid("6827d586-49f6-128e-47fb-8e576b3968f6"), "ISKI", "prefix", "seed" },
                    { new Guid("bf84696d-333c-a9c7-1912-e459288736d4"), null, new Guid("35c9a144-5c8f-88fa-44d5-50c32cabc87d"), "VODAFONE", "prefix", "seed" },
                    { new Guid("d46f3dcb-7d40-6677-3e55-a46699492de3"), null, new Guid("d3ff85a1-506e-d3c5-7bbf-bdc5bbb99829"), "GEDIZ ELEKTRIK", "prefix", "seed" },
                    { new Guid("d7fcf179-25e0-751b-ce72-2d1c8b7433a3"), null, new Guid("86a0b82d-c9bb-50a9-6f22-f46414a5dae6"), "IZSU", "prefix", "seed" },
                    { new Guid("e987cf57-438e-af87-54ba-f55021aae744"), null, new Guid("37c6d1c2-3727-a46f-923f-ac21d3c0a736"), "BASKENTGAZ", "prefix", "seed" },
                    { new Guid("f3104bd5-6b15-e1cb-9303-1f26dce5a800"), null, new Guid("d98b850d-3f0c-8785-7198-b443cb96bc90"), "TURKCELL", "prefix", "seed" },
                    { new Guid("fbf6f238-ab26-b653-c851-9d217e10120d"), null, new Guid("a5b110da-0227-fe62-abe0-580ff3b166db"), "ENERJISA", "prefix", "seed" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_merchant_aliases_category_id",
                table: "merchant_aliases",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_merchant_aliases_pattern_type_pattern",
                table: "merchant_aliases",
                columns: new[] { "pattern_type", "pattern" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_category_corrections_new_category_id",
                table: "category_corrections",
                column: "new_category_id");

            migrationBuilder.CreateIndex(
                name: "ix_category_corrections_old_category_id",
                table: "category_corrections",
                column: "old_category_id");

            migrationBuilder.CreateIndex(
                name: "ix_category_corrections_user_id_created_at",
                table: "category_corrections",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_user_category_rules_category_id",
                table: "user_category_rules",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_category_rules_user_id_match_key",
                table: "user_category_rules",
                columns: new[] { "user_id", "match_key" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_merchant_aliases_categories_category_id",
                table: "merchant_aliases",
                column: "category_id",
                principalTable: "categories",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_merchant_aliases_categories_category_id",
                table: "merchant_aliases");

            migrationBuilder.DropTable(
                name: "category_corrections");

            migrationBuilder.DropTable(
                name: "user_category_rules");

            migrationBuilder.DropIndex(
                name: "ix_merchant_aliases_category_id",
                table: "merchant_aliases");

            migrationBuilder.DropIndex(
                name: "ix_merchant_aliases_pattern_type_pattern",
                table: "merchant_aliases");

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 17);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 18);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 20);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 21);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 26);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 27);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 28);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 29);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 30);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 31);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 32);

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("00bd3ea2-4f24-dc48-9fec-611796d0e576"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("02395a2c-9d53-e927-e04e-6a0dca9c1668"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("044d48e4-9ce0-efac-1e3b-98f5d2075a76"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("053fb4e8-f172-1882-aa34-3da3bda4bd03"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("06a68fac-251d-2bbd-2739-7fbfc1d0cac9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("076d028b-2298-03d5-196f-f128bc510adb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("08510f8e-dcb2-ef6d-17a3-84770fd2ec22"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("08bd27ec-18e8-1697-4a30-8d9f7c4de632"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("09688b50-df82-7bb0-c893-9e6f97d1bf22"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0a43e087-f107-d151-b828-2dd4a14bcc68"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0a54939c-0a52-840f-4804-dd80c4dc33e9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0b79016d-f1c5-a449-841f-146b1387c84f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0cb88da9-c15c-32dc-72a5-0bbe9a87beaf"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0d876f92-55a5-0b51-1adc-360b1f7b3f48"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("14333d15-8eac-eff3-c58a-2bec07b50ad8"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("19e52d35-2295-6649-7e54-0df0adc01cab"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("21b44faa-07a0-6690-d534-0f181ac9f41e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("29a1453e-535d-f587-d709-d118f0423099"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2a361bc5-5e86-98f0-9069-bd7ef1866059"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2c0e4b46-1d7a-710e-c212-4dcbece72126"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2c3199e1-404f-42f0-503c-e0accf850ca1"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2f5d89e4-011c-ccf3-8b0c-8bf8cde4f41a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("306b504b-b4a5-6dc2-2265-683583b70005"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("30b7e409-6118-1181-51d8-866d1d006937"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("33f2db76-6d1c-f833-2eaa-50f0a6e014f4"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3432c7aa-1fdc-0bc4-2baf-074a7e5edc5e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("379ff080-c24e-006d-8391-8c7bed4c854f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3b53d42c-f2c6-61cc-269e-ef14451c5d94"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3b96abf4-4864-ca9b-19c4-5ea57927dbc8"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3ef5776f-ab1b-ef9a-8811-16911cc21a0f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("407cea6e-fe7a-7997-44a9-5391bf44551b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("42710dc9-ac13-06a8-8e87-067d7c2108a2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("46ce07c6-7881-bcf2-10fe-5e0ddb8cee01"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("48fb2e3b-4d98-1379-5343-3f9228602b5b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("52e5ebd8-f482-3496-dae1-6a8fcae9fc61"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("55219a87-ae08-7b03-2ab7-a9e929d5cf2f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("55da1b15-61f9-79fa-66e7-1cabd625104f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("56ef4c9f-e101-cbe8-82f2-63090d2b66cc"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("575f7555-297f-83f5-9410-3552007260eb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("59afe6eb-94a9-58bd-6103-e8a20f5b3559"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5c0d37fa-b0cd-51e3-b38e-91b0976bcf43"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5c5eee70-c032-d789-739c-b80cc629be90"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5d68513b-17e9-cd89-d45e-d28d3df0f145"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5de0f109-ab04-4a8a-f028-10888a5aa9ff"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5df53a3a-17bf-52a2-dcbf-3a1fff402b6d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("60c2176a-8cd9-18c3-ee54-5613b18f82d1"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("653fb24b-b194-04cc-c3e5-54ca82e19309"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("65ad8420-4ef6-0a08-6134-5e6ba7192665"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("65cd0115-bead-feaf-0375-4a7d7faa43f3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("67971869-d722-b074-5c48-cb77f15213cb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("689fc0b8-a767-9706-0231-41c320fbebc2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("69261b6e-3068-c79c-5c73-151c55ea17b9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6da4e3fe-e815-55d1-9304-ae52d8c0eb6d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("76b4bddb-f00a-47d7-395d-3446b9765c74"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("79949837-9b72-4238-3756-e966a3cad35b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7b476dc4-b286-86f7-bdae-4d273253a5ab"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7f0248e7-76c2-d269-e6cc-4c548c3976c6"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("80afe686-6252-5d60-82df-cebf75d3fd72"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("834310af-a415-8e8e-fd71-f178600358b2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("8699bc3d-a90c-7499-bc31-799ef44f1b8d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("880506c1-8c13-83e3-5bd7-1bc78a670906"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("89c10251-56c4-bd08-2516-9d22997113de"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("8e39e7d3-bfae-79bd-88ce-afac623dca81"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("962ae420-477d-d39f-7677-03f777c2f8dd"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("970e5126-5479-b049-96eb-f981587b1495"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("99099f30-9ff4-c8b5-8ba6-0f466488718f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a0d91a9e-84cb-00ee-13cc-61b0c7d93d87"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a15b2664-5a06-024e-c8d4-7c5bb46eb573"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a23dc10e-7281-75da-e541-34e52d28a9ec"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a6812c9a-cb24-7129-df63-7d138c994640"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a93138a1-d89d-637d-7cfe-4426b89338a1"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a931f1e0-13e6-8851-d643-9c4c8f8dfa6d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a981941f-4f24-2058-2800-4a17c350aa50"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("aa8c7862-c478-291e-f9ec-b7cdf3400eb5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("adcc81b0-5c5a-dc83-c71a-db5d5ef20e37"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("add9d64f-eb1b-1a4d-d102-de7ec11f1a80"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ae2bb6f2-2417-251d-c410-ffe0a0e157be"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ae618a19-920d-cc22-e40b-859607f9a7e9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("aed0f5a9-1009-b456-a11f-a8385a2e0028"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("af2655bf-f2be-f12c-3bb2-a4878121f59b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b0b117c1-7547-d43d-3f2d-d6291b4ccc09"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b35dcea3-6f07-2426-17f9-909f1dfa76e7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b4bde3e6-c2e8-8fe0-c137-37d4d3540db4"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b5a4d540-b54f-6fb8-4aab-b405cff78636"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("bb86387b-276d-e303-482e-aeaac9298bbe"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("bf84696d-333c-a9c7-1912-e459288736d4"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c930339d-3340-bc94-7d66-2c7838945d5e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("cc20327a-595a-303b-b5c3-0b8dc995816b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ccb33488-b663-dd84-f4c9-7a2a66839668"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("cfb69490-454f-a32d-1e19-24a3067125db"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d46f3dcb-7d40-6677-3e55-a46699492de3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d7ec3c55-ea74-8b47-ae52-a6201d309b67"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d7fcf179-25e0-751b-ce72-2d1c8b7433a3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d8419b2c-5f57-4292-5980-612fa88e6cfa"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dbf462b2-5cae-f331-9d11-4d6f25fe9b8d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e5a5066f-9566-de5b-dd7d-ed55cc26f9a3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e6e9527e-b782-9533-e185-56bae76b2240"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e95b1569-fefa-e223-3d6c-537a7115624f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e987cf57-438e-af87-54ba-f55021aae744"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e9aff4af-d1b0-c100-e2ec-69cd78eb5cd7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ed0ef1f8-4120-4822-1a7c-9e25d08365f1"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ed67e524-8f44-4036-4061-641df0d5e17d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ef142d5a-2307-4bdc-7d61-e63cfcbaadb5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ef7f1fc8-edb8-3b3b-006b-7741e7e7a21a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f2390d21-5aa9-54d9-59ef-7d6d4136cea5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f2576fd5-2584-7eeb-4d8c-4902ad2668b5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f3104bd5-6b15-e1cb-9303-1f26dce5a800"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f428e81c-ce95-690b-78f8-a90e330d27c0"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f4643878-6197-3109-9177-71a0b027befb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f87fce62-5b3f-e990-e8c3-c46d68ac4f15"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f8cf953c-f404-1f86-61a7-53ee0b6b7832"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fa093f84-ad78-bb1b-2427-d33f3d4d8505"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fbf6f238-ab26-b653-c851-9d217e10120d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fc410f9f-0776-17e0-3d97-cd05d9219038"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fc7c927a-2900-19ce-fd34-fb380373db18"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fcb300c0-eb26-d3d8-6a73-268467eafc89"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("feaf95e3-9375-57b0-0532-106c32425de2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ff829176-0a66-e192-7c58-5e25a86d4030"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("01c2edfe-5fb2-8b33-3030-1cf92340fc7e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("05e59b64-7864-3e17-5f20-bb2db9d9ffe3"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("0d5491a1-8ab1-925a-2e74-35cb61b7b91e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("0e39c08e-a7ee-a7a5-4a7b-6d8be0ac501f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("12af06df-5f9a-0595-808f-1590674c7e81"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("145264f1-b2e9-a1ad-bb93-05992068bf6f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("1539640d-4c7f-9a26-465e-d7062db57ff0"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("1698aaf9-fa62-dd40-26a0-575508eaf46f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("1b6f9137-3638-3363-34b8-a4ea7735b0f3"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("1ccead4e-6445-d99d-caeb-53caabb99a84"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("22b3422d-6afb-62c8-d15d-123ed82d89a1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2ee906dc-386d-9baf-d227-4c1458052fe5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("33c2dbef-7dc1-1ee6-6445-7285421e2614"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("357c4170-d39a-8c19-1949-ffe253d9a7e8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("35c9a144-5c8f-88fa-44d5-50c32cabc87d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("37c6d1c2-3727-a46f-923f-ac21d3c0a736"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3e520acf-844d-44e4-8975-9f13cd82bdb8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("4131084d-c8ba-be5b-6862-74c4ef0c5ffd"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("47ee7afe-9f06-10d0-9cf0-0c79c727c6e6"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("49226fe5-6c69-894c-e136-b701a1a5646b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("4bb07c92-f46e-654e-181c-8185d23103cd"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("4c4f1586-3476-87bf-0486-4e565fe4ec3d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("50a9f1e1-bc12-da0a-6cf6-ee4e7428b887"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5424c99b-507b-e969-98d2-1d8099845309"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("558a3ef0-dc3f-7c29-5ad4-9b8e58abcc76"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("64d0c94b-b762-81e1-2081-302d55cd05f1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("65b91af6-d574-9a02-7ba0-318691387503"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6827d586-49f6-128e-47fb-8e576b3968f6"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6aabe5cd-d72e-5a9a-9473-bcd717d4dc45"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7371f0cf-7cd6-8967-ec00-ec5d8516b55a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("754b848e-515a-33ed-e87e-ee2f269801d5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7d9c2004-fdf9-096e-8a4a-147b3b285613"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("800ca01c-c9f8-fb67-1430-c593d39180b3"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("84b61e15-7013-169a-59cb-96a95b3233ca"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("86a0b82d-c9bb-50a9-6f22-f46414a5dae6"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("873eac08-6602-4300-b624-f9f821464bc1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("8d971acc-7624-e608-3d5b-521056864dfc"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("91c4405b-bade-a4cb-90f6-517c48e24447"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("92e74c9c-5ed3-9949-a8d1-d0ce24c3dba7"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("96dec5e8-c878-e902-9c41-c9a3ad35d1f4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("98bffabb-9fb1-5533-de54-cb7689a36365"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("9d58173f-a427-20d3-b530-919c8b18f53d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("9e3f7a6e-c830-2e56-37e4-cd66728911b6"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("9f30ab65-37d1-0e53-1b3d-094f1dec434b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("a5b110da-0227-fe62-abe0-580ff3b166db"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("a9e1967a-7968-67b0-7f65-01860c990ee3"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("aacc77d4-5227-b9b0-12bc-101b276d6931"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b3f156cf-d95a-d91d-4684-a677c9843e85"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b3fedc42-8770-051a-6a01-6dea3d2ac271"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b4824186-932d-4edb-1a4c-f758ca5571f5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b4a4795b-c169-6413-d460-942065c64894"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b6aa52d8-5a42-207f-b22f-473778a4d523"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("bcbe9154-301a-2177-ce80-ed31e1de9e7a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c180e534-4f3f-6d52-fc3d-278ee2995977"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c3c28755-599d-ac56-da36-a5869a303965"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c58dad38-91d6-eb45-1336-7aa46916825b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c71b2106-5c8b-c729-2857-0013ea653094"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("cc1e1d62-2fb2-4003-cd55-c7c8b9ed2da4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d199750e-8a17-ccd3-b84f-660d71f68b9e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d1f81bef-8c80-c01f-de51-c17cb92063c5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d3ff85a1-506e-d3c5-7bbf-bdc5bbb99829"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d98b850d-3f0c-8785-7198-b443cb96bc90"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ddd5dbed-34d6-60af-b4c1-8e013440ed9d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("de3ccc71-13e5-7d69-51fb-79c518eba56a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("de78bb72-61c6-6102-d5fc-e5f66e254463"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("df7c7582-4712-c0a9-e735-b01bb8ae1d3d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e21a0b28-f9ab-b990-cab5-6b5f96a7a2fc"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e245c4c3-531e-e5f7-ed5b-226c7004a62c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e3dd4883-abcc-7d70-fdee-7a56024c6596"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e68fb678-b1ac-d962-88b1-cc15aaceaa8b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e6ad6489-9fa9-4fda-2c07-1b3ef49d457f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e7c362e7-5705-2f1c-f0cd-8da4ec035e74"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("eb8b5249-70ac-e0fd-62d0-8fd98e7eea06"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f35a74c1-ba23-5614-abc8-99174205cb4d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f40217b0-c9a2-cb98-335a-c545e12e0a63"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f83302e7-3501-2f39-294d-8587a12fd46f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f8860617-424c-3f23-d0cd-f346961c7334"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fc136846-7b3d-c44b-f2c5-83537ffd334f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fc1e44db-0f60-e235-3aa8-42d6f31d5bb7"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fc29d1e0-1067-ccb0-32a3-6ece9b94fbf5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fd37c4f3-33b2-19a3-3075-83e51c1bbc42"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ff80171d-856b-0734-7d58-1a0c41b810d8"));

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 22);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 23);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 24);

            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 25);

            migrationBuilder.DropColumn(
                name: "category_id",
                table: "merchant_aliases");

            migrationBuilder.DropColumn(
                name: "is_transfer",
                table: "categories");

            // Kimlikler sabit kalırken slug'lar yer değiştiriyor (örn. 9 eglence → 8): güncelleme sırasında
            // benzersiz indeks çakışmasın diye indeks kaldırılıp sonda yeniden kurulur.
            migrationBuilder.DropIndex(
                name: "ix_categories_slug",
                table: "categories");

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 1,
                column: "icon",
                value: null);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 2,
                column: "icon",
                value: null);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 3,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Ulaşım", "ulasim" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 4,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Fatura", "fatura" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 5,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Kira", "kira" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 6,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Abonelik", "abonelik" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 7,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Sağlık", "saglik" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 8,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Eğitim", "egitim" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 9,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Eğlence", "eglence" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 10,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Giyim", "giyim" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 11,
                columns: new[] { "icon", "is_income", "name_tr", "slug" },
                values: new object[] { null, true, "Maaş", "maas" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 12,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Transfer", "transfer" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 13,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Banka Masrafı", "banka-masrafi" });

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 14,
                columns: new[] { "icon", "name_tr", "slug" },
                values: new object[] { null, "Diğer", "diger" });

            migrationBuilder.CreateIndex(
                name: "ix_categories_slug",
                table: "categories",
                column: "slug",
                unique: true);
        }
    }
}
