using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Фасетите (Етап 7.3): кои филтри се рисуват, какво казват броячите и какво
/// става при избор.
///
/// Сцената в „Перодръжки k7“ е четири публикувани продукта:
/// A — черен (40 €, 3 бр.) и син (60 €, 0 бр.), месинг, 31 г;
/// B — черен (120 €, 5 бр.), смола;
/// C — зелен (900 €, 0 бр.), месинг;
/// D — патронче (5 €, 10 бр.), без цвят и без материал.
/// Всички очаквани числа по-долу излизат от тези четири реда.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogFacetsTests
{
    private readonly PeroApiFactory _fabrika;

    public CatalogFacetsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>
    /// Числовият атрибут НЕ става фасет: стойността му е суров текст, значи
    /// няма slug за адреса. Лентата „от–до“ по число е друга контрола и влиза
    /// с III.А.
    /// </summary>
    [Fact]
    public async Task Fasetite_sa_cena_cvyat_i_material_no_ne_i_chisloto()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var klyuchove = stranica.Facets.Select(faset => faset.Key).ToList();

        Assert.Equal(["cena", $"{KatalogScenata.Prefiks}-cvyat", $"{KatalogScenata.Prefiks}-material"], klyuchove);
        Assert.DoesNotContain($"{KatalogScenata.Prefiks}-teglo", klyuchove);
    }

    /// <summary>
    /// Р37: „Перодръжки“ няма свои филтри и наследява тези на корена. Същото
    /// правило, което панелът показва като „наследени от…“.
    /// </summary>
    [Fact]
    public async Task Podkategoriyata_nasledyava_filtrite_na_korena()
    {
        var (klient, scena) = await ScenaAsync();

        var dete = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var koren = await StranicaAsync(klient, scena.KoreniyaSlug);

        Assert.Equal(
            koren.Facets.Select(faset => faset.Key),
            dete.Facets.Select(faset => faset.Key));
    }

    [Fact]
    public async Task Promotiraniyat_filtar_se_kazva_v_otgovora()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        var cvyat = Faset(stranica, $"{KatalogScenata.Prefiks}-cvyat");
        var material = Faset(stranica, $"{KatalogScenata.Prefiks}-material");

        Assert.True(cvyat.IsPromoted);
        Assert.False(material.IsPromoted);
    }

    /// <summary>
    /// Критерий 3: до всяка опция стои брой съвпадения, а опция с нула е
    /// НЕАКТИВНА — не скрита. Yee и колектив (CHI 2003): 82 празни резултата
    /// без фасети срещу 26 с фасети.
    /// </summary>
    [Fact]
    public async Task Vsyaka_opciya_nosi_broy_a_nulata_e_neaktivna()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var cvyat = Faset(stranica, $"{KatalogScenata.Prefiks}-cvyat");

        Assert.Equal(2, Opciya(cvyat, "cheren").Count);
        Assert.Equal(1, Opciya(cvyat, "sin").Count);
        Assert.Equal(1, Opciya(cvyat, "zelen").Count);
        Assert.All(cvyat.Options, opciya => Assert.True(opciya.Enabled));

        // Ценовият фасет има интервали, в които няма нищо — те са мястото,
        // където „неактивна опция“ се вижда.
        var cena = Faset(stranica, "cena");
        var prazni = cena.Options.Where(opciya => opciya.Count == 0).ToList();

        Assert.NotEmpty(prazni);
        Assert.All(prazni, opciya => Assert.False(opciya.Enabled));
    }

    [Fact]
    public async Task Mostrata_nosi_cveta_si_vav_faseta()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var cvyat = Faset(stranica, $"{KatalogScenata.Prefiks}-cvyat");

        Assert.Equal("Swatch", cvyat.Kind);
        Assert.Equal("#141413", Opciya(cvyat, "cheren").SwatchHex);
        Assert.False(string.IsNullOrWhiteSpace(cvyat.HelpText));
    }

    /// <summary>
    /// Критерий 2, първата половина: две стойности от един тип връщат
    /// ОБЕДИНЕНИЕТО. Baymard: точно това е невъзможно у конкурента, където
    /// филтърът е падащо меню с един избор.
    /// </summary>
    [Fact]
    public async Task Dve_stoynosti_ot_edin_tip_vrashtat_obedinenieto()
    {
        var (klient, scena) = await ScenaAsync();
        var klyuch = $"{KatalogScenata.Prefiks}-cvyat";

        var samo = await StranicaAsync(klient, scena.PeroderzhkiSlug, $"{klyuch}=zelen");
        var dvete = await StranicaAsync(klient, scena.PeroderzhkiSlug, $"{klyuch}=cheren,zelen");

        Assert.Equal(1, samo.Total);
        Assert.Equal(3, dvete.Total);
    }

    /// <summary>Критерий 2, втората половина: два типа връщат СЕЧЕНИЕТО.</summary>
    [Fact]
    public async Task Dva_tipa_vrashtat_sechenieto()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(
            klient,
            scena.PeroderzhkiSlug,
            $"{KatalogScenata.Prefiks}-cvyat=cheren&{KatalogScenata.Prefiks}-material=smola");

        // Черен И смола е само B — A е черен, но от месинг.
        Assert.Equal(1, stranica.Total);
        Assert.Equal(scena.PisalkaBId, stranica.Items[0].Id);
    }

    /// <summary>
    /// Критерий 4 и О33 — най-важната проверка в този файл. Избор на цвят НЕ
    /// занулява останалите цветове, защото своят тип се брои без своя филтър.
    /// Инак вторият цвят става недостижим и сравняването на две стойности
    /// отнема деветте стъпки, които Baymard мери.
    /// </summary>
    [Fact]
    public async Task Izborat_ne_zanulyava_svoya_tip_no_promenya_drugite()
    {
        var (klient, scena) = await ScenaAsync();
        var cvyat = $"{KatalogScenata.Prefiks}-cvyat";
        var material = $"{KatalogScenata.Prefiks}-material";

        var predi = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var sled = await StranicaAsync(klient, scena.PeroderzhkiSlug, $"{cvyat}=cheren");

        var predicvyat = Faset(predi, cvyat);
        var sledcvyat = Faset(sled, cvyat);

        // Своят тип: същите опции, същите броеве.
        Assert.Equal(predicvyat.Options.Length, sledcvyat.Options.Length);
        Assert.Equal(Opciya(predicvyat, "sin").Count, Opciya(sledcvyat, "sin").Count);
        Assert.Equal(Opciya(predicvyat, "zelen").Count, Opciya(sledcvyat, "zelen").Count);
        Assert.True(Opciya(sledcvyat, "cheren").Selected);
        Assert.False(Opciya(sledcvyat, "sin").Selected);

        // Другият тип: броевете се стесняват. Месингът пада от 2 на 1,
        // защото зеленият месинг (C) вече е вън.
        Assert.Equal(2, Opciya(Faset(predi, material), "mesing").Count);
        Assert.Equal(1, Opciya(Faset(sled, material), "mesing").Count);
    }

    [Fact]
    public async Task Cenoviyat_filtar_reje_po_variant()
    {
        var (klient, scena) = await ScenaAsync();

        var evtini = await StranicaAsync(klient, scena.PeroderzhkiSlug, "cena=0-10");

        Assert.Equal(1, evtini.Total);
        Assert.Equal(scena.PatroncheId, evtini.Items[0].Id);

        // A има варианти за 40 и 60: интервалът 50–200 го хваща по втория.
        var sredni = await StranicaAsync(klient, scena.PeroderzhkiSlug, "cena=50-200");
        var idta = sredni.Items.Select(karta => karta.Id).ToList();

        Assert.Contains(scena.PisalkaAId, idta);
        Assert.Contains(scena.PisalkaBId, idta);
        Assert.DoesNotContain(scena.PisalkaCId, idta);
    }

    /// <summary>
    /// Критерий 5: приложените филтри са чипове с отделен ✕ — всеки носи
    /// ключа и стойността си, за да може да се махне точно той.
    /// </summary>
    [Fact]
    public async Task Prilozhenite_filtri_sa_chipove_s_klyuch_i_stoynost()
    {
        var (klient, scena) = await ScenaAsync();
        var cvyat = $"{KatalogScenata.Prefiks}-cvyat";

        var stranica = await StranicaAsync(
            klient, scena.PeroderzhkiSlug, $"{cvyat}=cheren,sin&cena=50-200");

        Assert.Equal(3, stranica.Applied.Length);

        var cherenChip = stranica.Applied.Single(chip => chip.Value == "cheren");

        Assert.Equal(cvyat, cherenChip.Key);
        Assert.Equal("Цвят k7", cherenChip.FacetLabel);
        Assert.Equal("Черен", cherenChip.Label);

        var cenovChip = stranica.Applied.Single(chip => chip.Key == "cena");

        Assert.Equal("50-200", cenovChip.Value);
        Assert.Equal("50 – 200 €", cenovChip.Label);
    }

    [Fact]
    public async Task Etiketat_na_otvoreniya_i_na_doluniya_interval_e_kazan_s_dumi()
    {
        var (klient, scena) = await ScenaAsync();

        var nagore = await StranicaAsync(klient, scena.PeroderzhkiSlug, "cena=750-");
        var nadolu = await StranicaAsync(klient, scena.PeroderzhkiSlug, "cena=0-10");

        Assert.Equal("над 750 €", nagore.Applied.Single().Label);
        Assert.Equal("до 10 €", nadolu.Applied.Single().Label);
    }

    /// <summary>
    /// Непознат ключ е 400, не тихо пренебрегване: адрес, който обещава
    /// филтър, а показва целия списък, лъже — и точно такъв адрес се споделя.
    /// </summary>
    [Fact]
    public async Task Nepoznat_klyuch_na_filtar_dava_400()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{scena.PeroderzhkiSlug}?nyama-takav-filtar=cheren");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("catalog.unknown_filter", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Nesashtestvuvashta_stoynost_sashto_dava_400()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{scena.PeroderzhkiSlug}"
            + $"?{KatalogScenata.Prefiks}-cvyat=nyama-takav-cvyat");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("catalog.unknown_filter", (await otgovor.ProblemAsync())?.Code);
    }

    [Theory]
    [InlineData("cena=abc")]
    [InlineData("cena=100-50")]
    [InlineData("cena=50-abc")]
    public async Task Nerazbiraem_cenov_filtar_dava_400(string parametar)
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{scena.PeroderzhkiSlug}?{parametar}");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("catalog.unknown_filter", (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Празен ключ (`?cvyat=`) не е филтър: той влиза от форма, в която нищо
    /// не е отметнато, и не бива да изпразва резултата.
    /// </summary>
    [Fact]
    public async Task Prazen_klyuch_ne_filtrira()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(
            klient, scena.PeroderzhkiSlug, $"{KatalogScenata.Prefiks}-cvyat=");

        Assert.Equal(4, stranica.Total);
        Assert.Empty(stranica.Applied);
    }

    /// <summary>
    /// SQL-ът срещу ОРАКУЛА. `FacetRules.Saotvetstva` е правилото „И между
    /// типовете, ИЛИ в рамките на тип“ като чиста функция; услугата прави
    /// същото в SQL. Две реализации на едно правило са точно онова, от което
    /// проектът вече е пострадал — затова тестът смята очаквания набор с
    /// функцията и го сравнява с отговора на API-то. Разминат ли се, падат
    /// заедно и се вижда КОЯ от двете лъже.
    /// </summary>
    [Theory]
    [InlineData("cheren", null)]
    [InlineData("cheren,zelen", null)]
    [InlineData("cheren", "mesing")]
    [InlineData("cheren,sin,zelen", "mesing,smola")]
    [InlineData("zelen", "smola")]
    public async Task SQL_i_orakulat_davat_edin_i_sasht_nabor(string cvetove, string? materiali)
    {
        var (klient, scena) = await ScenaAsync();

        var cvyat = $"{KatalogScenata.Prefiks}-cvyat";
        var material = $"{KatalogScenata.Prefiks}-material";

        var izbrani = new Dictionary<string, IReadOnlyList<string>>
        {
            [cvyat] = FacetRules.RazdeliStoynosti(cvetove),
        };

        if (materiali is not null)
        {
            izbrani[material] = FacetRules.RazdeliStoynosti(materiali);
        }

        // Какво носи всеки продукт от сцената, изписано веднъж тук. Това е
        // „истината“, срещу която се мери и функцията, и SQL-ът.
        var sceneni = new Dictionary<Guid, Dictionary<string, IReadOnlyList<string>>>
        {
            [scena.PisalkaAId] = new()
            {
                [cvyat] = new[] { "cheren", "sin" },
                [material] = new[] { "mesing" },
            },
            [scena.PisalkaBId] = new()
            {
                [cvyat] = new[] { "cheren" },
                [material] = new[] { "smola" },
            },
            [scena.PisalkaCId] = new()
            {
                [cvyat] = new[] { "zelen" },
                [material] = new[] { "mesing" },
            },
            [scena.PatroncheId] = new(),
        };

        var ochakvani = sceneni
            .Where(red => FacetRules.Saotvetstva(izbrani, red.Value))
            .Select(red => red.Key)
            .OrderBy(id => id)
            .ToList();

        var parametri = $"{cvyat}={cvetove}"
            + (materiali is null ? string.Empty : $"&{material}={materiali}");

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug, parametri);

        Assert.Equal(
            ochakvani,
            stranica.Items.Select(karta => karta.Id).OrderBy(id => id).ToList());
    }

    /// <summary>
    /// Р70: празният резултат ПАЗИ филтрите, за да може посетителят да махне
    /// по един, и предлага продукти от категорията. Празна страница с „няма
    /// резултати“ праща посетителя обратно в търсачката.
    /// </summary>
    [Fact]
    public async Task Prazniyat_rezultat_pazi_filtrite_i_predlaga_produkti()
    {
        var (klient, scena) = await ScenaAsync();

        // Зелено И смола: няма такъв продукт — C е зелен, но от месинг.
        var stranica = await StranicaAsync(
            klient,
            scena.PeroderzhkiSlug,
            $"{KatalogScenata.Prefiks}-cvyat=zelen&{KatalogScenata.Prefiks}-material=smola");

        Assert.Equal(0, stranica.Total);
        Assert.Empty(stranica.Items);
        Assert.Equal(2, stranica.Applied.Length);
        Assert.NotEmpty(stranica.Suggestions);
        Assert.True(stranica.Suggestions.Length <= 4);

        // Фасетите остават: избраните стойности още се виждат като избрани,
        // инак „махни този филтър“ няма за какво да се хване.
        Assert.True(Opciya(Faset(stranica, $"{KatalogScenata.Prefiks}-cvyat"), "zelen").Selected);
    }

    /// <summary>
    /// Категория без нито един продукт не предлага нищо: празнотата не идва
    /// от филтрите, значи няма какво да се махне, а предложение от другаде би
    /// било подмяна.
    /// </summary>
    [Fact]
    public async Task Bez_filtri_prazniyat_rezultat_ne_predlaga()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PraznaSlug);

        Assert.Equal(0, stranica.Total);
        Assert.Empty(stranica.Items);
        Assert.Empty(stranica.Applied);
        Assert.Empty(stranica.Suggestions);

        // Фасети също няма: нито една стойност не се среща, а фасет без
        // попадения не е избор — само заема първия екран.
        Assert.Empty(stranica.Facets);
    }

    private static KatalogFasetTyalo Faset(KatalogStranicaTyalo stranica, string klyuch) =>
        stranica.Facets.Single(faset => faset.Key == klyuch);

    private static KatalogOpciyaTyalo Opciya(KatalogFasetTyalo faset, string stoynost) =>
        faset.Options.Single(opciya => opciya.Value == stoynost);

    private async Task<(HttpClient Klient, KatalogScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await KatalogScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<KatalogStranicaTyalo> StranicaAsync(
        HttpClient klient,
        string slug,
        string? parametri = null)
    {
        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{slug}{(parametri is null ? string.Empty : "?" + parametri)}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KatalogStranicaTyalo>()
            ?? throw new InvalidOperationException("Каталогът не върна тяло.");
    }
}
