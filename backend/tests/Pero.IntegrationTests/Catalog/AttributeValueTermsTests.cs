using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Таблицата „Конфигуриране на термини“ и масовото изтриване на стойности:
/// броят продукти по двата пътя (спецификация и ос на вариант), търсенето,
/// подредбата, описанието и прегледът в списъка на атрибутите. Имената носят
/// представката „trm“ — адресите са общи за тестовата база.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AttributeValueTermsTests
{
    private readonly PeroApiFactory _fabrika;

    public AttributeValueTermsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Broyat_e_unikalni_produkti_po_dvata_patya_bez_koshcheto()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAtributAsync(klient, token, "Цвят trm1", "trm1-cvyat");
        var cherna = await SazdayStoynostAsync(klient, token, atribut.Id, "Черна", "trm1-cherna");
        var sinya = await SazdayStoynostAsync(klient, token, atribut.Id, "Синя", "trm1-sinya");

        var kategoriya = await KategoriyaAsync(klient, token, "Категория trm1");

        // Четири продукта: спецификация, ос, и двете, и кошче. „И двете“
        // трябва да се брои ВЕДНЪЖ, кошчето — хич.
        await ProduktAsync(kategoriya, "trm1-spec", atribut.Id, cherna.Id,
            kakoSpecifikaciya: true, kakoOs: false);
        await ProduktAsync(kategoriya, "trm1-os", atribut.Id, cherna.Id,
            kakoSpecifikaciya: false, kakoOs: true);
        await ProduktAsync(kategoriya, "trm1-dvete", atribut.Id, cherna.Id,
            kakoSpecifikaciya: true, kakoOs: true);
        await ProduktAsync(kategoriya, "trm1-koshche", atribut.Id, cherna.Id,
            kakoSpecifikaciya: true, kakoOs: false, ProductStatus.Trashed);

        // Ред със сурова стойност по същия атрибут: няма ид на стойност и не
        // бива нито да се брои, нито да събори заявката.
        await SurovaStoynostAsync(kategoriya, "trm1-surov", atribut.Id);

        var tablica = await TablicaAsync(klient, token, atribut.Id, string.Empty);

        Assert.Equal(2, tablica.Total);

        var chernaRed = Assert.Single(tablica.Items, red => red.Id == cherna.Id);
        var sinyaRed = Assert.Single(tablica.Items, red => red.Id == sinya.Id);

        Assert.Equal(3, chernaRed.ProductCount);
        Assert.Equal(0, sinyaRed.ProductCount);
    }

    [Fact]
    public async Task Tarseneto_hvashta_ime_kratak_etiket_i_adres_bez_registar()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAtributAsync(klient, token, "Перо trm2", "trm2-pero");

        await SazdayStoynostAsync(
            klient, token, atribut.Id, "Извънтънко", "trm2-izvantanko", kratko: "EF");
        await SazdayStoynostAsync(
            klient, token, atribut.Id, "Средно", "trm2-sredno", kratko: "M");

        // По името, с друг регистър.
        var poIme = await TablicaAsync(klient, token, atribut.Id, "search=иЗвЪн");

        Assert.Equal("Извънтънко", Assert.Single(poIme.Items).Name);

        // По краткия етикет.
        var poEtiket = await TablicaAsync(klient, token, atribut.Id, "search=ef");

        Assert.Equal("Извънтънко", Assert.Single(poEtiket.Items).Name);

        // По адреса.
        var poAdres = await TablicaAsync(klient, token, atribut.Id, "search=SREDNO");

        Assert.Equal("Средно", Assert.Single(poAdres.Items).Name);

        // Без съвпадение: празна страница, не грешка.
        var prazno = await TablicaAsync(klient, token, atribut.Id, "search=nyamatakova");

        Assert.Empty(prazno.Items);
        Assert.Equal(0, prazno.Total);
    }

    [Fact]
    public async Task Podredbata_e_po_rechnika_po_ime_ili_po_broy_i_se_stranicira()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAtributAsync(klient, token, "Дебелина trm3", "trm3-debelina");

        // Нарочно не по азбучен ред: редът на речника е EF · F · M.
        var ef = await SazdayStoynostAsync(klient, token, atribut.Id, "EF тънко", "trm3-ef");
        var f = await SazdayStoynostAsync(klient, token, atribut.Id, "F средно", "trm3-f");
        var m = await SazdayStoynostAsync(klient, token, atribut.Id, "M широко", "trm3-m");

        var kategoriya = await KategoriyaAsync(klient, token, "Категория trm3");

        // „M широко“ е на два продукта, „F средно“ — на един: броят обръща реда.
        await ProduktAsync(kategoriya, "trm3-p1", atribut.Id, m.Id,
            kakoSpecifikaciya: true, kakoOs: false);
        await ProduktAsync(kategoriya, "trm3-p2", atribut.Id, m.Id,
            kakoSpecifikaciya: false, kakoOs: true);
        await ProduktAsync(kategoriya, "trm3-p3", atribut.Id, f.Id,
            kakoSpecifikaciya: true, kakoOs: false);

        // Празно: редът на речника, както го е наредил човекът.
        var poRechnika = await TablicaAsync(klient, token, atribut.Id, string.Empty);

        Assert.Equal(
            new[] { ef.Id, f.Id, m.Id },
            poRechnika.Items.Select(red => red.Id).ToArray());

        // По име, обратно.
        var poIme = await TablicaAsync(klient, token, atribut.Id, "sort=name&desc=true");

        Assert.Equal(
            ["M широко", "F средно", "EF тънко"],
            poIme.Items.Select(red => red.Name).ToArray());

        // По брой, низходящо: M (2), F (1), EF (0).
        var poBroy = await TablicaAsync(klient, token, atribut.Id, "sort=count&desc=true");

        Assert.Equal(
            new[] { m.Id, f.Id, ef.Id },
            poBroy.Items.Select(red => red.Id).ToArray());
        Assert.Equal([2, 1, 0], poBroy.Items.Select(red => red.ProductCount).ToArray());

        // Страниране: втора страница по един ред.
        var stranica = await TablicaAsync(klient, token, atribut.Id, "page=2&pageSize=1");

        Assert.Equal(f.Id, Assert.Single(stranica.Items).Id);
        Assert.Equal(3, stranica.Total);
        Assert.Equal(3, stranica.Pages);

        // Непознато поле за подредба се отказва, не подрежда тихо.
        using var greshna = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/attributes/{atribut.Id}/values/table?sort=nepoznato",
            accessToken: token);

        using var otkaz = await klient.SendAsync(greshna);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
    }

    [Fact]
    public async Task Masovoto_iztrivane_e_chastichno_s_prichini_i_red_v_dnevnika()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAtributAsync(klient, token, "Масово trm4", "trm4-masovo");

        var vUpotreba = await SazdayStoynostAsync(
            klient, token, atribut.Id, "В употреба", "trm4-v-upotreba");
        var svobodna = await SazdayStoynostAsync(
            klient, token, atribut.Id, "Свободна", "trm4-svobodna");
        var lipsvashta = Guid.CreateVersion7();

        var kategoriya = await KategoriyaAsync(klient, token, "Категория trm4");

        await ProduktAsync(kategoriya, "trm4-p1", atribut.Id, vUpotreba.Id,
            kakoSpecifikaciya: true, kakoOs: true);

        var otchet = await MasovoAsync(klient, token, [vUpotreba.Id, svobodna.Id, lipsvashta]);

        // Една изтрита, две пропуснати — с причина на български за всяка.
        Assert.Equal(1, otchet.Succeeded);
        Assert.Equal(2, otchet.Skipped.Length);

        var zaradiProdukti = Assert.Single(otchet.Skipped, red => red.Id == vUpotreba.Id);

        Assert.Equal("В употреба", zaradiProdukti.Name);
        Assert.Contains("се ползва от продукти", zaradiProdukti.Reason, StringComparison.Ordinal);
        Assert.Contains("1 варианта", zaradiProdukti.Reason, StringComparison.Ordinal);
        Assert.Contains("1 спецификации", zaradiProdukti.Reason, StringComparison.Ordinal);

        var nyamaTakava = Assert.Single(otchet.Skipped, red => red.Id == lipsvashta);

        Assert.Contains("Няма такава стойност", nyamaTakava.Reason, StringComparison.Ordinal);

        // Свободната наистина я няма, пропуснатата наистина я има.
        var ostanali = await TablicaAsync(klient, token, atribut.Id, string.Empty);

        Assert.Equal([vUpotreba.Id], ostanali.Items.Select(red => red.Id).ToArray());

        // Изтритата остави ред в одитния дневник — автоматичният запис на
        // следените ентита, същият като при единичното изтриване.
        var vDnevnika = await _fabrika.VBazataAsync(baza => baza.AuditLogs.CountAsync(red =>
            red.Action == "attribute_value.deleted"
            && red.EntityId == svobodna.Id.ToString()));

        Assert.Equal(1, vDnevnika);
    }

    [Fact]
    public async Task Povtornoto_iztrivane_na_iztrit_termin_e_smislena_greshka()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAtributAsync(klient, token, "Повторно trm5", "trm5-povtorno");
        var stoynost = await SazdayStoynostAsync(klient, token, atribut.Id, "Една", "trm5-edna");

        using var parvo = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/attribute-values/" + stoynost.Id, accessToken: token);

        using var iztrito = await klient.SendAsync(parvo);

        Assert.Equal(HttpStatusCode.NoContent, iztrito.StatusCode);

        // Второто единично изтриване: разбираем отказ, не крах.
        using var vtoro = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/attribute-values/" + stoynost.Id, accessToken: token);

        using var nyama = await klient.SendAsync(vtoro);

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
        Assert.Equal("attribute_value.not_found", (await nyama.ProblemAsync())?.Code);

        // Повторно и през масовото: ред в отчета, не грешка.
        var otchet = await MasovoAsync(klient, token, [stoynost.Id]);

        Assert.Equal(0, otchet.Succeeded);
        Assert.Contains(
            "Няма такава стойност",
            Assert.Single(otchet.Skipped).Reason,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Opisanieto_se_pazi_vrashta_i_chisti()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAtributAsync(klient, token, "Описание trm6", "trm6-opisanie");

        // Създаване с описание.
        using var sazdavane = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{atribut.Id}/values",
            new
            {
                name = "С описание",
                slug = "trm6-s-opisanie",
                description = "Извънтънко перо за ситен почерк.",
            },
            token);

        using var sazdadeno = await klient.SendAsync(sazdavane);

        Assert.Equal(HttpStatusCode.Created, sazdadeno.StatusCode);

        var stoynost = await sazdadeno.Content.ReadFromJsonAsync<StoynostTyalo>();

        Assert.NotNull(stoynost);
        Assert.Equal("Извънтънко перо за ситен почерк.", stoynost.Description);

        // Вижда се и в таблицата на термините, цялото.
        var tablica = await TablicaAsync(klient, token, atribut.Id, string.Empty);

        Assert.Equal(
            "Извънтънко перо за ситен почерк.",
            Assert.Single(tablica.Items).Description);

        // Празният низ при промяна чисти описанието, както при другите полета.
        using var promyana = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/attribute-values/" + stoynost.Id,
            new { name = "С описание", slug = "trm6-s-opisanie", description = " ", isActive = true },
            token);

        using var promeneno = await klient.SendAsync(promyana);

        Assert.Equal(HttpStatusCode.OK, promeneno.StatusCode);
        Assert.Null((await promeneno.Content.ReadFromJsonAsync<StoynostTyalo>())?.Description);

        // Над тавана от 1000 знака се отказва от валидатора.
        using var dalgo = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{atribut.Id}/values",
            new
            {
                name = "Твърде дълго",
                slug = "trm6-dalgo",
                description = new string('я', 1001),
            },
            token);

        using var otkaz = await klient.SendAsync(dalgo);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
    }

    [Fact]
    public async Task Spisakat_na_atributite_nosi_pregled_na_terminite()
    {
        var (klient, token) = await AdminAsync();

        // Кратък речник: целият влиза, без „има още“.
        var kratak = await SazdayAtributAsync(klient, token, "Кратък trm7", "trm7-kratak");

        await SazdayStoynostAsync(klient, token, kratak.Id, "Синя", "trm7-sinya");
        await SazdayStoynostAsync(klient, token, kratak.Id, "Черна", "trm7-cherna");

        var kratakRed = await RedOtSpisakaAsync(klient, token, "trm7-kratak");

        Assert.Equal("Синя, Черна", kratakRed.ValuesPreview);
        Assert.False(kratakRed.ValuesPreviewMore);

        // Дълъг речник: прегледът се реже на граница на цяло име до ~100 знака.
        var dalag = await SazdayAtributAsync(klient, token, "Дълъг trm8", "trm8-dalag");

        var imena = Enumerable.Range(1, 12)
            .Select(nomer => $"Стойност номер {nomer:00}")
            .ToList();

        for (var nomer = 0; nomer < imena.Count; nomer++)
        {
            await SazdayStoynostAsync(
                klient, token, dalag.Id, imena[nomer], $"trm8-stoynost-{nomer + 1}");
        }

        var dalagRed = await RedOtSpisakaAsync(klient, token, "trm8-dalag");

        Assert.NotNull(dalagRed.ValuesPreview);
        Assert.True(dalagRed.ValuesPreviewMore);
        Assert.True(dalagRed.ValuesPreview.Length <= 100);

        // Само цели имена, в реда на речника.
        var pokazani = dalagRed.ValuesPreview.Split(", ");

        Assert.Equal(imena.Take(pokazani.Length), pokazani);

        // Без речник: празен преглед, не празен низ.
        var prazen = await SazdayAtributAsync(klient, token, "Празен trm9", "trm9-prazen");
        var prazenRed = await RedOtSpisakaAsync(klient, token, "trm9-prazen");

        Assert.Equal(prazen.Id, prazenRed.Id);
        Assert.Null(prazenRed.ValuesPreview);
        Assert.False(prazenRed.ValuesPreviewMore);
    }

    [Fact]
    public async Task Tablicata_na_nesashtestvuvasht_atribut_e_404()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/attributes/{Guid.CreateVersion7()}/values/table",
            accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("attribute.not_found", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Nepoznato_masovo_deystvie_i_prazen_izbor_se_otkazvat()
    {
        var (klient, token) = await AdminAsync();

        using var nepoznato = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attribute-values/bulk",
            new { action = "skriy", ids = new[] { Guid.CreateVersion7() } },
            token);

        using var otkaz = await klient.SendAsync(nepoznato);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

        using var prazno = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attribute-values/bulk",
            new { action = "iztriy", ids = Array.Empty<Guid>() },
            token);

        using var otkazPrazno = await klient.SendAsync(prazno);

        Assert.Equal(HttpStatusCode.BadRequest, otkazPrazno.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_chete_tablicata_no_ne_mozhe_masovo_iztrivane()
    {
        var (adminKlient, adminToken) = await AdminAsync();

        var atribut = await SazdayAtributAsync(
            adminKlient, adminToken, "Редакторски trm10", "trm10-redaktorski");

        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var chetene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/attributes/{atribut.Id}/values/table",
            accessToken: sesiya.AccessToken);

        using var prochetenoto = await klient.SendAsync(chetene);

        Assert.Equal(HttpStatusCode.OK, prochetenoto.StatusCode);

        using var pisane = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attribute-values/bulk",
            new { action = "iztriy", ids = new[] { Guid.CreateVersion7() } },
            sesiya.AccessToken);

        using var otkazano = await klient.SendAsync(pisane);

        Assert.Equal(HttpStatusCode.Forbidden, otkazano.StatusCode);
    }

    // --- Помощници --------------------------------------------------------

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    /// <summary>Атрибут-ос с речник: мострата и спецификацията минават през него.</summary>
    private static async Task<AtributDetailTyalo> SazdayAtributAsync(
        HttpClient klient,
        string token,
        string ime,
        string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attributes",
            new
            {
                name = ime,
                slug,
                inputKind = "Select",
                isVariantAxis = true,
                isFilterable = true,
                helpText = $"Какво значи „{ime}“.",
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<AtributDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task<StoynostTyalo> SazdayStoynostAsync(
        HttpClient klient,
        string token,
        Guid atribut,
        string ime,
        string slug,
        string? kratko = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{atribut}/values",
            new { name = ime, shortLabel = kratko, slug },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<StoynostTyalo>()
            ?? throw new InvalidOperationException("Стойността не върна тяло.");
    }

    private static async Task<Guid> KategoriyaAsync(HttpClient klient, string token, string ime)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/categories", new { name = ime }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var kategoriya = await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>();

        Assert.NotNull(kategoriya);

        return kategoriya.Id;
    }

    private static async Task<TerminiStranicaTyalo> TablicaAsync(
        HttpClient klient,
        string token,
        Guid atribut,
        string zapitvane)
    {
        var adres = $"/api/attributes/{atribut}/values/table";

        if (zapitvane.Length > 0)
        {
            adres += "?" + zapitvane;
        }

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, adres, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<TerminiStranicaTyalo>()
            ?? throw new InvalidOperationException("Таблицата не върна тяло.");
    }

    private static async Task<TerminiMasovoTyalo> MasovoAsync(
        HttpClient klient,
        string token,
        Guid[] idta)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attribute-values/bulk",
            new { action = "iztriy", ids = idta },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<TerminiMasovoTyalo>()
            ?? throw new InvalidOperationException("Масовото действие не върна тяло.");
    }

    /// <summary>Редът на атрибута от списъка, намерен по адреса му.</summary>
    private static async Task<AtributRedTyalo> RedOtSpisakaAsync(
        HttpClient klient,
        string token,
        string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/attributes?search=" + slug, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var stranica = await otgovor.Content.ReadFromJsonAsync<AtributStranicaTyalo>();

        Assert.NotNull(stranica);

        return Assert.Single(stranica.Items);
    }

    /// <summary>
    /// Продукт със стойността — направо в базата: писането на продукти има
    /// свои тестове, тук продуктът е само бройка. Спецификацията е ред в
    /// `ProductAttributeValues`, оста — вариант с ред в `ProductVariantValues`.
    /// </summary>
    private Task ProduktAsync(
        Guid kategoriyaId,
        string slug,
        Guid atributId,
        Guid stoynostId,
        bool kakoSpecifikaciya,
        bool kakoOs,
        ProductStatus sastoyanie = ProductStatus.Published) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var produkt = NovProdukt(baza, kategoriyaId, slug, sastoyanie);

            if (kakoSpecifikaciya)
            {
                baza.ProductAttributeValues.Add(new ProductAttributeValue
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = produkt.Id,
                    AttributeId = atributId,
                    AttributeValueId = stoynostId,
                });
            }

            if (kakoOs)
            {
                var variant = new ProductVariant
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = produkt.Id,
                    Sku = slug + "-v1",
                    Price = 10,
                    Stock = 1,
                    IsActive = true,
                    AxisKey = VariantAxisKey.Build([(atributId, stoynostId)]),
                };

                baza.ProductVariants.Add(variant);

                baza.ProductVariantValues.Add(new ProductVariantValue
                {
                    ProductVariantId = variant.Id,
                    AttributeId = atributId,
                    AttributeValueId = stoynostId,
                });
            }

            await baza.SaveChangesAsync();
        });

    /// <summary>Ред „свойство“ със сурова стойност: без ид на стойност от речника.</summary>
    private Task SurovaStoynostAsync(Guid kategoriyaId, string slug, Guid atributId) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var produkt = NovProdukt(baza, kategoriyaId, slug, ProductStatus.Published);

            baza.ProductAttributeValues.Add(new ProductAttributeValue
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt.Id,
                AttributeId = atributId,
                RawValue = "139",
            });

            await baza.SaveChangesAsync();
        });

    private static Product NovProdukt(
        PeroDbContext baza,
        Guid kategoriyaId,
        string slug,
        ProductStatus sastoyanie)
    {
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
            Description = "<p>Продукт за броене.</p>",
            ManufacturerName = "Производител trm",
            ManufacturerAddress = "гр. София, ул. Четвърта 4",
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

        return produkt;
    }
}
