using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Дублирането (Р180): `POST /api/products` с `copyFromId`.
///
/// Предметът е двоен: копието носи всичко, което виси на оригинала, и не е
/// закачено за него — ново ид навсякъде и нито един ред, който сочи обратно.
///
/// Префиксът е `kp`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductCopyTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductCopyTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Няколко варианта ---------------------------------------------------

    [Fact]
    public async Task Galeriyata_se_kopira_s_novi_idta()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp1");
        var kopie = await KopirayAsync(klient, palen, "Копие kp1", "kp1-kopie");
        var galeriya = await GaleriyaAsync(klient, kopie.Id);

        Assert.Equal(
            palen.Galeriya.Select(red => (red.MediaAssetId, red.SortOrder, red.Role, red.AltText)),
            galeriya.Select(red => (red.MediaAssetId, red.SortOrder, red.Role, red.AltText)));
        Assert.Empty(palen.Galeriya.Select(red => red.Id).Intersect(galeriya.Select(red => red.Id)));
    }

    [Fact]
    public async Task Variantite_se_kopirat_vsichki_bez_nomerata_im()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp2");

        // Полетата на първия вариант не се четат при няколко, нито зает номер.
        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                palen.Osnova, "Копие kp2", "kp2-kopie",
                sku: palen.Varianti[0].Sku, cena: 1.00m, nalichnost: 77, kopieOt: palen.Id));

        var varianti = await VariantiteAsync(klient, kopie.Id);

        Assert.Equal(2, varianti.Length);
        Assert.Equal(palen.Varianti.Select(Sadarzhanie), varianti.Select(Sadarzhanie));
        Assert.Contains(varianti, variant => variant.SalePrice == 599.00m);
        Assert.All(varianti, variant => Assert.Null(variant.Sku));
        Assert.Empty(palen.Varianti.Select(red => red.Id).Intersect(varianti.Select(red => red.Id)));
    }

    /// <summary>
    /// Докато търговецът не е пренареждал, редът на вариантите е по номера им, а
    /// копието номера няма. Без свое поредно число то би ги разбъркало.
    /// </summary>
    [Fact]
    public async Task Redat_na_variantite_ostava_i_bez_rachna_podredba()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp12");

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(variant => variant.ProductId == palen.Id)
            .ExecuteUpdateAsync(promyana => promyana.SetProperty(red => red.SortOrder, 0)));

        var kopie = await KopirayAsync(klient, palen, "Копие kp12", "kp12-kopie");
        var varianti = await VariantiteAsync(klient, kopie.Id);

        Assert.Equal(
            (await VariantiteAsync(klient, palen.Id)).Select(variant => variant.AxisKey),
            varianti.Select(variant => variant.AxisKey));
        Assert.Equal([0, 1], varianti.Select(variant => variant.SortOrder));
    }

    /// <summary>
    /// Стар ред от галерията би показвал при копието снимка на оригинала, а
    /// изтриването на оригинала би я отнесло.
    /// </summary>
    [Fact]
    public async Task Snimkata_na_varianta_sochi_kam_galeriyata_na_kopieto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp3");
        var kopie = await KopirayAsync(klient, palen, "Копие kp3", "kp3-kopie");

        var sasSnimka = Assert.Single(
            await VariantiteAsync(klient, kopie.Id), variant => variant.ProductImageId is not null);
        var snimka = Assert.Single(
            await GaleriyaAsync(klient, kopie.Id), red => red.Id == sasSnimka.ProductImageId);

        Assert.Equal(palen.Galeriya[1].MediaAssetId, snimka.MediaAssetId);
    }

    [Fact]
    public async Task Specifikaciite_i_savmestimostta_se_kopirat()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp4");
        var kopie = await KopirayAsync(klient, palen, "Копие kp4", "kp4-kopie");

        var svoystva = await klient.GetFromJsonAsync<SvoystvaTyalo>(
            $"/api/products/{kopie.Id}/specs");
        var savmestimost = await SavmestimostAsync(klient, kopie.Id);

        Assert.Equal(palen.Svoystva.Specs.SelectMany(Sadarzhanie), svoystva!.Specs.SelectMany(Sadarzhanie));
        Assert.Contains(svoystva.Specs, red => red.IsHighlight);

        Assert.Equal(
            palen.Savmestimost.FitsOn.Select(red => (red.Id, red.SortOrder)),
            savmestimost.FitsOn.Select(red => (red.Id, red.SortOrder)));
        Assert.Equal(2, savmestimost.Consumables.Length);
        Assert.Equal(
            palen.Savmestimost.Consumables.Select(red => (red.Id, red.SortOrder)),
            savmestimost.Consumables.Select(red => (red.Id, red.SortOrder)));
    }

    /// <summary>
    /// Историята започва от копирането (Р45): старите цени са на оригинала и
    /// зачертаната цена на копието не може да стъпва на тях.
    /// </summary>
    [Fact]
    public async Task Istoriyata_na_cenite_zapochva_nanovo()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp5");
        var kopie = await KopirayAsync(klient, palen, "Копие kp5", "kp5-kopie");

        foreach (var variant in await VariantiteAsync(klient, kopie.Id))
        {
            var red = Assert.Single((await klient.GetFromJsonAsync<IstoriyaTyalo[]>(
                $"/api/variants/{variant.Id}/price-history"))!);

            Assert.Equal((variant.Price, variant.SalePrice), (red.Price, red.SalePrice));
            Assert.NotNull(red.ChangedByUserId);
        }
    }

    /// <summary>
    /// Основните полета идват от заявката, защото човекът може да ги е сменил.
    /// Копието винаги е чернова, и на публикуван продукт.
    /// </summary>
    [Fact]
    public async Task Kopieto_e_nova_chernova_s_poletata_ot_zayavkata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp6");
        var tag = await klient.SazdayAsync<TagDetailTyalo>(
            "/api/tags", new { kind = "Occasion", name = "Етикет kp6", slug = "kp6-etiket" });

        using var publikuvane = await klient.PostAsync($"/api/products/{palen.Id}/publish", null);

        publikuvane.EnsureSuccessStatusCode();

        // Движение по оригинала: копието не бива да го носи.
        using var korekciya = await klient.PostAsJsonAsync(
            $"/api/stock/{palen.Varianti[1].Id}/adjust",
            new { newStock = 8, reason = "Преброяване" });

        korekciya.EnsureSuccessStatusCode();

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>("/api/products", new
        {
            name = "Сменено име kp6",
            slug = "kp6-kopie",
            kind = "Accessory",
            categoryId = palen.Osnova.Kategoriya,
            brandId = palen.Osnova.Marka,
            shortDescription = "Сменен текст.",
            tagIds = new[] { tag.Id },
            copyFromId = palen.Id,
        });

        Assert.Equal("Draft", kopie.Status);
        Assert.Null(kopie.PublishedAt);
        Assert.Equal("Сменено име kp6", kopie.Name);
        Assert.Equal("Accessory", kopie.Kind);
        Assert.Equal("Сменен текст.", kopie.ShortDescription);
        Assert.Empty(kopie.Description);
        Assert.Equal([tag.Id], kopie.TagIds);

        var original = Assert.Single((await klient.TarsiProduktiAsync("search=kp6-palen")).Items);
        var red = Assert.Single((await klient.TarsiProduktiAsync("search=kp6-kopie")).Items);

        Assert.True(red.Number > original.Number);

        var varianti = (await VariantiteAsync(klient, kopie.Id)).Select(edin => edin.Id).ToArray();

        // Книгата започва наново: само с колко се е родило копието (Р206), без
        // движенията на оригинала.
        Assert.All(
            await _fabrika.VBazataAsync(baza => baza.StockMovements
                .Where(edno => varianti.Contains(edno.ProductVariantId))
                .Select(edno => edno.Kind)
                .ToListAsync()),
            vid => Assert.Equal(StockMovementKind.Initial, vid));
    }

    [Fact]
    public async Task Originalat_ostava_sashtiyat_a_kopieto_se_trie_okonchatelno()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await SDvaVariantaAsync(klient, "kp7");
        var predi = await SnimkaNaOriginalaAsync(klient, palen.Id);
        var kopie = await KopirayAsync(klient, palen, "Копие kp7", "kp7-kopie");

        Assert.Equal(predi, await SnimkaNaOriginalaAsync(klient, palen.Id));

        await klient.PremestiVKoshchetoAsync(kopie.Id);

        using var iztrivane = await klient.DeleteAsync($"/api/products/{kopie.Id}");

        Assert.Equal(HttpStatusCode.OK, iztrivane.StatusCode);
        Assert.Contains("\"deleted\":true", await iztrivane.Content.ReadAsStringAsync());
        Assert.Equal(predi, await SnimkaNaOriginalaAsync(klient, palen.Id));
    }

    // --- Един вариант -------------------------------------------------------

    /// <summary>
    /// Полетата са на екрана и човекът ги е видял: важи написаното в тях.
    /// Останалото от варианта идва от оригинала.
    /// </summary>
    [Fact]
    public async Task Pri_edin_variant_cenata_i_nalichnostta_sa_ot_zayavkata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (osnova, original) = await SPromociyaAsync(klient, "kp8", promociya: 599.00m);

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, "Копие kp8", "kp8-kopie",
                sku: "KP8-NOV", cena: 650.00m, nalichnost: 11, kopieOt: original));

        var variant = Assert.Single(await VariantiteAsync(klient, kopie.Id));

        Assert.Equal("KP8-NOV", variant.Sku);
        Assert.Equal(650.00m, variant.Price);
        Assert.Equal(11, variant.Stock);
        Assert.Equal(599.00m, variant.SalePrice);
        Assert.Equal(PalenProdukt.PromociyaDo, variant.SaleEndsAt);
        Assert.Equal(6, variant.PackSize);
        Assert.Equal(5, variant.LowStockThreshold);
    }

    // --- Откази -------------------------------------------------------------

    [Fact]
    public async Task Lipsvasht_original_i_original_v_koshcheto_se_otkazvat()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("kp9");
        var original = await klient.ProduktAsync(osnova, "Изхвърлен kp9", "kp9-original");

        await klient.PremestiVKoshchetoAsync(original.Id);

        foreach (var otKogo in new[] { original.Id, Guid.CreateVersion7() })
        {
            await OtkazvaAsync(
                klient,
                ProduktPomoshtnitsi.TyaloNaProdukt(osnova, "Копие kp9", "kp9-kopie", kopieOt: otKogo),
                HttpStatusCode.BadRequest,
                "product.copy_source_not_found");
        }

        await NyamaGoAsync(klient, "kp9-kopie");
    }

    [Theory]
    [InlineData(599.00)]
    [InlineData(500.00)]
    [InlineData(null)]
    public async Task Promociya_koyato_ne_e_pod_novata_cena_se_otkazva(double? novaCena)
    {
        var prefiks = $"kp10{(novaCena is null ? "n" : ((int)novaCena).ToString())}";
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (osnova, original) = await SPromociyaAsync(klient, prefiks, promociya: 599.00m);

        var problem = await OtkazvaAsync(
            klient,
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, $"Копие {prefiks}", $"{prefiks}-kopie",
                cena: (decimal?)novaCena, kopieOt: original),
            HttpStatusCode.BadRequest,
            "product.copy_sale_price");

        // Двете числа: без тях човекът не знае кое от тях да смени.
        Assert.Contains("599,00", problem.Title);
        Assert.Contains($"{novaCena ?? 0:0}", problem.Title);

        await NyamaGoAsync(klient, $"{prefiks}-kopie");
    }

    [Fact]
    public async Task Zaet_adres_i_nomer_se_otkazvat_kakto_pri_nov()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("kp11");
        var original = await klient.ProduktAsync(osnova, "Оригинал kp11", "kp11-original", "KP11-1");

        await OtkazvaAsync(
            klient,
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, "Копие kp11", "kp11-original", kopieOt: original.Id),
            HttpStatusCode.Conflict,
            "taxonomy.slug_taken");
        await OtkazvaAsync(
            klient,
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, "Копие kp11", "kp11-kopie", sku: "KP11-1", kopieOt: original.Id),
            HttpStatusCode.Conflict,
            "product.sku_taken");

        await NyamaGoAsync(klient, "kp11-kopie");
    }

    // --- Помощници ----------------------------------------------------------

    /// <summary>
    /// Пълен продукт с двата си варианта включени. Изключеният не се копира
    /// (Р211) и това се пази в `SingleVariantTests`.
    /// </summary>
    private async Task<PalenProdukt> SDvaVariantaAsync(HttpClient klient, string prefiks)
    {
        var palen = await PalenProdukt.SazdayAsync(klient, prefiks);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(variant => variant.ProductId == palen.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(variant => variant.IsActive, true)));

        return palen with { Varianti = await VariantiteAsync(klient, palen.Id) };
    }

    private static Task<ProduktDetailTyalo> KopirayAsync(
        HttpClient klient,
        PalenProdukt original,
        string ime,
        string slug) =>
        klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                original.Osnova, ime, slug, cena: null, nalichnost: null, kopieOt: original.Id));

    /// <summary>Продукт с един вариант без оси, който е в промоция.</summary>
    private async Task<(ProduktOsnova Osnova, Guid Produkt)> SPromociyaAsync(
        HttpClient klient,
        string prefiks,
        decimal promociya)
    {
        var osnova = await klient.OsnovaAsync(prefiks);
        var produkt = await klient.ProduktAsync(osnova, $"Оригинал {prefiks}", $"{prefiks}-original");

        await klient.ZapishiAsync<VariantTyalo>(
            $"/api/variants/{await _fabrika.VariantNaAsync(produkt.Id)}",
            new
            {
                price = ProduktPomoshtnitsi.Cena,
                salePrice = promociya,
                saleStartsAt = PalenProdukt.PromociyaOt,
                saleEndsAt = PalenProdukt.PromociyaDo,
                stock = 3,
                lowStockThreshold = 5,
                packSize = 6,
                isActive = true,
            });

        return (osnova, produkt.Id);
    }

    private static async Task<ProblemTyalo> OtkazvaAsync(
        HttpClient klient,
        object tyalo,
        HttpStatusCode kod,
        string prichina)
    {
        using var otgovor = await klient.PostAsJsonAsync("/api/products", tyalo);

        Assert.Equal(kod, otgovor.StatusCode);

        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(prichina, problem.Code);

        return problem;
    }

    /// <summary>При отказ не остава нищо: нито в списъка, нито в кошчето.</summary>
    private static async Task NyamaGoAsync(HttpClient klient, string slug)
    {
        Assert.Empty((await klient.TarsiProduktiAsync($"search={slug}")).Items);
        Assert.Empty((await klient.TarsiProduktiAsync($"search={slug}&status=Trashed")).Items);
    }

    private static async Task<SnimkaTyalo[]> GaleriyaAsync(HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<SnimkaTyalo[]>($"/api/products/{produkt}/images"))!;

    private static async Task<VariantTyalo[]> VariantiteAsync(HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<VariantTyalo[]>($"/api/products/{produkt}/variants"))!;

    private static async Task<SavmestimostTyalo> SavmestimostAsync(HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<SavmestimostTyalo>($"/api/products/{produkt}/compatibility"))!;

    /// <summary>Вариантът без онова, което копието нарочно не носи: ид, номер и снимка.</summary>
    private static object Sadarzhanie(VariantTyalo variant) => (
        variant.AxisKey,
        string.Join(',', variant.Axes.Select(os => $"{os.AttributeId}:{os.AttributeValueId}")),
        variant.Price,
        variant.SalePrice,
        variant.SaleStartsAt,
        variant.SaleEndsAt,
        (variant.Stock, variant.LowStockThreshold, variant.PackSize, variant.IsActive));

    private static IEnumerable<object> Sadarzhanie(ProduktSvoystvoTyalo svoystvo) =>
        svoystvo.Values.Select(stoynost => (object)(
            svoystvo.AttributeId,
            svoystvo.IsHighlight,
            stoynost.AttributeValueId,
            stoynost.RawValue));

    /// <summary>Всичко, което API-то показва за оригинала, като текст за сравнение.</summary>
    private static async Task<string> SnimkaNaOriginalaAsync(HttpClient klient, Guid produkt)
    {
        var chasti = new List<string>();

        foreach (var chast in new[] { "", "/images", "/variants", "/specs", "/compatibility" })
        {
            chasti.Add(await klient.GetStringAsync($"/api/products/{produkt}{chast}"));
        }

        // Часът на сървъра (Р202) е различен при всяко четене и не е данни на
        // оригинала.
        return Regex.Replace(string.Join('\n', chasti), "\"serverNow\":\"[^\"]*\"", string.Empty);
    }
}
