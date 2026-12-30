using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Shipping;
using Pero.Infrastructure.Persistence;
using Pero.Infrastructure.Persistence.Seed;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Изтрит метод остава изтрит (решение 10): сеедът засява методите само в
/// ПРАЗНА таблица, плащанията — само в празна.
///
/// Всеки тест е в транзакция, която се връща накрая: сеедът пише в същия
/// контекст и записът му влиза в нея. Така изтритият вграден ред не оставя
/// следа — и поръчките, чийто `SetNull` би изтрил връзката, остават каквито са.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ShippingSeederTests
{
    private readonly PeroApiFactory _fabrika;

    public ShippingSeederTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Iztrit_vgraden_metod_ne_se_vrashta()
    {
        await VTranzakciyaAsync(async baza =>
        {
            await baza.ShippingMethods
                .Where(red => red.Code == ShippingCodes.DoAvtomat)
                .ExecuteDeleteAsync();

            await ShippingSeeder.SeedAsync(baza, includeDemoOffices: false);

            Assert.False(await baza.ShippingMethods.AnyAsync(red => red.Code == ShippingCodes.DoAvtomat));
        });
    }

    /// <summary>
    /// Стар ред с преименуван `locker` (отпреди заключването на кода): сеедът
    /// не добавя втори `locker`, защото таблицата не е празна.
    /// </summary>
    [Fact]
    public async Task Preimenuvan_vgraden_metod_ne_razhda_vtori()
    {
        await VTranzakciyaAsync(async baza =>
        {
            var predi = await baza.ShippingMethods.CountAsync();

            await baza.ShippingMethods
                .Where(red => red.Code == ShippingCodes.DoAvtomat)
                .ExecuteUpdateAsync(red => red.SetProperty(metod => metod.Code, "avtomat-staro-ime"));

            await ShippingSeeder.SeedAsync(baza, includeDemoOffices: false);

            Assert.Equal(predi, await baza.ShippingMethods.CountAsync());
            Assert.False(await baza.ShippingMethods.AnyAsync(red => red.Code == ShippingCodes.DoAvtomat));
        });
    }

    [Fact]
    public async Task Iztrit_vgraden_nachin_na_plashtane_ne_se_vrashta()
    {
        await VTranzakciyaAsync(async baza =>
        {
            await baza.PaymentMethods
                .Where(red => red.Code == PaymentCodes.Karta)
                .ExecuteDeleteAsync();

            await ShippingSeeder.SeedAsync(baza, includeDemoOffices: false);

            Assert.False(await baza.PaymentMethods.AnyAsync(red => red.Code == PaymentCodes.Karta));
        });
    }

    /// <summary>Празна таблица се засява: нова база тръгва с трите метода и трите плащания.</summary>
    [Fact]
    public async Task Prazna_tablica_se_zasyava()
    {
        await VTranzakciyaAsync(async baza =>
        {
            await baza.ShippingMethods.ExecuteDeleteAsync();
            await baza.PaymentMethods.ExecuteDeleteAsync();

            await ShippingSeeder.SeedAsync(baza, includeDemoOffices: false);

            var metodi = await baza.ShippingMethods.Select(red => red.Code).ToListAsync();
            var plashtaniya = await baza.PaymentMethods.Select(red => red.Code).ToListAsync();

            Assert.Equal(
                new[] { ShippingCodes.DoAdres, ShippingCodes.DoAvtomat, ShippingCodes.DoOfis },
                metodi.Order());
            Assert.Equal(
                new[] { PaymentCodes.BankovPrevod, PaymentCodes.Karta, PaymentCodes.NalozhenPlatezh },
                plashtaniya.Order());
        });
    }

    private Task VTranzakciyaAsync(Func<PeroDbContext, Task> rabota) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            await using var tranzakciya = await baza.Database.BeginTransactionAsync();

            try
            {
                await rabota(baza);
            }
            finally
            {
                await tranzakciya.RollbackAsync();
            }
        });
}
