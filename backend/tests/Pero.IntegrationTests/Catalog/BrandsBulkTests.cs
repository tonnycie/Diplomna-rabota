using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Масовите действия върху марки (/api/brands/bulk): изтриване с частичен
/// отказ и разбираеми причини, скриване/показване. Имената носят представката
/// „ММАС9“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BrandsBulkTests
{
    private readonly PeroApiFactory _fabrika;

    public BrandsBulkTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Iztrivaneto_e_chastichno_i_kazva_koy_red_zashto_e_propusnat()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "ММАС9 родител");
        await SazdayAsync(klient, token, "ММАС9 дете", roditel.Id);
        var sSeriya = await SazdayAsync(klient, token, "ММАС9 със серия");
        var sProdukt = await SazdayAsync(klient, token, "ММАС9 с продукт");
        var svobodna = await SazdayAsync(klient, token, "ММАС9 свободна");
        var lipsvashta = Guid.CreateVersion7();

        await SazdaySeriyaAsync(klient, token, sSeriya.Id, "ММАС9 серия");
        await ZakachiProduktAsync(sProdukt.Id, "mmas9-p1");

        var otchet = await MasovoAsync(klient, token, "iztriy",
            [roditel.Id, sSeriya.Id, sProdukt.Id, svobodna.Id, lipsvashta]);

        // Една изтрита, четири пропуснати — с причина на български за всяка.
        Assert.Equal(1, otchet.Succeeded);
        Assert.Equal(4, otchet.Skipped.Length);

        var zaradiDeca = Assert.Single(otchet.Skipped, red => red.Id == roditel.Id);

        Assert.Equal("ММАС9 родител", zaradiDeca.Name);
        Assert.Contains("подмарк", zaradiDeca.Reason, StringComparison.Ordinal);

        var zaradiSeriya = Assert.Single(otchet.Skipped, red => red.Id == sSeriya.Id);

        Assert.Contains("сери", zaradiSeriya.Reason, StringComparison.Ordinal);

        var zaradiProdukt = Assert.Single(otchet.Skipped, red => red.Id == sProdukt.Id);

        Assert.Contains("продукт", zaradiProdukt.Reason, StringComparison.Ordinal);

        var nyamaTakava = Assert.Single(otchet.Skipped, red => red.Id == lipsvashta);

        Assert.Contains("Няма такава марка", nyamaTakava.Reason, StringComparison.Ordinal);

        // Свободната наистина я няма, пропуснатите наистина ги има.
        Assert.Equal(HttpStatusCode.NotFound, await KodAsync(klient, token, svobodna.Id));
        Assert.Equal(HttpStatusCode.OK, await KodAsync(klient, token, roditel.Id));
        Assert.Equal(HttpStatusCode.OK, await KodAsync(klient, token, sProdukt.Id));
    }

    [Fact]
    public async Task Dete_i_roditel_izbrani_zaedno_se_triyat_i_dvete()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "ММАС9 цяло дърво");
        var dete = await SazdayAsync(klient, token, "ММАС9 цяло дърво дете", roditel.Id);

        // Редът в заявката е нарочно „родителят пръв“: изтриването трябва да
        // върви от подмарките нагоре, не по реда на списъка.
        var otchet = await MasovoAsync(klient, token, "iztriy", [roditel.Id, dete.Id]);

        Assert.Equal(2, otchet.Succeeded);
        Assert.Empty(otchet.Skipped);

        Assert.Equal(HttpStatusCode.NotFound, await KodAsync(klient, token, roditel.Id));
        Assert.Equal(HttpStatusCode.NotFound, await KodAsync(klient, token, dete.Id));
    }

    [Fact]
    public async Task Marka_s_produkt_v_koshcheto_ne_se_trie()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayAsync(klient, token, "ММАС9 с кошче");

        await ZakachiProduktAsync(marka.Id, "mmas9-koshche", ProductStatus.Trashed);

        // Същото правило като единичното изтриване: продукт в кошчето пак е
        // продукт — изтритата марка би го оставила без марка при връщане.
        var otchet = await MasovoAsync(klient, token, "iztriy", [marka.Id]);

        Assert.Equal(0, otchet.Succeeded);
        Assert.Contains("продукт", Assert.Single(otchet.Skipped).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Skrivane_i_pokazvane_rabotyat_varhu_spisak()
    {
        var (klient, token) = await AdminAsync();

        var parva = await SazdayAsync(klient, token, "ММАС9 флаг първа");
        var vtora = await SazdayAsync(klient, token, "ММАС9 флаг втора");
        var lipsvashta = Guid.CreateVersion7();

        var skriti = await MasovoAsync(klient, token, "skriy", [parva.Id, vtora.Id, lipsvashta]);

        Assert.Equal(2, skriti.Succeeded);
        Assert.Single(skriti.Skipped);
        Assert.False((await DetailAsync(klient, token, parva.Id)).IsActive);
        Assert.False((await DetailAsync(klient, token, vtora.Id)).IsActive);

        var pokazani = await MasovoAsync(klient, token, "pokazhi", [parva.Id, vtora.Id]);

        Assert.Equal(2, pokazani.Succeeded);
        Assert.True((await DetailAsync(klient, token, parva.Id)).IsActive);
        Assert.True((await DetailAsync(klient, token, vtora.Id)).IsActive);
    }

    [Fact]
    public async Task Nepoznato_deystvie_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayAsync(klient, token, "ММАС9 непознато действие");

        // Менюто е категорийно действие — марките нямат такъв флаг.
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/brands/bulk",
            new { action = "v-menyuto", ids = new[] { marka.Id } },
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
            "/api/brands/bulk",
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

    private static async Task<MarkaDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string ime,
        Guid? roditel = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/brands", new { parentId = roditel, name = ime }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task SazdaySeriyaAsync(
        HttpClient klient,
        string token,
        Guid marka,
        string ime)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/brands/{marka}/series", new { name = ime }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);
    }

    private static async Task<MarkiMasovoTyalo> MasovoAsync(
        HttpClient klient,
        string token,
        string deystvie,
        Guid[] idta)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/brands/bulk", new { action = deystvie, ids = idta }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<MarkiMasovoTyalo>()
            ?? throw new InvalidOperationException("Масовото действие не върна тяло.");
    }

    private static async Task<MarkaDetailTyalo> DetailAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Детайлът не върна тяло.");
    }

    private static async Task<HttpStatusCode> KodAsync(HttpClient klient, string token, Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.StatusCode;
    }

    /// <summary>
    /// Продукт с марката, направо в базата: писането на продукти има свои
    /// тестове, тук продуктът е само спирачка за изтриването.
    /// </summary>
    private Task ZakachiProduktAsync(
        Guid markaId,
        string slug,
        ProductStatus sastoyanie = ProductStatus.Published) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var id = Guid.CreateVersion7();

            var kategoriya = new Category
            {
                Id = id,
                Name = "Категория " + slug,
                Slug = slug + "-kategoriya",
                SortOrder = 90,
                IsActive = true,
                ShowInMenu = false,
            };

            kategoriya.Path = CategoryTree.BuildPath(null, id);
            kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);

            baza.Categories.Add(kategoriya);

            var produkt = new Product
            {
                Id = Guid.CreateVersion7(),
                Name = "Продукт " + slug,
                Slug = slug,
                Kind = ProductKind.Instrument,
                Status = sastoyanie,
                CategoryId = kategoriya.Id,
                BrandId = markaId,
                Description = "<p>Продукт за спирачка.</p>",
                ManufacturerName = "Производител ммас9",
                ManufacturerAddress = "гр. София, ул. Пета 5",
            };

            produkt.SetShortDescription("Кратко описание.");

            baza.Products.Add(produkt);

            baza.ProductCategories.Add(new ProductCategory
            {
                ProductId = produkt.Id,
                CategoryId = kategoriya.Id,
            });

            baza.ProductBrands.Add(new ProductBrand
            {
                ProductId = produkt.Id,
                BrandId = markaId,
            });

            await baza.SaveChangesAsync();
        });
}
