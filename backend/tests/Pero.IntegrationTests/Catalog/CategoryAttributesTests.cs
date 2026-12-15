using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Връзката категория → атрибути: кои филтри стоят в коя категория и в какъв
/// ред (Етап 4.4). Проверява се подредбата, замяната с втори PUT, отказите и
/// наследяването от предшественик.
///
/// Адресите на атрибутите и категориите са уникални в целия магазин, затова
/// всеки тест пише със свой префикс.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CategoryAttributesTests
{
    private readonly PeroApiFactory _fabrika;

    public CategoryAttributesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Filtrite_vlizat_v_izbran_red_i_vtoriyat_PUT_go_smenya()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayKategoriyaAsync(klient, token, "Писалки f1", "f1-pisalki");

        var pero = await SazdayAtributAsync(klient, token, "Дебелина на перото f1", "f1-pero");
        var cvyat = await SazdayAtributAsync(klient, token, "Цвят f1", "f1-cvyat");
        var materiya = await SazdayAtributAsync(klient, token, "Материал f1", "f1-material");

        // В макета перото е преди цвета: него купувачът избира първо.
        var sled = await ZadaiAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = pero, isCollapsed = false },
            new { attributeId = cvyat, isCollapsed = false },
            new { attributeId = materiya, isCollapsed = true },
        });

        Assert.Null(sled.InheritedFromCategoryId);
        Assert.Equal(new[] { pero, cvyat, materiya }, Idta(sled));
        Assert.Equal([0, 1, 2], sled.Attributes.Select(filtar => filtar.SortOrder).ToArray());
        Assert.Equal(
            [false, false, true],
            sled.Attributes.Select(filtar => filtar.IsCollapsed).ToArray());

        // Вторият PUT сменя реда и изпуска материала: списъкът е целият, не
        // добавка — затова материалът си отива, а не остава на трето място.
        var vtori = await ZadaiAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = cvyat, isCollapsed = true },
            new { attributeId = pero, isCollapsed = false },
        });

        Assert.Equal(new[] { cvyat, pero }, Idta(vtori));
        Assert.Equal([0, 1], vtori.Attributes.Select(filtar => filtar.SortOrder).ToArray());

        // Без дубликат от първия PUT: връзката е ПРОМЕНЕНА, не добавена пак.
        Assert.Equal(2, vtori.Attributes.Length);
        Assert.True(vtori.Attributes[0].IsCollapsed);

        // Четенето вижда същото, което записът върна.
        var procheteno = await FiltriAsync(klient, token, kategoriya);

        Assert.Equal(Idta(vtori), Idta(procheteno));
    }

    /// <summary>
    /// „Промотиран“ (Р66) се записва и се чете обратно. Отделно поле от
    /// „свит“: свитият стои в лентата, но затворен, а промотираният стои НАД
    /// решетката.
    ///
    /// Тестът твърди и третото: ред, пратен БЕЗ отметката, я губи. Това е
    /// договорът на „целият списък наведнъж“ — и точно от него панелът щеше
    /// да зануляваше промотираните при всеки запис, докато не получи полето.
    /// </summary>
    [Fact]
    public async Task Promotiraniyat_filtar_se_zapisva_i_se_chete()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayKategoriyaAsync(klient, token, "Писалки f9", "f9-pisalki");
        var pero = await SazdayAtributAsync(klient, token, "Дебелина на перото f9", "f9-pero");
        var cvyat = await SazdayAtributAsync(klient, token, "Цвят f9", "f9-cvyat");

        var sled = await ZadaiAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = cvyat, isCollapsed = false, isPromoted = true },
            new { attributeId = pero, isCollapsed = true, isPromoted = false },
        });

        Assert.True(sled.Attributes[0].IsPromoted);
        Assert.False(sled.Attributes[1].IsPromoted);

        // Свит и промотиран са различни неща: първият е отворен и промотиран,
        // вторият — свит и непромотиран.
        Assert.False(sled.Attributes[0].IsCollapsed);
        Assert.True(sled.Attributes[1].IsCollapsed);

        var bez = await ZadaiAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = cvyat, isCollapsed = false, isPromoted = false },
            new { attributeId = pero, isCollapsed = true, isPromoted = false },
        });

        Assert.False(bez.Attributes[0].IsPromoted);
    }

    [Fact]
    public async Task Atribut_bez_otmetka_za_filtar_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayKategoriyaAsync(
            klient, token, "Бележници f2", "f2-belezhnici");

        // Вид „Text“ без отметка за филтър: гравирането е спецификация, не
        // филтър — по свободен текст лента отстрани не се прави.
        var gravirane = await SazdayAtributAsync(
            klient,
            token,
            "Гравиране f2",
            "f2-gravirane",
            vid: "Text",
            filtar: false);

        var (kod, problem) = await OpitayAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = gravirane, isCollapsed = false },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod);
        Assert.Equal("attribute.not_filterable", problem?.Code);
    }

    [Fact]
    public async Task Nepoznat_atribut_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayKategoriyaAsync(klient, token, "Мастила f3", "f3-mastila");

        var (kod, problem) = await OpitayAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = Guid.NewGuid(), isCollapsed = false },
        });

        Assert.Equal(HttpStatusCode.NotFound, kod);
        Assert.Equal("attribute.not_found", problem?.Code);
    }

    [Fact]
    public async Task Edin_atribut_dva_pati_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayKategoriyaAsync(klient, token, "Калъфи f4", "f4-kalafi");
        var cvyat = await SazdayAtributAsync(klient, token, "Цвят f4", "f4-cvyat");

        var (kod, _) = await OpitayAsync(klient, token, kategoriya, new[]
        {
            new { attributeId = cvyat, isCollapsed = false },
            new { attributeId = cvyat, isCollapsed = true },
        });

        // Два филтъра с едно име в лентата отстрани. Валидаторът го хваща като
        // грешка по поле, преди съставният ключ да гръмне в базата.
        Assert.Equal(HttpStatusCode.BadRequest, kod);
    }

    [Fact]
    public async Task Podkategoriya_bez_svoi_filtri_nasledyava_ot_roditelya()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayKategoriyaAsync(klient, token, "Писалки с перо f5", "f5-pero");
        var dete = await SazdayKategoriyaAsync(klient, token, "Lamy f5", "f5-lamy", roditel);
        var vnuk = await SazdayKategoriyaAsync(
            klient, token, "Lamy 2000 f5", "f5-lamy-2000", dete);

        var pero = await SazdayAtributAsync(klient, token, "Дебелина f5", "f5-debelina");
        var cvyat = await SazdayAtributAsync(klient, token, "Цвят f5", "f5-cvyat");

        await ZadaiAsync(klient, token, roditel, new[]
        {
            new { attributeId = pero, isCollapsed = false },
            new { attributeId = cvyat, isCollapsed = true },
        });

        // Внукът няма свои филтри и никой по пътя до него няма — взема
        // филтрите на корена и казва чии са.
        var nasledeni = await FiltriAsync(klient, token, vnuk);

        Assert.Equal(roditel, nasledeni.InheritedFromCategoryId);
        Assert.Equal("Писалки с перо f5", nasledeni.InheritedFromName);
        Assert.Equal(new[] { pero, cvyat }, Idta(nasledeni));

        // Щом детето получи свои, внукът наследява от него: най-близкият
        // предшественик с връзка, не коренът.
        await ZadaiAsync(klient, token, dete, new[]
        {
            new { attributeId = cvyat, isCollapsed = false },
        });

        var otdete = await FiltriAsync(klient, token, vnuk);

        Assert.Equal(dete, otdete.InheritedFromCategoryId);
        Assert.Equal(new[] { cvyat }, Idta(otdete));

        // А собствените филтри на детето вече не са наследени.
        var svoi = await FiltriAsync(klient, token, dete);

        Assert.Null(svoi.InheritedFromCategoryId);
        Assert.Null(svoi.InheritedFromName);
    }

    [Fact]
    public async Task Prazen_spisak_vrashta_kategoriyata_kam_nasledenite()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayKategoriyaAsync(klient, token, "Моливи f6", "f6-molivi");
        var dete = await SazdayKategoriyaAsync(
            klient, token, "Автоматични f6", "f6-avtomatichni", roditel);

        var tvardost = await SazdayAtributAsync(klient, token, "Твърдост f6", "f6-tvardost");
        var debelina = await SazdayAtributAsync(
            klient, token, "Дебелина на графита f6", "f6-grafit");

        await ZadaiAsync(klient, token, roditel, new[]
        {
            new { attributeId = tvardost, isCollapsed = false },
        });

        await ZadaiAsync(klient, token, dete, new[]
        {
            new { attributeId = debelina, isCollapsed = false },
        });

        // Празният списък маха своите филтри, а не слага нула филтъра:
        // категорията се връща към наследените от родителя. Това е бутонът
        // „Върни наследените“ в панела.
        var sled = await ZadaiAsync(klient, token, dete, Array.Empty<object>());

        Assert.Equal(roditel, sled.InheritedFromCategoryId);
        Assert.Equal(new[] { tvardost }, Idta(sled));
    }

    /// <summary>Само ид-тата, в реда, в който отговорът ги върна.</summary>
    private static Guid[] Idta(KategoriyaFiltriTyalo filtri) =>
        filtri.Attributes.Select(filtar => filtar.AttributeId).ToArray();

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<Guid> SazdayKategoriyaAsync(
        HttpClient klient,
        string token,
        string ime,
        string slug,
        Guid? roditel = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories",
            new { parentId = roditel, name = ime, slug },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Категорията не върна тяло.");

        return tyalo.Id;
    }

    private static async Task<Guid> SazdayAtributAsync(
        HttpClient klient,
        string token,
        string ime,
        string slug,
        string vid = "Select",
        bool filtar = true)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/attributes",
            new
            {
                name = ime,
                slug,
                inputKind = vid,
                isVariantAxis = false,
                isFilterable = filtar,
                helpText = filtar ? "Какво значи това свойство за купувача." : null,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<AtributDetailTyalo>()
            ?? throw new InvalidOperationException("Атрибутът не върна тяло.");

        return tyalo.Id;
    }

    private static async Task<KategoriyaFiltriTyalo> ZadaiAsync(
        HttpClient klient,
        string token,
        Guid kategoriya,
        object filtri)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/categories/{kategoriya}/attributes",
            new { attributes = filtri },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaFiltriTyalo>()
            ?? throw new InvalidOperationException("Записът на филтрите не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayAsync(
        HttpClient klient,
        string token,
        Guid kategoriya,
        object filtri)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/categories/{kategoriya}/attributes",
            new { attributes = filtri },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<KategoriyaFiltriTyalo> FiltriAsync(
        HttpClient klient,
        string token,
        Guid kategoriya)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/categories/{kategoriya}/attributes",
            accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaFiltriTyalo>()
            ?? throw new InvalidOperationException("Филтрите не върнаха тяло.");
    }
}
