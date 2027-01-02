using Microsoft.EntityFrameworkCore;
using Pero.Domain.Orders;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Контролните поръчки на „Анализи → Приходи“ (3.1).
///
/// „Приходи“ няма филтър по продукт, а базата на тестовете е обща и пълна с
/// поръчки от други тестове. Затова сцената е в 2021 г. (сравнението — в
/// 2020), година, която никой друг тест не ползва (проверено с търсене).
/// Чужди поръчки не се трият.
/// </summary>
/// <param name="Totali">`Order.Total` на всяка контролна поръчка, по името ѝ.</param>
public sealed record PrihodiScena(
    Guid A,
    Guid B,
    Guid V,
    IReadOnlyDictionary<string, decimal> Totali)
{
    public const string Prefiks = "pr21";
}

public static class PrihodiScenata
{
    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static PrihodiScena? _scena;

    public static async Task<PrihodiScena> VzemiAsync(PeroApiFactory fabrika)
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

    private static async Task<PrihodiScena> PostroiAsync(PeroApiFactory fabrika)
    {
        var admin = await fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await admin.OsnovaAsync(PrihodiScena.Prefiks);

        async Task<Guid> ProduktAsync(string ime, string slug, string sku, decimal cena) =>
            (await admin.SazdayAsync<ProduktDetailTyalo>(
                "/api/products",
                ProduktPomoshtnitsi.TyaloNaProdukt(osnova, ime, slug, sku, cena, 5, kratko: "Тетрадка."))).Id;

        var a = await ProduktAsync("Приходна писалка А", "pr21-a", "PR21-A", 100.00m);
        var b = await ProduktAsync("Приходна писалка Б", "pr21-b", "PR21-B", 10.00m);
        var v = await ProduktAsync("Приходна писалка В", "pr21-v", "PR21-V", 49.99m);

        var produkti = new Dictionary<Guid, (string Ime, string Sku, decimal Cena, Guid Variant)>
        {
            [a] = ("Приходна писалка А", "PR21-A", 100.00m, await fabrika.VariantNaAsync(a)),
            [b] = ("Приходна писалка Б", "PR21-B", 10.00m, await fabrika.VariantNaAsync(b)),
            [v] = ("Приходна писалка В", "PR21-V", 49.99m, await fabrika.VariantNaAsync(v)),
        };

        var pusk = Guid.NewGuid().ToString("N")[..8];
        var totali = new Dictionary<string, decimal>();

        static DateTimeOffset Utc(int g, int m, int d, int h, int min = 0) => new(g, m, d, h, min, 0, TimeSpan.Zero);

        async Task Dobavi(
            string ime,
            DateTimeOffset moment,
            string sastoyanie,
            decimal otstapka,
            decimal dostavka,
            decimal dds,
            (Guid Produkt, int Broy, decimal? Cena)[] redove,
            bool vKoshcheto = false,
            DateTimeOffset? varnataNa = null)
        {
            var id = Guid.CreateVersion7();
            var elementi = redove.Select(red =>
            {
                var (imeNaProdukta, sku, cena, variant) = produkti[red.Produkt];
                var edinichna = red.Cena ?? cena;

                return new OrderItem
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = red.Produkt,
                    ProductVariantId = variant,
                    ProductName = imeNaProdukta,
                    Sku = sku,
                    Quantity = red.Broy,
                    UnitPrice = edinichna,
                    LineTotal = edinichna * red.Broy,
                    VatRate = dds,
                };
            }).ToList();

            // Сумите на поръчката са верни помежду си (сцената на „Продукти“
            // не слага доставка; тук я има).
            var mezhdinna = elementi.Sum(red => red.LineTotal);
            var obshto = mezhdinna - otstapka + dostavka;

            totali[ime] = obshto;

            await fabrika.VBazataAsync(async baza =>
            {
                baza.Orders.Add(new Order
                {
                    Id = id,
                    Number = $"PR21-{pusk}-{ime}",
                    AccessToken = Guid.NewGuid().ToString("N"),
                    Status = sastoyanie,
                    Email = "prihodi@pero.test",
                    CustomerName = "Приходи Тестов",
                    Phone = "0888000000",
                    Subtotal = mezhdinna,
                    Discount = otstapka,
                    ShippingCost = dostavka,
                    Total = obshto,
                    VatRate = dds,
                    Items = elementi,
                });

                await baza.SaveChangesAsync();

                // Записът слага `CreatedAt = сега`, затова моментът се задава след него.
                return await baza.Orders
                    .Where(red => red.Id == id)
                    .ExecuteUpdateAsync(red => red
                        .SetProperty(pole => pole.CreatedAt, moment)
                        .SetProperty(pole => pole.TrashedAt, vKoshcheto ? moment : null)
                        .SetProperty(pole => pole.ReturnedAt, varnataNa));
            });
        }

        await Dobavi("K1", Utc(2021, 12, 1, 21, 30), OrderStatus.Nova, 0m, 4.90m, 0.20m, [(a, 1, null)]);
        await Dobavi("K2", Utc(2021, 12, 1, 22, 30), OrderStatus.Prieta, 0m, 0m, 0.20m, [(a, 2, null)]);
        await Dobavi("K3", Utc(2021, 12, 10, 10), OrderStatus.Dostavena, 20.00m, 4.90m, 0.20m, [(a, 1, null), (b, 3, null), (v, 1, null)]);
        await Dobavi("K4", Utc(2021, 12, 10, 12), OrderStatus.Otkazana, 0m, 4.90m, 0.20m, [(a, 5, null)]);
        await Dobavi("K5", Utc(2021, 12, 11, 12), OrderStatus.Vrasteno, 5.00m, 4.90m, 0.20m, [(b, 5, null)], varnataNa: Utc(2022, 1, 8, 10));
        await Dobavi("K6", Utc(2021, 12, 12, 12), OrderStatus.Nova, 0m, 4.90m, 0.20m, [(v, 5, null)], vKoshcheto: true);
        await Dobavi("K7", Utc(2021, 12, 15, 9), OrderStatus.Izpratena, 0m, 2.50m, 0.09m, [(v, 2, null)]);
        await Dobavi("K8", Utc(2021, 12, 30, 21, 59), OrderStatus.Nova, 0m, 4.90m, 0.20m, [(b, 1, null)]);
        await Dobavi("K9", Utc(2021, 12, 30, 22, 0), OrderStatus.Nova, 0m, 4.90m, 0.20m, [(b, 7, null)]);
        await Dobavi("L1", Utc(2020, 12, 2, 10), OrderStatus.Dostavena, 0m, 4.90m, 0.20m, [(a, 1, 90.00m)]);
        await Dobavi("L2", Utc(2020, 12, 30, 21, 59), OrderStatus.Dostavena, 0m, 0m, 0.20m, [(b, 4, null)]);
        await Dobavi("L3", Utc(2020, 12, 30, 22, 0), OrderStatus.Dostavena, 0m, 0m, 0.20m, [(b, 9, null)]);
        await Dobavi("M1", Utc(2021, 11, 30, 21, 59), OrderStatus.Dostavena, 0m, 0m, 0.20m, [(v, 1, null)]);
        await Dobavi("M2", Utc(2021, 11, 30, 22, 0), OrderStatus.Dostavena, 0m, 0m, 0.20m, [(v, 3, null)]);
        await Dobavi("M3", Utc(2021, 11, 5, 10), OrderStatus.Vrasteno, 0m, 4.90m, 0.20m, [(a, 2, null)]);

        return new PrihodiScena(a, b, v, totali);
    }
}
