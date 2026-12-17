using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OsmBrands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "merchants",
                columns: new[] { "id", "canonical_name", "default_category_id", "display_name", "logo_url" },
                values: new object[,]
                {
                    { new Guid("02c367de-5aef-a237-925c-007d4fb7a789"), "RE/MAX", null, "RE/MAX", null },
                    { new Guid("034c2735-aca9-33b4-34cd-70a5066cdb8e"), "IBB", 2, "İBB", null },
                    { new Guid("03b6cd55-aff6-224d-1614-57ca7ad50af8"), "BPET", 3, "Bpet", null },
                    { new Guid("06e91682-7b8f-5f0e-f31c-e823181b2706"), "DOGA KOLEJI", 15, "Doğa Koleji", null },
                    { new Guid("0ab367d7-34ff-fe51-cbb9-2208f4f01c52"), "PAPA JOHNS", 2, "Papa John's", null },
                    { new Guid("0ace9cab-04de-77cb-5ea0-e7ec2e7839e5"), "SUNPET", 3, "Sunpet", null },
                    { new Guid("0b569085-a9ef-a717-3994-c3170251203a"), "ADIDAS", null, "Adidas", null },
                    { new Guid("0fe96db5-4998-f68c-5eab-02a1520f55c9"), "PIZZA HUT", 2, "Pizza Hut", null },
                    { new Guid("118be698-3b25-50d0-341a-aa2fa078e234"), "TURK KIZILAYI", 7, "Türk Kızılayı", null },
                    { new Guid("12a5f6c7-550d-3f9e-64d7-fc2b93fbc3a0"), "CIGKOFTEM", 2, "Çiğköftem", null },
                    { new Guid("139ed401-c269-9313-214d-3fd47b6afb03"), "SARAR", 5, "Sarar", null },
                    { new Guid("13b72ed2-c25b-25ea-109c-9e52d0bd8ad9"), "VESTEL", 6, "Vestel", null },
                    { new Guid("14beba5a-069a-8623-3338-3440158c7aa0"), "ENERGY", 3, "Energy", null },
                    { new Guid("1d1c5dff-7092-0989-132d-d29bec0b8e9a"), "KIPA", 1, "Kipa", null },
                    { new Guid("1e6e4292-b88a-5bf3-c199-8cfcd803ed1b"), "DHL ECOMMERCE", null, "DHL eCommerce", null },
                    { new Guid("213f6ae0-9f1c-b244-5177-e072a78c7ed4"), "ZIPCAR", null, "Zipcar", null },
                    { new Guid("21d6f334-5779-6330-f3f0-2179384f80b4"), "COFFEE LAB", 2, "Coffee Lab", null },
                    { new Guid("2328a70a-4bd4-18a6-742c-adf9d0b590a1"), "PEUGEOT", 21, "Peugeot", null },
                    { new Guid("277725a1-d36b-0b22-ad71-9ea47a0990e1"), "IDAS", 9, "İDAŞ", null },
                    { new Guid("2a8e5116-0b6c-c92c-a3d5-4b7708fd2fcc"), "HYUNDAI", 21, "Hyundai", null },
                    { new Guid("2d494d54-6dd6-f8df-98bd-573dd4992dc2"), "KTM", 21, "KTM", null },
                    { new Guid("2df001cc-2b41-72d4-ab2f-7ff5fbb6c716"), "NIKE", 5, "Nike", null },
                    { new Guid("2df75fbd-c042-126f-aa3c-a21d83761875"), "ATASUN OPTIK", 7, "Atasun Optik", null },
                    { new Guid("2e573e14-3dcc-91da-114e-ac37180fcb3e"), "MERCEDES-BENZ", 21, "Mercedes-Benz", null },
                    { new Guid("2f72097b-4781-a6e3-ecf7-b5ec558a91ae"), "ATASAY", 21, "Atasay", null },
                    { new Guid("31e5bcf9-2f14-1edc-476a-ad679a985775"), "GLORIA JEANS", 2, "Gloria Jean's", null },
                    { new Guid("3470b3f9-d0fb-4155-1e0a-763accbf9a07"), "HILTON", 10, "Hilton", null },
                    { new Guid("35042d35-98a4-3129-2606-50d51ddc0783"), "MADAME COCO", 9, "Madame Coco", null },
                    { new Guid("35d7476b-2aaa-856c-07c4-157c5bb55c54"), "TERMO", 3, "termo", null },
                    { new Guid("3667fc46-4830-46dc-cca6-457a84704548"), "TURKIYE TARIM KREDI KOOPERATIF MARKET", 1, "Türkiye Tarım Kredi Kooperatif Market", null },
                    { new Guid("3a941e02-238a-d412-9d1e-9ee6799dff86"), "ESPRESSOLAB", 2, "Espressolab", null },
                    { new Guid("3c1e4403-a4be-59c9-0b9e-ebd37c215472"), "KIA", 21, "Kia", null },
                    { new Guid("3c6247f2-b450-df44-60c2-2a63588cd3ad"), "TUVTURK", null, "TÜVTÜRK", null },
                    { new Guid("3d4d6221-57c6-14b8-6a01-63af7698d13d"), "ISKUR", null, "İŞKUR", null },
                    { new Guid("3d74fa23-2170-c075-73c0-d9e1f002992f"), "EKOMINI", 1, "Ekomini", null },
                    { new Guid("3df0041d-4f98-0259-3997-2b530599a07a"), "KIGILI", 5, "Kiğılı", null },
                    { new Guid("3f62cf12-ce4e-a0ed-63d0-92de846a2dc8"), "ETILER MARMARIS", 2, "Etiler Marmaris", null },
                    { new Guid("44765dc7-0e22-0673-f333-9c78111048b2"), "BMW", 21, "BMW", null },
                    { new Guid("449ccc71-8589-7975-c741-16f16fc59d36"), "PASAPORT PIZZA", 2, "Pasaport Pizza", null },
                    { new Guid("498cbb77-2d8a-c8e0-c26d-762d4c8952f2"), "BOSCH CAR SERVICE", 21, "Bosch Car Service", null },
                    { new Guid("49fa020a-1d54-458f-788b-1e95d4927369"), "SAMSUNG", 6, "Samsung", null },
                    { new Guid("4bdf9594-a5db-5862-84a5-e6a5574e06ee"), "DOGTAS", 9, "Doğtaş", null },
                    { new Guid("4e2b2bee-e825-2e50-d7a9-edb893bb5f2a"), "MAC COSMETICS", 7, "MAC Cosmetics", null },
                    { new Guid("4fee5e5e-5db8-0c53-e101-35258b744ff8"), "TOYZZ SHOP", null, "Toyzz Shop", null },
                    { new Guid("53f1ec3b-2b4f-e3f2-bbc0-c3a7609a6ac0"), "BELLONA", 9, "Bellona", null },
                    { new Guid("54a34ded-12db-200f-fe59-b5c9b3dec27b"), "LOVA YATAK", 9, "Lova Yatak", null },
                    { new Guid("561e099f-70e2-8742-eb4c-ac85e8b10bc2"), "DEICHMANN", 5, "Deichmann", null },
                    { new Guid("56693d12-9c41-ddd1-afaf-b2b1b7820f7e"), "TEKZEN", 9, "Tekzen", null },
                    { new Guid("57450bb4-1942-5538-51e4-1f0c5a15f043"), "EGITIM-SEN", null, "Eğitim-Sen", null },
                    { new Guid("5841d366-678a-7d3c-2997-03c57c72ce74"), "PENTI", 5, "Penti", null },
                    { new Guid("5ae04254-ceda-f811-20d7-d4df81a3541f"), "BOSCH", 6, "Bosch", null },
                    { new Guid("5ae48b5f-3a4a-c56f-74ed-467971b227a3"), "APPLE STORE", 6, "Apple Store", null },
                    { new Guid("5c96fe53-0854-3866-3ba8-9af775f6c4f5"), "LUKOIL", 3, "Lukoil", null },
                    { new Guid("5d592b2c-8e43-0912-f9ac-3425945c6635"), "CITROEN", 21, "Citroën", null },
                    { new Guid("5dfe4c51-aaea-9660-43b8-84000b6a348b"), "ARABICA", 2, "Arabica", null },
                    { new Guid("5e707695-4e06-1e10-1c6b-479c2f0efefb"), "COLUMBIA", 5, "Columbia", null },
                    { new Guid("60579bb8-384d-8a71-f357-1bb3ae7df876"), "SOCAR", 3, "SOCAR", null },
                    { new Guid("60669399-6d2c-fc3e-3b0f-0718809d3e18"), "ARBYS", 2, "Arby's", null },
                    { new Guid("6084cd86-dae6-eefe-d8ed-3751cc47b478"), "DERIMOD", 5, "Derimod", null },
                    { new Guid("66490254-60d1-6c6c-b08b-e14fd938bf5e"), "DACIA", 21, "Dacia", null },
                    { new Guid("680de70f-9ed3-70d7-1140-4a1def4ea198"), "AUDI", 21, "Audi", null },
                    { new Guid("6b3fb081-8f52-b064-7d1d-3cc49c2e6865"), "ONUR MARKET", 1, "Onur Market", null },
                    { new Guid("6cd57491-4ca6-944f-45e6-78b0106d7ce6"), "SURAT KARGO", null, "Sürat Kargo", null },
                    { new Guid("6d331c7a-b377-d72b-8ccc-d2e8fe1d3af5"), "HONDA", 21, "Honda", null },
                    { new Guid("6dca2dad-9c41-a02c-edf6-db65d5eaaee9"), "MICHELIN", 21, "Michelin", null },
                    { new Guid("6f22078f-a7fb-fb63-c441-b716c6530c69"), "BEST", 3, "Best", null },
                    { new Guid("71060d6f-94bf-3232-0f3d-abfdca669db7"), "YURTICI KARGO", null, "Yurtiçi Kargo", null },
                    { new Guid("71a14768-542b-97e2-22d8-a3eb0a91a5a5"), "BEKO", 6, "Beko", null },
                    { new Guid("725273f5-1f68-ec51-0280-3a033bde055c"), "FIAT", 21, "Fiat", null },
                    { new Guid("727f3add-b012-f2df-1110-ad80adcbbabd"), "H&M", 5, "H&M", null },
                    { new Guid("739af333-e0ad-1db4-bc36-7dd09968e963"), "PIERRE CARDIN", 5, "Pierre Cardin", null },
                    { new Guid("74a2303b-235f-012f-dc66-a594ff652254"), "TAVUK DUNYASI", 2, "Tavuk Dünyası", null },
                    { new Guid("75114e52-f36b-3d68-accd-7f19ee1c5fe1"), "ENZA HOME", 9, "Enza Home", null },
                    { new Guid("769cbd3e-09fd-43f3-f3ca-0276ebcc28a9"), "ARCELIK", 6, "Arçelik", null },
                    { new Guid("7b16dad3-f861-92c1-ae02-7143a2393949"), "PUMA", 5, "Puma", null },
                    { new Guid("7b392655-3d60-e7bf-5c8b-6e7a6c888345"), "SUZUKI", 21, "Suzuki", null },
                    { new Guid("7b7965c8-7fdb-63e3-77a1-9e2900f6fdd0"), "CARIBOU COFFEE", 2, "Caribou Coffee", null },
                    { new Guid("7b8b5d49-09af-1be6-2374-87a42d628acf"), "AS KONTEYNER", null, "As Konteyner", null },
                    { new Guid("7bca827a-64c2-de6d-2e7a-7a2a9dc74844"), "ALPET", 3, "Alpet", null },
                    { new Guid("7ce256c5-529f-8a17-baf5-a9b376c538fc"), "HILTON GARDEN INN", 10, "Hilton Garden Inn", null },
                    { new Guid("7da165ab-6b51-c674-8ff8-871210956e79"), "OZSUT", 2, "Özsüt", null },
                    { new Guid("7ee3fd5e-440e-6f6a-10dd-7289ad4dbc9b"), "DOUBLETREE", 10, "DoubleTree", null },
                    { new Guid("8895e1fe-0d58-42dc-acb5-e715d968eb61"), "BESAS", 2, "BESAŞ", null },
                    { new Guid("8971dff7-ff0e-d8f7-c1cf-8fb3d65dfae1"), "YATAS BEDDING", 9, "Yataş Bedding", null },
                    { new Guid("8cca2aea-ec07-884c-33a6-f160495fbc46"), "SBARRO", 2, "Sbarro", null },
                    { new Guid("8e63f3f1-50a3-e2e8-5bab-79561af91589"), "FORD", 21, "Ford", null },
                    { new Guid("927c612d-0cfa-c2f6-12fb-44fe02a4ac9f"), "ISTIKBAL", 9, "İstikbal", null },
                    { new Guid("93fe2e2a-7ec9-8006-8edd-978cbd0414c8"), "VOLVO", 21, "Volvo", null },
                    { new Guid("9731a096-c375-e019-b549-496c69cae916"), "SKECHERS", 5, "Skechers", null },
                    { new Guid("97fb42b8-d8cd-bd3c-0ee1-af8baf3ba2cd"), "BIGCHEFS", 2, "BigChefs", null },
                    { new Guid("a3cbaeed-438d-1ca7-54c2-74b13279f21d"), "CAFFE NERO", 2, "Caffè Nero", null },
                    { new Guid("aca05cc2-4000-c950-b34c-d09166a4b250"), "IZMAR", 1, "İZMAR", null },
                    { new Guid("ae93a113-e128-6fe7-8c44-41f24f2d628c"), "ISPARK", 4, "İSPARK", null },
                    { new Guid("afded91a-9bdf-0b72-0b43-e767b31aea75"), "TECO", 3, "Teco", null },
                    { new Guid("b1d0e904-c796-a42b-f8b6-57f7929e68e0"), "BAMBI YATAK", 9, "Bambi Yatak", null },
                    { new Guid("b1eab2df-3455-187f-d893-fb753ca08916"), "EBEBEK", null, "ebebek", null },
                    { new Guid("b4be059d-305b-1e63-29a1-37d5e4fb6e3d"), "MOIL", 3, "Moil", null },
                    { new Guid("b504c823-a878-6cb1-0a35-49083a3b3035"), "BAHCESEHIR KOLEJI", 15, "Bahçeşehir Koleji", null },
                    { new Guid("bb7a23c4-db5d-3886-a61f-baa735ae062f"), "OPEL", 21, "Opel", null },
                    { new Guid("be1c7368-e306-a16e-fa72-a13903e8aeb8"), "BAYDONER", 2, "Baydöner", null },
                    { new Guid("bf00f564-e46c-df96-8715-cad969b2662a"), "HOLIDAY INN", 10, "Holiday Inn", null },
                    { new Guid("c058cdd2-e272-bb71-0c72-594cb8fec605"), "PROFILO", 6, "Profilo", null },
                    { new Guid("c23183aa-1d32-98fd-7b8c-665d17ce4152"), "WESTERN UNION", null, "Western Union", null },
                    { new Guid("c392441a-20cc-1376-5183-741c093dd5bf"), "KELEBEK", 9, "Kelebek", null },
                    { new Guid("c87cd6e6-34b7-c356-ad5c-66bfb0196ccb"), "ALTINBAS", 21, "Altınbaş", null },
                    { new Guid("c985e404-d359-f937-de23-b83b38046e99"), "RAMADA", 10, "Ramada", null },
                    { new Guid("cab7118c-1315-2b8f-6dc9-5243397921ee"), "YVES ROCHER", 7, "Yves Rocher", null },
                    { new Guid("cc3eb7d2-73b4-0034-ec26-5cef0b25e28a"), "KOMAGENE", 2, "Komagene", null },
                    { new Guid("d05416c4-305e-9f4c-1132-2d91ea44d4de"), "MANGO", 5, "Mango", null },
                    { new Guid("d0a48bea-604b-0b1d-5c12-9813899aa820"), "KADOIL", 3, "Kadoil", null },
                    { new Guid("d1110e89-3fb4-3d49-e411-f7e5e425fb64"), "OKYANUS KOLEJI", 15, "Okyanus Koleji", null },
                    { new Guid("d289aa33-560d-e10c-df47-071000fa910a"), "TURKISH AIRLINES", 10, "Turkish Airlines", null },
                    { new Guid("d2fa2725-143a-099d-f75a-1d5893b417c4"), "VOLVO TRUCKS", null, "Volvo Trucks", null },
                    { new Guid("d582a0ab-296a-d068-097a-e48220a5db30"), "SHERATON", 10, "Sheraton", null },
                    { new Guid("d5972ba1-45cb-9157-2b0b-4475faaefe4c"), "DHL", null, "DHL", null },
                    { new Guid("d805410c-50e1-8982-650e-3cae24d0a90c"), "TURKIYE PETROLLERI", 3, "Türkiye Petrolleri", null },
                    { new Guid("d8db04aa-bf69-f99f-815c-5a7c002065c4"), "DECATHLON", null, "Decathlon", null },
                    { new Guid("d9aa3451-8c33-4353-f6da-4e6fc830fd72"), "NISSAN", 21, "Nissan", null },
                    { new Guid("daf18e00-063e-6f76-4a06-861fc308b613"), "KOFTECI YUSUF", 2, "Köfteci Yusuf", null },
                    { new Guid("db03f97d-9a10-7e3a-a0d6-6f1b05273a04"), "PULL & BEAR", 5, "Pull & Bear", null },
                    { new Guid("dccd54f0-5285-cdac-ab6f-3e93543afabc"), "RENAULT", 21, "Renault", null },
                    { new Guid("ddc38c60-a7be-d06a-92fb-02641e379251"), "BRIDGESTONE", 21, "Bridgestone", null },
                    { new Guid("dde6ab2d-9bec-428e-20a3-b81e5e4a95b9"), "ISBIKE", 4, "İSBİKE", null },
                    { new Guid("dffbec05-c06f-a0a0-a5c6-9300d7619c1c"), "HD ISKENDER", 2, "HD İskender", null },
                    { new Guid("e0347fc4-8303-2b58-1618-030722c95e1a"), "KODAK EXPRESS", 6, "Kodak Express", null },
                    { new Guid("e25a48e2-a2e9-7176-a250-e4883c01d5c4"), "VOLKSWAGEN", 21, "Volkswagen", null },
                    { new Guid("e344f202-96a4-53f7-5adf-673600e2266a"), "U.S. POLO ASSN.", 5, "U.S. Polo Assn.", null },
                    { new Guid("e7b76155-1caf-f777-bf3f-c818f62c4a66"), "MAPFRE", 7, "Mapfre", null },
                    { new Guid("e805d285-3e6a-88de-968a-79cd98f1e379"), "SUBWAY", 2, "Subway", null },
                    { new Guid("eb16754c-70a5-d0b1-9b8a-5b6024284cf8"), "COLINS", 5, "Colin's", null },
                    { new Guid("eba33ccd-17e3-45cb-7a0e-ec0886b00a06"), "HAMPTON", 10, "Hampton", null },
                    { new Guid("ecb1d881-8986-5b87-4a7f-b786b694e14c"), "USTA DONERCI", 2, "Usta Dönerci", null },
                    { new Guid("ed8cd87f-7967-8de7-b7a0-823e32a41128"), "TOYOTA", 21, "Toyota", null },
                    { new Guid("f19d3d8e-9542-9e8f-f4ac-436ae8eaab64"), "RADISSON BLU", 10, "Radisson Blu", null },
                    { new Guid("f210524c-6906-a19e-a169-51ce1a20b4d8"), "BOYNER", 5, "Boyner", null },
                    { new Guid("f2fc1788-7e5e-2127-2a8c-8c6b537fba92"), "D&R", 15, "D&R", null },
                    { new Guid("f5f408a5-11e6-6c28-5355-28ccb6d48d27"), "LITTLE CAESARS", 2, "Little Caesars", null },
                    { new Guid("f7aa35c4-e41a-b6d3-12b3-c9c5f1ae3f34"), "LEVIS", 5, "Levi's", null },
                    { new Guid("f8d7e549-4a47-7830-7e9c-f578f9d1b26f"), "ISTANBUL HALK EKMEK", 2, "İstanbul Halk Ekmek", null },
                    { new Guid("fa9a4919-fbee-d084-01d8-5c0b6fd98f81"), "AYGAZ", 3, "Aygaz", null },
                    { new Guid("fb75d911-2289-f7af-5872-4a9e6398ee11"), "MONDI", 9, "Mondi", null },
                    { new Guid("fdb4ecf1-5fa6-02cf-f973-ba1a28a38892"), "MR.DIY", 9, "MR.DIY", null },
                    { new Guid("ffe6960b-800d-a7fd-365e-0a8bebac08d8"), "SKODA", 21, "Škoda", null }
                });

            migrationBuilder.InsertData(
                table: "merchant_aliases",
                columns: new[] { "id", "category_id", "merchant_id", "pattern", "pattern_type", "source" },
                values: new object[,]
                {
                    { new Guid("01566101-2f0f-1e4b-fdd8-8feca5919609"), null, new Guid("3667fc46-4830-46dc-cca6-457a84704548"), "TURKIYE TARIM KREDI KOOPERATIF MARKET", "prefix", "seed" },
                    { new Guid("0510c922-bb88-bfbb-8c5e-4b0e653d1fe3"), null, new Guid("be1c7368-e306-a16e-fa72-a13903e8aeb8"), "BAYDONER", "prefix", "seed" },
                    { new Guid("064120b7-56d6-b0f2-3728-17be9f817c93"), null, new Guid("3df0041d-4f98-0259-3997-2b530599a07a"), "KIGILI", "prefix", "seed" },
                    { new Guid("095953ee-7192-c043-b49e-b41040a7aa74"), null, new Guid("14beba5a-069a-8623-3338-3440158c7aa0"), "ENERGY", "prefix", "seed" },
                    { new Guid("096af374-4251-bb58-6718-88d0f39cdd47"), null, new Guid("eba33ccd-17e3-45cb-7a0e-ec0886b00a06"), "HAMPTON", "prefix", "seed" },
                    { new Guid("0bab9f37-4be3-f4a0-d7b5-a4ebb51b5546"), null, new Guid("7ce256c5-529f-8a17-baf5-a9b376c538fc"), "HILTONGARDENINN", "prefix", "seed" },
                    { new Guid("0ce7912d-ce7e-6035-4150-523674fa6a5c"), null, new Guid("7da165ab-6b51-c674-8ff8-871210956e79"), "OZSUT", "prefix", "seed" },
                    { new Guid("0e3a183b-8180-12b1-5a8b-ecf80ac2c6ae"), null, new Guid("3d4d6221-57c6-14b8-6a01-63af7698d13d"), "ISKUR", "prefix", "seed" },
                    { new Guid("108cde85-f8d2-9bdc-f7d0-1cf2a882b802"), null, new Guid("71060d6f-94bf-3232-0f3d-abfdca669db7"), "YURTICIKARGO", "prefix", "seed" },
                    { new Guid("1145825d-0b14-67d7-64ef-bfe508d93761"), null, new Guid("db03f97d-9a10-7e3a-a0d6-6f1b05273a04"), "PULL&BEAR", "prefix", "seed" },
                    { new Guid("11a6cb71-0196-1e9b-3af2-d07068e1d002"), null, new Guid("e25a48e2-a2e9-7176-a250-e4883c01d5c4"), "VOLKSWAGEN", "prefix", "seed" },
                    { new Guid("11cca120-58fa-fc61-bee0-62bcbd504410"), null, new Guid("8895e1fe-0d58-42dc-acb5-e715d968eb61"), "BESAS", "prefix", "seed" },
                    { new Guid("11e5120b-1e34-ee8c-41bc-f9e607664139"), null, new Guid("f5f408a5-11e6-6c28-5355-28ccb6d48d27"), "LITTLE CAESARS", "prefix", "seed" },
                    { new Guid("12f03617-1263-cf84-a3bf-2dfbf379f37c"), null, new Guid("3f62cf12-ce4e-a0ed-63d0-92de846a2dc8"), "ETILERMARMARIS", "prefix", "seed" },
                    { new Guid("136c33b8-4649-eb21-248c-9062bea24756"), null, new Guid("06e91682-7b8f-5f0e-f31c-e823181b2706"), "DOGA KOLEJI", "prefix", "seed" },
                    { new Guid("1449171e-2df1-3abf-c35a-50966c26ac72"), null, new Guid("60579bb8-384d-8a71-f357-1bb3ae7df876"), "SOCAR", "prefix", "seed" },
                    { new Guid("15ba1682-8895-7e14-be1c-820fb2ad2816"), null, new Guid("0fe96db5-4998-f68c-5eab-02a1520f55c9"), "PIZZA HUT", "prefix", "seed" },
                    { new Guid("1997706d-3b28-1199-e619-8b49501061bd"), null, new Guid("44765dc7-0e22-0673-f333-9c78111048b2"), "BMW", "prefix", "seed" },
                    { new Guid("1ba81a6e-a07d-b8cf-82ba-5da735b82c9a"), null, new Guid("ddc38c60-a7be-d06a-92fb-02641e379251"), "BRIDGESTONE", "prefix", "seed" },
                    { new Guid("1c39cd4c-084a-4293-3a7f-804aa8a4d628"), null, new Guid("680de70f-9ed3-70d7-1140-4a1def4ea198"), "AUDI", "prefix", "seed" },
                    { new Guid("1e549c27-0061-db42-bb07-17c2f3953b87"), null, new Guid("d1110e89-3fb4-3d49-e411-f7e5e425fb64"), "OKYANUSKOLEJI", "prefix", "seed" },
                    { new Guid("206922e4-09ef-5492-a61c-aed614df7b6e"), null, new Guid("4e2b2bee-e825-2e50-d7a9-edb893bb5f2a"), "MACCOSMETICS", "prefix", "seed" },
                    { new Guid("21d1673b-f596-b1d9-3fdb-594d0fff9879"), null, new Guid("f2fc1788-7e5e-2127-2a8c-8c6b537fba92"), "D&R", "prefix", "seed" },
                    { new Guid("260ae39e-d4ed-0253-f6c4-7c33d6520c9f"), null, new Guid("5841d366-678a-7d3c-2997-03c57c72ce74"), "PENTI", "prefix", "seed" },
                    { new Guid("26526bad-49a9-e50f-8ce1-f3026993e408"), null, new Guid("b504c823-a878-6cb1-0a35-49083a3b3035"), "BAHCESEHIRKOLEJI", "prefix", "seed" },
                    { new Guid("26aecf0d-4d2d-9af2-a44c-4e6cf4ce825e"), null, new Guid("2a8e5116-0b6c-c92c-a3d5-4b7708fd2fcc"), "HYUNDAI", "prefix", "seed" },
                    { new Guid("2a17bbe0-de85-b53e-3211-7db09f62c49e"), null, new Guid("5ae04254-ceda-f811-20d7-d4df81a3541f"), "BOSCH", "prefix", "seed" },
                    { new Guid("2b74d1f9-b126-fb14-b0a9-bec2dbf3a3a3"), null, new Guid("1e6e4292-b88a-5bf3-c199-8cfcd803ed1b"), "DHL ECOMMERCE", "prefix", "seed" },
                    { new Guid("2bd2c32b-229f-8ab9-f509-c7294b53c540"), null, new Guid("12a5f6c7-550d-3f9e-64d7-fc2b93fbc3a0"), "CIGKOFTEM", "prefix", "seed" },
                    { new Guid("2c4f2491-6f10-47c9-21f6-afa3832e9e4e"), null, new Guid("7b7965c8-7fdb-63e3-77a1-9e2900f6fdd0"), "CARIBOUCOFFEE", "prefix", "seed" },
                    { new Guid("2d74f270-57db-cd0d-2843-df2e37e11c80"), null, new Guid("d2fa2725-143a-099d-f75a-1d5893b417c4"), "VOLVOTRUCKS", "prefix", "seed" },
                    { new Guid("2dd3ba6d-e481-e2a5-59e8-0ae77d41ab2f"), null, new Guid("118be698-3b25-50d0-341a-aa2fa078e234"), "TURK KIZILAYI", "prefix", "seed" },
                    { new Guid("2faf9f36-1700-5bdd-055c-f37f742e86cd"), null, new Guid("bf00f564-e46c-df96-8715-cad969b2662a"), "HOLIDAYINN", "prefix", "seed" },
                    { new Guid("2fd12dd6-d3cc-36c0-5174-9f7c409796a9"), null, new Guid("498cbb77-2d8a-c8e0-c26d-762d4c8952f2"), "BOSCH CAR SERVICE", "prefix", "seed" },
                    { new Guid("307fc0ea-9c2f-8950-baf6-cd440c9c863f"), null, new Guid("f5f408a5-11e6-6c28-5355-28ccb6d48d27"), "LITTLECAESARS", "prefix", "seed" },
                    { new Guid("33ea458c-bc32-0d81-e3ba-c30f9f12e66b"), null, new Guid("fa9a4919-fbee-d084-01d8-5c0b6fd98f81"), "AYGAZ", "prefix", "seed" },
                    { new Guid("3476dd8e-4c9c-b79f-4c17-b3b04b58bae2"), null, new Guid("5d592b2c-8e43-0912-f9ac-3425945c6635"), "CITROEN", "prefix", "seed" },
                    { new Guid("355ce711-7739-d50a-f5a5-1a698feb76fa"), null, new Guid("cab7118c-1315-2b8f-6dc9-5243397921ee"), "YVESROCHER", "prefix", "seed" },
                    { new Guid("35fad5f4-1f62-15fb-c650-95ed61dbf88f"), null, new Guid("6b3fb081-8f52-b064-7d1d-3cc49c2e6865"), "ONURMARKET", "prefix", "seed" },
                    { new Guid("361b790d-2133-e5c0-fd6a-0084cbbe4f47"), null, new Guid("56693d12-9c41-ddd1-afaf-b2b1b7820f7e"), "TEKZEN", "prefix", "seed" },
                    { new Guid("36b5e4d4-a6c4-4dbf-f4bc-0c9260813f32"), null, new Guid("cab7118c-1315-2b8f-6dc9-5243397921ee"), "YVES ROCHER", "prefix", "seed" },
                    { new Guid("3728450c-3451-7c31-ca56-3f1d44b40ca3"), null, new Guid("21d6f334-5779-6330-f3f0-2179384f80b4"), "COFFEE LAB", "prefix", "seed" },
                    { new Guid("392e39e1-d223-30e6-d46a-693efe37036c"), null, new Guid("06e91682-7b8f-5f0e-f31c-e823181b2706"), "DOGAKOLEJI", "prefix", "seed" },
                    { new Guid("3957c0d4-b9e0-d427-dbaa-efc2dd213754"), null, new Guid("5dfe4c51-aaea-9660-43b8-84000b6a348b"), "ARABICA", "prefix", "seed" },
                    { new Guid("3a58b185-b30f-0bc7-220b-f81434224b4b"), null, new Guid("49fa020a-1d54-458f-788b-1e95d4927369"), "SAMSUNG", "prefix", "seed" },
                    { new Guid("3ad9c9ca-ca4a-0995-c1bd-fe08bb1cdb4d"), null, new Guid("8971dff7-ff0e-d8f7-c1cf-8fb3d65dfae1"), "YATASBEDDING", "prefix", "seed" },
                    { new Guid("3b4394e4-1833-49b4-5752-db588f4c5ce0"), null, new Guid("e7b76155-1caf-f777-bf3f-c818f62c4a66"), "MAPFRE", "prefix", "seed" },
                    { new Guid("3cea5967-c270-6e88-4b6a-853d3afe39e4"), null, new Guid("e344f202-96a4-53f7-5adf-673600e2266a"), "U.S.POLOASSN.", "prefix", "seed" },
                    { new Guid("3d0875a2-bd44-37dd-596b-02442adad588"), null, new Guid("2328a70a-4bd4-18a6-742c-adf9d0b590a1"), "PEUGEOT", "prefix", "seed" },
                    { new Guid("3d65abda-48c6-d6b7-5d01-0c2c226dee7b"), null, new Guid("f7aa35c4-e41a-b6d3-12b3-c9c5f1ae3f34"), "LEVIS", "prefix", "seed" },
                    { new Guid("3dd5c473-b5eb-7304-da65-d3bef57c8aa5"), null, new Guid("5ae48b5f-3a4a-c56f-74ed-467971b227a3"), "APPLE STORE", "prefix", "seed" },
                    { new Guid("406153fe-2c6c-a3b5-2c71-87ede5acd7b5"), null, new Guid("5e707695-4e06-1e10-1c6b-479c2f0efefb"), "COLUMBIA", "prefix", "seed" },
                    { new Guid("46797bc4-b534-521b-1224-2fe377d4ba30"), null, new Guid("93fe2e2a-7ec9-8006-8edd-978cbd0414c8"), "VOLVO", "prefix", "seed" },
                    { new Guid("47c62c7a-ecd2-e613-4b67-094c2c09535f"), null, new Guid("21d6f334-5779-6330-f3f0-2179384f80b4"), "COFFEELAB", "prefix", "seed" },
                    { new Guid("4888fb58-e894-6049-fcfd-dcaa41c5fb1c"), null, new Guid("dffbec05-c06f-a0a0-a5c6-9300d7619c1c"), "HD ISKENDER", "prefix", "seed" },
                    { new Guid("49b31489-8bed-ef20-d86d-2601dd43c11a"), null, new Guid("71a14768-542b-97e2-22d8-a3eb0a91a5a5"), "BEKO", "prefix", "seed" },
                    { new Guid("49cb67d8-c911-6562-b843-ac39221e332b"), null, new Guid("034c2735-aca9-33b4-34cd-70a5066cdb8e"), "IBB", "exact", "seed" },
                    { new Guid("4b87b02a-0b2f-18bb-7089-8960565a71fe"), null, new Guid("561e099f-70e2-8742-eb4c-ac85e8b10bc2"), "DEICHMANN", "prefix", "seed" },
                    { new Guid("4e1b7d11-390d-75bb-ca6a-0600bb2b3e1b"), null, new Guid("b1d0e904-c796-a42b-f8b6-57f7929e68e0"), "BAMBIYATAK", "prefix", "seed" },
                    { new Guid("4e2b2ef9-1cc1-ccae-ab54-1b954a046038"), null, new Guid("35042d35-98a4-3129-2606-50d51ddc0783"), "MADAME COCO", "prefix", "seed" },
                    { new Guid("4ecc2c97-67c9-d72f-f1bd-daee94798b78"), null, new Guid("3f62cf12-ce4e-a0ed-63d0-92de846a2dc8"), "ETILER MARMARIS", "prefix", "seed" },
                    { new Guid("4f01ebaf-ca69-d020-720f-83849c07c7d7"), null, new Guid("6dca2dad-9c41-a02c-edf6-db65d5eaaee9"), "MICHELIN", "prefix", "seed" },
                    { new Guid("4f3a2be3-07d6-0bb6-7620-ab481bb63c6d"), null, new Guid("57450bb4-1942-5538-51e4-1f0c5a15f043"), "EGITIM-SEN", "prefix", "seed" },
                    { new Guid("4f4e0c5d-e615-e38d-e157-0853c638f26f"), null, new Guid("4e2b2bee-e825-2e50-d7a9-edb893bb5f2a"), "MAC COSMETICS", "prefix", "seed" },
                    { new Guid("50a4cb49-09ea-f438-b588-2ff2c149c24b"), null, new Guid("739af333-e0ad-1db4-bc36-7dd09968e963"), "PIERRECARDIN", "prefix", "seed" },
                    { new Guid("50faeb02-c74e-4cce-b85b-38b763f017f6"), null, new Guid("ed8cd87f-7967-8de7-b7a0-823e32a41128"), "TOYOTA", "prefix", "seed" },
                    { new Guid("55813763-ec0b-4fe3-a67e-4ba015a2e1a2"), null, new Guid("7b7965c8-7fdb-63e3-77a1-9e2900f6fdd0"), "CARIBOU COFFEE", "prefix", "seed" },
                    { new Guid("56ca178c-db02-eee1-d668-19da058d8c69"), null, new Guid("e805d285-3e6a-88de-968a-79cd98f1e379"), "SUBWAY", "prefix", "seed" },
                    { new Guid("577f4eed-0d0b-e89f-e4ed-0094c5f81360"), null, new Guid("d0a48bea-604b-0b1d-5c12-9813899aa820"), "KADOIL", "prefix", "seed" },
                    { new Guid("57e346f1-abd7-a268-1323-530b7fc00933"), null, new Guid("2e573e14-3dcc-91da-114e-ac37180fcb3e"), "MERCEDES-BENZ", "prefix", "seed" },
                    { new Guid("58d26bfd-8675-09d6-65cd-6ad34cea661e"), null, new Guid("1d1c5dff-7092-0989-132d-d29bec0b8e9a"), "KIPA", "prefix", "seed" },
                    { new Guid("5a70b908-343a-f680-de50-008650085f30"), null, new Guid("a3cbaeed-438d-1ca7-54c2-74b13279f21d"), "CAFFENERO", "prefix", "seed" },
                    { new Guid("5ba49ffc-4d57-324c-7824-ef86279fbd16"), null, new Guid("dccd54f0-5285-cdac-ab6f-3e93543afabc"), "RENAULT", "prefix", "seed" },
                    { new Guid("5db4ea26-b111-bba2-52db-cb603f533c33"), null, new Guid("db03f97d-9a10-7e3a-a0d6-6f1b05273a04"), "PULL & BEAR", "prefix", "seed" },
                    { new Guid("5ebc1099-1f16-329d-760b-20c7a49c0963"), null, new Guid("139ed401-c269-9313-214d-3fd47b6afb03"), "SARAR", "prefix", "seed" },
                    { new Guid("60bd804f-de4b-de47-1263-6901c2f08723"), null, new Guid("2df001cc-2b41-72d4-ab2f-7ff5fbb6c716"), "NIKE", "prefix", "seed" },
                    { new Guid("61e98d2c-05fd-6f00-6c3c-6d44d6027723"), null, new Guid("6b3fb081-8f52-b064-7d1d-3cc49c2e6865"), "ONUR MARKET", "prefix", "seed" },
                    { new Guid("62a44d58-1899-9585-3381-c2c54710527c"), null, new Guid("3d74fa23-2170-c075-73c0-d9e1f002992f"), "EKOMINI", "prefix", "seed" },
                    { new Guid("63398374-46e4-d5dd-747b-53a3b9a53423"), null, new Guid("97fb42b8-d8cd-bd3c-0ee1-af8baf3ba2cd"), "BIGCHEFS", "prefix", "seed" },
                    { new Guid("64046d73-e395-23ea-c7cc-889e722536b4"), null, new Guid("739af333-e0ad-1db4-bc36-7dd09968e963"), "PIERRE CARDIN", "prefix", "seed" },
                    { new Guid("655b95da-eda7-9d08-c78a-378e2ceff43b"), null, new Guid("dffbec05-c06f-a0a0-a5c6-9300d7619c1c"), "HDISKENDER", "prefix", "seed" },
                    { new Guid("68d71b4b-77bf-29f5-d53c-12743742083f"), null, new Guid("0b569085-a9ef-a717-3994-c3170251203a"), "ADIDAS", "prefix", "seed" },
                    { new Guid("6a22a3b2-7895-fd7e-aa54-bf3ee34c1094"), null, new Guid("d9aa3451-8c33-4353-f6da-4e6fc830fd72"), "NISSAN", "prefix", "seed" },
                    { new Guid("6a2cb115-def6-50ed-2a86-3570c7e9763a"), null, new Guid("3a941e02-238a-d412-9d1e-9ee6799dff86"), "ESPRESSOLAB", "prefix", "seed" },
                    { new Guid("6a927e09-9bde-08d4-2023-612969a6dfc7"), null, new Guid("4bdf9594-a5db-5862-84a5-e6a5574e06ee"), "DOGTAS", "prefix", "seed" },
                    { new Guid("6ac19964-98db-ccf2-07f1-566366c50c1d"), null, new Guid("e344f202-96a4-53f7-5adf-673600e2266a"), "U.S. POLO ASSN.", "prefix", "seed" },
                    { new Guid("6bb7cd65-37be-92ad-c831-f4d966bf029b"), null, new Guid("5ae48b5f-3a4a-c56f-74ed-467971b227a3"), "APPLESTORE", "prefix", "seed" },
                    { new Guid("6bd2133b-e660-cc3a-65e7-75d3dd40b3f2"), null, new Guid("f19d3d8e-9542-9e8f-f4ac-436ae8eaab64"), "RADISSONBLU", "prefix", "seed" },
                    { new Guid("6d7f5633-9187-8df4-2644-e1e00410d16b"), null, new Guid("2df75fbd-c042-126f-aa3c-a21d83761875"), "ATASUN OPTIK", "prefix", "seed" },
                    { new Guid("70d4620c-a78e-1662-f18c-c59743564d54"), null, new Guid("d289aa33-560d-e10c-df47-071000fa910a"), "TURKISH AIRLINES", "prefix", "seed" },
                    { new Guid("71931c87-d704-928c-6ce0-c6981e51e45f"), null, new Guid("4fee5e5e-5db8-0c53-e101-35258b744ff8"), "TOYZZ SHOP", "prefix", "seed" },
                    { new Guid("728dba97-9596-fa4d-f354-9399bcd5f72f"), null, new Guid("d289aa33-560d-e10c-df47-071000fa910a"), "TURKISHAIRLINES", "prefix", "seed" },
                    { new Guid("74a86fcf-ffe6-5588-87f8-8037418ae24a"), null, new Guid("7ee3fd5e-440e-6f6a-10dd-7289ad4dbc9b"), "DOUBLETREE", "prefix", "seed" },
                    { new Guid("76aade84-953b-7722-7a3d-46d8ae47bb3d"), null, new Guid("0ab367d7-34ff-fe51-cbb9-2208f4f01c52"), "PAPAJOHNS", "prefix", "seed" },
                    { new Guid("79bf5611-f0f4-eadc-6314-c98a494f2414"), null, new Guid("0fe96db5-4998-f68c-5eab-02a1520f55c9"), "PIZZAHUT", "prefix", "seed" },
                    { new Guid("7a68bdcf-91cc-c639-2e68-e0786562ce4c"), null, new Guid("c985e404-d359-f937-de23-b83b38046e99"), "RAMADA", "prefix", "seed" },
                    { new Guid("7ae93cee-f632-5c1b-e74b-ed372144708a"), null, new Guid("c058cdd2-e272-bb71-0c72-594cb8fec605"), "PROFILO", "prefix", "seed" },
                    { new Guid("7b17db67-543a-27b0-19ce-7bbaa999fc8b"), null, new Guid("60669399-6d2c-fc3e-3b0f-0718809d3e18"), "ARBYS", "prefix", "seed" },
                    { new Guid("7bbdfbbc-39c4-855d-2b39-22c1141ffb6b"), null, new Guid("2d494d54-6dd6-f8df-98bd-573dd4992dc2"), "KTM", "exact", "seed" },
                    { new Guid("7e9e416d-faba-5429-ccf7-3007e2f1559f"), null, new Guid("7b392655-3d60-e7bf-5c8b-6e7a6c888345"), "SUZUKI", "prefix", "seed" },
                    { new Guid("81c8a3de-fd52-da33-d57a-7bf32276401c"), null, new Guid("7b8b5d49-09af-1be6-2374-87a42d628acf"), "AS KONTEYNER", "prefix", "seed" },
                    { new Guid("8297b96b-dca0-d97c-ca23-e0167a4e664a"), null, new Guid("ecb1d881-8986-5b87-4a7f-b786b694e14c"), "USTADONERCI", "prefix", "seed" },
                    { new Guid("85c81b23-7145-2af1-594c-d07ed3778c8b"), null, new Guid("03b6cd55-aff6-224d-1614-57ca7ad50af8"), "BPET", "prefix", "seed" },
                    { new Guid("85ed4916-509d-cb51-0119-7bf184e98c0e"), null, new Guid("ffe6960b-800d-a7fd-365e-0a8bebac08d8"), "SKODA", "prefix", "seed" },
                    { new Guid("870494dc-eee1-0b79-1200-9e7bc1323071"), null, new Guid("0ab367d7-34ff-fe51-cbb9-2208f4f01c52"), "PAPA JOHNS", "prefix", "seed" },
                    { new Guid("870c1666-f023-083b-de8f-123e7a5d4bbb"), null, new Guid("d805410c-50e1-8982-650e-3cae24d0a90c"), "TURKIYE PETROLLERI", "prefix", "seed" },
                    { new Guid("882f58eb-86d6-e7e9-ba2c-55ad40e3503a"), null, new Guid("d2fa2725-143a-099d-f75a-1d5893b417c4"), "VOLVO TRUCKS", "prefix", "seed" },
                    { new Guid("8d231d37-1a45-f429-2f7a-f5f0a40f6de3"), null, new Guid("b504c823-a878-6cb1-0a35-49083a3b3035"), "BAHCESEHIR KOLEJI", "prefix", "seed" },
                    { new Guid("922e2ef3-b552-fc50-bc15-a696f4936f90"), null, new Guid("71060d6f-94bf-3232-0f3d-abfdca669db7"), "YURTICI KARGO", "prefix", "seed" },
                    { new Guid("928dcc08-f10b-9805-a8a0-dbc15c600365"), null, new Guid("c23183aa-1d32-98fd-7b8c-665d17ce4152"), "WESTERN UNION", "prefix", "seed" },
                    { new Guid("931a5f2c-bd53-7eb5-1ea6-458ac19f04bb"), null, new Guid("dde6ab2d-9bec-428e-20a3-b81e5e4a95b9"), "ISBIKE", "prefix", "seed" },
                    { new Guid("9328ca01-e81b-ea66-c441-1083298ffe4e"), null, new Guid("daf18e00-063e-6f76-4a06-861fc308b613"), "KOFTECIYUSUF", "prefix", "seed" },
                    { new Guid("93cbd0f5-bb31-0b7f-d202-0152fc646b88"), null, new Guid("3c1e4403-a4be-59c9-0b9e-ebd37c215472"), "KIA", "prefix", "seed" },
                    { new Guid("94340267-4731-4adb-b899-827477e0dd6f"), null, new Guid("6cd57491-4ca6-944f-45e6-78b0106d7ce6"), "SURATKARGO", "prefix", "seed" },
                    { new Guid("948ab558-d2f9-78bf-16ab-3bd72d037a86"), null, new Guid("afded91a-9bdf-0b72-0b43-e767b31aea75"), "TECO", "prefix", "seed" },
                    { new Guid("94a7f66d-9067-59f9-2308-2aafae599a42"), null, new Guid("cc3eb7d2-73b4-0034-ec26-5cef0b25e28a"), "KOMAGENE", "prefix", "seed" },
                    { new Guid("95c2f313-f98c-85b1-6fff-9b4e6f3156ae"), null, new Guid("f8d7e549-4a47-7830-7e9c-f578f9d1b26f"), "ISTANBUL HALK EKMEK", "prefix", "seed" },
                    { new Guid("960633b7-6115-3582-4b2e-d7aa4d26f894"), null, new Guid("7ce256c5-529f-8a17-baf5-a9b376c538fc"), "HILTON GARDEN INN", "prefix", "seed" },
                    { new Guid("9716f1fd-b211-099a-48c8-cefcea2122b5"), null, new Guid("6084cd86-dae6-eefe-d8ed-3751cc47b478"), "DERIMOD", "prefix", "seed" },
                    { new Guid("99493a29-54d5-67b6-4eff-59032d4375a4"), null, new Guid("f8d7e549-4a47-7830-7e9c-f578f9d1b26f"), "ISTANBULHALKEKMEK", "prefix", "seed" },
                    { new Guid("9a5b1ffd-4e22-3d9f-618f-fd2247390676"), null, new Guid("e0347fc4-8303-2b58-1618-030722c95e1a"), "KODAKEXPRESS", "prefix", "seed" },
                    { new Guid("9b610c00-0c24-95c8-fba9-3464935e3369"), null, new Guid("bf00f564-e46c-df96-8715-cad969b2662a"), "HOLIDAY INN", "prefix", "seed" },
                    { new Guid("a148b7e3-e212-da19-c3f9-44e20a4ec315"), null, new Guid("d582a0ab-296a-d068-097a-e48220a5db30"), "SHERATON", "prefix", "seed" },
                    { new Guid("a2d052c9-f6ff-1782-6865-719f03814b5c"), null, new Guid("7b16dad3-f861-92c1-ae02-7143a2393949"), "PUMA", "prefix", "seed" },
                    { new Guid("a5fb776b-1a6d-d6ef-72a5-f9eb4be09ec7"), null, new Guid("31e5bcf9-2f14-1edc-476a-ad679a985775"), "GLORIAJEANS", "prefix", "seed" },
                    { new Guid("a6dcf8dd-566c-9456-60c0-296b9728ad1a"), null, new Guid("75114e52-f36b-3d68-accd-7f19ee1c5fe1"), "ENZAHOME", "prefix", "seed" },
                    { new Guid("a84bb2fa-3862-e2d1-d1f4-2d5455aad98c"), null, new Guid("aca05cc2-4000-c950-b34c-d09166a4b250"), "IZMAR", "prefix", "seed" },
                    { new Guid("a913adaf-98ab-c94c-5300-4a2c19078c6a"), null, new Guid("f19d3d8e-9542-9e8f-f4ac-436ae8eaab64"), "RADISSON BLU", "prefix", "seed" },
                    { new Guid("aa9712c0-e56b-ba49-986e-92df98bd49ae"), null, new Guid("6f22078f-a7fb-fb63-c441-b716c6530c69"), "BEST", "exact", "seed" },
                    { new Guid("ac253df6-7c56-7f87-c7f9-bc24eb02a6e7"), null, new Guid("ae93a113-e128-6fe7-8c44-41f24f2d628c"), "ISPARK", "prefix", "seed" },
                    { new Guid("acb55c4e-b7a9-e2ef-e5e5-7c2b40794e9a"), null, new Guid("927c612d-0cfa-c2f6-12fb-44fe02a4ac9f"), "ISTIKBAL", "prefix", "seed" },
                    { new Guid("acdba3ab-c3ca-29ef-cc41-95d28f7eff44"), null, new Guid("c87cd6e6-34b7-c356-ad5c-66bfb0196ccb"), "ALTINBAS", "prefix", "seed" },
                    { new Guid("adbb10ab-6301-8650-f752-ae2600b075a8"), null, new Guid("daf18e00-063e-6f76-4a06-861fc308b613"), "KOFTECI YUSUF", "prefix", "seed" },
                    { new Guid("af215f57-5723-f31b-e34c-a5afe7f9c41e"), null, new Guid("498cbb77-2d8a-c8e0-c26d-762d4c8952f2"), "BOSCHCARSERVICE", "prefix", "seed" },
                    { new Guid("b4545029-f538-5abd-04d9-b5b6fd33c837"), null, new Guid("31e5bcf9-2f14-1edc-476a-ad679a985775"), "GLORIA JEANS", "prefix", "seed" },
                    { new Guid("b68ac5b9-6697-c63c-6c7e-89ea6b197975"), null, new Guid("35d7476b-2aaa-856c-07c4-157c5bb55c54"), "TERMO", "prefix", "seed" },
                    { new Guid("b6b9d9aa-16d6-b9ac-1244-d0af11e64ec3"), null, new Guid("449ccc71-8589-7975-c741-16f16fc59d36"), "PASAPORT PIZZA", "prefix", "seed" },
                    { new Guid("b9cefd99-c055-db1d-beb3-9bb840ea3498"), null, new Guid("5c96fe53-0854-3866-3ba8-9af775f6c4f5"), "LUKOIL", "prefix", "seed" },
                    { new Guid("baa6e6bf-9505-c742-0057-7ca4f7d4bc76"), null, new Guid("727f3add-b012-f2df-1110-ad80adcbbabd"), "H&M", "prefix", "seed" },
                    { new Guid("bef54925-2007-3d3b-12e3-63c5ab7f437c"), null, new Guid("35042d35-98a4-3129-2606-50d51ddc0783"), "MADAMECOCO", "prefix", "seed" },
                    { new Guid("c41ca579-4ff4-9848-a368-20aadb874ef0"), null, new Guid("b4be059d-305b-1e63-29a1-37d5e4fb6e3d"), "MOIL", "prefix", "seed" },
                    { new Guid("c439dbdb-4b98-78cc-4914-4f5d0c173274"), null, new Guid("d5972ba1-45cb-9157-2b0b-4475faaefe4c"), "DHL", "prefix", "seed" },
                    { new Guid("c4b2a384-5faf-b14e-22c6-ad2a36a90f5c"), null, new Guid("66490254-60d1-6c6c-b08b-e14fd938bf5e"), "DACIA", "prefix", "seed" },
                    { new Guid("c4d0b352-fa74-ce55-2210-25873811a2fb"), null, new Guid("02c367de-5aef-a237-925c-007d4fb7a789"), "RE/MAX", "prefix", "seed" },
                    { new Guid("c5dc3ef6-1f9a-d6ac-c266-99e764bf78db"), null, new Guid("d1110e89-3fb4-3d49-e411-f7e5e425fb64"), "OKYANUS KOLEJI", "prefix", "seed" },
                    { new Guid("c79e6056-64e2-71c4-61e1-dc4ae7c13a36"), null, new Guid("d05416c4-305e-9f4c-1132-2d91ea44d4de"), "MANGO", "prefix", "seed" },
                    { new Guid("c84ad015-14dc-bd97-7d24-eb8a266c5c93"), null, new Guid("7b8b5d49-09af-1be6-2374-87a42d628acf"), "ASKONTEYNER", "prefix", "seed" },
                    { new Guid("c8f2794f-57e4-9b28-99dc-a5a995079b11"), null, new Guid("74a2303b-235f-012f-dc66-a594ff652254"), "TAVUKDUNYASI", "prefix", "seed" },
                    { new Guid("cc3e569a-3e42-070d-402e-f1a7eb33b318"), null, new Guid("6cd57491-4ca6-944f-45e6-78b0106d7ce6"), "SURAT KARGO", "prefix", "seed" },
                    { new Guid("cd6497bd-8fba-bfb0-2bb3-97af6be14a87"), null, new Guid("d8db04aa-bf69-f99f-815c-5a7c002065c4"), "DECATHLON", "prefix", "seed" },
                    { new Guid("cf918c1c-e2ad-fee8-5a43-2e34d829003b"), null, new Guid("c23183aa-1d32-98fd-7b8c-665d17ce4152"), "WESTERNUNION", "prefix", "seed" },
                    { new Guid("d0a0e3c8-b3f0-3102-0242-8ae523ae660b"), null, new Guid("13b72ed2-c25b-25ea-109c-9e52d0bd8ad9"), "VESTEL", "prefix", "seed" },
                    { new Guid("d138322a-2d6b-91db-9c88-9c8b292e85c5"), null, new Guid("3667fc46-4830-46dc-cca6-457a84704548"), "TURKIYETARIMKREDIKOOPERATIFMARKET", "prefix", "seed" },
                    { new Guid("d2a2ae48-a6fa-6da8-5507-b0242249b089"), null, new Guid("b1eab2df-3455-187f-d893-fb753ca08916"), "EBEBEK", "prefix", "seed" },
                    { new Guid("d657ee62-7e59-abaf-fe0d-f918a8a10076"), null, new Guid("8cca2aea-ec07-884c-33a6-f160495fbc46"), "SBARRO", "prefix", "seed" },
                    { new Guid("d73f63ce-23bc-5e15-9cde-c27bbee94f0f"), null, new Guid("449ccc71-8589-7975-c741-16f16fc59d36"), "PASAPORTPIZZA", "prefix", "seed" },
                    { new Guid("d933b671-bd74-7684-ee1e-941585f64b55"), null, new Guid("b1d0e904-c796-a42b-f8b6-57f7929e68e0"), "BAMBI YATAK", "prefix", "seed" },
                    { new Guid("d933c572-3094-da72-01f3-bbebbc0e3cac"), null, new Guid("2f72097b-4781-a6e3-ecf7-b5ec558a91ae"), "ATASAY", "prefix", "seed" },
                    { new Guid("dc8cc27b-9219-1c9d-4893-c6d7fefb4576"), null, new Guid("8971dff7-ff0e-d8f7-c1cf-8fb3d65dfae1"), "YATAS BEDDING", "prefix", "seed" },
                    { new Guid("dc98c136-3d9f-ebab-5d13-2bc49a0b8c8c"), null, new Guid("fdb4ecf1-5fa6-02cf-f973-ba1a28a38892"), "MR.DIY", "prefix", "seed" },
                    { new Guid("dcde4f78-53a9-e38b-2be0-7475b27e0eef"), null, new Guid("8e63f3f1-50a3-e2e8-5bab-79561af91589"), "FORD", "prefix", "seed" },
                    { new Guid("dcee0abe-461d-e8a3-cca6-b061996b384b"), null, new Guid("6d331c7a-b377-d72b-8ccc-d2e8fe1d3af5"), "HONDA", "prefix", "seed" },
                    { new Guid("dcf3af4e-257d-1a54-ea34-fbf7cfacfee0"), null, new Guid("277725a1-d36b-0b22-ad71-9ea47a0990e1"), "IDAS", "prefix", "seed" },
                    { new Guid("dd56b850-9f99-4a2b-ffdb-bbff65782165"), null, new Guid("725273f5-1f68-ec51-0280-3a033bde055c"), "FIAT", "prefix", "seed" },
                    { new Guid("e13aacdd-b2eb-1687-a051-49b1f5980bd6"), null, new Guid("1e6e4292-b88a-5bf3-c199-8cfcd803ed1b"), "DHLECOMMERCE", "prefix", "seed" },
                    { new Guid("e3bf831c-61ab-61d6-6995-cf71bd55e9f2"), null, new Guid("c392441a-20cc-1376-5183-741c093dd5bf"), "KELEBEK", "exact", "seed" },
                    { new Guid("e5414af8-9e5c-f443-4aea-a54a1e25716f"), null, new Guid("f210524c-6906-a19e-a169-51ce1a20b4d8"), "BOYNER", "prefix", "seed" },
                    { new Guid("e578962e-92b0-683b-2517-d2ce4e342872"), null, new Guid("3c6247f2-b450-df44-60c2-2a63588cd3ad"), "TUVTURK", "prefix", "seed" },
                    { new Guid("e5dd55ff-186b-5103-32e4-82d0d158f2fd"), null, new Guid("54a34ded-12db-200f-fe59-b5c9b3dec27b"), "LOVAYATAK", "prefix", "seed" },
                    { new Guid("e6524463-1bd8-af1d-1cf6-4ded00f475a9"), null, new Guid("e0347fc4-8303-2b58-1618-030722c95e1a"), "KODAK EXPRESS", "prefix", "seed" },
                    { new Guid("ea09f3bf-4008-6a46-c863-224689b76dfd"), null, new Guid("118be698-3b25-50d0-341a-aa2fa078e234"), "TURKKIZILAYI", "prefix", "seed" },
                    { new Guid("eb96a6be-f8dd-0d83-bc86-9a9029d4cc1f"), null, new Guid("d805410c-50e1-8982-650e-3cae24d0a90c"), "TURKIYEPETROLLERI", "prefix", "seed" },
                    { new Guid("ee90ff56-db03-b926-b324-30f89d0d493d"), null, new Guid("74a2303b-235f-012f-dc66-a594ff652254"), "TAVUK DUNYASI", "prefix", "seed" },
                    { new Guid("f01e321d-c576-6d50-6d19-acf9f0bd2094"), null, new Guid("fb75d911-2289-f7af-5872-4a9e6398ee11"), "MONDI", "prefix", "seed" },
                    { new Guid("f042207a-6b96-4dc7-95d4-9a54b2f899d0"), null, new Guid("0ace9cab-04de-77cb-5ea0-e7ec2e7839e5"), "SUNPET", "prefix", "seed" },
                    { new Guid("f11f14be-ff42-a7b3-f5b9-1bf4f1aab98f"), null, new Guid("769cbd3e-09fd-43f3-f3ca-0276ebcc28a9"), "ARCELIK", "prefix", "seed" },
                    { new Guid("f1500f55-ddaf-6cc8-1685-9f836d5ae41b"), null, new Guid("4fee5e5e-5db8-0c53-e101-35258b744ff8"), "TOYZZSHOP", "prefix", "seed" },
                    { new Guid("f2208d26-18d6-1a50-d94a-429e580437f9"), null, new Guid("ecb1d881-8986-5b87-4a7f-b786b694e14c"), "USTA DONERCI", "prefix", "seed" },
                    { new Guid("f49c06a9-387c-28aa-83e7-7f45bad455a0"), null, new Guid("7bca827a-64c2-de6d-2e7a-7a2a9dc74844"), "ALPET", "prefix", "seed" },
                    { new Guid("f65fa712-615c-b10d-5e6d-c34ced3e1a99"), null, new Guid("53f1ec3b-2b4f-e3f2-bbc0-c3a7609a6ac0"), "BELLONA", "prefix", "seed" },
                    { new Guid("f7f0644f-2ca1-d798-cb88-6737f57d55ef"), null, new Guid("a3cbaeed-438d-1ca7-54c2-74b13279f21d"), "CAFFE NERO", "prefix", "seed" },
                    { new Guid("f96f321e-8244-9915-0eb5-0d3749742dce"), null, new Guid("2df75fbd-c042-126f-aa3c-a21d83761875"), "ATASUNOPTIK", "prefix", "seed" },
                    { new Guid("f994a5aa-4aa0-69fd-e1fb-6250311dfffe"), null, new Guid("3470b3f9-d0fb-4155-1e0a-763accbf9a07"), "HILTON", "prefix", "seed" },
                    { new Guid("f9e1791e-04ba-4045-d724-6ec4dac89798"), null, new Guid("75114e52-f36b-3d68-accd-7f19ee1c5fe1"), "ENZA HOME", "prefix", "seed" },
                    { new Guid("fa65a37c-7769-a55f-f289-1ccd57e15ec7"), null, new Guid("eb16754c-70a5-d0b1-9b8a-5b6024284cf8"), "COLINS", "prefix", "seed" },
                    { new Guid("fb599548-1963-773d-72ca-c55fd793e9f7"), null, new Guid("bb7a23c4-db5d-3886-a61f-baa735ae062f"), "OPEL", "prefix", "seed" },
                    { new Guid("fb76b626-3487-d7be-1221-800004eb96c9"), null, new Guid("9731a096-c375-e019-b549-496c69cae916"), "SKECHERS", "prefix", "seed" },
                    { new Guid("fbdbb72b-7bfe-2ec7-ca2e-4d98bd359aa7"), null, new Guid("213f6ae0-9f1c-b244-5177-e072a78c7ed4"), "ZIPCAR", "prefix", "seed" },
                    { new Guid("fe087279-9740-778b-ccbe-bac7f708d20b"), null, new Guid("54a34ded-12db-200f-fe59-b5c9b3dec27b"), "LOVA YATAK", "prefix", "seed" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("01566101-2f0f-1e4b-fdd8-8feca5919609"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0510c922-bb88-bfbb-8c5e-4b0e653d1fe3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("064120b7-56d6-b0f2-3728-17be9f817c93"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("095953ee-7192-c043-b49e-b41040a7aa74"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("096af374-4251-bb58-6718-88d0f39cdd47"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0bab9f37-4be3-f4a0-d7b5-a4ebb51b5546"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0ce7912d-ce7e-6035-4150-523674fa6a5c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("0e3a183b-8180-12b1-5a8b-ecf80ac2c6ae"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("108cde85-f8d2-9bdc-f7d0-1cf2a882b802"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("1145825d-0b14-67d7-64ef-bfe508d93761"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("11a6cb71-0196-1e9b-3af2-d07068e1d002"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("11cca120-58fa-fc61-bee0-62bcbd504410"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("11e5120b-1e34-ee8c-41bc-f9e607664139"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("12f03617-1263-cf84-a3bf-2dfbf379f37c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("136c33b8-4649-eb21-248c-9062bea24756"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("1449171e-2df1-3abf-c35a-50966c26ac72"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("15ba1682-8895-7e14-be1c-820fb2ad2816"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("1997706d-3b28-1199-e619-8b49501061bd"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("1ba81a6e-a07d-b8cf-82ba-5da735b82c9a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("1c39cd4c-084a-4293-3a7f-804aa8a4d628"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("1e549c27-0061-db42-bb07-17c2f3953b87"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("206922e4-09ef-5492-a61c-aed614df7b6e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("21d1673b-f596-b1d9-3fdb-594d0fff9879"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("260ae39e-d4ed-0253-f6c4-7c33d6520c9f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("26526bad-49a9-e50f-8ce1-f3026993e408"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("26aecf0d-4d2d-9af2-a44c-4e6cf4ce825e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2a17bbe0-de85-b53e-3211-7db09f62c49e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2b74d1f9-b126-fb14-b0a9-bec2dbf3a3a3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2bd2c32b-229f-8ab9-f509-c7294b53c540"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2c4f2491-6f10-47c9-21f6-afa3832e9e4e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2d74f270-57db-cd0d-2843-df2e37e11c80"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2dd3ba6d-e481-e2a5-59e8-0ae77d41ab2f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2faf9f36-1700-5bdd-055c-f37f742e86cd"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("2fd12dd6-d3cc-36c0-5174-9f7c409796a9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("307fc0ea-9c2f-8950-baf6-cd440c9c863f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("33ea458c-bc32-0d81-e3ba-c30f9f12e66b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3476dd8e-4c9c-b79f-4c17-b3b04b58bae2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("355ce711-7739-d50a-f5a5-1a698feb76fa"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("35fad5f4-1f62-15fb-c650-95ed61dbf88f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("361b790d-2133-e5c0-fd6a-0084cbbe4f47"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("36b5e4d4-a6c4-4dbf-f4bc-0c9260813f32"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3728450c-3451-7c31-ca56-3f1d44b40ca3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("392e39e1-d223-30e6-d46a-693efe37036c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3957c0d4-b9e0-d427-dbaa-efc2dd213754"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3a58b185-b30f-0bc7-220b-f81434224b4b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3ad9c9ca-ca4a-0995-c1bd-fe08bb1cdb4d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3b4394e4-1833-49b4-5752-db588f4c5ce0"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3cea5967-c270-6e88-4b6a-853d3afe39e4"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3d0875a2-bd44-37dd-596b-02442adad588"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3d65abda-48c6-d6b7-5d01-0c2c226dee7b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("3dd5c473-b5eb-7304-da65-d3bef57c8aa5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("406153fe-2c6c-a3b5-2c71-87ede5acd7b5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("46797bc4-b534-521b-1224-2fe377d4ba30"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("47c62c7a-ecd2-e613-4b67-094c2c09535f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4888fb58-e894-6049-fcfd-dcaa41c5fb1c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("49b31489-8bed-ef20-d86d-2601dd43c11a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("49cb67d8-c911-6562-b843-ac39221e332b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4b87b02a-0b2f-18bb-7089-8960565a71fe"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4e1b7d11-390d-75bb-ca6a-0600bb2b3e1b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4e2b2ef9-1cc1-ccae-ab54-1b954a046038"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4ecc2c97-67c9-d72f-f1bd-daee94798b78"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4f01ebaf-ca69-d020-720f-83849c07c7d7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4f3a2be3-07d6-0bb6-7620-ab481bb63c6d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("4f4e0c5d-e615-e38d-e157-0853c638f26f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("50a4cb49-09ea-f438-b588-2ff2c149c24b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("50faeb02-c74e-4cce-b85b-38b763f017f6"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("55813763-ec0b-4fe3-a67e-4ba015a2e1a2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("56ca178c-db02-eee1-d668-19da058d8c69"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("577f4eed-0d0b-e89f-e4ed-0094c5f81360"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("57e346f1-abd7-a268-1323-530b7fc00933"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("58d26bfd-8675-09d6-65cd-6ad34cea661e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5a70b908-343a-f680-de50-008650085f30"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5ba49ffc-4d57-324c-7824-ef86279fbd16"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5db4ea26-b111-bba2-52db-cb603f533c33"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("5ebc1099-1f16-329d-760b-20c7a49c0963"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("60bd804f-de4b-de47-1263-6901c2f08723"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("61e98d2c-05fd-6f00-6c3c-6d44d6027723"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("62a44d58-1899-9585-3381-c2c54710527c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("63398374-46e4-d5dd-747b-53a3b9a53423"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("64046d73-e395-23ea-c7cc-889e722536b4"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("655b95da-eda7-9d08-c78a-378e2ceff43b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("68d71b4b-77bf-29f5-d53c-12743742083f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6a22a3b2-7895-fd7e-aa54-bf3ee34c1094"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6a2cb115-def6-50ed-2a86-3570c7e9763a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6a927e09-9bde-08d4-2023-612969a6dfc7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6ac19964-98db-ccf2-07f1-566366c50c1d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6bb7cd65-37be-92ad-c831-f4d966bf029b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6bd2133b-e660-cc3a-65e7-75d3dd40b3f2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("6d7f5633-9187-8df4-2644-e1e00410d16b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("70d4620c-a78e-1662-f18c-c59743564d54"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("71931c87-d704-928c-6ce0-c6981e51e45f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("728dba97-9596-fa4d-f354-9399bcd5f72f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("74a86fcf-ffe6-5588-87f8-8037418ae24a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("76aade84-953b-7722-7a3d-46d8ae47bb3d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("79bf5611-f0f4-eadc-6314-c98a494f2414"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7a68bdcf-91cc-c639-2e68-e0786562ce4c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7ae93cee-f632-5c1b-e74b-ed372144708a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7b17db67-543a-27b0-19ce-7bbaa999fc8b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7bbdfbbc-39c4-855d-2b39-22c1141ffb6b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("7e9e416d-faba-5429-ccf7-3007e2f1559f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("81c8a3de-fd52-da33-d57a-7bf32276401c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("8297b96b-dca0-d97c-ca23-e0167a4e664a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("85c81b23-7145-2af1-594c-d07ed3778c8b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("85ed4916-509d-cb51-0119-7bf184e98c0e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("870494dc-eee1-0b79-1200-9e7bc1323071"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("870c1666-f023-083b-de8f-123e7a5d4bbb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("882f58eb-86d6-e7e9-ba2c-55ad40e3503a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("8d231d37-1a45-f429-2f7a-f5f0a40f6de3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("922e2ef3-b552-fc50-bc15-a696f4936f90"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("928dcc08-f10b-9805-a8a0-dbc15c600365"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("931a5f2c-bd53-7eb5-1ea6-458ac19f04bb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("9328ca01-e81b-ea66-c441-1083298ffe4e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("93cbd0f5-bb31-0b7f-d202-0152fc646b88"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("94340267-4731-4adb-b899-827477e0dd6f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("948ab558-d2f9-78bf-16ab-3bd72d037a86"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("94a7f66d-9067-59f9-2308-2aafae599a42"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("95c2f313-f98c-85b1-6fff-9b4e6f3156ae"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("960633b7-6115-3582-4b2e-d7aa4d26f894"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("9716f1fd-b211-099a-48c8-cefcea2122b5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("99493a29-54d5-67b6-4eff-59032d4375a4"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("9a5b1ffd-4e22-3d9f-618f-fd2247390676"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("9b610c00-0c24-95c8-fba9-3464935e3369"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a148b7e3-e212-da19-c3f9-44e20a4ec315"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a2d052c9-f6ff-1782-6865-719f03814b5c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a5fb776b-1a6d-d6ef-72a5-f9eb4be09ec7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a6dcf8dd-566c-9456-60c0-296b9728ad1a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a84bb2fa-3862-e2d1-d1f4-2d5455aad98c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("a913adaf-98ab-c94c-5300-4a2c19078c6a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("aa9712c0-e56b-ba49-986e-92df98bd49ae"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ac253df6-7c56-7f87-c7f9-bc24eb02a6e7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("acb55c4e-b7a9-e2ef-e5e5-7c2b40794e9a"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("acdba3ab-c3ca-29ef-cc41-95d28f7eff44"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("adbb10ab-6301-8650-f752-ae2600b075a8"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("af215f57-5723-f31b-e34c-a5afe7f9c41e"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b4545029-f538-5abd-04d9-b5b6fd33c837"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b68ac5b9-6697-c63c-6c7e-89ea6b197975"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b6b9d9aa-16d6-b9ac-1244-d0af11e64ec3"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("b9cefd99-c055-db1d-beb3-9bb840ea3498"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("baa6e6bf-9505-c742-0057-7ca4f7d4bc76"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("bef54925-2007-3d3b-12e3-63c5ab7f437c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c41ca579-4ff4-9848-a368-20aadb874ef0"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c439dbdb-4b98-78cc-4914-4f5d0c173274"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c4b2a384-5faf-b14e-22c6-ad2a36a90f5c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c4d0b352-fa74-ce55-2210-25873811a2fb"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c5dc3ef6-1f9a-d6ac-c266-99e764bf78db"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c79e6056-64e2-71c4-61e1-dc4ae7c13a36"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c84ad015-14dc-bd97-7d24-eb8a266c5c93"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("c8f2794f-57e4-9b28-99dc-a5a995079b11"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("cc3e569a-3e42-070d-402e-f1a7eb33b318"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("cd6497bd-8fba-bfb0-2bb3-97af6be14a87"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("cf918c1c-e2ad-fee8-5a43-2e34d829003b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d0a0e3c8-b3f0-3102-0242-8ae523ae660b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d138322a-2d6b-91db-9c88-9c8b292e85c5"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d2a2ae48-a6fa-6da8-5507-b0242249b089"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d657ee62-7e59-abaf-fe0d-f918a8a10076"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d73f63ce-23bc-5e15-9cde-c27bbee94f0f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d933b671-bd74-7684-ee1e-941585f64b55"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("d933c572-3094-da72-01f3-bbebbc0e3cac"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dc8cc27b-9219-1c9d-4893-c6d7fefb4576"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dc98c136-3d9f-ebab-5d13-2bc49a0b8c8c"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dcde4f78-53a9-e38b-2be0-7475b27e0eef"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dcee0abe-461d-e8a3-cca6-b061996b384b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dcf3af4e-257d-1a54-ea34-fbf7cfacfee0"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("dd56b850-9f99-4a2b-ffdb-bbff65782165"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e13aacdd-b2eb-1687-a051-49b1f5980bd6"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e3bf831c-61ab-61d6-6995-cf71bd55e9f2"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e5414af8-9e5c-f443-4aea-a54a1e25716f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e578962e-92b0-683b-2517-d2ce4e342872"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e5dd55ff-186b-5103-32e4-82d0d158f2fd"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("e6524463-1bd8-af1d-1cf6-4ded00f475a9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ea09f3bf-4008-6a46-c863-224689b76dfd"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("eb96a6be-f8dd-0d83-bc86-9a9029d4cc1f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("ee90ff56-db03-b926-b324-30f89d0d493d"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f01e321d-c576-6d50-6d19-acf9f0bd2094"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f042207a-6b96-4dc7-95d4-9a54b2f899d0"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f11f14be-ff42-a7b3-f5b9-1bf4f1aab98f"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f1500f55-ddaf-6cc8-1685-9f836d5ae41b"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f2208d26-18d6-1a50-d94a-429e580437f9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f49c06a9-387c-28aa-83e7-7f45bad455a0"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f65fa712-615c-b10d-5e6d-c34ced3e1a99"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f7f0644f-2ca1-d798-cb88-6737f57d55ef"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f96f321e-8244-9915-0eb5-0d3749742dce"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f994a5aa-4aa0-69fd-e1fb-6250311dfffe"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("f9e1791e-04ba-4045-d724-6ec4dac89798"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fa65a37c-7769-a55f-f289-1ccd57e15ec7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fb599548-1963-773d-72ca-c55fd793e9f7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fb76b626-3487-d7be-1221-800004eb96c9"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fbdbb72b-7bfe-2ec7-ca2e-4d98bd359aa7"));

            migrationBuilder.DeleteData(
                table: "merchant_aliases",
                keyColumn: "id",
                keyValue: new Guid("fe087279-9740-778b-ccbe-bac7f708d20b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("02c367de-5aef-a237-925c-007d4fb7a789"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("034c2735-aca9-33b4-34cd-70a5066cdb8e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("03b6cd55-aff6-224d-1614-57ca7ad50af8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("06e91682-7b8f-5f0e-f31c-e823181b2706"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("0ab367d7-34ff-fe51-cbb9-2208f4f01c52"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("0ace9cab-04de-77cb-5ea0-e7ec2e7839e5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("0b569085-a9ef-a717-3994-c3170251203a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("0fe96db5-4998-f68c-5eab-02a1520f55c9"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("118be698-3b25-50d0-341a-aa2fa078e234"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("12a5f6c7-550d-3f9e-64d7-fc2b93fbc3a0"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("139ed401-c269-9313-214d-3fd47b6afb03"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("13b72ed2-c25b-25ea-109c-9e52d0bd8ad9"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("14beba5a-069a-8623-3338-3440158c7aa0"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("1d1c5dff-7092-0989-132d-d29bec0b8e9a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("1e6e4292-b88a-5bf3-c199-8cfcd803ed1b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("213f6ae0-9f1c-b244-5177-e072a78c7ed4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("21d6f334-5779-6330-f3f0-2179384f80b4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2328a70a-4bd4-18a6-742c-adf9d0b590a1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("277725a1-d36b-0b22-ad71-9ea47a0990e1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2a8e5116-0b6c-c92c-a3d5-4b7708fd2fcc"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2d494d54-6dd6-f8df-98bd-573dd4992dc2"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2df001cc-2b41-72d4-ab2f-7ff5fbb6c716"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2df75fbd-c042-126f-aa3c-a21d83761875"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2e573e14-3dcc-91da-114e-ac37180fcb3e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("2f72097b-4781-a6e3-ecf7-b5ec558a91ae"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("31e5bcf9-2f14-1edc-476a-ad679a985775"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3470b3f9-d0fb-4155-1e0a-763accbf9a07"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("35042d35-98a4-3129-2606-50d51ddc0783"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("35d7476b-2aaa-856c-07c4-157c5bb55c54"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3667fc46-4830-46dc-cca6-457a84704548"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3a941e02-238a-d412-9d1e-9ee6799dff86"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3c1e4403-a4be-59c9-0b9e-ebd37c215472"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3c6247f2-b450-df44-60c2-2a63588cd3ad"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3d4d6221-57c6-14b8-6a01-63af7698d13d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3d74fa23-2170-c075-73c0-d9e1f002992f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3df0041d-4f98-0259-3997-2b530599a07a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("3f62cf12-ce4e-a0ed-63d0-92de846a2dc8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("44765dc7-0e22-0673-f333-9c78111048b2"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("449ccc71-8589-7975-c741-16f16fc59d36"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("498cbb77-2d8a-c8e0-c26d-762d4c8952f2"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("49fa020a-1d54-458f-788b-1e95d4927369"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("4bdf9594-a5db-5862-84a5-e6a5574e06ee"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("4e2b2bee-e825-2e50-d7a9-edb893bb5f2a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("4fee5e5e-5db8-0c53-e101-35258b744ff8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("53f1ec3b-2b4f-e3f2-bbc0-c3a7609a6ac0"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("54a34ded-12db-200f-fe59-b5c9b3dec27b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("561e099f-70e2-8742-eb4c-ac85e8b10bc2"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("56693d12-9c41-ddd1-afaf-b2b1b7820f7e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("57450bb4-1942-5538-51e4-1f0c5a15f043"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5841d366-678a-7d3c-2997-03c57c72ce74"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5ae04254-ceda-f811-20d7-d4df81a3541f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5ae48b5f-3a4a-c56f-74ed-467971b227a3"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5c96fe53-0854-3866-3ba8-9af775f6c4f5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5d592b2c-8e43-0912-f9ac-3425945c6635"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5dfe4c51-aaea-9660-43b8-84000b6a348b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("5e707695-4e06-1e10-1c6b-479c2f0efefb"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("60579bb8-384d-8a71-f357-1bb3ae7df876"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("60669399-6d2c-fc3e-3b0f-0718809d3e18"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6084cd86-dae6-eefe-d8ed-3751cc47b478"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("66490254-60d1-6c6c-b08b-e14fd938bf5e"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("680de70f-9ed3-70d7-1140-4a1def4ea198"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6b3fb081-8f52-b064-7d1d-3cc49c2e6865"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6cd57491-4ca6-944f-45e6-78b0106d7ce6"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6d331c7a-b377-d72b-8ccc-d2e8fe1d3af5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6dca2dad-9c41-a02c-edf6-db65d5eaaee9"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("6f22078f-a7fb-fb63-c441-b716c6530c69"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("71060d6f-94bf-3232-0f3d-abfdca669db7"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("71a14768-542b-97e2-22d8-a3eb0a91a5a5"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("725273f5-1f68-ec51-0280-3a033bde055c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("727f3add-b012-f2df-1110-ad80adcbbabd"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("739af333-e0ad-1db4-bc36-7dd09968e963"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("74a2303b-235f-012f-dc66-a594ff652254"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("75114e52-f36b-3d68-accd-7f19ee1c5fe1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("769cbd3e-09fd-43f3-f3ca-0276ebcc28a9"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7b16dad3-f861-92c1-ae02-7143a2393949"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7b392655-3d60-e7bf-5c8b-6e7a6c888345"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7b7965c8-7fdb-63e3-77a1-9e2900f6fdd0"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7b8b5d49-09af-1be6-2374-87a42d628acf"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7bca827a-64c2-de6d-2e7a-7a2a9dc74844"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7ce256c5-529f-8a17-baf5-a9b376c538fc"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7da165ab-6b51-c674-8ff8-871210956e79"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("7ee3fd5e-440e-6f6a-10dd-7289ad4dbc9b"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("8895e1fe-0d58-42dc-acb5-e715d968eb61"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("8971dff7-ff0e-d8f7-c1cf-8fb3d65dfae1"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("8cca2aea-ec07-884c-33a6-f160495fbc46"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("8e63f3f1-50a3-e2e8-5bab-79561af91589"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("927c612d-0cfa-c2f6-12fb-44fe02a4ac9f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("93fe2e2a-7ec9-8006-8edd-978cbd0414c8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("9731a096-c375-e019-b549-496c69cae916"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("97fb42b8-d8cd-bd3c-0ee1-af8baf3ba2cd"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("a3cbaeed-438d-1ca7-54c2-74b13279f21d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("aca05cc2-4000-c950-b34c-d09166a4b250"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ae93a113-e128-6fe7-8c44-41f24f2d628c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("afded91a-9bdf-0b72-0b43-e767b31aea75"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b1d0e904-c796-a42b-f8b6-57f7929e68e0"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b1eab2df-3455-187f-d893-fb753ca08916"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b4be059d-305b-1e63-29a1-37d5e4fb6e3d"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("b504c823-a878-6cb1-0a35-49083a3b3035"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("bb7a23c4-db5d-3886-a61f-baa735ae062f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("be1c7368-e306-a16e-fa72-a13903e8aeb8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("bf00f564-e46c-df96-8715-cad969b2662a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c058cdd2-e272-bb71-0c72-594cb8fec605"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c23183aa-1d32-98fd-7b8c-665d17ce4152"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c392441a-20cc-1376-5183-741c093dd5bf"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c87cd6e6-34b7-c356-ad5c-66bfb0196ccb"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("c985e404-d359-f937-de23-b83b38046e99"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("cab7118c-1315-2b8f-6dc9-5243397921ee"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("cc3eb7d2-73b4-0034-ec26-5cef0b25e28a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d05416c4-305e-9f4c-1132-2d91ea44d4de"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d0a48bea-604b-0b1d-5c12-9813899aa820"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d1110e89-3fb4-3d49-e411-f7e5e425fb64"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d289aa33-560d-e10c-df47-071000fa910a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d2fa2725-143a-099d-f75a-1d5893b417c4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d582a0ab-296a-d068-097a-e48220a5db30"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d5972ba1-45cb-9157-2b0b-4475faaefe4c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d805410c-50e1-8982-650e-3cae24d0a90c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d8db04aa-bf69-f99f-815c-5a7c002065c4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("d9aa3451-8c33-4353-f6da-4e6fc830fd72"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("daf18e00-063e-6f76-4a06-861fc308b613"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("db03f97d-9a10-7e3a-a0d6-6f1b05273a04"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("dccd54f0-5285-cdac-ab6f-3e93543afabc"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ddc38c60-a7be-d06a-92fb-02641e379251"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("dde6ab2d-9bec-428e-20a3-b81e5e4a95b9"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("dffbec05-c06f-a0a0-a5c6-9300d7619c1c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e0347fc4-8303-2b58-1618-030722c95e1a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e25a48e2-a2e9-7176-a250-e4883c01d5c4"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e344f202-96a4-53f7-5adf-673600e2266a"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e7b76155-1caf-f777-bf3f-c818f62c4a66"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("e805d285-3e6a-88de-968a-79cd98f1e379"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("eb16754c-70a5-d0b1-9b8a-5b6024284cf8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("eba33ccd-17e3-45cb-7a0e-ec0886b00a06"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ecb1d881-8986-5b87-4a7f-b786b694e14c"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ed8cd87f-7967-8de7-b7a0-823e32a41128"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f19d3d8e-9542-9e8f-f4ac-436ae8eaab64"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f210524c-6906-a19e-a169-51ce1a20b4d8"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f2fc1788-7e5e-2127-2a8c-8c6b537fba92"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f5f408a5-11e6-6c28-5355-28ccb6d48d27"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f7aa35c4-e41a-b6d3-12b3-c9c5f1ae3f34"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("f8d7e549-4a47-7830-7e9c-f578f9d1b26f"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fa9a4919-fbee-d084-01d8-5c0b6fd98f81"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fb75d911-2289-f7af-5872-4a9e6398ee11"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("fdb4ecf1-5fa6-02cf-f973-ba1a28a38892"));

            migrationBuilder.DeleteData(
                table: "merchants",
                keyColumn: "id",
                keyValue: new Guid("ffe6960b-800d-a7fd-365e-0a8bebac08d8"));
        }
    }
}
