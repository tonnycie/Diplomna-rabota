using Microsoft.EntityFrameworkCore;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Доставната цена, платеното на куриера и себестойността на реда не влизат в
/// дневника (задача „… „Печалба““, Етап 3, Р330): дневникът се чете и от хора без
/// политика `Orders`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SkritiKoloniPechalbaTests
{
    private readonly PeroApiFactory _fabrika;

    public SkritiKoloniPechalbaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Dostavnata_cena_i_kuriert_ne_sa_v_dnevnika()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await admin.OsnovaAsync("sk39");
        var produkt = await admin.ProduktAsync(osnova, "Скрита цена sk39", "sk39-skrita");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);
        var metod = Guid.CreateVersion7();

        try
        {
            // Цената заедно с видима промяна: редът в дневника го има, цената — не.
            await _fabrika.VBazataAsync(async baza =>
            {
                var zapis = await baza.ProductVariants.SingleAsync(red => red.Id == variant);
                zapis.CostPrice = 7413.2917m;
                zapis.SortOrder += 7;

                // Изключен, за да не влезе в чужда поръчка на общата база.
                baza.ShippingMethods.Add(new ShippingMethod
                {
                    Id = metod,
                    Code = "sk39-kurier",
                    Name = "Скрит куриер sk39",
                    Price = 1.23m,
                    CourierCost = 9.87m,
                    LeadTimeDaysMin = 1,
                    LeadTimeDaysMax = 1,
                    IsActive = false,
                });

                return await baza.SaveChangesAsync();
            });

            // Само цената: няма какво видимо да се каже — записът се пропуска цял.
            await _fabrika.VBazataAsync(async baza =>
            {
                var zapis = await baza.ProductVariants.SingleAsync(red => red.Id == variant);
                zapis.CostPrice = 8524.3028m;

                return await baza.SaveChangesAsync();
            });

            var redove = await _fabrika.VBazataAsync(baza => baza.AuditLogs
                .AsNoTracking()
                .Where(red => red.EntityId == variant.ToString() || red.EntityId == metod.ToString())
                .Select(red => new { red.Action, red.Changes })
                .ToListAsync());

            Assert.Contains(redove, red => red.Action == "product_variant.updated");
            Assert.Contains(redove, red => red.Action == "shipping_method.created");

            // Една промяна на варианта в дневника — втората (само цената) не оставя ред.
            Assert.Single(redove, red => red.Action == "product_variant.updated");

            foreach (var red in redove)
            {
                var promeni = red.Changes ?? string.Empty;

                Assert.DoesNotContain("CostPrice", promeni, StringComparison.Ordinal);
                Assert.DoesNotContain("CourierCost", promeni, StringComparison.Ordinal);
                Assert.DoesNotContain("UnitCost", promeni, StringComparison.Ordinal);
                Assert.DoesNotContain("7413", promeni, StringComparison.Ordinal);
                Assert.DoesNotContain("8524", promeni, StringComparison.Ordinal);
                Assert.DoesNotContain("9.87", promeni, StringComparison.Ordinal);
            }
        }
        finally
        {
            await _fabrika.VBazataAsync(baza =>
                baza.ShippingMethods.Where(red => red.Id == metod).ExecuteDeleteAsync());
        }
    }
}
