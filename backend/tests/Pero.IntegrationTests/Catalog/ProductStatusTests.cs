using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Смяната на статус от лентата и насрочването (Р224, Р225): новата точка
/// `POST /api/products/{id}/status`, фоновата задача и какво вижда магазинът.
///
/// Всеки тест работи със свои продукти, с префикс `ns` (насрочване/статус).
/// Първият е `ns01`, не `ns1`: търсенето по „ns1“ хваща и „ns10“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductStatusTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductStatusTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Менюто на статуса ---------------------------------------------------

    /// <summary>
    /// Пътят на екипа: писането върви в чернова, после „прегледай ме“, после
    /// публикуване. Непълният спира на „Публична“ с изброените липси.
    /// </summary>
    [Fact]
    public async Task Chernova_ochakvashta_publichna_s_lipsite_po_patya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns01");
        var produkt = await SazdayAsync(klient, osnova, "Път ns01", "ns01-pat", "NS01-0001");

        var ochakvasht = await SmeniAsync(klient, produkt.Id, "PendingReview");

        Assert.Equal("PendingReview", ochakvasht.Status);
        Assert.Null(ochakvasht.PublishedAt);

        // Без снимка продуктът е непълен: отказът е 400 `product.incomplete`
        // с липсите по поле, както при `/publish`.
        using var nepalen = await klient.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status", new { status = "Published" });

        Assert.Equal(HttpStatusCode.BadRequest, nepalen.StatusCode);

        var otkaz = await nepalen.ProblemAsync();

        Assert.Equal("product.incomplete", otkaz?.Code);
        Assert.Contains("images", otkaz!.Errors!.Keys);
        Assert.Equal("PendingReview", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);

        // Със снимка минава и `PublishedAt` се слага.
        await DobaviSnimkaAsync(produkt.Id);

        var publikuvan = await SmeniAsync(klient, produkt.Id, "Published");

        Assert.Equal("Published", publikuvan.Status);
        Assert.NotNull(publikuvan.PublishedAt);
    }

    /// <summary>Менюто показва и текущото „Скрит“ — и двата изхода от него работят.</summary>
    [Fact]
    public async Task Skrit_stava_chernova_ili_publichen()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns02");

        var kamChernova = await SazdayAsync(klient, 
            osnova, "Скрит към чернова ns02", "ns02-chernova", "NS02-0001");
        var kamPublichen = await SazdayAsync(klient, 
            osnova, "Скрит към публичен ns02", "ns02-publichen", "NS02-0002");

        foreach (var id in new[] { kamChernova.Id, kamPublichen.Id })
        {
            await _fabrika.PublikuvayAsync(klient, id);

            using var skrivane = await klient.PostAsync($"/api/products/{id}/unpublish", null);

            skrivane.EnsureSuccessStatusCode();
        }

        var chernova = await SmeniAsync(klient, kamChernova.Id, "Draft");
        var publichen = await SmeniAsync(klient, kamPublichen.Id, "Published");

        Assert.Equal("Draft", chernova.Status);
        Assert.Equal("Published", publichen.Status);

        // Датата на първото публикуване се пази и в двете посоки.
        Assert.NotNull(chernova.PublishedAt);
        Assert.NotNull(publichen.PublishedAt);
    }

    [Fact]
    public async Task Izcherpan_stava_chernova()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns03");
        var produkt = await SazdayAsync(klient, osnova, "Изчерпан ns03", "ns03-izcherpan", "NS03-0001");

        // Движение в склада + кошче + изтриване = „Изчерпан“ (Р178): трие се
        // само от кошчето, а историята спира изтриването.
        using var dvizhenie = await klient.PostAsJsonAsync(
            $"/api/stock/{await _fabrika.VariantNaAsync(produkt.Id)}/adjust",
            new { newStock = 9, reason = "Преброяване ns03" });

        dvizhenie.EnsureSuccessStatusCode();
        await klient.PremestiVKoshchetoAsync(produkt.Id);

        using var iztrivane = await klient.DeleteAsync($"/api/products/{produkt.Id}");

        iztrivane.EnsureSuccessStatusCode();
        Assert.Equal("Discontinued", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);

        Assert.Equal("Draft", (await SmeniAsync(klient, produkt.Id, "Draft")).Status);
    }

    [Fact]
    public async Task Koshcheto_otkazva_smyana_na_status()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns04");
        var produkt = await SazdayAsync(klient, osnova, "В кошчето ns04", "ns04-koshche");

        await klient.PremestiVKoshchetoAsync(produkt.Id);

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status", new { status = "Draft" });

        // Както при `/publish`: кошчето не се заобикаля през задната врата.
        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("product.trashed", (await otgovor.ProblemAsync())?.Code);
        Assert.Equal("Trashed", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);
    }

    [Fact]
    public async Task Nepoznat_status_zabranena_cel_i_data_ne_na_myasto_davat_400()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns05");
        var produkt = await SazdayAsync(klient, osnova, "Валидатор ns05", "ns05-validator");

        using var nepoznat = await klient.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status", new { status = "Izmislen" });
        using var zabranen = await klient.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status", new { status = "Hidden" });
        using var bezData = await klient.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status", new { status = "Scheduled" });
        using var izlishnaData = await klient.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status",
            new { status = "Draft", scheduledFor = DateTimeOffset.UtcNow.AddDays(1) });

        Assert.Equal(HttpStatusCode.BadRequest, nepoznat.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, zabranen.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, bezData.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, izlishnaData.StatusCode);
        Assert.Equal("Draft", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);
    }

    [Fact]
    public async Task Redaktorat_ne_smenya_status()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await admin.OsnovaAsync("ns06");
        var produkt = await admin.ProduktAsync(osnova, "Само четене ns06", "ns06-chetene");

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using var otgovor = await redaktor.PostAsJsonAsync(
            $"/api/products/{produkt.Id}/status", new { status = "PendingReview" });

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Povtorniyat_identichen_zapis_ne_menya_nishto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns07");
        var produkt = await SazdayAsync(klient, osnova, "Два пъти ns07", "ns07-dva-pati", "NS07-0001");

        await DobaviSnimkaAsync(produkt.Id);

        var parvo = await SmeniAsync(klient, produkt.Id, "Published");
        var vtoro = await SmeniAsync(klient, produkt.Id, "Published");

        // Същата дата на публикуване — не е публикуван „наново“.
        Assert.Equal(parvo.PublishedAt, vtoro.PublishedAt);
        Assert.Equal(parvo.UpdatedAt, vtoro.UpdatedAt);

        // И при насрочен: същата дата не пише нищо.
        var chas = DateTimeOffset.UtcNow.AddDays(2);
        var skrit = await SazdayAsync(klient, osnova, "Пак ns07", "ns07-pak", "NS07-0002");

        await DobaviSnimkaAsync(skrit.Id);

        var nasrochen = await SmeniAsync(klient, skrit.Id, "Scheduled", chas);
        var pak = await SmeniAsync(klient, skrit.Id, "Scheduled", chas);

        Assert.Equal(nasrochen.ScheduledFor, pak.ScheduledFor);
        Assert.Equal(nasrochen.UpdatedAt, pak.UpdatedAt);
    }

    // --- Насрочването --------------------------------------------------------

    [Fact]
    public async Task Nasrochvane_na_chernova_s_badeshta_data()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns08");
        var produkt = await SazdayAsync(klient, osnova, "Насрочен ns08", "ns08-nasrochen", "NS08-0001");

        await DobaviSnimkaAsync(produkt.Id);

        var chas = DateTimeOffset.UtcNow.AddHours(3);
        var nasrochen = await SmeniAsync(klient, produkt.Id, "Scheduled", chas);

        Assert.Equal("Scheduled", nasrochen.Status);
        Assert.Equal(chas, nasrochen.ScheduledFor);

        // Насрочването не е публикуване: датата „откога го има“ още я няма.
        Assert.Null(nasrochen.PublishedAt);

        // Насрочен → нова дата: позволено, датата просто се сменя.
        var nov = chas.AddHours(2);

        Assert.Equal(nov, (await SmeniAsync(klient, produkt.Id, "Scheduled", nov)).ScheduledFor);

        // Насрочен → чернова: датата се чисти.
        var chernova = await SmeniAsync(klient, produkt.Id, "Draft");

        Assert.Equal("Draft", chernova.Status);
        Assert.Null(chernova.ScheduledFor);
    }

    [Fact]
    public async Task Minala_data_nepalen_produkt_i_publikuvan_otkazvat_nasrochvane()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns09");

        // Минала дата: отказ с текста от заданието.
        var minal = await SazdayAsync(klient, osnova, "Минало ns09", "ns09-minalo", "NS09-0001");

        await DobaviSnimkaAsync(minal.Id);

        using var minala = await klient.PostAsJsonAsync(
            $"/api/products/{minal.Id}/status",
            new { status = "Scheduled", scheduledFor = DateTimeOffset.UtcNow.AddMinutes(-5) });

        Assert.Equal(HttpStatusCode.BadRequest, minala.StatusCode);

        var otkazMinala = await minala.ProblemAsync();

        Assert.Equal("product.schedule_in_past", otkazMinala?.Code);
        Assert.Equal("Не може да се избере такава дата.", otkazMinala?.Title);

        // Непълен продукт: проверката за пълнота минава ОЩЕ ПРИ НАСРОЧВАНЕТО.
        var nepalen = await SazdayAsync(klient, osnova, "Непълен ns09", "ns09-nepalen", "NS09-0002");

        using var bezSnimka = await klient.PostAsJsonAsync(
            $"/api/products/{nepalen.Id}/status",
            new { status = "Scheduled", scheduledFor = DateTimeOffset.UtcNow.AddHours(1) });

        Assert.Equal(HttpStatusCode.BadRequest, bezSnimka.StatusCode);

        var otkazNepalen = await bezSnimka.ProblemAsync();

        Assert.Equal("product.incomplete", otkazNepalen?.Code);
        Assert.Contains("images", otkazNepalen!.Errors!.Keys);

        // Публикуваният не се насрочва.
        var publikuvan = await SazdayAsync(klient, osnova, "Навън ns09", "ns09-navan", "NS09-0003");

        await _fabrika.PublikuvayAsync(klient, publikuvan.Id);

        using var veche = await klient.PostAsJsonAsync(
            $"/api/products/{publikuvan.Id}/status",
            new { status = "Scheduled", scheduledFor = DateTimeOffset.UtcNow.AddHours(1) });

        Assert.Equal(HttpStatusCode.BadRequest, veche.StatusCode);
        Assert.Equal("product.already_published", (await veche.ProblemAsync())?.Code);

        // Никой от тримата не е мръднал.
        Assert.Equal("Draft", (await klient.ProchetiProduktaAsync(minal.Id)).Status);
        Assert.Equal("Draft", (await klient.ProchetiProduktaAsync(nepalen.Id)).Status);
        Assert.Equal("Published", (await klient.ProchetiProduktaAsync(publikuvan.Id)).Status);
    }

    // --- Фоновата задача -----------------------------------------------------

    /// <summary>
    /// Узрелият се публикува с `PublishedAt` в мига на публикуването; ранният
    /// не се пипа. Датата в миналото влиза през услугата с бъдеща дата и после
    /// се подменя в базата: часовникът на сървъра не се мести.
    /// </summary>
    [Fact]
    public async Task Jobat_publikuva_uzreliya_i_ne_pipa_ranniya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns10");
        var uzryal = await SazdayAsync(klient, osnova, "Узрял ns10", "ns10-uzryal", "NS10-0001");
        var ranen = await SazdayAsync(klient, osnova, "Ранен ns10", "ns10-ranen", "NS10-0002");

        await DobaviSnimkaAsync(uzryal.Id);
        await DobaviSnimkaAsync(ranen.Id);

        var nasrochenoZa = DateTimeOffset.UtcNow.AddHours(1);

        await SmeniAsync(klient, uzryal.Id, "Scheduled", nasrochenoZa);
        await SmeniAsync(klient, ranen.Id, "Scheduled", DateTimeOffset.UtcNow.AddDays(3));

        await VBazataNazadAsync(uzryal.Id, TimeSpan.FromMinutes(90));

        var predi = DateTimeOffset.UtcNow;
        var publikuvani = await PusniZadachataAsync();

        Assert.Equal(1, publikuvani);

        var sled = await klient.ProchetiProduktaAsync(uzryal.Id);

        Assert.Equal("Published", sled.Status);
        Assert.Null(sled.ScheduledFor);

        // Мигът на публикуването, не на насрочването.
        Assert.NotNull(sled.PublishedAt);
        Assert.True(sled.PublishedAt >= predi.AddMinutes(-1));

        var oshte = await klient.ProchetiProduktaAsync(ranen.Id);

        Assert.Equal("Scheduled", oshte.Status);
        Assert.NotNull(oshte.ScheduledFor);

        // И в магазина е: целта на насрочването.
        var posetitel = await _fabrika.KlientAsync();

        using var stranica = await posetitel.GetAsync("/api/catalog/product/ns10-uzryal");

        Assert.Equal(HttpStatusCode.OK, stranica.StatusCode);
    }

    /// <summary>Станалият непълен след насрочването се връща в чернова, не гърми.</summary>
    [Fact]
    public async Task Jobat_vrashta_v_chernova_stanaliya_nepalen()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns11");
        var produkt = await SazdayAsync(klient, osnova, "Окълцан ns11", "ns11-okaltsan", "NS11-0001");

        await DobaviSnimkaAsync(produkt.Id);
        await SmeniAsync(klient, produkt.Id, "Scheduled", DateTimeOffset.UtcNow.AddHours(1));

        // Някой маха снимката, докато продуктът чака часа си.
        await _fabrika.VBazataAsync(async baza =>
            await baza.ProductImages
                .Where(snimka => snimka.ProductId == produkt.Id)
                .ExecuteDeleteAsync());

        await VBazataNazadAsync(produkt.Id, TimeSpan.FromMinutes(90));

        Assert.Equal(0, await PusniZadachataAsync());

        var sled = await klient.ProchetiProduktaAsync(produkt.Id);

        Assert.Equal("Draft", sled.Status);
        Assert.Null(sled.ScheduledFor);
        Assert.Null(sled.PublishedAt);
    }

    // --- Броячите и списъкът -------------------------------------------------

    [Fact]
    public async Task Broyachite_broyat_novite_sastoyaniya_i_all_gi_vklyuchva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns12");
        var predi = await BroyachiAsync(klient);

        var ochakvasht = await SazdayAsync(klient, osnova, "Чака ns12", "ns12-chaka", "NS12-0001");
        var nasrochen = await SazdayAsync(klient, osnova, "Утре ns12", "ns12-utre", "NS12-0002");

        await DobaviSnimkaAsync(nasrochen.Id);
        await SmeniAsync(klient, ochakvasht.Id, "PendingReview");
        await SmeniAsync(klient, nasrochen.Id, "Scheduled", DateTimeOffset.UtcNow.AddDays(1));

        Assert.Equal(
            predi with
            {
                All = predi.All + 2,
                PendingReview = predi.PendingReview + 1,
                Scheduled = predi.Scheduled + 1,
            },
            await BroyachiAsync(klient));

        // Списъкът на панела ги дава по status, както останалите състояния.
        var ochakvashti = await klient.TarsiProduktiAsync("search=ns12&status=PendingReview");
        var nasrocheni = await klient.TarsiProduktiAsync("search=ns12&status=Scheduled");

        Assert.Equal(ochakvasht.Id, Assert.Single(ochakvashti.Items).Id);
        Assert.Equal(nasrochen.Id, Assert.Single(nasrocheni.Items).Id);
    }

    // --- Магазинът -----------------------------------------------------------

    [Fact]
    public async Task Magazinat_ne_vizhda_ochakvasht_i_nasrochen()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns13");
        var ochakvasht = await SazdayAsync(klient, 
            osnova, "Очакващ ns13", "ns13-ochakvasht", "NS13-0001");
        var nasrochen = await SazdayAsync(klient, 
            osnova, "Насрочен ns13", "ns13-nasrochen", "NS13-0002");

        await DobaviSnimkaAsync(ochakvasht.Id);
        await DobaviSnimkaAsync(nasrochen.Id);
        await SmeniAsync(klient, ochakvasht.Id, "PendingReview");
        await SmeniAsync(klient, nasrochen.Id, "Scheduled", DateTimeOffset.UtcNow.AddDays(1));

        var posetitel = await _fabrika.KlientAsync();

        // Търсенето мълчи и за двата.
        using var tarsene = await posetitel.GetAsync("/api/catalog/search?q=ns13");

        Assert.Equal(HttpStatusCode.OK, tarsene.StatusCode);

        var namereno = await tarsene.Content.ReadFromJsonAsync<KatalogStranicaTyalo>();

        Assert.Empty(namereno!.Items);

        // Каталогът на категорията също.
        using var kategoriya = await posetitel.GetAsync("/api/catalog/category/ns13-kategoriya");

        Assert.Equal(HttpStatusCode.OK, kategoriya.StatusCode);
        Assert.Empty((await kategoriya.Content.ReadFromJsonAsync<KatalogStranicaTyalo>())!.Items);

        // Страниците: никога непубликуваният е 404, не 410.
        using var stranicaOchakvasht = await posetitel.GetAsync(
            "/api/catalog/product/ns13-ochakvasht");
        using var stranicaNasrochen = await posetitel.GetAsync(
            "/api/catalog/product/ns13-nasrochen");

        Assert.Equal(HttpStatusCode.NotFound, stranicaOchakvasht.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, stranicaNasrochen.StatusCode);
    }

    /// <summary>
    /// Бивш публикуван, върнат в „Очакваща преглед“: адресът е бил в индекса,
    /// значи 410 — както кошчето (Р224).
    /// </summary>
    [Fact]
    public async Task Bivsh_publikuvan_v_ochakvashta_dava_410()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("ns14");
        var produkt = await SazdayAsync(klient, osnova, "Бил навън ns14", "ns14-bil", "NS14-0001");

        await _fabrika.PublikuvayAsync(klient, produkt.Id);
        await SmeniAsync(klient, produkt.Id, "PendingReview");

        var posetitel = await _fabrika.KlientAsync();

        using var stranica = await posetitel.GetAsync("/api/catalog/product/ns14-bil");

        Assert.Equal(HttpStatusCode.Gone, stranica.StatusCode);
    }

    // --- Помощници -----------------------------------------------------------

    private sealed record BroyachiTyalo(
        int All,
        int Published,
        int Drafts,
        int Hidden,
        int Discontinued,
        int Trashed,
        int PendingReview,
        int Scheduled);

    private static async Task<BroyachiTyalo> BroyachiAsync(HttpClient klient) =>
        (await klient.GetFromJsonAsync<BroyachiTyalo>("/api/products/counts"))!;

    /// <summary>
    /// Със свое кратко описание: подразбиращото се носи „Писалка“, а то влиза
    /// в търсенето на магазина и десетки такива продукти избутват сцената на
    /// `CatalogSearchTests` от първата страница.
    /// </summary>
    private static Task<ProduktDetailTyalo> SazdayAsync(
        HttpClient klient,
        ProduktOsnova osnova,
        string ime,
        string slug,
        string? sku = null) =>
        klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, ime, slug, sku, kratko: $"Акцент {slug}: злато и лак."));

    private static async Task<ProduktDetailTyalo> SmeniAsync(
        HttpClient klient,
        Guid id,
        string status,
        DateTimeOffset? chas = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/products/{id}/status", new { status, scheduledFor = chas });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>())!;
    }

    /// <summary>Снимка направо в базата, както в <see cref="ProduktPomoshtnitsi"/>.</summary>
    private Task DobaviSnimkaAsync(Guid produkt) =>
        _fabrika.VBazataAsync(async baza =>
        {
            baza.ProductImages.Add(new Pero.Domain.Catalog.ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt,
                MediaAssetId = Guid.CreateVersion7(),
                SortOrder = 0,
                Role = Pero.Domain.Catalog.ProductImageRole.Main,
            });

            return await baza.SaveChangesAsync();
        });

    /// <summary>
    /// Мести насрочения час назад направо в базата: датата е влязла през
    /// услугата като бъдеща, а часовникът на сървъра не се мести.
    /// </summary>
    private Task VBazataNazadAsync(Guid produkt, TimeSpan nazad)
    {
        var minalo = DateTimeOffset.UtcNow - nazad;

        return _fabrika.VBazataAsync(baza =>
            baza.Products
                .Where(red => red.Id == produkt)
                .ExecuteUpdateAsync(red =>
                    red.SetProperty(zapis => zapis.ScheduledFor, minalo)));
    }

    /// <summary>Логиката на задачата, без Hangfire — както я вика и самата тя.</summary>
    private Task<int> PusniZadachataAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<IProductService>().PublishDueScheduledAsync());
}
