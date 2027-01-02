using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Масовите действия върху категории (/api/categories/bulk): изтриване с
/// частичен отказ и разбираеми причини, скриване/показване и менюто.
/// Имената носят представката „кмас9“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CategoriesBulkTests
{
    private readonly PeroApiFactory _fabrika;

    public CategoriesBulkTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Iztrivaneto_e_chastichno_i_kazva_koy_red_zashto_e_propusnat()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "Кмас9 родител");
        await SazdayAsync(klient, token, "Кмас9 дете", roditel.Id);
        var sProdukt = await SazdayAsync(klient, token, "Кмас9 с продукт");
        var svobodna = await SazdayAsync(klient, token, "Кмас9 свободна");
        var lipsvashta = Guid.CreateVersion7();

        await ZakachiProduktAsync(sProdukt.Id, "kmas9-p1");

        var otchet = await MasovoAsync(klient, token, "iztriy",
            [roditel.Id, sProdukt.Id, svobodna.Id, lipsvashta]);

        // Една изтрита, три пропуснати — с причина на български за всяка.
        Assert.Equal(1, otchet.Succeeded);
        Assert.Equal(3, otchet.Skipped.Length);

        var zaradiDeca = Assert.Single(otchet.Skipped, red => red.Id == roditel.Id);

        Assert.Equal("Кмас9 родител", zaradiDeca.Name);
        Assert.Contains("подкатегории", zaradiDeca.Reason, StringComparison.Ordinal);

        var zaradiProdukt = Assert.Single(otchet.Skipped, red => red.Id == sProdukt.Id);

        Assert.Contains("продукт", zaradiProdukt.Reason, StringComparison.Ordinal);

        var nyamaTakava = Assert.Single(otchet.Skipped, red => red.Id == lipsvashta);

        Assert.Contains("Няма такава категория", nyamaTakava.Reason, StringComparison.Ordinal);

        // Свободната наистина я няма, пропуснатите наистина ги има.
        Assert.Equal(HttpStatusCode.NotFound, await KodAsync(klient, token, svobodna.Id));
        Assert.Equal(HttpStatusCode.OK, await KodAsync(klient, token, roditel.Id));
        Assert.Equal(HttpStatusCode.OK, await KodAsync(klient, token, sProdukt.Id));
    }

    [Fact]
    public async Task Dete_i_roditel_izbrani_zaedno_se_triyat_i_dvete()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "Кмас9 цяло дърво");
        var dete = await SazdayAsync(klient, token, "Кмас9 цяло дърво дете", roditel.Id);

        // Редът в заявката е нарочно „родителят пръв“: изтриването трябва да
        // върви от листата нагоре, не по реда на списъка.
        var otchet = await MasovoAsync(klient, token, "iztriy", [roditel.Id, dete.Id]);

        Assert.Equal(2, otchet.Succeeded);
        Assert.Empty(otchet.Skipped);

        Assert.Equal(HttpStatusCode.NotFound, await KodAsync(klient, token, roditel.Id));
        Assert.Equal(HttpStatusCode.NotFound, await KodAsync(klient, token, dete.Id));
    }

    [Fact]
    public async Task Kategoriya_s_produkt_v_koshcheto_ne_se_trie()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync(klient, token, "Кмас9 с кошче");

        await ZakachiProduktAsync(kategoriya.Id, "kmas9-koshche", ProductStatus.Trashed);

        // Същото правило като единичното изтриване: продукт в кошчето пак е
        // продукт — изтритата категория би го оставила без място при връщане.
        var otchet = await MasovoAsync(klient, token, "iztriy", [kategoriya.Id]);

        Assert.Equal(0, otchet.Succeeded);
        Assert.Contains("продукт", Assert.Single(otchet.Skipped).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Skrivane_pokazvane_i_menyuto_rabotyat_varhu_spisak()
    {
        var (klient, token) = await AdminAsync();

        var parva = await SazdayAsync(klient, token, "Кмас9 флаг първа");
        var vtora = await SazdayAsync(klient, token, "Кмас9 флаг втора");
        var lipsvashta = Guid.CreateVersion7();

        var skriti = await MasovoAsync(klient, token, "skriy", [parva.Id, vtora.Id, lipsvashta]);

        Assert.Equal(2, skriti.Succeeded);
        Assert.Single(skriti.Skipped);
        Assert.False((await DetailAsync(klient, token, parva.Id)).IsActive);
        Assert.False((await DetailAsync(klient, token, vtora.Id)).IsActive);

        var pokazani = await MasovoAsync(klient, token, "pokazhi", [parva.Id, vtora.Id]);

        Assert.Equal(2, pokazani.Succeeded);
        Assert.True((await DetailAsync(klient, token, parva.Id)).IsActive);

        var otMenyuto = await MasovoAsync(klient, token, "ot-menyuto", [parva.Id]);

        Assert.Equal(1, otMenyuto.Succeeded);
        Assert.False((await DetailAsync(klient, token, parva.Id)).ShowInMenu);

        var vMenyuto = await MasovoAsync(klient, token, "v-menyuto", [parva.Id]);

        Assert.Equal(1, vMenyuto.Succeeded);
        Assert.True((await DetailAsync(klient, token, parva.Id)).ShowInMenu);
    }

    [Fact]
    public async Task Nepoznato_deystvie_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync(klient, token, "Кмас9 непознато действие");

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories/bulk",
            new { action = "preimenuvay", ids = new[] { kategoriya.Id } },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_ne_mozhe_masovi_deystviya()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories/bulk",
            new { action = "skriy", ids = new[] { Guid.CreateVersion7() } },
            sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<KategoriyaDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string ime,
        Guid? roditel = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/categories", new { parentId = roditel, name = ime }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task<KategoriiMasovoTyalo> MasovoAsync(
        HttpClient klient,
        string token,
        string deystvie,
        Guid[] idta)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/categories/bulk", new { action = deystvie, ids = idta }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KategoriiMasovoTyalo>()
            ?? throw new InvalidOperationException("Масовото действие не върна тяло.");
    }

    private static async Task<KategoriyaDetailTyalo> DetailAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Детайлът не върна тяло.");
    }

    private static async Task<HttpStatusCode> KodAsync(HttpClient klient, string token, Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.StatusCode;
    }

    /// <summary>
    /// Продукт в категорията, направо в базата: писането на продукти има
    /// свои тестове, тук продуктът е само спирачка за изтриването.
    /// </summary>
    private Task ZakachiProduktAsync(
        Guid kategoriyaId,
        string slug,
        ProductStatus sastoyanie = ProductStatus.Published) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var marka = new Brand
            {
                Id = Guid.CreateVersion7(),
                Name = "Марка " + slug,
                Slug = slug + "-marka",
                IsActive = true,
            };

            baza.Brands.Add(marka);

            var produkt = new Product
            {
                Id = Guid.CreateVersion7(),
                Name = "Продукт " + slug,
                Slug = slug,
                Kind = ProductKind.Instrument,
                Status = sastoyanie,
                CategoryId = kategoriyaId,
                BrandId = marka.Id,
                Description = "<p>Продукт за спирачка.</p>",
                ManufacturerName = "Производител кмас9",
                ManufacturerAddress = "гр. София, ул. Трета 3",
            };

            produkt.SetShortDescription("Кратко описание.");

            baza.Products.Add(produkt);

            baza.ProductCategories.Add(new ProductCategory
            {
                ProductId = produkt.Id,
                CategoryId = kategoriyaId,
            });

            baza.ProductBrands.Add(new ProductBrand
            {
                ProductId = produkt.Id,
                BrandId = marka.Id,
            });

            await baza.SaveChangesAsync();
        });
}
