using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Catalog;
using Pero.Domain.Orders;
using Pero.Domain.Seo;
using Pero.Domain.Settings;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Снимка, която се ползва, не се трие (Р189, Д28).
///
/// Никъде няма чужд ключ към библиотеката, затова базата не би отказала: мястото
/// просто остава да сочи към нищо. Всяко от осемте места се пита отделно, а
/// накрая снимката се маха оттам и изтриването трябва да мине. Без второто
/// тестът би минал и при отказ, който идва от друго място.
///
/// Префиксът е `zs`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class MediaInUseTests
{
    private readonly PeroApiFactory _fabrika;

    public MediaInUseTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Осемте места ---------------------------------------------------------

    [Fact]
    public async Task Snimka_ot_galeriya_na_produkt()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs1");
        var produkt = await klient.ProduktAsync(osnova, "Писалка zs1", "zs1-pisalka");

        await SlozhiVGaleriyataAsync(produkt.Id, snimka);

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "продукт „Писалка zs1“", () =>
            MahniOtGaleriyataAsync(snimka));
    }

    [Fact]
    public async Task Snimka_na_produkt_v_koshcheto()
    {
        // Продуктът в кошчето се връща (Р173) и ще си поиска снимката.
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs2");
        var produkt = await klient.ProduktAsync(osnova, "Писалка zs2", "zs2-pisalka");

        await SlozhiVGaleriyataAsync(produkt.Id, snimka);
        await klient.PremestiVKoshchetoAsync(produkt.Id);

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "продукт „Писалка zs2“ (в кошчето)", () =>
            MahniOtGaleriyataAsync(snimka));
    }

    [Fact]
    public async Task Snimka_na_kategoriya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);

        await klient.SazdayAsync<KategoriyaDetailTyalo>("/api/categories", new
        {
            name = "Писалки zs3", slug = "zs3-kategoriya", imageMediaAssetId = snimka,
        });

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "категория „Писалки zs3“", () =>
            _fabrika.VBazataAsync(baza => baza.Categories
                .Where(red => red.ImageMediaAssetId == snimka)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.ImageMediaAssetId, (Guid?)null))));
    }

    [Fact]
    public async Task Logo_na_marka()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);

        await klient.SazdayAsync<MarkaDetailTyalo>("/api/brands", new
        {
            name = "Марка zs4", slug = "zs4-marka", logoMediaAssetId = snimka,
        });

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "марка „Марка zs4“", () =>
            _fabrika.VBazataAsync(baza => baza.Brands
                .Where(red => red.LogoMediaAssetId == snimka)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.LogoMediaAssetId, (Guid?)null))));
    }

    [Fact]
    public async Task Snimka_na_seriya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs5");

        await klient.SazdayAsync<SeriyaDetailTyalo>($"/api/brands/{osnova.Marka}/series", new
        {
            name = "Сонет zs5", slug = "zs5-seriya", imageMediaAssetId = snimka,
        });

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "серия „Сонет zs5“", () =>
            _fabrika.VBazataAsync(baza => baza.ProductSeries
                .Where(red => red.ImageMediaAssetId == snimka)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.ImageMediaAssetId, (Guid?)null))));
    }

    [Fact]
    public async Task Snimka_na_etiket()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);

        await klient.SazdayAsync<TagDetailTyalo>("/api/tags", new
        {
            kind = "Occasion", name = "За абитуриент zs6", slug = "zs6-tag", imageMediaAssetId = snimka,
        });

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "етикет „За абитуриент zs6“", () =>
            _fabrika.VBazataAsync(baza => baza.Tags
                .Where(red => red.ImageMediaAssetId == snimka)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.ImageMediaAssetId, (Guid?)null))));
    }

    [Fact]
    public async Task Mostra_na_stoynost()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var atribut = await klient.SazdayAsync<AtributDetailTyalo>("/api/attributes", new
        {
            name = "Покритие zs7",
            slug = "zs7-pokritie",
            inputKind = "Swatch",
            isFilterable = true,
            helpText = "Мостра.",
        });

        await klient.SazdayAsync<StoynostTyalo>($"/api/attributes/{atribut.Id}/values", new
        {
            name = "Златно", slug = "zs7-zlatno", swatchMediaAssetId = snimka,
        });

        await OtkazvaDokatoSePolzvaAsync(
            klient, snimka, "стойност „Златно“ на „Покритие zs7“", () =>
            _fabrika.VBazataAsync(baza => baza.AttributeValues
                .Where(red => red.SwatchMediaAssetId == snimka)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.SwatchMediaAssetId, (Guid?)null))));
    }

    /// <summary>
    /// Логото се записва през крайната точка, за да е в същия вид, в който го
    /// пише услугата. Базата е обща за всички тестове, затова редовете ѝ се
    /// връщат точно каквито са били: записът пише всички ключове наведнъж.
    /// </summary>
    [Fact]
    public async Task Logoto_v_seo_nastroykite()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var snimka = await KachiAsync(admin);
        var predi = await SeoRedoveteAsync();

        try
        {
            var osnova = (await admin.GetFromJsonAsync<SeoNastroykiTyalo>("/api/seo/settings"))!;

            await admin.ZapishiAsync<SeoNastroykiTyalo>("/api/seo/settings", SLogo(osnova, snimka));

            await OtkazvaDokatoSePolzvaAsync(admin, snimka, "логото в SEO настройките", () =>
                admin.ZapishiAsync<SeoNastroykiTyalo>("/api/seo/settings", SLogo(osnova, null)));
        }
        finally
        {
            await VarniSeoAsync(predi);
        }
    }

    [Fact]
    public async Task Snimka_v_stara_porachka()
    {
        // Поръчката пази снимката, която клиентът е видял (Р122), и когато
        // продуктът отдавна го няма.
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var nomer = await PorachkaAsync(snimka);

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, $"поръчка {nomer}", () =>
            _fabrika.VBazataAsync(baza => baza.OrderItems
                .Where(red => red.ImageMediaAssetId == snimka)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.ImageMediaAssetId, (Guid?)null))));
    }

    // --- Снимка в текста на описанието (Р227) -----------------------------------

    /// <summary>
    /// Вмъкнатата с „Добавяне на файл“ снимка стои в HTML-а на описанието, а
    /// не в галерията: и тя пази файла. Махната от текста — трие се.
    /// </summary>
    [Fact]
    public async Task Snimka_v_opisanieto_na_produkt()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs11");

        var produkt = await klient.SazdayAsync<ProduktDetailTyalo>("/api/products", new
        {
            name = "Писалка zs11",
            slug = "zs11-pisalka",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            description = $"<p>Перото отблизо: <img src=\"/media/{snimka}/gallery\" alt=\"Перо\" /></p>",
        });

        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "описанието на продукт „Писалка zs11“", () =>
            klient.ZapishiAsync<ProduktDetailTyalo>($"/api/products/{produkt.Id}", new
            {
                name = "Писалка zs11",
                slug = "zs11-pisalka",
                kind = "Instrument",
                categoryId = osnova.Kategoriya,
                brandId = osnova.Marka,
                description = "<p>Перото отблизо, вече без снимка.</p>",
            }));
    }

    [Fact]
    public async Task Snimka_v_kratkoto_opisanie_na_produkt()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs12");

        var produkt = await klient.SazdayAsync<ProduktDetailTyalo>("/api/products", new
        {
            name = "Писалка zs12",
            slug = "zs12-pisalka",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            shortDescription = $"<p>Акцент: <img src=\"/media/{snimka}/gallery\" alt=\"Перо\" /></p>",
        });

        // Двете описания са ЕДНО място на продукт: името не се повтаря.
        await OtkazvaDokatoSePolzvaAsync(klient, snimka, "описанието на продукт „Писалка zs12“", () =>
            klient.ZapishiAsync<ProduktDetailTyalo>($"/api/products/{produkt.Id}", new
            {
                name = "Писалка zs12",
                slug = "zs12-pisalka",
                kind = "Instrument",
                categoryId = osnova.Kategoriya,
                brandId = osnova.Marka,
                shortDescription = "<p>Акцент без снимка.</p>",
            }));
    }

    // --- Няколко места наведнъж -------------------------------------------------

    [Fact]
    public async Task Nyakolko_mesta_se_izbroyavat_v_edin_red()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs9");
        var produkt = await klient.ProduktAsync(osnova, "Писалка zs9", "zs9-pisalka");

        // Два пъти в един продукт и два пъти в една поръчка: пак са едно място.
        await SlozhiVGaleriyataAsync(produkt.Id, snimka);
        await SlozhiVGaleriyataAsync(produkt.Id, snimka);

        var nomer = await PorachkaAsync(snimka, redove: 2);

        await _fabrika.VBazataAsync(baza => baza.Brands
            .Where(red => red.Id == osnova.Marka)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.LogoMediaAssetId, snimka)));

        Assert.Equal(
            "Снимката се ползва и не може да се изтрие: "
            + $"продукт „Писалка zs9“, марка „Марка zs9“ и поръчка {nomer}.",
            await OtkazAsync(klient, snimka));
    }

    [Fact]
    public async Task Nad_pet_mesta_ostanalite_sa_samo_broy()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var snimka = await KachiAsync(klient);
        var osnova = await klient.OsnovaAsync("zs10");
        var produkt = await klient.ProduktAsync(osnova, "Писалка zs10", "zs10-pisalka");

        await SlozhiVGaleriyataAsync(produkt.Id, snimka);

        var nomera = new List<string>();

        for (var i = 0; i < 7; i++)
        {
            nomera.Add(await PorachkaAsync(snimka));
        }

        nomera.Sort(StringComparer.Ordinal);

        Assert.Equal(
            "Снимката се ползва и не може да се изтрие: продукт „Писалка zs10“, "
            + string.Join(", ", nomera.Take(4).Select(nomer => $"поръчка {nomer}"))
            + " и още 3 места.",
            await OtkazAsync(klient, snimka));
    }

    // --- Помощници ------------------------------------------------------------------

    private async Task OtkazvaDokatoSePolzvaAsync(
        HttpClient klient,
        Guid snimka,
        string myasto,
        Func<Task> mahni)
    {
        var patishta = await PatishtaAsync(snimka);

        Assert.NotEmpty(patishta);
        Assert.Equal(
            $"Снимката се ползва и не може да се изтрие: {myasto}.",
            await OtkazAsync(klient, snimka));

        // 409 значи „не стана“, не „стана наполовина“.
        Assert.Equal(patishta, await PatishtaAsync(snimka));
        Assert.All(await ImaLiGiAsync(patishta), Assert.True);

        await mahni();

        using var iztrita = await klient.DeleteAsync($"/api/media/{snimka}");

        Assert.Equal(HttpStatusCode.NoContent, iztrita.StatusCode);
        Assert.Empty(await PatishtaAsync(snimka));
        Assert.All(await ImaLiGiAsync(patishta), Assert.False);
    }

    private static async Task<string?> OtkazAsync(HttpClient klient, Guid snimka)
    {
        using var otkaz = await klient.DeleteAsync($"/api/media/{snimka}");

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);

        var problem = await otkaz.ProblemAsync();

        Assert.Equal("media.in_use", problem?.Code);

        return problem?.Title;
    }

    private static async Task<Guid> KachiAsync(HttpClient klient) =>
        (await TestoviPomoshtnitsi.KachiSnimkaAsync(
            klient, klient.DefaultRequestHeaders.Authorization!.Parameter!, 300, 200)).Media.Id;

    /// <summary>Пътят на оригинала и на версиите; празно, когато записа го няма.</summary>
    private Task<string[]> PatishtaAsync(Guid snimka) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var zapis = await baza.MediaAssets
                .AsNoTracking()
                .Include(media => media.Renditions)
                .FirstOrDefaultAsync(media => media.Id == snimka);

            return zapis is null
                ? []
                : zapis.Renditions
                    .Select(versiya => versiya.StoredPath)
                    .Append(zapis.StoredPath)
                    .Order(StringComparer.Ordinal)
                    .ToArray();
        });

    private Task<bool[]> ImaLiGiAsync(string[] patishta) =>
        _fabrika.SObhvatAsync(dostavchik =>
        {
            var hranilishte = dostavchik.GetRequiredService<IMediaStorage>();

            return Task.FromResult(patishta.Select(hranilishte.Exists).ToArray());
        });

    private Task SlozhiVGaleriyataAsync(Guid produkt, Guid snimka) =>
        _fabrika.VBazataAsync(baza =>
        {
            baza.ProductImages.Add(new ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt,
                MediaAssetId = snimka,
            });

            return baza.SaveChangesAsync();
        });

    private Task MahniOtGaleriyataAsync(Guid snimka) =>
        _fabrika.VBazataAsync(baza => baza.ProductImages
            .Where(red => red.MediaAssetId == snimka)
            .ExecuteDeleteAsync());

    private Task<string> PorachkaAsync(Guid snimka, int redove = 1) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var porachka = new Order
            {
                Id = Guid.CreateVersion7(),
                Number = $"PERO-0001-{Random.Shared.Next(100000, 999999)}",
                Email = $"zs-{Guid.NewGuid():N}@pero.test",
                AccessToken = Guid.NewGuid().ToString("N"),
            };

            baza.Orders.Add(porachka);

            for (var i = 0; i < redove; i++)
            {
                baza.OrderItems.Add(new OrderItem
                {
                    Id = Guid.CreateVersion7(),
                    OrderId = porachka.Id,
                    ProductName = "Стара поръчка",
                    ImageMediaAssetId = snimka,
                    Quantity = 1,
                });
            }

            await baza.SaveChangesAsync();

            return porachka.Number;
        });

    private Task<SiteSetting[]> SeoRedoveteAsync() =>
        _fabrika.VBazataAsync(baza => baza.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key.StartsWith(SeoSettingKeys.Prefiks))
            .ToArrayAsync());

    private Task VarniSeoAsync(SiteSetting[] predi) =>
        _fabrika.VBazataAsync(async baza =>
        {
            await baza.SiteSettings
                .Where(red => red.Key.StartsWith(SeoSettingKeys.Prefiks))
                .ExecuteDeleteAsync();

            baza.SiteSettings.AddRange(predi);

            return await baza.SaveChangesAsync();
        });

    /// <summary>Пълната заявка: крайната точка заменя всичко, не само логото.</summary>
    private static object SLogo(SeoNastroykiTyalo osnova, Guid? logo) => new
    {
        templates = osnova.Templates.Select(red => new
        {
            kind = red.Kind, title = red.Title, description = red.Description,
        }),
        alternateName = osnova.Site.AlternateName,
        canonicalOrigin = osnova.Site.CanonicalOrigin,
        legalName = osnova.Organization.LegalName,
        vatId = osnova.Organization.VatId,
        logoMediaAssetId = logo,
        city = osnova.Organization.City,
        postalCode = osnova.Organization.PostalCode,
        country = osnova.Organization.Country,
        sameAs = osnova.Organization.SameAs,
        robotsTxt = osnova.RobotsTxt,
        indexDrafts = osnova.IndexDrafts,
        indexFiltered = osnova.IndexFiltered,
        confirmRobotsBlocksAll = false,
    };
}
