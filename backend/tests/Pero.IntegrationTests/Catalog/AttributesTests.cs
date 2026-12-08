using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Атрибутите — четвъртата ос. Проверяват се трите правила за съчетанията
/// (ос без списък, помощен текст, единица), речникът и подредбата му.
/// Адресът на атрибут е уникален в целия магазин, затова всеки тест си има
/// свой префикс.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AttributesTests
{
    private readonly PeroApiFactory _fabrika;

    public AttributesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Atribut_s_rechnik_se_sazdava_i_se_podrezhda_po_delbelina()
    {
        var (klient, token) = await AdminAsync();

        var pero = await SazdayAsync(klient, token, new
        {
            name = "Дебелина на перото t1",
            slug = "t1-pero",
            inputKind = "Select",
            isVariantAxis = true,
            isFilterable = true,
            helpText = "EF е най-тънкото, B — най-широкото. Стъб перото пише широко надолу.",
        });

        Assert.True(pero.AllowsValues);
        Assert.True(pero.CanBeVariantAxis);

        // Нарочно в азбучен ред на добавяне, за да се види после, че
        // подредбата не идва от него.
        var b = await SazdayStoynostAsync(klient, token, pero.Id, "B — широко", "B", "t1-b");
        var ef = await SazdayStoynostAsync(klient, token, pero.Id, "EF — извънтънко", "EF", "t1-ef");
        var f = await SazdayStoynostAsync(klient, token, pero.Id, "F — тънко", "F", "t1-f");

        Assert.Equal("B", b.ShortLabel);
        Assert.Equal([0, 1, 2], new[] { b.SortOrder, ef.SortOrder, f.SortOrder });

        using var podredba = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{pero.Id}/values/reorder",
            new { ids = new[] { ef.Id, f.Id, b.Id } },
            token);

        using var podredeno = await klient.SendAsync(podredba);

        Assert.Equal(HttpStatusCode.NoContent, podredeno.StatusCode);

        var sled = await AtributAsync(klient, token, pero.Id);

        // EF · F · B — по дебелина. Азбучният ред би дал B · EF · F.
        Assert.Equal(
            new[] { "EF", "F", "B" },
            sled.Values.Select(stoynost => stoynost.ShortLabel).ToArray());
    }

    [Fact]
    public async Task Mostrata_nosi_dva_cveta()
    {
        var (klient, token) = await AdminAsync();

        var cvyat = await SazdayAsync(klient, token, new
        {
            name = "Цвят и покритие t2",
            slug = "t2-cvyat",
            inputKind = "Swatch",
            isVariantAxis = true,
            isFilterable = true,
            helpText = "Първият цвят е лакът, вторият — обковът.",
        });

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{cvyat.Id}/values",
            new
            {
                name = "Черен лак и злато",
                slug = "t2-cheren-zlato",
                swatchHex = "#17181A",
                swatchHex2 = "#C3A049",
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var stoynost = await otgovor.Content.ReadFromJsonAsync<StoynostTyalo>();

        Assert.Equal("#17181A", stoynost?.SwatchHex);
        Assert.Equal("#C3A049", stoynost?.SwatchHex2);
    }

    [Fact]
    public async Task Vtori_cvyat_bez_parvi_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var cvyat = await SazdayAsync(klient, token, new
        {
            name = "Цвят t3",
            slug = "t3-cvyat",
            inputKind = "Swatch",
            isFilterable = true,
            helpText = "Мостра.",
        });

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{cvyat.Id}/values",
            new { name = "Само обков", slug = "t3-obkov", swatchHex2 = "#C3A049" },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Cvyat_ne_vav_vid_rrggbb_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var cvyat = await SazdayAsync(klient, token, new
        {
            name = "Цвят t4",
            slug = "t4-cvyat",
            inputKind = "Swatch",
            isFilterable = true,
            helpText = "Мостра.",
        });

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{cvyat.Id}/values",
            new { name = "Червено", slug = "t4-cherveno", swatchHex = "red" },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Os_koyato_ne_e_spisak_ili_mostra_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var otgovor = await OpitayAsync(klient, token, new
        {
            name = "Тегло t5",
            slug = "t5-teglo",
            inputKind = "Number",
            isVariantAxis = true,
            helpText = "Теглото в грамове.",
            unit = "г",
        });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.Kod);
        Assert.Equal("attribute.axis_requires_list", otgovor.Problem?.Code);
    }

    [Fact]
    public async Task Os_ili_filtar_bez_pomoshten_tekst_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var kakoOs = await OpitayAsync(klient, token, new
        {
            name = "Без помощ t6",
            slug = "t6-bez-pomosht",
            inputKind = "Select",
            isVariantAxis = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, kakoOs.Kod);
        Assert.Equal("attribute.help_required", kakoOs.Problem?.Code);

        var kakoFiltar = await OpitayAsync(klient, token, new
        {
            name = "Без помощ филтър t6",
            slug = "t6-bez-pomosht-filtar",
            inputKind = "Select",
            isFilterable = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, kakoFiltar.Kod);
        Assert.Equal("attribute.help_required", kakoFiltar.Problem?.Code);

        // Нито ос, нито филтър: помощен текст не е нужен.
        var spokoen = await OpitayAsync(klient, token, new
        {
            name = "Механизъм t6",
            slug = "t6-mehanizam",
            inputKind = "Text",
        });

        Assert.Equal(HttpStatusCode.Created, spokoen.Kod);
    }

    [Fact]
    public async Task Edinica_pri_nechislov_atribut_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var otgovor = await OpitayAsync(klient, token, new
        {
            name = "Материал t7",
            slug = "t7-material",
            inputKind = "MultiSelect",
            unit = "г",
        });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.Kod);
        Assert.Equal("attribute.unit_not_allowed", otgovor.Problem?.Code);
    }

    [Fact]
    public async Task Stoynost_pod_vid_bez_rechnik_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var tekst = await SazdayAsync(klient, token, new
        {
            name = "Данни на производителя t8",
            slug = "t8-proizvoditel",
            inputKind = "Text",
        });

        Assert.False(tekst.AllowsValues);
        Assert.False(tekst.CanBeVariantAxis);

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{tekst.Id}/values",
            new { name = "Нещо", slug = "t8-neshto" },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("attribute.values_not_allowed", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Edin_adres_pod_dva_atributa_e_pozvolen_a_pod_edin_ne()
    {
        var (klient, token) = await AdminAsync();

        var parvi = await SazdayAsync(klient, token, new
        {
            name = "Цвят на корпуса t9",
            slug = "t9-korpus",
            inputKind = "Swatch",
            isFilterable = true,
            helpText = "Цветът на корпуса.",
        });

        var vtori = await SazdayAsync(klient, token, new
        {
            name = "Цвят на мастилото t9",
            slug = "t9-mastilo",
            inputKind = "Select",
            isFilterable = true,
            helpText = "Цветът на мастилото.",
        });

        await SazdayStoynostAsync(klient, token, parvi.Id, "Черен", "Ч", "cheren-t9");
        await SazdayStoynostAsync(klient, token, vtori.Id, "Черен", "Ч", "cheren-t9");

        using var treti = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/attributes/{parvi.Id}/values",
            new { name = "Пак черен", slug = "cheren-t9" },
            token);

        using var otgovor = await klient.SendAsync(treti);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("taxonomy.slug_taken", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Zaet_adres_na_atribut_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, new
        {
            name = "Зает t10",
            slug = "t10-zaet",
            inputKind = "Text",
        });

        var vtori = await OpitayAsync(klient, token, new
        {
            name = "Друго име t10",
            slug = "t10-zaet",
            inputKind = "Text",
        });

        Assert.Equal(HttpStatusCode.Conflict, vtori.Kod);
        Assert.Equal("taxonomy.slug_taken", vtori.Problem?.Code);
    }

    [Fact]
    public async Task Grupata_se_trie_a_atributite_ostavat_bez_neya()
    {
        var (klient, token) = await AdminAsync();

        using var zayavkaGrupa = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/attribute-groups", new { name = "Размери t11" }, token);

        using var otgovorGrupa = await klient.SendAsync(zayavkaGrupa);

        Assert.Equal(HttpStatusCode.Created, otgovorGrupa.StatusCode);

        var grupa = await otgovorGrupa.Content.ReadFromJsonAsync<GrupaTyalo>();

        Assert.NotNull(grupa);

        var atribut = await SazdayAsync(klient, token, new
        {
            attributeGroupId = grupa.Id,
            name = "Дължина t11",
            slug = "t11-dalzhina",
            inputKind = "Number",
            unit = "мм",
        });

        Assert.Equal(grupa.Id, atribut.AttributeGroupId);
        Assert.Equal("Размери t11", atribut.GroupName);

        using var triene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/attribute-groups/" + grupa.Id, accessToken: token);

        using var iztrito = await klient.SendAsync(triene);

        // 200 с число, не 204: панелът казва колко атрибута остават без група.
        Assert.Equal(HttpStatusCode.OK, iztrito.StatusCode);

        // Връща колко атрибута остават без група — панелът го казва
        // предварително.
        Assert.Equal(1, await iztrito.Content.ReadFromJsonAsync<int>());

        // Атрибутът живее, само че без група: null значи „не се показва в
        // спецификациите“ и е законно състояние.
        var sled = await AtributAsync(klient, token, atribut.Id);

        Assert.Null(sled.AttributeGroupId);
        Assert.Null(sled.GroupName);
    }

    [Fact]
    public async Task Smyana_na_vid_pri_veche_vavedeni_stoynosti_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAsync(klient, token, new
        {
            name = "Смяна на вид t12",
            slug = "t12-smyana",
            inputKind = "Select",
            isFilterable = true,
            helpText = "Нещо за избор.",
        });

        await SazdayStoynostAsync(klient, token, atribut.Id, "Първа", "1", "t12-parva");

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/attributes/" + atribut.Id,
            new
            {
                name = "Смяна на вид t12",
                slug = "t12-smyana",
                inputKind = "Text",
                isActive = true,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("attribute.has_values", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Izrivaneto_na_atribut_otnasya_i_stoynostite_mu()
    {
        var (klient, token) = await AdminAsync();

        var atribut = await SazdayAsync(klient, token, new
        {
            name = "Триене t13",
            slug = "t13-triene",
            inputKind = "Select",
            isFilterable = true,
            helpText = "Нещо.",
        });

        await SazdayStoynostAsync(klient, token, atribut.Id, "Една", "1", "t13-edna");
        await SazdayStoynostAsync(klient, token, atribut.Id, "Друга", "2", "t13-druga");

        using var triene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/attributes/" + atribut.Id, accessToken: token);

        using var iztrito = await klient.SendAsync(triene);

        iztrito.EnsureSuccessStatusCode();

        // Връща колко стойности са отишли с него: стойност без атрибут е
        // безсмислена, но човекът трябва да знае колко губи.
        Assert.Equal(2, await iztrito.Content.ReadFromJsonAsync<int>());

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/attributes/" + atribut.Id, accessToken: token);

        using var nyama = await klient.SendAsync(sled);

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
        Assert.Equal("attribute.not_found", (await nyama.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Nepoznato_pole_za_podredba_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/attributes?sort=nepoznato", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_chete_atributite_no_ne_moze_da_pishe()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var chetene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/attributes", accessToken: sesiya.AccessToken);

        using var prochetenoto = await klient.SendAsync(chetene);

        Assert.Equal(HttpStatusCode.OK, prochetenoto.StatusCode);

        using var pisane = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attributes",
            new { name = "Редакторски t14", slug = "t14-redaktorski", inputKind = "Text" },
            sesiya.AccessToken);

        using var otkazano = await klient.SendAsync(pisane);

        Assert.Equal(HttpStatusCode.Forbidden, otkazano.StatusCode);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayAsync(
        HttpClient klient,
        string token,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/attributes", telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<AtributDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/attributes", telo, token);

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
        string kratko,
        string slug)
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

    private static async Task<AtributDetailTyalo> AtributAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/attributes/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<AtributDetailTyalo>()
            ?? throw new InvalidOperationException("Атрибутът не върна тяло.");
    }
}
