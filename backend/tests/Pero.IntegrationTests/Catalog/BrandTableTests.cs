using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Табличният изглед на марките (/api/brands): йерархичен ред с отстъпи, брой
/// продукти ВКЛЮЧИТЕЛНО подмарките, търсене, подредба и страниране. Сцената е
/// своя, с представка „мтаб9“, строи се веднъж.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BrandTableTests
{
    private readonly PeroApiFactory _fabrika;

    public BrandTableTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Yerarhichniyat_red_nosi_otstapi_i_broy_s_podmarkite()
    {
        var scena = await MtabScenata.Vzemi(_fabrika);
        var (klient, token) = await AdminAsync();

        var stranica = await TablicaAsync(klient, token, "?pageSize=200");

        var redove = stranica.Items.Where(red => red.Slug.StartsWith("mtab9-")).ToList();

        // Йерархичният ред: коренът, после подмарките му, после останалите.
        var koren = Namer(redove, "mtab9-koren");
        var podmarka = Namer(redove, "mtab9-podmarka");
        var klon = Namer(redove, "mtab9-klon");

        Assert.True(redove.IndexOf(koren) < redove.IndexOf(podmarka));
        Assert.True(redove.IndexOf(koren) < redove.IndexOf(klon));

        Assert.Equal(0, koren.Depth);
        Assert.Equal(1, podmarka.Depth);
        Assert.Equal(1, klon.Depth);
        Assert.Equal(koren.Id, podmarka.ParentId);

        // Броят включва подмарките, смята УНИКАЛНИ продукти (основна марка ∪
        // връзки, без дублиране) и не брои кошчето. Черновата СЕ брои:
        // колоната казва какво е закачено, не какво се вижда.
        Assert.Equal(4, koren.ProductCount);
        Assert.Equal(3, podmarka.ProductCount);
        Assert.Equal(0, klon.ProductCount);
        Assert.Equal(1, Namer(redove, "mtab9-chuzhda").ProductCount);
        Assert.Equal(0, Namer(redove, "mtab9-samotna").ProductCount);

        // Скритата подмарка е в таблицата — това е изгледът на панела.
        Assert.False(klon.IsActive);

        // Описанието идва отрязано, не цялото.
        Assert.NotNull(koren.ShortDescription);
        Assert.True(koren.ShortDescription!.Length <= 161);
        Assert.EndsWith("…", koren.ShortDescription, StringComparison.Ordinal);

        Assert.Equal(scena.LogoId, koren.LogoMediaAssetId);

        // Сериите остават преброени — колоната е в настройката на изгледа.
        Assert.Equal(1, koren.SeriesCount);
    }

    [Fact]
    public async Task Tarseneto_e_plosko_i_ne_gleda_registara()
    {
        await MtabScenata.Vzemi(_fabrika);
        var (klient, token) = await AdminAsync();

        // Подмарката съвпада, родителят ѝ — не: резултатът е плосък списък.
        var poIme = await TablicaAsync(
            klient, token, "?search=" + Uri.EscapeDataString("МТАБ9 ПОДМАРКА"));

        var red = Assert.Single(poIme.Items);

        Assert.Equal("mtab9-podmarka", red.Slug);

        // Търси се и в адреса.
        var poSlug = await TablicaAsync(klient, token, "?search=mtab9-chuzhda");

        Assert.Equal("mtab9-chuzhda", Assert.Single(poSlug.Items).Slug);

        var vsichki = await TablicaAsync(
            klient, token, "?pageSize=200&search=" + Uri.EscapeDataString("мтаб9"));

        Assert.Equal(5, vsichki.Total);

        // Филтърът по състояние също дава плосък списък — скрит родител не
        // бива да „носи“ видимо дете с отстъп.
        var skriti = await TablicaAsync(
            klient, token, "?isActive=false&pageSize=200&search=" + Uri.EscapeDataString("мтаб9"));

        Assert.Equal("mtab9-klon", Assert.Single(skriti.Items).Slug);
    }

    [Fact]
    public async Task Podredbata_po_kolona_i_straniciraneto_rabotyat()
    {
        await MtabScenata.Vzemi(_fabrika);
        var (klient, token) = await AdminAsync();

        var tarsene = "&search=" + Uri.EscapeDataString("мтаб9");

        // По име, втора страница от по два реда: клон, корен / подмарка,
        // самотна / чужда.
        var poIme = await TablicaAsync(
            klient, token, "?sort=name&pageSize=2&page=2" + tarsene);

        Assert.Equal(5, poIme.Total);
        Assert.Equal(3, poIme.Pages);
        Assert.Equal(
            ["mtab9-podmarka", "mtab9-samotna"],
            poIme.Items.Select(red => red.Slug).ToArray());

        // По адрес, обратно.
        var poSlugObratno = await TablicaAsync(
            klient, token, "?sort=slug&desc=true&pageSize=200" + tarsene);

        Assert.Equal("mtab9-samotna", poSlugObratno.Items[0].Slug);
        Assert.Equal("mtab9-chuzhda", poSlugObratno.Items[^1].Slug);

        // По брой, обратно: четворката отпред, нулите отзад.
        var poBroy = await TablicaAsync(
            klient, token, "?sort=count&desc=true&pageSize=200" + tarsene);

        Assert.Equal(4, poBroy.Items[0].ProductCount);
        Assert.Equal(3, poBroy.Items[1].ProductCount);
        Assert.Equal(0, poBroy.Items[^1].ProductCount);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<MarkaStranicaTyalo> TablicaAsync(
        HttpClient klient,
        string token,
        string zapitvane)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands" + zapitvane, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MarkaStranicaTyalo>()
            ?? throw new InvalidOperationException("Таблицата не върна тяло.");
    }

    private static MarkaRedTyalo Namer(List<MarkaRedTyalo> redove, string slug) =>
        redove.Single(red => red.Slug == slug);
}

/// <summary>Сцената на табличните тестове. Какво брои колоната „Брой“:</summary>
/// <remarks>
/// Корен (лого, серия, дълго описание)
/// ├── Подмарка (P1 основна; P2 основна + връзка към корена; P5 с връзка)
/// ├── Клон (скрита, празна)
/// Самотна (празна) · Чужда (основна на P5)
/// P3 е чернова с основна марка Корен (брои се), P4 е в кошчето и НЕ се брои.
/// </remarks>
public sealed record MtabScena(Guid KorenId, Guid LogoId);

public static class MtabScenata
{
    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static MtabScena? _scena;

    public static async Task<MtabScena> Vzemi(PeroApiFactory fabrika)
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

                var logo = Guid.CreateVersion7();

                var koren = Marka(baza, "Мтаб9 корен", "mtab9-koren", null);

                koren.LogoMediaAssetId = logo;
                koren.Description = string.Concat(
                    Enumerable.Repeat("Класически писалки с перо за всеки ден. ", 6));

                var podmarka = Marka(baza, "Мтаб9 подмарка", "mtab9-podmarka", koren);
                var klon = Marka(baza, "Мтаб9 клон", "mtab9-klon", koren);

                klon.IsActive = false;

                Marka(baza, "Мтаб9 самотна", "mtab9-samotna", null);
                var chuzhda = Marka(baza, "Мтаб9 чужда", "mtab9-chuzhda", null);

                baza.ProductSeries.Add(new ProductSeries
                {
                    Id = Guid.CreateVersion7(),
                    BrandId = koren.Id,
                    Name = "Мтаб9 серия",
                    Slug = "mtab9-seriya",
                    IsActive = true,
                });

                var kategoriya = Kategoriya(baza);

                Produkt(baza, podmarka, kategoriya, "Мтаб9 П1", "mtab9-p1");

                var p2 = Produkt(baza, podmarka, kategoriya, "Мтаб9 П2", "mtab9-p2");

                // Връзка и към корена: продуктът пак е ЕДИН продукт за корена.
                Vrazka(baza, p2, koren);

                Produkt(baza, koren, kategoriya, "Мтаб9 П3", "mtab9-p3", ProductStatus.Draft);
                Produkt(baza, koren, kategoriya, "Мтаб9 П4", "mtab9-p4", ProductStatus.Trashed);

                var p5 = Produkt(baza, chuzhda, kategoriya, "Мтаб9 П5", "mtab9-p5");

                Vrazka(baza, p5, podmarka);

                await baza.SaveChangesAsync();

                return new MtabScena(koren.Id, logo);
            });
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static Brand Marka(PeroDbContext baza, string ime, string slug, Brand? roditel)
    {
        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            ParentId = roditel?.Id,
            Name = ime,
            Slug = slug,
            SortOrder = 90,
            IsActive = true,
        };

        baza.Brands.Add(marka);

        return marka;
    }

    private static Category Kategoriya(PeroDbContext baza)
    {
        var id = Guid.CreateVersion7();

        var kategoriya = new Category
        {
            Id = id,
            Name = "Мтаб9 категория",
            Slug = "mtab9-kategoriya",
            SortOrder = 90,
            IsActive = true,
            ShowInMenu = false,
        };

        kategoriya.Path = CategoryTree.BuildPath(null, id);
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
            ManufacturerName = "Производител мтаб9",
            ManufacturerAddress = "гр. София, ул. Четвърта 4",
        };

        produkt.SetShortDescription($"Кратко описание на {ime}.");

        baza.Products.Add(produkt);

        baza.ProductCategories.Add(new ProductCategory
        {
            ProductId = produkt.Id,
            CategoryId = kategoriya.Id,
        });

        // Основната марка винаги има ред и във връзките (Р229) — броячът
        // не бива да брои продукта два пъти заради това.
        Vrazka(baza, produkt, marka);

        return produkt;
    }

    private static void Vrazka(PeroDbContext baza, Product produkt, Brand marka) =>
        baza.ProductBrands.Add(new ProductBrand
        {
            ProductId = produkt.Id,
            BrandId = marka.Id,
        });
}
