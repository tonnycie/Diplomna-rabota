using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Carts;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Jobs;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Почистването на изтеклите колички (Етап 10, Р100).
///
/// Предметът е РАЗЛИКАТА: гост-количката изтича, профилната — не. Задача,
/// която изтрие количката на влязъл клиент, не губи следа от посещение, а
/// негова вещ, и той няма как да разбере защо.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CartCleanUpTests
{
    private readonly PeroApiFactory _fabrika;

    public CartCleanUpTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Izteklata_gost_kolichka_se_trie_s_redovete_si()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var id = await SazdayKolichkaAsync(
            userId: null,
            dni: CartLimits.DniZhivotNaGost + 1,
            variant);

        await PochistiAsync();

        Assert.False(await SashtestvuvaAsync(id));
        Assert.Equal(0, await BroyRedoveAsync(id));
    }

    [Fact]
    public async Task Gost_kolichka_v_sroka_ostava()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var id = await SazdayKolichkaAsync(
            userId: null,
            dni: CartLimits.DniZhivotNaGost - 1,
            variant);

        await PochistiAsync();

        Assert.True(await SashtestvuvaAsync(id));

        await IztriyAsync(id);
    }

    /// <summary>
    /// Най-важната проверка на файла: количката на ВЛЯЗЪЛ клиент не изтича,
    /// колкото и отдавна да е пипана.
    /// </summary>
    [Fact]
    public async Task Kolichkata_na_vlyazal_klient_ne_izticha()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var userId = await IdPoImeylAsync(imeyl);

        var id = await SazdayKolichkaAsync(
            userId,
            dni: CartLimits.DniZhivotNaGost * 5,
            variant);

        await PochistiAsync();

        Assert.True(await SashtestvuvaAsync(id));

        await IztriyAsync(id);
    }

    // --- Помощници ---------------------------------------------------------

    private Task PochistiAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<CleanUpExpiredCartsJob>().RunAsync());

    private Task<Guid> SazdayKolichkaAsync(Guid? userId, int dni, Guid variant) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var kolichka = new Cart
            {
                UserId = userId,
                LastActivityAt = DateTimeOffset.UtcNow.AddDays(-dni),
            };

            kolichka.Items.Add(new CartItem
            {
                ProductVariantId = variant,
                Quantity = 1,
                PriceAtAdd = 100m,
            });

            baza.Carts.Add(kolichka);
            await baza.SaveChangesAsync();

            return kolichka.Id;
        });

    private Task<bool> SashtestvuvaAsync(Guid id) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Carts
                .AsNoTracking()
                .AnyAsync(kolichka => kolichka.Id == id));

    private Task<int> BroyRedoveAsync(Guid id) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .CartItems
                .AsNoTracking()
                .CountAsync(red => red.CartId == id));

    private Task IztriyAsync(Guid id) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            await dostavchik.GetRequiredService<PeroDbContext>()
                .Carts
                .Where(kolichka => kolichka.Id == id)
                .ExecuteDeleteAsync();
        });

    private Task<Guid> IdPoImeylAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .Where(red => red.Email == imeyl)
                .Select(red => red.Id)
                .FirstAsync());

    private Task<Guid> VariantAsync(string sku) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .ProductVariants
                .Where(variant => variant.Sku == sku)
                .Select(variant => variant.Id)
                .FirstAsync());
}
