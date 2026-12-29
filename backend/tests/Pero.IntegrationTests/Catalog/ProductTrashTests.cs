using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Stock;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Кошчето за продукти и броячите (Р173).
///
/// Предметът е двоен: продуктът се пази цял и може да се върне, а докато е в
/// кошчето, не излиза никъде — нито в панела, нито в магазина, нито в склада.
///
/// Всеки тест работи със свои продукти, с префикс `ks`. Общите сцени не се
/// пипат: преместен оттам продукт би съборил чужд тест. Първият префикс е
/// `ks01`, а не `ks1`: търсенето по „ks1“ хваща и „ks10“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductTrashTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductTrashTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Преместване --------------------------------------------------------

    [Fact]
    public async Task Premestenite_izlizat_samo_pri_status_Trashed()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks01");
        var parvi = await SazdayAsync(klient, osnova, "Първи ks01", "ks01-parvi");
        var vtori = await SazdayAsync(klient, osnova, "Втори ks01", "ks01-vtori");

        var rezultat = await PremestiAsync(klient, parvi.Id, vtori.Id);

        Assert.Equal(new RezultatTyalo(Moved: 2, Skipped: 0), rezultat);

        var bezStatus = await TarsiAsync(klient, $"categoryId={osnova.Kategoriya}");
        var poIme = await TarsiAsync(klient, "search=ks01");
        var vKoshcheto = await TarsiAsync(klient, "search=ks01&status=Trashed");

        Assert.Empty(bezStatus.Items);
        Assert.Equal(0, bezStatus.Total);
        Assert.Empty(poIme.Items);
        Assert.Equal(
            new[] { parvi.Id, vtori.Id }.Order(),
            vKoshcheto.Items.Select(red => red.Id).Order());
        Assert.All(vKoshcheto.Items, red => Assert.Equal("Trashed", red.Status));
    }

    [Fact]
    public async Task Status_Trashed_dava_samo_koshcheto()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks2");
        var ostava = await SazdayAsync(klient, osnova, "Остава ks2", "ks2-ostava");
        var otiva = await SazdayAsync(klient, osnova, "Отива ks2", "ks2-otiva");

        await PremestiAsync(klient, otiva.Id);

        var bezStatus = await TarsiAsync(klient, "search=ks2");
        var vKoshcheto = await TarsiAsync(klient, "search=ks2&status=Trashed");

        Assert.Equal(ostava.Id, Assert.Single(bezStatus.Items).Id);
        Assert.Equal(otiva.Id, Assert.Single(vKoshcheto.Items).Id);
    }

    /// <summary>
    /// Двама служители може да чистят един и същ списък: онова, което другият
    /// вече е преместил, се прескача, а не проваля цялата заявка.
    /// </summary>
    [Fact]
    public async Task Premesteni_nepoznati_i_povtoreni_ne_provalyat_zayavkata()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks3");
        var nov = await SazdayAsync(klient, osnova, "Нов ks3", "ks3-nov");
        var prediTova = await SazdayAsync(klient, osnova, "Преди това ks3", "ks3-predi");

        await PremestiAsync(klient, prediTova.Id);

        var rezultat = await PremestiAsync(
            klient, nov.Id, prediTova.Id, Guid.CreateVersion7(), nov.Id);

        Assert.Equal(new RezultatTyalo(Moved: 1, Skipped: 2), rezultat);
        Assert.Equal("Trashed", (await ProchetiAsync(klient, nov.Id)).Status);
    }

    [Fact]
    public async Task Prazen_lipsvasht_i_tvarde_dalag_spisak_dava_400()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        var mnogo = Enumerable
            .Range(0, CatalogLimits.RedoveNaStranicaVPanela + 1)
            .Select(_ => Guid.CreateVersion7())
            .ToArray();

        using var prazen = await klient.PostAsJsonAsync(
            "/api/products/trash", new { ids = Array.Empty<Guid>() });
        using var lipsvasht = await klient.PostAsJsonAsync("/api/products/trash", new { });
        using var dalag = await klient.PostAsJsonAsync("/api/products/trash", new { ids = mnogo });

        Assert.Equal(HttpStatusCode.BadRequest, prazen.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, lipsvasht.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, dalag.StatusCode);
    }

    /// <summary>Таванът е включително: точно двеста минават, както и редовете на страница.</summary>
    [Fact]
    public async Task Tochno_dvesta_ida_minavat()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        var nepoznati = Enumerable
            .Range(0, CatalogLimits.RedoveNaStranicaVPanela)
            .Select(_ => Guid.CreateVersion7())
            .ToArray();

        var rezultat = await PremestiAsync(klient, nepoznati);

        Assert.Equal(new RezultatTyalo(Moved: 0, Skipped: 200), rezultat);
    }

    // --- Права --------------------------------------------------------------

    [Fact]
    public async Task Bez_vhod_i_trite_tochki_davat_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var broyachi = await klient.GetAsync("/api/products/counts");
        using var premestvane = await klient.PostAsJsonAsync(
            "/api/products/trash", new { ids = new[] { Guid.CreateVersion7() } });
        using var vrashtane = await klient.PostAsync(
            $"/api/products/{Guid.CreateVersion7()}/restore", null);

        Assert.Equal(HttpStatusCode.Unauthorized, broyachi.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, premestvane.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, vrashtane.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_vizhda_broyachite_no_ne_mesti_i_ne_vrashta()
    {
        var klient = await KatoAsync(PeroApiFactory.RedaktorImeyl);

        using var broyachi = await klient.GetAsync("/api/products/counts");
        using var premestvane = await klient.PostAsJsonAsync(
            "/api/products/trash", new { ids = new[] { Guid.CreateVersion7() } });
        using var vrashtane = await klient.PostAsync(
            $"/api/products/{Guid.CreateVersion7()}/restore", null);

        Assert.Equal(HttpStatusCode.OK, broyachi.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, premestvane.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, vrashtane.StatusCode);
    }

    // --- Магазинът: 410 или 404 ---------------------------------------------

    /// <summary>
    /// Адресът е бил в индекса, значи отговорът е 410 (Р41, Р79). И страницата
    /// към него носи алтернативи: посетителят идва от стара връзка.
    /// </summary>
    [Fact]
    public async Task Publikuvan_i_posle_premesten_dava_410_s_alternativi()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks4");
        var produkt = await SazdayAsync(klient, osnova, "Бил в продажба ks4", "ks4-bil", "KS4-0001");
        var drug = await SazdayAsync(klient, osnova, "Алтернатива ks4", "ks4-drug", "KS4-0002");

        await PublikuvayAsync(klient, produkt.Id);
        await PublikuvayAsync(klient, drug.Id);
        await PremestiAsync(klient, produkt.Id);

        var posetitel = await _fabrika.KlientAsync();

        using var api = await posetitel.GetAsync("/api/catalog/product/ks4-bil");
        using var stranica = await posetitel.GetAsync("/produkt/ks4-bil");

        Assert.Equal(HttpStatusCode.Gone, api.StatusCode);
        Assert.Equal("catalog.product_withdrawn", (await api.ProblemAsync())?.Code);

        Assert.Equal(HttpStatusCode.Gone, stranica.StatusCode);
        Assert.Contains("/produkt/ks4-drug", await stranica.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Никога непубликуван продукт не е имал адрес в индекса: 410 би казало
    /// „беше тук“ за нещо, което не е било.
    /// </summary>
    [Fact]
    public async Task Chernova_i_posle_premestena_dava_404()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks5");
        var produkt = await SazdayAsync(klient, osnova, "Само чернова ks5", "ks5-chernova");

        await PremestiAsync(klient, produkt.Id);

        var posetitel = await _fabrika.KlientAsync();

        using var api = await posetitel.GetAsync("/api/catalog/product/ks5-chernova");
        using var stranica = await posetitel.GetAsync("/produkt/ks5-chernova");

        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.Equal("catalog.product_not_found", (await api.ProblemAsync())?.Code);
        Assert.Equal(HttpStatusCode.NotFound, stranica.StatusCode);
    }

    // --- Връщане ------------------------------------------------------------

    [Fact]
    public async Task Varnatiyat_stava_chernova_sas_sashtata_data_na_publikuvane()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks6");
        var produkt = await SazdayAsync(klient, osnova, "За връщане ks6", "ks6-vrashtane", "KS6-0001");
        var publikuvan = await PublikuvayAsync(klient, produkt.Id);

        await PremestiAsync(klient, produkt.Id);

        using var otgovor = await klient.PostAsync($"/api/products/{produkt.Id}/restore", null);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var varnat = await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>();

        // Чернова, не „публикуван“: в магазина се стига само през проверката
        // за пълнота (Р42).
        Assert.Equal("Draft", varnat?.Status);
        Assert.NotNull(publikuvan.PublishedAt);
        Assert.Equal(publikuvan.PublishedAt, varnat?.PublishedAt);

        // Пак е в списъка на панела, а черновата се отваря както досега.
        Assert.Equal(produkt.Id, Assert.Single((await TarsiAsync(klient, "search=ks6")).Items).Id);

        using var stranica = await klient.GetAsync("/api/catalog/product/ks6-vrashtane");

        Assert.Equal(HttpStatusCode.OK, stranica.StatusCode);
    }

    [Fact]
    public async Task Vrashtane_na_neshto_izvan_koshcheto_se_otkazva()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks7");
        var produkt = await SazdayAsync(klient, osnova, "Два пъти ks7", "ks7-dva-pati");

        await PremestiAsync(klient, produkt.Id);

        using var parvo = await klient.PostAsync($"/api/products/{produkt.Id}/restore", null);
        using var vtoro = await klient.PostAsync($"/api/products/{produkt.Id}/restore", null);
        using var nepoznat = await klient.PostAsync(
            $"/api/products/{Guid.CreateVersion7()}/restore", null);

        Assert.Equal(HttpStatusCode.OK, parvo.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, vtoro.StatusCode);
        Assert.Equal("product.not_trashed", (await vtoro.ProblemAsync())?.Code);
        Assert.Equal(HttpStatusCode.NotFound, nepoznat.StatusCode);
        Assert.Equal("product.not_found", (await nepoznat.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Целият път на служителя (Р176): върнатият е при черновите, редактира се и
    /// след публикуване пак е в продажба, с новото име и със старата дата.
    /// </summary>
    [Fact]
    public async Task Varnatiyat_se_redaktira_i_pak_se_publikuva()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks15");
        var produkt = await SazdayAsync(klient, osnova, "Преди ks15", "ks15-pat", "KS15-0001");
        var parvoto = await PublikuvayAsync(klient, produkt.Id);

        await PremestiAsync(klient, produkt.Id);

        using var vrashtane = await klient.PostAsync($"/api/products/{produkt.Id}/restore", null);

        Assert.Equal(HttpStatusCode.OK, vrashtane.StatusCode);

        var priChernovite = await TarsiAsync(klient, "search=ks15&status=Draft");

        Assert.Equal(produkt.Id, Assert.Single(priChernovite.Items).Id);
        Assert.Empty((await TarsiAsync(klient, "search=ks15&status=Published")).Items);

        using var promyana = await klient.PutAsJsonAsync(
            $"/api/products/{produkt.Id}", Tyalo(osnova, "След ks15", "ks15-pat"));

        Assert.Equal(HttpStatusCode.OK, promyana.StatusCode);

        // Направо през API-то, а не с помощника: той добавя снимка, а тук трябва
        // да стига онази отпреди кошчето.
        using var publikuvane = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.OK, publikuvane.StatusCode);

        var publikuvan = Assert.Single(
            (await TarsiAsync(klient, "search=ks15&status=Published")).Items);

        Assert.Equal(produkt.Id, publikuvan.Id);
        Assert.Equal("След ks15", publikuvan.Name);
        Assert.Empty((await TarsiAsync(klient, "search=ks15&status=Draft")).Items);

        Assert.NotNull(parvoto.PublishedAt);
        Assert.Equal(parvoto.PublishedAt, (await ProchetiAsync(klient, produkt.Id)).PublishedAt);
    }

    // --- Кошчето не се заобикаля --------------------------------------------

    /// <summary>
    /// Публикуване и скриване сменят състоянието, тоест вадят продукта от
    /// кошчето през задната врата. `PUT` не го сменя, затова остава разрешен.
    /// </summary>
    [Fact]
    public async Task V_koshcheto_ne_se_publikuva_i_ne_se_skriva_no_se_redaktira()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks8");
        var produkt = await SazdayAsync(klient, osnova, "Заключен ks8", "ks8-zaklyuchen", "KS8-0001");

        // Пълен продукт: иначе публикуването би отказало заради липсите и
        // тестът нямаше да провери кошчето.
        await PublikuvayAsync(klient, produkt.Id);
        await PremestiAsync(klient, produkt.Id);

        using var publikuvane = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.Conflict, publikuvane.StatusCode);

        var otkaz = await publikuvane.ProblemAsync();

        Assert.Equal("product.trashed", otkaz?.Code);
        Assert.Equal("Продуктът е в кошчето. Върни го, преди да го променяш.", otkaz?.Title);
        Assert.Equal("Trashed", (await ProchetiAsync(klient, produkt.Id)).Status);

        using var skrivane = await klient.PostAsync($"/api/products/{produkt.Id}/unpublish", null);

        Assert.Equal(HttpStatusCode.Conflict, skrivane.StatusCode);
        Assert.Equal("product.trashed", (await skrivane.ProblemAsync())?.Code);
        Assert.Equal("Trashed", (await ProchetiAsync(klient, produkt.Id)).Status);

        using var promyana = await klient.PutAsJsonAsync(
            $"/api/products/{produkt.Id}",
            Tyalo(osnova, "Преименуван ks8", "ks8-zaklyuchen"));

        Assert.Equal(HttpStatusCode.OK, promyana.StatusCode);

        var sled = await ProchetiAsync(klient, produkt.Id);

        Assert.Equal("Преименуван ks8", sled.Name);
        Assert.Equal("Trashed", sled.Status);
    }

    // --- Зает адрес и номер -------------------------------------------------

    /// <summary>
    /// Без тази дума служителят търси в списъка продукт, който не вижда.
    /// </summary>
    [Fact]
    public async Task Zaet_adres_ot_koshcheto_se_kazva()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks9");
        var stariyat = await SazdayAsync(klient, osnova, "Държи адреса ks9", "ks9-zaet");
        var drug = await SazdayAsync(klient, osnova, "Друг ks9", "ks9-drug");

        using var prediKoshcheto = await klient.PostAsJsonAsync(
            "/api/products", Tyalo(osnova, "Нов ks9", "ks9-zaet"));

        await PremestiAsync(klient, stariyat.Id);

        using var sazdavane = await klient.PostAsJsonAsync(
            "/api/products", Tyalo(osnova, "Нов ks9", "ks9-zaet"));
        using var promyana = await klient.PutAsJsonAsync(
            $"/api/products/{drug.Id}", Tyalo(osnova, "Друг ks9", "ks9-zaet"));

        // Докато продуктът се вижда в списъка, текстът остава старият.
        await OtkazAsync(prediKoshcheto, "taxonomy.slug_taken", koshche: false);
        await OtkazAsync(promyana, "taxonomy.slug_taken", koshche: true);

        var otkaz = await OtkazAsync(sazdavane, "taxonomy.slug_taken", koshche: true);

        Assert.Equal(
            "Адресът „ks9-zaet“ е зает от продукт в кошчето. Върни го или избери друг адрес.",
            otkaz.Title);
    }

    [Fact]
    public async Task Zaet_nomer_ot_koshcheto_se_kazva_i_pri_produkt_i_pri_variant()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks10");
        var stariyat = await SazdayAsync(
            klient, osnova, "Държи номера ks10", "ks10-zaet", "KS10-0001");
        var drug = await SazdayAsync(klient, osnova, "Друг ks10", "ks10-drug");
        var negoviyatVariant = await VariantNaAsync(drug.Id);

        var sasZaetNomer = new
        {
            sku = "KS10-0001",
            price = 10m,
            stock = 1,
            isActive = true,
        };

        using var prediKoshcheto = await klient.PutAsJsonAsync(
            $"/api/variants/{negoviyatVariant}", sasZaetNomer);

        await PremestiAsync(klient, stariyat.Id);

        using var produkt = await klient.PostAsJsonAsync(
            "/api/products", Tyalo(osnova, "Нов ks10", "ks10-nov", "KS10-0001"));
        using var variant = await klient.PutAsJsonAsync(
            $"/api/variants/{negoviyatVariant}", sasZaetNomer);

        await OtkazAsync(prediKoshcheto, "product.sku_taken", koshche: false);

        var otkazProdukt = await OtkazAsync(produkt, "product.sku_taken", koshche: true);
        var otkazVariant = await OtkazAsync(variant, "product.sku_taken", koshche: true);

        Assert.Equal(
            "Артикулният номер „KS10-0001“ е зает от продукт в кошчето."
                + " Върни го или избери друг номер.",
            otkazProdukt.Title);
        Assert.Equal(otkazProdukt.Title, otkazVariant.Title);
    }

    // --- Броячите -----------------------------------------------------------

    /// <summary>
    /// Сравнява се преди и след, защото базата е обща за всички тестове:
    /// точно число тук би зависело от реда, в който са минали.
    /// </summary>
    [Fact]
    public async Task Broyachite_sledvat_sastoyanieto()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks11");
        var predi = await BroyachiAsync(klient);

        var produkt = await SazdayAsync(klient, osnova, "Броен ks11", "ks11-broen", "KS11-0001");

        Assert.Equal(
            predi with { All = predi.All + 1, Drafts = predi.Drafts + 1 },
            await BroyachiAsync(klient));

        await PublikuvayAsync(klient, produkt.Id);

        Assert.Equal(
            predi with { All = predi.All + 1, Published = predi.Published + 1 },
            await BroyachiAsync(klient));

        using var skrivane = await klient.PostAsync($"/api/products/{produkt.Id}/unpublish", null);

        skrivane.EnsureSuccessStatusCode();

        // Скритият е свален от продажба, но е в „Всички“: той си е в списъка.
        Assert.Equal(
            predi with { All = predi.All + 1, Hidden = predi.Hidden + 1 },
            await BroyachiAsync(klient));

        await PremestiAsync(klient, produkt.Id);

        Assert.Equal(predi with { Trashed = predi.Trashed + 1 }, await BroyachiAsync(klient));

        // С движение в склада изтриването го мести при изчерпаните (Р178), а те
        // пак са в „Всички“.
        await KorigirayAsync(klient, produkt.Id);

        using var iztrivane = await klient.DeleteAsync($"/api/products/{produkt.Id}");

        iztrivane.EnsureSuccessStatusCode();

        Assert.Equal(
            predi with { All = predi.All + 1, Discontinued = predi.Discontinued + 1 },
            await BroyachiAsync(klient));
    }

    // --- Дневникът ----------------------------------------------------------

    [Fact]
    public async Task Vseki_premesten_ima_svoy_red_v_dnevnika_sas_sluzhitelya()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(admin, "ks12");
        var parvi = await SazdayAsync(admin, osnova, "Първи ks12", "ks12-parvi");
        var vtori = await SazdayAsync(admin, osnova, "Втори ks12", "ks12-vtori");

        var upravitel = await KatoAsync(PeroApiFactory.UpravitelImeyl);

        await PremestiAsync(upravitel, parvi.Id, vtori.Id);

        var zaParviya = await RedoveVDnevnikaAsync(admin, parvi.Id);
        var zaVtoriya = await RedoveVDnevnikaAsync(admin, vtori.Id);

        var redParvi = Assert.Single(zaParviya);
        var redVtori = Assert.Single(zaVtoriya);

        Assert.Equal(PeroApiFactory.UpravitelImeyl, redParvi.UserEmail);
        Assert.Equal(PeroApiFactory.UpravitelImeyl, redVtori.UserEmail);
        Assert.Contains("Status", redParvi.Changes ?? string.Empty, StringComparison.Ordinal);

        // Един запис в базата за цялата заявка: часът се взема веднъж на
        // `SaveChangesAsync`, значи два записа биха имали два часа.
        Assert.Equal(redParvi.OccurredAt, redVtori.OccurredAt);
    }

    // --- Складът и количката ------------------------------------------------

    [Fact]
    public async Task Premesteniyat_lipsva_v_sklada_i_v_niskata_nalichnost()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(klient, "ks13");
        var produkt = await SazdayAsync(klient, osnova, "На привършване ks13", "ks13-sklad", "KS13-0001");

        await SlozhiPragAsync(produkt.Id, 5);

        // Преди преместването редът е там — иначе тестът би минал и при празен
        // склад.
        Assert.Single((await SkladAsync(klient, "ks13")).Items);
        Assert.Contains(await NiskaNalichnostAsync(klient), red => red.Sku == "KS13-0001");

        await PremestiAsync(klient, produkt.Id);

        var sklad = await SkladAsync(klient, "ks13");

        Assert.Empty(sklad.Items);
        Assert.Equal(0, sklad.Total);
        Assert.DoesNotContain(await NiskaNalichnostAsync(klient), red => red.Sku == "KS13-0001");
    }

    /// <summary>
    /// Р104: редът остава видим, защото човекът помни, че го е сложил, но не
    /// влиза в сумата.
    /// </summary>
    [Fact]
    public async Task Red_s_premesten_produkt_e_nedostapen_i_izvan_sumata()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await OsnovaAsync(admin, "ks14");
        var otiva = await SazdayAsync(admin, osnova, "Отива ks14", "ks14-otiva", "KS14-0001");
        var ostava = await SazdayAsync(admin, osnova, "Остава ks14", "ks14-ostava", "KS14-0002");

        await PublikuvayAsync(admin, otiva.Id);
        await PublikuvayAsync(admin, ostava.Id);

        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();

        await DobaviAsync(kupuvach, await VariantNaAsync(otiva.Id));

        var predi = await DobaviAsync(kupuvach, await VariantNaAsync(ostava.Id));

        Assert.Equal(2 * Cena, predi.Subtotal);

        await PremestiAsync(admin, otiva.Id);

        var sled = await kupuvach.GetFromJsonAsync<KolichkaTyalo>("/api/cart");

        Assert.NotNull(sled);
        Assert.True(sled.HasUnavailable);
        Assert.False(sled.Items.Single(red => red.ProductId == otiva.Id).Available);
        Assert.True(sled.Items.Single(red => red.ProductId == ostava.Id).Available);
        Assert.Equal(Cena, sled.Subtotal);
    }

    // --- Помощници ----------------------------------------------------------

    private const decimal Cena = 749.00m;

    private sealed record Osnova(Guid Kategoriya, Guid Marka);

    private sealed record RezultatTyalo(int Moved, int Skipped);

    private sealed record BroyachiTyalo(
        int All,
        int Published,
        int Drafts,
        int Hidden,
        int Discontinued,
        int Trashed,
        int PendingReview,
        int Scheduled);

    private sealed record KolichkaTyalo(KolichkaRedTyalo[] Items, decimal Subtotal, bool HasUnavailable);

    private sealed record KolichkaRedTyalo(Guid ProductId, bool Available);

    private async Task<HttpClient> KatoAsync(string imeyl)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    /// <summary>Категория и марка — продукт без тях не съществува.</summary>
    private static async Task<Osnova> OsnovaAsync(HttpClient klient, string prefiks)
    {
        using var kategoriya = await klient.PostAsJsonAsync(
            "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });
        using var marka = await klient.PostAsJsonAsync(
            "/api/brands",
            new { name = $"Марка {prefiks}", slug = $"{prefiks}-marka" });

        Assert.Equal(HttpStatusCode.Created, kategoriya.StatusCode);
        Assert.Equal(HttpStatusCode.Created, marka.StatusCode);

        return new Osnova(
            (await kategoriya.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>())!.Id,
            (await marka.Content.ReadFromJsonAsync<MarkaDetailTyalo>())!.Id);
    }

    /// <summary>Пълно тяло: липсва само снимката, за да може продуктът да се публикува.</summary>
    private static object Tyalo(Osnova osnova, string ime, string slug, string? sku = null) => new
    {
        name = ime,
        slug,
        kind = "Instrument",
        categoryId = osnova.Kategoriya,
        brandId = osnova.Marka,
        shortDescription = "Писалка със златно перо и лакиран корпус.",
        description = "<p>Описание, написано за този магазин.</p>",
        manufacturerName = "Newell Brands",
        manufacturerAddress = "Atlanta, GA, USA",
        euResponsibleName = "Newell Europe",
        euResponsibleAddress = "Hoofddorp, Nederland",
        sku,
        price = Cena,
        stock = 3,
    };

    private static async Task<ProduktDetailTyalo> SazdayAsync(
        HttpClient klient,
        Osnova osnova,
        string ime,
        string slug,
        string? sku = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/products", Tyalo(osnova, ime, slug, sku));

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>())!;
    }

    /// <summary>
    /// Снимката влиза направо през базата, както в <see cref="ProductsTests"/>:
    /// предметът е състоянието, не галерията. Публикуването минава през API-то,
    /// защото то слага `PublishedAt`.
    /// </summary>
    private async Task<ProduktDetailTyalo> PublikuvayAsync(HttpClient klient, Guid id)
    {
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            baza.ProductImages.Add(new ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = id,
                MediaAssetId = Guid.CreateVersion7(),
                SortOrder = 0,
                Role = ProductImageRole.Main,
            });

            await baza.SaveChangesAsync();
        });

        using var otgovor = await klient.PostAsync($"/api/products/{id}/publish", null);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>())!;
    }

    private static async Task<RezultatTyalo> PremestiAsync(HttpClient klient, params Guid[] ida)
    {
        using var otgovor = await klient.PostAsJsonAsync("/api/products/trash", new { ids = ida });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<RezultatTyalo>())!;
    }

    private static async Task<ProduktDetailTyalo> ProchetiAsync(HttpClient klient, Guid id) =>
        (await klient.GetFromJsonAsync<ProduktDetailTyalo>($"/api/products/{id}"))!;

    private static async Task<ProduktStranicaTyalo> TarsiAsync(HttpClient klient, string zapitvane) =>
        (await klient.GetFromJsonAsync<ProduktStranicaTyalo>($"/api/products?{zapitvane}"))!;

    /// <summary>
    /// Сборът се проверява при всяко четене: число в реда със състоянията, което
    /// не излиза, праща служителя да търси продукт, който го няма (Р176).
    /// </summary>
    private static async Task<BroyachiTyalo> BroyachiAsync(HttpClient klient)
    {
        var broyachi = (await klient.GetFromJsonAsync<BroyachiTyalo>("/api/products/counts"))!;

        // „Всички“ е всичко без кошчето — от Р224 и очакващите преглед, и
        // насрочените влизат в сбора.
        Assert.Equal(
            broyachi.All,
            broyachi.Published + broyachi.Drafts + broyachi.Hidden + broyachi.Discontinued
                + broyachi.PendingReview + broyachi.Scheduled);

        return broyachi;
    }

    private static async Task<StockPage> SkladAsync(HttpClient klient, string tarsene) =>
        (await klient.GetFromJsonAsync<StockPage>($"/api/stock?q={tarsene}"))!;

    private static async Task<LowStockRow[]> NiskaNalichnostAsync(HttpClient klient) =>
        (await klient.GetFromJsonAsync<LowStockRow[]>("/api/stock/low"))!;

    private static async Task<AuditRedTyalo[]> RedoveVDnevnikaAsync(HttpClient admin, Guid produkt)
    {
        var deystvie = AuditActions.For(Product.AuditType, AuditActions.Updated);

        var stranica = await admin.GetFromJsonAsync<AuditStranicaTyalo>(
            $"/api/audit?entityType={Product.AuditType}&entityId={produkt}&action={deystvie}");

        return stranica!.Items;
    }

    private static async Task<KolichkaTyalo> DobaviAsync(HttpClient kupuvach, Guid variant)
    {
        using var otgovor = await kupuvach.PostAsJsonAsync(
            "/api/cart/items", new { productVariantId = variant, quantity = 1 });

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;
    }

    private static async Task<ProblemTyalo> OtkazAsync(
        HttpResponseMessage otgovor,
        string kod,
        bool koshche)
    {
        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(kod, problem.Code);
        Assert.Equal(
            koshche,
            (problem.Title ?? string.Empty).Contains("кошчето", StringComparison.Ordinal));

        return problem;
    }

    private Task<Guid> VariantNaAsync(Guid produkt) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .ProductVariants
                .Where(variant => variant.ProductId == produkt)
                .Select(variant => variant.Id)
                .SingleAsync());

    /// <summary>Ръчна корекция: оставя движение в книгата на склада.</summary>
    private async Task KorigirayAsync(HttpClient klient, Guid produkt)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{await VariantNaAsync(produkt)}/adjust",
            new { newStock = 9, reason = "Преброяване" });

        otgovor.EnsureSuccessStatusCode();
    }

    private Task SlozhiPragAsync(Guid produkt, int prag) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var variant = await baza.ProductVariants.SingleAsync(red => red.ProductId == produkt);

            variant.LowStockThreshold = prag;

            await baza.SaveChangesAsync();
        });
}
