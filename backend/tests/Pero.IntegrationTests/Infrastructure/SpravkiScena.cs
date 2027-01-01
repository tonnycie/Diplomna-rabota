using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.Domain.Orders;
using Pero.Domain.Stock;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Контролната сцена на „Анализи → Поръчки, Вариации, Категории, Кодове“
/// (задача „Анализи → четири справки“, 3.1).
///
/// Сегашните контролни поръчки са от един клиент, в една категория и без
/// кодове. Тази е в 2024 г. (сравнението — в 2023): търсене на 01.01.2027 и
/// пак при изпълнението показа, че другите интеграционни тестове не ползват
/// 2023 и 2024. Новите справки са без филтър по продукт, затова годината
/// трябва да е само тяхна. Чужди поръчки не се трият.
/// </summary>
/// <param name="Porachki">Ид-тата на поръчките по името им: „N1“, „L1“… „S11“ (Н1, Л1… С11 в заданието).</param>
public sealed record SpravkiScena(
    Guid A,
    Guid B,
    Guid V,
    Guid G,
    Guid D,
    Guid Iztrit,
    Guid Pisane,
    Guid Pisalki,
    Guid Roleri,
    Guid Podaratsi,
    Guid Spr10,
    Guid Spr5,
    IReadOnlyDictionary<string, Guid> Porachki,
    IReadOnlyDictionary<string, string> Nomera)
{
    public const string Dekemvri = "preset=custom&from=2024-12-01&to=2024-12-30";

    public const string Imeyl = "@spravki.test";
}

public static class SpravkiScenata
{
    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static SpravkiScena? _scena;

    public static async Task<SpravkiScena> VzemiAsync(PeroApiFactory fabrika)
    {
        if (_scena is not null)
        {
            return _scena;
        }

        await Vrata.WaitAsync();

        try
        {
            return _scena ??= await PostroiAsync(fabrika);
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static async Task<SpravkiScena> PostroiAsync(PeroApiFactory fabrika)
    {
        var admin = await fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        // --- Категориите и марката ---------------------------------------------

        var pisane = await admin.SazdayAsync<KategoriyaDetailTyalo>(
            "/api/categories", new { name = "Сцена писане", slug = "sp24-pisane" });
        var pisalki = await admin.SazdayAsync<KategoriyaDetailTyalo>(
            "/api/categories", new { name = "Сцена писалки", slug = "sp24-pisalki", parentId = pisane.Id });
        var roleri = await admin.SazdayAsync<KategoriyaDetailTyalo>(
            "/api/categories", new { name = "Сцена ролери", slug = "sp24-roleri", parentId = pisane.Id });
        var podaratsi = await admin.SazdayAsync<KategoriyaDetailTyalo>(
            "/api/categories", new { name = "Сцена подаръци", slug = "sp24-podaratsi" });
        var marka = await admin.SazdayAsync<MarkaDetailTyalo>(
            "/api/brands", new { name = "Марка sp24", slug = "sp24-marka" });

        // --- Продуктите ---------------------------------------------------------------

        async Task<Guid> ProduktAsync(string ime, string slug, string sku, decimal cena, Guid kategoriya, int nalichnost) =>
            (await admin.SazdayAsync<ProduktDetailTyalo>(
                "/api/products",
                ProduktPomoshtnitsi.TyaloNaProdukt(
                    new ProduktOsnova(kategoriya, marka.Id), ime, slug, sku, cena, nalichnost, kratko: "Тетрадка."))).Id;

        var a = await ProduktAsync("Справочна писалка А", "sp24-a", "SP-A", 100.00m, pisalki.Id, 3);
        var b = await ProduktAsync("Справочна писалка Б", "sp24-b", "SP-B", 10.00m, pisalki.Id, 5);
        var v = await ProduktAsync("Справочна писалка В", "sp24-v", "SP-V", 49.99m, roleri.Id, 0);
        var g = await ProduktAsync("Справочна писалка Г", "sp24-g", "SP-G", 20.00m, podaratsi.Id, 0);
        var d = await ProduktAsync("Справочна писалка Д", "sp24-d", "SP-D", 20.00m, podaratsi.Id, 1);

        await admin.PremestiVKoshchetoAsync(d);

        var produkti = new Dictionary<Guid, (string Ime, string Sku, decimal Cena, Guid Variant)>
        {
            [a] = ("Справочна писалка А", "SP-A", 100.00m, await fabrika.VariantNaAsync(a)),
            [b] = ("Справочна писалка Б", "SP-B", 10.00m, await fabrika.VariantNaAsync(b)),
            [v] = ("Справочна писалка В", "SP-V", 49.99m, await fabrika.VariantNaAsync(v)),
        };

        await fabrika.VBazataAsync(async baza =>
        {
            // А е и в подаръците, Б — и в „Сцена писане“ (родителя на основната си).
            baza.ProductCategories.Add(new ProductCategory { ProductId = a, CategoryId = podaratsi.Id });
            baza.ProductCategories.Add(new ProductCategory { ProductId = b, CategoryId = pisane.Id });

            // А: 3 при праг 5 — на привършване; В: не се следи, в наличност.
            await baza.ProductVariants
                .Where(variant => variant.ProductId == a)
                .ExecuteUpdateAsync(variant => variant.SetProperty(pole => pole.LowStockThreshold, 5));
            await baza.ProductVariants
                .Where(variant => variant.ProductId == v)
                .ExecuteUpdateAsync(variant => variant
                    .SetProperty(pole => pole.TrackStock, false)
                    .SetProperty(pole => pole.StockStatus, StockStatus.InStock));

            var grupa = new VariantGroup { Id = Guid.CreateVersion7() };

            baza.VariantGroups.Add(grupa);
            baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = a, SortOrder = 0 });
            baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = v, SortOrder = 1 });
            baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = g, SortOrder = 2 });
            baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = d, SortOrder = 3 });

            return await baza.SaveChangesAsync();
        });

        // --- Купоните: преди поръчките, датите — полунощ по българско време --------

        async Task<Guid> KuponAsync(string kod, string vid, decimal stoynost, DateTimeOffset? ot, DateTimeOffset? doKoga)
        {
            using var otgovor = await admin.PostAsJsonAsync("/api/coupons", new
            {
                code = kod,
                name = (string?)null,
                kind = vid,
                value = stoynost,
                minimumSubtotal = 0m,
                validFrom = ot,
                validTo = doKoga,
                maxRedemptions = 0,
                maxPerCustomer = 0,
                scope = CouponScope.Vsichko,
                scopeId = (Guid?)null,
                isActive = true,
            });

            Assert.Equal(System.Net.HttpStatusCode.Created, otgovor.StatusCode);

            return (await otgovor.Content.ReadFromJsonAsync<KuponTyalo>())!.Id;
        }

        var sofiya = TimeSpan.FromHours(2);
        var spr10 = await KuponAsync("SPR10", CouponKind.Procent, 0.10m,
            new DateTimeOffset(2024, 12, 1, 0, 0, 0, sofiya), new DateTimeOffset(2024, 12, 31, 0, 0, 0, sofiya));
        var spr5 = await KuponAsync("SPR5", CouponKind.Suma, 5.00m, null, null);

        // --- Поръчките ---------------------------------------------------------------

        var iztrit = Guid.CreateVersion7();
        var pusk = Guid.NewGuid().ToString("N")[..8];
        var porachki = new Dictionary<string, Guid>();
        var nomera = new Dictionary<string, string>();

        static DateTimeOffset Utc(int g, int m, int d, int h, int min = 0) => new(g, m, d, h, min, 0, TimeSpan.Zero);

        async Task Dobavi(
            string ime,
            DateTimeOffset moment,
            string sastoyanie,
            string imeyl,
            Guid? kupon,
            string? kod,
            decimal otstapka,
            decimal dostavka,
            decimal dds,
            (Guid Produkt, int Broy)[] redove,
            bool vKoshcheto = false)
        {
            var id = Guid.CreateVersion7();
            var elementi = redove.Select(red =>
            {
                if (red.Produkt == iztrit)
                {
                    // Продуктът вече го няма в каталога (`DobaviIztritAsync` в „Продукти“).
                    return new OrderItem
                    {
                        Id = Guid.CreateVersion7(),
                        ProductId = iztrit,
                        ProductName = "Изтрита справочна писалка (И)",
                        Sku = "SP-DEL",
                        Quantity = red.Broy,
                        UnitPrice = 12.00m,
                        LineTotal = 12.00m * red.Broy,
                        VatRate = dds,
                    };
                }

                var (imeNaProdukta, sku, cena, variant) = produkti[red.Produkt];

                return new OrderItem
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = red.Produkt,
                    ProductVariantId = variant,
                    ProductName = imeNaProdukta,
                    Sku = sku,
                    Quantity = red.Broy,
                    UnitPrice = cena,
                    LineTotal = cena * red.Broy,
                    VatRate = dds,
                };
            }).ToList();

            var mezhdinna = elementi.Sum(red => red.LineTotal);
            var nomer = $"SP24-{pusk}-{ime}";

            porachki[ime] = id;
            nomera[ime] = nomer;

            await fabrika.VBazataAsync(async baza =>
            {
                baza.Orders.Add(new Order
                {
                    Id = id,
                    Number = nomer,
                    AccessToken = Guid.NewGuid().ToString("N"),
                    Status = sastoyanie,
                    Email = imeyl + SpravkiScena.Imeyl,
                    CustomerName = "Справки Тестов",
                    Phone = "0888123456",
                    Subtotal = mezhdinna,
                    Discount = otstapka,
                    ShippingCost = dostavka,
                    Total = mezhdinna - otstapka + dostavka,
                    VatRate = dds,
                    CouponId = kupon,
                    CouponCode = kod,
                    Items = elementi,
                });

                await baza.SaveChangesAsync();

                // Записът слага `CreatedAt = сега`, затова моментът се задава след него.
                return await baza.Orders
                    .Where(red => red.Id == id)
                    .ExecuteUpdateAsync(red => red
                        .SetProperty(pole => pole.CreatedAt, moment)
                        .SetProperty(pole => pole.TrashedAt, vKoshcheto ? moment : null));
            });
        }

        await Dobavi("N1", Utc(2023, 6, 10, 10), OrderStatus.Dostavena, "ivan", null, null, 0m, 0m, 0.20m, [(b, 1)]);
        await Dobavi("L1", Utc(2023, 12, 5, 10), OrderStatus.Dostavena, "petar", null, null, 0m, 0m, 0.20m, [(a, 1)]);
        await Dobavi("L2", Utc(2023, 12, 30, 21, 59), OrderStatus.Dostavena, "petar", spr5, "SPR5", 5.00m, 0m, 0.20m, [(v, 2)]);
        await Dobavi("L3", Utc(2023, 12, 30, 22, 0), OrderStatus.Dostavena, "petar", null, null, 0m, 0m, 0.20m, [(b, 1)]);
        await Dobavi("M1", Utc(2024, 11, 10, 10), OrderStatus.Dostavena, "petar", null, null, 0m, 0m, 0.20m, [(b, 3)]);
        await Dobavi("S1", Utc(2024, 12, 2, 9), OrderStatus.Nova, "maria", null, null, 0m, 4.90m, 0.20m, [(a, 1)]);
        await Dobavi("S2", Utc(2024, 12, 5, 10), OrderStatus.Dostavena, "Maria", spr10, "SPR10", 13.00m, 0m, 0.20m, [(a, 1), (b, 3)]);
        await Dobavi("S3", Utc(2024, 12, 5, 12), OrderStatus.Dostavena, "ivan", null, null, 0m, 0m, 0.20m, [(v, 2)]);
        await Dobavi("S4", Utc(2024, 12, 8, 10), OrderStatus.Prieta, "petar", spr10, "SPRPREDI", 6.00m, 4.90m, 0.20m, [(b, 1), (v, 1)]);
        await Dobavi("S5", Utc(2024, 12, 10, 10), OrderStatus.Vrasteno, "georgi", spr10, "SPR10", 5.00m, 4.90m, 0.20m, [(b, 5)]);
        await Dobavi("S6", Utc(2024, 12, 12, 10), OrderStatus.Izpratena, "georgi", null, null, 0m, 0m, 0.09m, [(a, 1)]);
        await Dobavi("S7", Utc(2024, 12, 15, 10), OrderStatus.Otkazana, "ana", null, null, 0m, 0m, 0.20m, [(a, 2)]);
        await Dobavi("S8", Utc(2024, 12, 15, 12), OrderStatus.Nova, "ana", null, "SPRSTAR", 5.00m, 4.90m, 0.20m, [(v, 1), (iztrit, 1)]);
        await Dobavi("S9", Utc(2024, 12, 18, 10), OrderStatus.Nova, "ana", null, null, 0m, 4.90m, 0.20m, [(b, 4)], vKoshcheto: true);
        await Dobavi("S10", Utc(2024, 12, 30, 21, 59), OrderStatus.Nova, "ana", null, null, 0m, 4.90m, 0.20m, [(b, 3)]);
        await Dobavi("S11", Utc(2024, 12, 30, 22, 0), OrderStatus.Nova, "maria", null, null, 0m, 4.90m, 0.20m, [(b, 1)]);

        return new SpravkiScena(
            a, b, v, g, d, iztrit, pisane.Id, pisalki.Id, roleri.Id, podaratsi.Id, spr10, spr5, porachki, nomera);
    }

    private sealed record KuponTyalo(Guid Id, string Code);
}
