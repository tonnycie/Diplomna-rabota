using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Табличният изглед на категориите (/api/categories/table): йерархичен ред с
/// отстъпи, брой продукти ВКЛЮЧИТЕЛНО подкатегориите, търсене, подредба и
/// страниране. Сцената е своя, с представка „ктаб9“, строи се веднъж.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CategoryTableTests
{
    private readonly PeroApiFactory _fabrika;

    public CategoryTableTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Yerarhichniyat_red_nosi_otstapi_i_broy_s_podkategoriite()
    {
        var scena = await KtabScenata.Vzemi(_fabrika);
        var (klient, token) = await AdminAsync();

        var stranica = await TablicaAsync(klient, token, "?pageSize=200");

        var redove = stranica.Items.Where(red => red.Slug.StartsWith("ktab9-")).ToList();

        // Йерархичният ред: коренът, после средата, после листото.
        var koren = Namer(redove, "ktab9-koren");
        var sreda = Namer(redove, "ktab9-sreda");
        var listo = Namer(redove, "ktab9-listo");

        Assert.True(redove.IndexOf(koren) < redove.IndexOf(sreda));
        Assert.True(redove.IndexOf(sreda) < redove.IndexOf(listo));

        Assert.Equal(0, koren.Depth);
        Assert.Equal(1, sreda.Depth);
        Assert.Equal(2, listo.Depth);

        // Броят включва поддървото, смята УНИКАЛНИ продукти (основна
        // категория ∪ връзки, без дублиране) и не брои кошчето. Черновата СЕ
        // брои: колоната казва какво е закачено, не какво се вижда.
        Assert.Equal(4, koren.ProductCount);
        Assert.Equal(4, sreda.ProductCount);
        Assert.Equal(2, listo.ProductCount);
        Assert.Equal(1, Namer(redove, "ktab9-chuzhda").ProductCount);
        Assert.Equal(0, Namer(redove, "ktab9-samotna").ProductCount);

        // Скритата категория е в таблицата — това е изгледът на панела.
        var klon = Namer(redove, "ktab9-klon");

        Assert.False(klon.IsActive);
        Assert.False(klon.ShowInMenu);

        // Описанието идва отрязано, не цялото.
        Assert.NotNull(koren.ShortDescription);
        Assert.True(koren.ShortDescription!.Length <= 161);
        Assert.EndsWith("…", koren.ShortDescription, StringComparison.Ordinal);

        Assert.Equal(scena.SnimkaId, koren.ImageMediaAssetId);
    }

    [Fact]
    public async Task Tarseneto_e_plosko_i_ne_gleda_registara()
    {
        await KtabScenata.Vzemi(_fabrika);
        var (klient, token) = await AdminAsync();

        // Листото съвпада, родителите му — не: резултатът е плосък списък.
        var poIme = await TablicaAsync(klient, token, "?search=" + Uri.EscapeDataString("КТАБ9 ЛИСТО"));

        var red = Assert.Single(poIme.Items);

        Assert.Equal("ktab9-listo", red.Slug);

        // Търси се и в адреса.
        var poSlug = await TablicaAsync(klient, token, "?search=ktab9-sreda");

        Assert.Equal("ktab9-sreda", Assert.Single(poSlug.Items).Slug);

        var vsichki = await TablicaAsync(
            klient, token, "?pageSize=200&search=" + Uri.EscapeDataString("ктаб9"));

        Assert.Equal(6, vsichki.Total);
    }

    [Fact]
    public async Task Podredbata_po_kolona_i_straniciraneto_rabotyat()
    {
        await KtabScenata.Vzemi(_fabrika);
        var (klient, token) = await AdminAsync();

        var tarsene = "&search=" + Uri.EscapeDataString("ктаб9");

        // По име, втора страница от по два реда: листо и самотна.
        var poIme = await TablicaAsync(
            klient, token, "?sort=name&pageSize=2&page=2" + tarsene);

        Assert.Equal(6, poIme.Total);
        Assert.Equal(3, poIme.Pages);
        Assert.Equal(
            ["ktab9-listo", "ktab9-samotna"],
            poIme.Items.Select(red => red.Slug).ToArray());

        // По адрес, обратно.
        var poSlugObratno = await TablicaAsync(
            klient, token, "?sort=slug&desc=true&pageSize=200" + tarsene);

        Assert.Equal("ktab9-sreda", poSlugObratno.Items[0].Slug);
        Assert.Equal("ktab9-chuzhda", poSlugObratno.Items[^1].Slug);

        // По брой, обратно: двете четворки отпред, нулите отзад.
        var poBroy = await TablicaAsync(
            klient, token, "?sort=count&desc=true&pageSize=200" + tarsene);

        Assert.Equal(4, poBroy.Items[0].ProductCount);
        Assert.Equal(4, poBroy.Items[1].ProductCount);
        Assert.Equal(0, poBroy.Items[^1].ProductCount);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<KategoriyaStranicaTyalo> TablicaAsync(
        HttpClient klient,
        string token,
        string zapitvane)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories/table" + zapitvane, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaStranicaTyalo>()
            ?? throw new InvalidOperationException("Таблицата не върна тяло.");
    }

    private static KategoriyaRedTyalo Namer(List<KategoriyaRedTyalo> redove, string slug) =>
        redove.Single(red => red.Slug == slug);
}

/// <summary>Сцената на табличните тестове. Какво брои колоната „Брой“:</summary>
/// <remarks>
/// Корен (снимка, дълго описание)
/// ├── Среда ── Листо (P1 основна; P2 основна + връзка към корена)
/// │            P3 чернова в средата (брои се), P5 с връзка към средата
/// ├── Клон (скрит, празен)
/// Самотна (празна) · Чужда (основна на P5)
/// P4 е в кошчето при корена и НЕ се брои.
/// </remarks>
public sealed record KtabScena(Guid KorenId, Guid SnimkaId);

public static class KtabScenata
{
    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static KtabScena? _scena;

    public static async Task<KtabScena> Vzemi(PeroApiFactory fabrika)
    {
        if (_scena is not null)
        {
            return _scena;
        }

        await Vrata.WaitAsync();

        try
        {
            return _scena ??= await fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                var snimka = Guid.CreateVersion7();

                var koren = Kategoriya(baza, "Ктаб9 корен", "ktab9-koren", null);

                koren.ImageMediaAssetId = snimka;
                koren.Description = string.Concat(
                    Enumerable.Repeat("Класически писалки с перо за всеки ден. ", 6));

                var sreda = Kategoriya(baza, "Ктаб9 среда", "ktab9-sreda", koren);
                var listo = Kategoriya(baza, "Ктаб9 листо", "ktab9-listo", sreda);
                var klon = Kategoriya(baza, "Ктаб9 клон", "ktab9-klon", koren);

                klon.IsActive = false;
                klon.ShowInMenu = false;

                Kategoriya(baza, "Ктаб9 самотна", "ktab9-samotna", null);
                var chuzhda = Kategoriya(baza, "Ктаб9 чужда", "ktab9-chuzhda", null);

                var marka = new Brand
                {
                    Id = Guid.CreateVersion7(),
                    Name = "Марка ктаб9",
                    Slug = "ktab9-marka",
                    IsActive = true,
                };

                baza.Brands.Add(marka);

                Produkt(baza, marka, listo, "Ктаб9 П1", "ktab9-p1");

                var p2 = Produkt(baza, marka, listo, "Ктаб9 П2", "ktab9-p2");

                // Връзка и към корена: продуктът пак е ЕДИН продукт за корена.
                Vrazka(baza, p2, koren);

                Produkt(baza, marka, sreda, "Ктаб9 П3", "ktab9-p3", ProductStatus.Draft);
                Produkt(baza, marka, koren, "Ктаб9 П4", "ktab9-p4", ProductStatus.Trashed);

                var p5 = Produkt(baza, marka, chuzhda, "Ктаб9 П5", "ktab9-p5");

                Vrazka(baza, p5, sreda);

                await baza.SaveChangesAsync();

                return new KtabScena(koren.Id, snimka);
            });
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static Category Kategoriya(
        PeroDbContext baza,
        string ime,
        string slug,
        Category? roditel)
    {
        var id = Guid.CreateVersion7();

        var kategoriya = new Category
        {
            Id = id,
            ParentId = roditel?.Id,
            Path = CategoryTree.BuildPath(roditel?.Path, id),
            Name = ime,
            Slug = slug,
            SortOrder = 90,
            IsActive = true,
            ShowInMenu = true,
        };

        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);

        baza.Categories.Add(kategoriya);

        return kategoriya;
    }

    private static Product Produkt(
        PeroDbContext baza,
        Brand marka,
        Category kategoriya,
        string ime,
        string slug,
        ProductStatus sastoyanie = ProductStatus.Published)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = ProductKind.Instrument,
            Status = sastoyanie,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител ктаб9",
            ManufacturerAddress = "гр. София, ул. Втора 2",
        };

        produkt.SetShortDescription($"Кратко описание на {ime}.");

        baza.Products.Add(produkt);

        // Основната категория винаги има ред и във връзките (Р229) — броячът
        // не бива да брои продукта два пъти заради това.
        Vrazka(baza, produkt, kategoriya);

        baza.ProductBrands.Add(new ProductBrand
        {
            ProductId = produkt.Id,
            BrandId = marka.Id,
        });

        return produkt;
    }

    private static void Vrazka(PeroDbContext baza, Product produkt, Category kategoriya) =>
        baza.ProductCategories.Add(new ProductCategory
        {
            ProductId = produkt.Id,
            CategoryId = kategoriya.Id,
        });
}
