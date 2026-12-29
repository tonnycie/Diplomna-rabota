using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Витрината и филтрите по връзките (Р229): продукт с няколко категории и
/// марки излиза на всичките им страници и в родителските по поддървото;
/// броячите го броят веднъж; трохите остават по основната. Своя сцена с
/// префикс `nk`, строена направо в базата — предметът е четене.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogNaboriTests
{
    private const string Prefiks = "nk";

    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static Scena? _scena;

    private readonly PeroApiFactory _fabrika;

    public CatalogNaboriTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>
    /// Писалката: основна категория „Пера nk“ (дете на „Писалки nk“), втора
    /// връзка към „Подаръци nk“ и към скритата; основна марка М1, втора М2.
    /// Моливът: само в „Подаръци nk“ и М2 — контролата, че чуждите страници
    /// не придърпват всичко.
    /// </summary>
    private sealed record Scena(
        Guid Koren,
        string KorenSlug,
        Guid Dete,
        string DeteSlug,
        Guid Podaraci,
        string PodaraciSlug,
        string SkritaSlug,
        Guid Marka1,
        string Marka1Slug,
        Guid Marka2,
        string Marka2Slug,
        Guid PisalkaId,
        string PisalkaSlug,
        string MolivSlug);

    // --- Витрината -------------------------------------------------------------

    [Fact]
    public async Task Produktat_izliza_na_vsichkite_si_kategoriyni_stranici()
    {
        var (klient, scena) = await ScenaAsync();

        var dete = await SpisakAsync(klient, $"/api/catalog/category/{scena.DeteSlug}");
        var podaraci = await SpisakAsync(klient, $"/api/catalog/category/{scena.PodaraciSlug}");

        Assert.Contains(dete.Items, karta => karta.Slug == scena.PisalkaSlug);
        Assert.Contains(podaraci.Items, karta => karta.Slug == scena.PisalkaSlug);

        // Контролата: страницата на подаръците не придърпва по основната.
        Assert.Contains(podaraci.Items, karta => karta.Slug == scena.MolivSlug);
        Assert.DoesNotContain(dete.Items, karta => karta.Slug == scena.MolivSlug);
    }

    [Fact]
    public async Task Produktat_izliza_v_roditelskata_po_poddarvoto_i_se_broi_vednazh()
    {
        var (klient, scena) = await ScenaAsync();

        var koren = await SpisakAsync(klient, $"/api/catalog/category/{scena.KorenSlug}");

        // Писалката има връзка и към корена, и към детето му: страницата на
        // корена я показва и брои ВЕДНЪЖ.
        Assert.Single(koren.Items, karta => karta.Slug == scena.PisalkaSlug);
        Assert.Equal(koren.Total, koren.Items.Length);
    }

    [Fact]
    public async Task Produktat_izliza_na_dvete_markovi_stranici()
    {
        var (klient, scena) = await ScenaAsync();

        var parva = await SpisakAsync(klient, $"/api/catalog/brand/{scena.Marka1Slug}");
        var vtora = await SpisakAsync(klient, $"/api/catalog/brand/{scena.Marka2Slug}");

        Assert.Contains(parva.Items, karta => karta.Slug == scena.PisalkaSlug);
        Assert.Contains(vtora.Items, karta => karta.Slug == scena.PisalkaSlug);

        // Марковата страница показва ОСНОВНАТА марка на картата — тя е
        // текстът под името, не филтърът.
        Assert.DoesNotContain(parva.Items, karta => karta.Slug == scena.MolivSlug);
    }

    [Fact]
    public async Task Plochkite_broyat_po_vrazkite()
    {
        var (klient, scena) = await ScenaAsync();

        var koren = await SpisakAsync(klient, $"/api/catalog/category/{scena.KorenSlug}");
        var plochka = Assert.Single(koren.Subcategories, red => red.Slug == scena.DeteSlug);

        // В „Пера nk“ е само писалката, по връзката ѝ.
        Assert.Equal(1, plochka.ProductCount);
    }

    [Fact]
    public async Task Trohite_na_produkta_sa_po_osnovnata_kategoriya()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await klient.GetFromJsonAsync<VitrinaProduktTyalo>(
            $"/api/catalog/product/{scena.PisalkaSlug}")
            ?? throw new InvalidOperationException("Продуктът не върна тяло.");

        // Коренът и детето — пътят на ОСНОВНАТА категория, не на втората
        // (след тях трохите продължават с марката и самия продукт).
        Assert.Equal(
            [$"/kategoriya/{scena.KorenSlug}", $"/kategoriya/{scena.DeteSlug}"],
            stranica.Breadcrumbs.Take(2).Select(troha => troha.Url).ToArray());
        Assert.DoesNotContain(
            stranica.Breadcrumbs,
            troha => troha.Url == $"/kategoriya/{scena.PodaraciSlug}");
    }

    /// <summary>
    /// Скрита категория по връзка: страницата ѝ е 404 (както при скрита
    /// основна), а продуктът продължава да излиза по другите си връзки.
    /// </summary>
    [Fact]
    public async Task Skrita_kategoriya_po_vrazka_ne_chupi_vitrinata()
    {
        var (klient, scena) = await ScenaAsync();

        using var skrita = await klient.GetAsync($"/api/catalog/category/{scena.SkritaSlug}");

        Assert.Equal(HttpStatusCode.NotFound, skrita.StatusCode);

        var dete = await SpisakAsync(klient, $"/api/catalog/category/{scena.DeteSlug}");

        Assert.Contains(dete.Items, karta => karta.Slug == scena.PisalkaSlug);
    }

    // --- Филтрите на панела ------------------------------------------------------

    [Fact]
    public async Task Filtarat_po_kategoriya_namira_po_vsyaka_vrazka()
    {
        var (_, scena) = await ScenaAsync();
        var admin = await AdminAsync();

        // По втората връзка, без поддърво.
        var poVtorata = await TarsiAsync(admin, $"categoryId={scena.Podaraci}");

        Assert.Contains(poVtorata.Items, red => red.Slug == scena.PisalkaSlug);

        // По корена, с поддървото: детето е връзка на писалката.
        var poKorena = await TarsiAsync(
            admin, $"categoryId={scena.Koren}&includeSubcategories=true");

        Assert.Contains(poKorena.Items, red => red.Slug == scena.PisalkaSlug);

        // Веднъж, не по ред на връзка.
        Assert.Single(poKorena.Items, red => red.Slug == scena.PisalkaSlug);

        // Без поддърво коренът намира писалката по пряката ѝ връзка.
        var samoKorena = await TarsiAsync(admin, $"categoryId={scena.Koren}");

        Assert.Contains(samoKorena.Items, red => red.Slug == scena.PisalkaSlug);
    }

    [Fact]
    public async Task Filtarat_po_marka_namira_po_vsyaka_vrazka()
    {
        var (_, scena) = await ScenaAsync();
        var admin = await AdminAsync();

        var poVtorata = await TarsiAsync(admin, $"brandId={scena.Marka2}");

        Assert.Contains(poVtorata.Items, red => red.Slug == scena.PisalkaSlug);

        // Колоните на списъка показват основната (не се пипат).
        var redat = poVtorata.Items.Single(red => red.Slug == scena.PisalkaSlug);

        Assert.Equal(scena.Marka1, redat.BrandId);
    }

    // --- Сцената -----------------------------------------------------------------

    private async Task<(HttpClient Klient, Scena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();

        if (_scena is not null)
        {
            return (klient, _scena);
        }

        await Vrata.WaitAsync();

        try
        {
            _scena ??= await _fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                return await PostroiAsync(baza);
            });

            return (klient, _scena);
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static async Task<Scena> PostroiAsync(PeroDbContext baza)
    {
        var koren = Kategoriya(baza, "Писалки nk", $"{Prefiks}-pisalki", null);
        var dete = Kategoriya(baza, "Пера nk", $"{Prefiks}-pera", koren);
        var podaraci = Kategoriya(baza, "Подаръци nk", $"{Prefiks}-podaraci", null);
        var skrita = Kategoriya(baza, "Скрита nk", $"{Prefiks}-skrita", null);

        skrita.IsActive = false;

        var marka1 = Marka(baza, "Марка nk1", $"{Prefiks}-marka1");
        var marka2 = Marka(baza, "Марка nk2", $"{Prefiks}-marka2");

        // Писалката: основна `dete`/`marka1`; връзки и към корена, подаръците,
        // скритата и втората марка.
        var pisalka = Produkt(baza, dete, marka1, "Писалка nk", $"{Prefiks}-pisalka", 10);

        Vrazhi(baza, pisalka, [dete.Id, koren.Id, podaraci.Id, skrita.Id], [marka1.Id, marka2.Id]);

        var moliv = Produkt(baza, podaraci, marka2, "Молив nk", $"{Prefiks}-moliv", 5);

        Vrazhi(baza, moliv, [podaraci.Id], [marka2.Id]);

        await baza.SaveChangesAsync();

        return new Scena(
            koren.Id, koren.Slug,
            dete.Id, dete.Slug,
            podaraci.Id, podaraci.Slug,
            skrita.Slug,
            marka1.Id, marka1.Slug,
            marka2.Id, marka2.Slug,
            pisalka.Id, pisalka.Slug,
            moliv.Slug);
    }

    private static Category Kategoriya(
        PeroDbContext baza, string ime, string slug, Category? roditel)
    {
        var kategoriya = new Category
        {
            Id = Guid.CreateVersion7(),
            ParentId = roditel?.Id,
            Name = ime,
            Slug = slug,
            IsActive = true,
            ShowInMenu = true,
        };

        kategoriya.Path = CategoryTree.BuildPath(roditel?.Path, kategoriya.Id);
        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);
        baza.Categories.Add(kategoriya);

        return kategoriya;
    }

    private static Brand Marka(PeroDbContext baza, string ime, string slug)
    {
        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            IsActive = true,
        };

        baza.Brands.Add(marka);

        return marka;
    }

    private static Product Produkt(
        PeroDbContext baza, Category kategoriya, Brand marka, string ime, string slug, int dni)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = ProductKind.Instrument,
            Status = ProductStatus.Published,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител nk",
            ManufacturerAddress = "гр. София, ул. Първа 1",
            PublishedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(dni),
        };

        produkt.SetShortDescription($"Кратко описание на {ime}.");
        baza.Products.Add(produkt);

        baza.ProductVariants.Add(new ProductVariant
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            Sku = $"{slug}-1",
            AxisKey = string.Empty,
            Price = 50m,
            Stock = 3,
            IsActive = true,
        });

        return produkt;
    }

    /// <summary>Пише наборите направо: сцената е четене, не минава през услугата.</summary>
    private static void Vrazhi(
        PeroDbContext baza, Product produkt, Guid[] kategorii, Guid[] marki)
    {
        foreach (var kategoriya in kategorii)
        {
            baza.ProductCategories.Add(new ProductCategory
            {
                ProductId = produkt.Id,
                CategoryId = kategoriya,
            });
        }

        foreach (var marka in marki)
        {
            baza.ProductBrands.Add(new ProductBrand
            {
                ProductId = produkt.Id,
                BrandId = marka,
            });
        }
    }

    private static async Task<KatalogStranicaTyalo> SpisakAsync(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KatalogStranicaTyalo>()
            ?? throw new InvalidOperationException("Списъкът не върна тяло.");
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<ProduktStranicaTyalo> TarsiAsync(
        (HttpClient Klient, string Token) admin,
        string zapitvane)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/products?page=1&pageSize=100&{zapitvane}",
            accessToken: admin.Token);

        using var otgovor = await admin.Klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<ProduktStranicaTyalo>()
            ?? throw new InvalidOperationException("Търсенето не върна тяло.");
    }
}
