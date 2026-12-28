using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Трите списъка на продукта (Етап 5.5): галерия, спецификации, съвместимост.
///
/// Всеки се записва наведнъж и всеки има по един отказ, който пази нещо, което
/// витрината после приема за дадено: галерия без главна снимка, спецификация
/// с две стойности, съвместимост в двете посоки.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductContentTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductContentTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Галерия ----------------------------------------------------------

    [Fact]
    public async Task Galeriyata_se_zapisva_navednazh_i_redat_e_podredbata()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc1");

        var parva = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 900, 600);
        var vtora = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 800, 600);
        var treta = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 700, 500);

        var galeriya = await ZapishiGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = treta.Media.Id, role = "Main", altText = "Перото отблизо" },
            new { mediaAssetId = parva.Media.Id, role = "Scale" },
            new { mediaAssetId = vtora.Media.Id, role = (string?)null },
        });

        Assert.Equal(3, galeriya.Length);

        // Подредбата се ПРЕСМЯТА от позицията в списъка, не се подава:
        // подадено число би позволило две снимки с един номер.
        Assert.Equal([0, 1, 2], galeriya.Select(snimka => snimka.SortOrder));
        Assert.Equal(treta.Media.Id, galeriya[0].MediaAssetId);
        Assert.Equal("Main", galeriya[0].Role);
        Assert.Equal("Перото отблизо", galeriya[0].AltText);
        Assert.Null(galeriya[2].Role);

        // Размерите и адресите идват наготово: панелът рисува миниатюрите без
        // да дърпа всеки запис от библиотеката поотделно.
        Assert.Equal(700, galeriya[0].Width);
        Assert.Equal($"/media/{treta.Media.Id}", galeriya[0].Url);
        Assert.Equal($"/media/{treta.Media.Id}/thumb", galeriya[0].ThumbUrl);
    }

    [Fact]
    public async Task Vtoriyat_zapis_pazi_idtata_i_prenarezhda()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc2");

        var parva = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 600, 400);
        var vtora = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 600, 400);

        var nachalo = await ZapishiGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = parva.Media.Id, role = "Main" },
            new { mediaAssetId = vtora.Media.Id },
        });

        var sled = await ZapishiGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { id = nachalo[1].Id, mediaAssetId = nachalo[1].MediaAssetId },
            new { id = nachalo[0].Id, mediaAssetId = nachalo[0].MediaAssetId, role = "Main" },
        });

        // Редовете са същите, разменени: подаденото ид значи „този ред“, не
        // „нов ред“. Инак всяко влачене на миниатюра би правило нови редове и
        // снимката на варианта би сочила към изтрит.
        Assert.Equal(nachalo[1].Id, sled[0].Id);
        Assert.Equal(nachalo[0].Id, sled[1].Id);
        Assert.Equal("Main", sled[1].Role);
    }

    [Fact]
    public async Task Edna_snimka_dva_pati_v_galeriyata_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc3");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);

        var kod = await OpitayGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = snimka.Media.Id },
            new { mediaAssetId = snimka.Media.Id },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
    }

    [Fact]
    public async Task Dve_glavni_snimki_se_otkazvat()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc4");

        var parva = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);
        var vtora = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);

        // Главната отива в решетката на каталога и в резултатите на
        // търсачката. Две главни значат, че „главната“ зависи от това кой ред
        // е прочетен пръв.
        var kod = await OpitayGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = parva.Media.Id, role = "Main" },
            new { mediaAssetId = vtora.Media.Id, role = "main" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
    }

    [Fact]
    public async Task Snimka_izvan_bibliotekata_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc5");

        var kod = await OpitayGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = Guid.CreateVersion7() },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("media.not_found", kod.Problem?.Code);
    }

    [Fact]
    public async Task Red_ot_chuzhda_galeriya_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var naviya = await ProduktAsync(klient, token, "pc6a");
        var naDrugiya = await ProduktAsync(klient, token, "pc6b");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);

        var chuzhda = await ZapishiGaleriyaAsync(klient, token, naDrugiya, new object[]
        {
            new { mediaAssetId = snimka.Media.Id },
        });

        var kod = await OpitayGaleriyaAsync(klient, token, naviya, new object[]
        {
            new { id = chuzhda[0].Id, mediaAssetId = snimka.Media.Id },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.image_not_found", kod.Problem?.Code);
    }

    [Fact]
    public async Task Snimka_koyato_variant_polzva_ne_se_mahva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc7");

        var parva = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);
        var vtora = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);

        var galeriya = await ZapishiGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = parva.Media.Id, role = "Main" },
            new { mediaAssetId = vtora.Media.Id },
        });

        var variant = (await VariantiAsync(klient, token, produkt))[0];

        await PromeniVariantAsync(klient, token, variant, galeriya[1].Id);

        // Снимката се връща със списъка на вариантите, които я показват:
        // панелът може да каже кои са, преди редакторът да опита.
        var sled = await GaleriyaAsync(klient, token, produkt);

        Assert.Equal([variant.Id], sled[1].VariantIds);

        var kod = await OpitayGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { id = galeriya[0].Id, mediaAssetId = parva.Media.Id, role = "Main" },
        });

        // Тихото изчистване на избора на варианта е промяна, която никой не е
        // поискал. Отказът е 409, както петте откази при таксономията.
        Assert.Equal(HttpStatusCode.Conflict, kod.Kod);
        Assert.Equal("product.image_in_use", kod.Problem?.Code);
    }

    [Fact]
    public async Task Variant_sas_snimka_ot_drug_produkt_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var naviya = await ProduktAsync(klient, token, "pc8a");
        var naDrugiya = await ProduktAsync(klient, token, "pc8b");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);

        var chuzhda = await ZapishiGaleriyaAsync(klient, token, naDrugiya, new object[]
        {
            new { mediaAssetId = snimka.Media.Id },
        });

        var variant = (await VariantiAsync(klient, token, naviya))[0];

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/variants/{variant.Id}",
            new
            {
                sku = variant.Sku,
                price = variant.Price,
                stock = variant.Stock,
                productImageId = chuzhda[0].Id,
                isActive = true,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        // Инак витрината в Етап 8 би показала при варианта снимка на друг
        // продукт, без някъде да се е оплакало.
        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("product.image_not_found", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Galeriyata_maha_lipsata_za_publikuvane()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc9", sku: "PC9-0001");

        var predi = await ProchetiAsync(klient, token, produkt);

        Assert.Contains(predi.PublishGaps, lipsa => lipsa.Field == "images");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 900, 600);

        await ZapishiGaleriyaAsync(klient, token, produkt, new object[]
        {
            new { mediaAssetId = snimka.Media.Id, role = "Main" },
        });

        var sled = await ProchetiAsync(klient, token, produkt);

        Assert.DoesNotContain(sled.PublishGaps, lipsa => lipsa.Field == "images");
        Assert.Empty(sled.PublishGaps);
    }

    // --- Спецификации -----------------------------------------------------

    [Fact]
    public async Task Naborat_na_kategoriyata_izliza_grupiran()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc10");

        var grupa = await SazdayGrupaAsync(klient, token, "Размери pc10");
        var (chislo, _) = await SazdayAtributAsync(klient, token, "pc10-dalzhina", "Number", grupa: grupa);
        var (spisak, stoynosti) = await SazdayAtributAsync(klient, token, "pc10-mehanizam", "Select", broyStoynosti: 2);

        await NaborAsync(klient, token, produkt.CategoryId, [chislo, spisak]);

        var svoystva = await SvoystvaAsync(klient, token, produkt.Id);

        Assert.Equal(2, svoystva.Specs.Length);
        Assert.All(svoystva.Specs, svoystvo => Assert.True(svoystvo.InCategorySet));
        Assert.All(svoystva.Specs, svoystvo => Assert.Empty(svoystvo.Values));

        // Групата идва наготово: таба рисува заглавие „Размери“ над полето,
        // без да пита услугата за атрибути втори път.
        var sGrupa = svoystva.Specs.Single(svoystvo => svoystvo.AttributeId == chislo);

        Assert.Equal(grupa, sGrupa.AttributeGroupId);
        Assert.Equal("Размери pc10", sGrupa.GroupName);

        var zapisani = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = chislo, rawValue = "139" },
            new { attributeId = spisak, attributeValueId = stoynosti[0] },
        });

        Assert.Equal("139", Edna(zapisani, chislo).RawValue);
        Assert.Equal(stoynosti[0], Edna(zapisani, spisak).AttributeValueId);
        Assert.NotNull(Edna(zapisani, spisak).ValueName);
    }

    /// <summary>
    /// Р80: акцентът се записва и се чете обратно.
    ///
    /// Поуката от Етап 7.10, където панелът не пращаше новото поле и го
    /// зануляваше при всеки запис: ново поле в заявката иска тест, че
    /// ПРЕЖИВЯВА обиколката, а не само че съществува в DTO-то.
    /// </summary>
    [Fact]
    public async Task Akcentat_se_zapisva_i_se_chete()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc10a");

        var (chislo, _) = await SazdayAtributAsync(klient, token, "pc10a-dalzhina", "Number");

        var zapisani = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = chislo, rawValue = "139", isHighlight = true },
        });

        Assert.True(Edno(zapisani, chislo).IsHighlight);

        // И обратното: махането на отметката също преживява записа. Инак
        // „включено“ би било еднопосочно.
        var sled = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = chislo, rawValue = "139", isHighlight = false },
        });

        Assert.False(Edno(sled, chislo).IsHighlight);
    }

    [Fact]
    public async Task Mnozhestveniyat_izbor_priema_nyakolko_stoynosti()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc11");

        var (mnogo, stoynosti) = await SazdayAtributAsync(
            klient, token, "pc11-material", "MultiSelect", broyStoynosti: 3);

        var zapisani = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = mnogo, attributeValueId = stoynosti[0] },
            new { attributeId = mnogo, attributeValueId = stoynosti[1] },
        });

        // Един ред на АТРИБУТ, не на стойност: „материал: месинг и лак“ е
        // едно свойство с две стойности и панелът рисува един контрол.
        var svoystvo = Assert.Single(zapisani.Specs);

        Assert.Equal(2, svoystvo.Values.Length);
    }

    [Fact]
    public async Task Edin_izbor_s_dve_stoynosti_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc12");

        var (spisak, stoynosti) = await SazdayAtributAsync(
            klient, token, "pc12-debelina", "Select", broyStoynosti: 2);

        var kod = await OpitaySvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = spisak, attributeValueId = stoynosti[0] },
            new { attributeId = spisak, attributeValueId = stoynosti[1] },
        });

        // „Дебелина на перото: EF и M“ не е свойство на един продукт — това
        // са два варианта.
        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.spec_invalid", kod.Problem?.Code);
    }

    [Fact]
    public async Task Rechnikov_atribut_sas_svoboden_tekst_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc13");

        var (spisak, _) = await SazdayAtributAsync(klient, token, "pc13-cvyat", "Select", broyStoynosti: 1);

        var kod = await OpitaySvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = spisak, rawValue = "черен" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.spec_invalid", kod.Problem?.Code);
    }

    [Fact]
    public async Task Chislo_s_merna_edinica_v_teksta_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc14");

        var (chislo, _) = await SazdayAtributAsync(klient, token, "pc14-teglo", "Number");

        var kod = await OpitaySvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = chislo, rawValue = "31 г" },
        });

        // Единицата е на атрибута (Р36). Инак сортиране и лента „от–до“ в
        // Етап 7 са невъзможни върху тази колона.
        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.spec_invalid", kod.Problem?.Code);
    }

    [Fact]
    public async Task Stoynost_ot_drug_atribut_v_specifikaciite_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc15");

        var (parvi, _) = await SazdayAtributAsync(klient, token, "pc15-a", "Select", broyStoynosti: 1);
        var (_, chuzhdi) = await SazdayAtributAsync(klient, token, "pc15-b", "Select", broyStoynosti: 1);

        var kod = await OpitaySvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = parvi, attributeValueId = chuzhdi[0] },
        });

        Assert.Equal(HttpStatusCode.NotFound, kod.Kod);
        Assert.Equal("attribute_value.not_found", kod.Problem?.Code);
    }

    [Fact]
    public async Task Vtoriyat_zapis_zamestva_specifikaciite()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc16");

        var (mnogo, stoynosti) = await SazdayAtributAsync(
            klient, token, "pc16-material", "MultiSelect", broyStoynosti: 3);

        await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = mnogo, attributeValueId = stoynosti[0] },
            new { attributeId = mnogo, attributeValueId = stoynosti[1] },
        });

        var sled = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = mnogo, attributeValueId = stoynosti[2] },
        });

        // Записът е замяна, не добавяне: инак махната отметка би останала в
        // базата и страницата би показвала свойство, което редакторът е свалил.
        var svoystvo = Assert.Single(sled.Specs);

        Assert.Equal([stoynosti[2]], svoystvo.Values.Select(stoynost => stoynost.AttributeValueId));

        var prazno = await ZapishiSvoystvaAsync(klient, token, produkt.Id, []);

        Assert.All(prazno.Specs, edno => Assert.Empty(edno.Values));
    }

    [Fact]
    public async Task Stoynost_izvan_nabora_se_vizhda_kato_takava()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc17");

        var (vNabora, vNaboraStoynosti) = await SazdayAtributAsync(
            klient, token, "pc17-v-nabora", "Select", broyStoynosti: 1);

        var (izvan, izvanStoynosti) = await SazdayAtributAsync(
            klient, token, "pc17-izvan", "Select", broyStoynosti: 1);

        await NaborAsync(klient, token, produkt.CategoryId, [vNabora]);

        var zapisani = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = vNabora, attributeValueId = vNaboraStoynosti[0] },
            new { attributeId = izvan, attributeValueId = izvanStoynosti[0] },
        });

        // Продукт, преместен в друга категория, запазва стойностите си.
        // Тихото триене би изхвърлило работа без следа, затова отговорът ги
        // показва с отметка „извън набора“ и редакторът решава.
        Assert.True(Edno(zapisani, vNabora).InCategorySet);
        Assert.False(Edno(zapisani, izvan).InCategorySet);
        Assert.Equal(izvan, zapisani.Specs[^1].AttributeId);
    }

    /// <summary>
    /// И5 (Р216): табът „Атрибути“ закача атрибут ИЗВЪН набора на категорията.
    /// Записът минава (няма проверка по набора — нарочно), а магазинът показва
    /// стойността в таблицата „Спецификации“: тя чете редовете на продукта, не
    /// набора.
    /// </summary>
    [Fact]
    public async Task Stoynost_izvan_nabora_izliza_na_stranicata_v_magazina()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var token = klient.DefaultRequestHeaders.Authorization!.Parameter!;
        var produkt = await ProduktAsync(klient, token, "pc24", sku: "PC24-0001");

        var (vNabora, vNaboraStoynosti) = await SazdayAtributAsync(
            klient, token, "pc24-v-nabora", "Select", broyStoynosti: 1);

        var (izvan, izvanStoynosti) = await SazdayAtributAsync(
            klient, token, "pc24-izvan", "Select", broyStoynosti: 1);

        await NaborAsync(klient, token, produkt.CategoryId, [vNabora]);

        await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = vNabora, attributeValueId = vNaboraStoynosti[0] },
            new { attributeId = izvan, attributeValueId = izvanStoynosti[0] },
        });

        await _fabrika.PublikuvayAsync(klient, produkt.Id);

        using var otgovor = await klient.GetAsync($"/api/catalog/product/{produkt.Slug}");

        otgovor.EnsureSuccessStatusCode();

        var stranica = await otgovor.Content.ReadFromJsonAsync<VitrinaProduktTyalo>();
        var redove = stranica!.Specs.SelectMany(grupa => grupa.Rows).ToList();

        Assert.Contains(redove, red => red.Label == "Атрибут pc24-izvan"
            && red.Value == "Стойност pc24-izvan 1");
        Assert.Contains(redove, red => red.Label == "Атрибут pc24-v-nabora");
    }

    /// <summary>
    /// Р80 и уникалният индекс: акцентът е на АТРИБУТА, а редовете са по
    /// стойност. Панелът праща отметката с всеки ред на атрибута и в базата
    /// двата реда я носят — половин атрибут отметнат е невъзможно състояние.
    /// </summary>
    [Fact]
    public async Task Akcent_na_atribut_s_dve_stoynosti_otbelyazva_i_dvata_reda()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc25");

        var (mnogo, stoynosti) = await SazdayAtributAsync(
            klient, token, "pc25-material", "MultiSelect", broyStoynosti: 2);

        var zapisani = await ZapishiSvoystvaAsync(klient, token, produkt.Id, new object[]
        {
            new { attributeId = mnogo, attributeValueId = stoynosti[0], isHighlight = true },
            new { attributeId = mnogo, attributeValueId = stoynosti[1], isHighlight = true },
        });

        Assert.True(Edno(zapisani, mnogo).IsHighlight);

        var redove = await _fabrika.VBazataAsync(baza => baza.ProductAttributeValues
            .Where(red => red.ProductId == produkt.Id && red.AttributeId == mnogo)
            .Select(red => red.IsHighlight)
            .ToListAsync());

        Assert.Equal(2, redove.Count);
        Assert.All(redove, akcent => Assert.True(akcent));
    }

    /// <summary>
    /// Разликовият запис в <c>SetSpecsAsync</c> е нарочен: повторението на
    /// същото тяло не трие и не създава редове, а ги оставя същите. Инак
    /// „изтрит и новопоявил се“ ред би се сблъскал с уникалния индекс.
    /// </summary>
    [Fact]
    public async Task Povtoreniyat_zapis_pazi_redovete()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc26");

        var (mnogo, stoynosti) = await SazdayAtributAsync(
            klient, token, "pc26-material", "MultiSelect", broyStoynosti: 2);
        var (chislo, _) = await SazdayAtributAsync(klient, token, "pc26-dalzhina", "Number");

        var tyalo = new object[]
        {
            new { attributeId = mnogo, attributeValueId = stoynosti[0], isHighlight = true },
            new { attributeId = mnogo, attributeValueId = stoynosti[1], isHighlight = true },
            new { attributeId = chislo, rawValue = "139" },
        };

        await ZapishiSvoystvaAsync(klient, token, produkt.Id, tyalo);

        async Task<List<Guid>> RedoveAsync() => await _fabrika.VBazataAsync(baza =>
            baza.ProductAttributeValues
                .Where(red => red.ProductId == produkt.Id)
                .OrderBy(red => red.Id)
                .Select(red => red.Id)
                .ToListAsync());

        var predi = await RedoveAsync();

        await ZapishiSvoystvaAsync(klient, token, produkt.Id, tyalo);

        // Същите ид-та значи същите редове: нищо изтрито, нищо създадено наново.
        Assert.Equal(3, predi.Count);
        Assert.Equal(predi, await RedoveAsync());
    }

    // --- Съвместимост -----------------------------------------------------

    [Fact]
    public async Task Dvete_posoki_se_zapisvat_ot_edin_ekran_i_se_chetat_obarnati()
    {
        var (klient, token) = await AdminAsync();
        var pisalka = await ProduktAsync(klient, token, "pc18a");
        var patroncheta = await ProduktAsync(klient, token, "pc18b");
        var mastilo = await ProduktAsync(klient, token, "pc18c");

        // От екрана на писалката: патрончетата и мастилото ѝ пасват.
        var ot = await ZapishiSavmestimostAsync(
            klient, token, pisalka.Id, [], [patroncheta.Id, mastilo.Id]);

        Assert.Empty(ot.FitsOn);
        Assert.Equal(2, ot.Consumables.Length);
        Assert.Equal([patroncheta.Id, mastilo.Id], ot.Consumables.Select(red => red.Id));
        Assert.Equal([0, 1], ot.Consumables.Select(red => red.SortOrder));

        // От екрана на патрончетата същият ред се чете обърнат: „подходящо
        // за“. Една таблица, две посоки (Р44) — две таблици биха позволили
        // пълнител, който пасва на писалка, която не го приема.
        var obratno = await SavmestimostAsync(klient, token, patroncheta.Id);

        Assert.Equal([pisalka.Id], obratno.FitsOn.Select(red => red.Id));
        Assert.Empty(obratno.Consumables);
        Assert.Equal(pisalka.Name, obratno.FitsOn[0].Name);
    }

    [Fact]
    public async Task Prazen_spisak_izchistva_savmestimostta()
    {
        var (klient, token) = await AdminAsync();
        var pisalka = await ProduktAsync(klient, token, "pc19a");
        var patronche = await ProduktAsync(klient, token, "pc19b");

        await ZapishiSavmestimostAsync(klient, token, patronche.Id, [pisalka.Id], []);

        var sled = await ZapishiSavmestimostAsync(klient, token, patronche.Id, [], []);

        Assert.Empty(sled.FitsOn);
        Assert.Empty((await SavmestimostAsync(klient, token, pisalka.Id)).Consumables);
    }

    [Fact]
    public async Task Produkt_savmestim_sas_sebe_si_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc20");

        var kod = await OpitaySavmestimostAsync(klient, token, produkt.Id, [produkt.Id], []);

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.compatibility_invalid", kod.Problem?.Code);
    }

    [Fact]
    public async Task Edin_produkt_v_dvata_spisaka_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var pisalka = await ProduktAsync(klient, token, "pc21a");
        var patronche = await ProduktAsync(klient, token, "pc21b");

        // „Пълнителят пасва на писалката“ и „писалката пасва на пълнителя“
        // наведнъж не значи нищо: посоката носи смисъла.
        var kod = await OpitaySavmestimostAsync(
            klient, token, pisalka.Id, [patronche.Id], [patronche.Id]);

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.compatibility_invalid", kod.Problem?.Code);
    }

    [Fact]
    public async Task Nesashtestvuvasht_produkt_v_savmestimostta_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "pc22");

        var kod = await OpitaySavmestimostAsync(
            klient, token, produkt.Id, [], [Guid.CreateVersion7()]);

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.compatibility_invalid", kod.Problem?.Code);
    }

    [Fact]
    public async Task Iztrit_produkt_otnasya_i_obratnata_posoka()
    {
        var (klient, token) = await AdminAsync();
        var pisalka = await ProduktAsync(klient, token, "pc23a");
        var patronche = await ProduktAsync(klient, token, "pc23b");

        await ZapishiSavmestimostAsync(klient, token, patronche.Id, [pisalka.Id], []);

        // Окончателно се трие само от кошчето (Р178).
        using var premestvane = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/products/trash", new { ids = new[] { pisalka.Id } }, token);

        using var premesten = await klient.SendAsync(premestvane);

        premesten.EnsureSuccessStatusCode();

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/products/{pisalka.Id}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        // Вторият чужд ключ е `NoAction` по принуда (SQL Server отказва два
        // пътя на каскада), затова изтриването маха обратните редове изрично.
        Assert.Empty((await SavmestimostAsync(klient, token, patronche.Id)).FitsOn);
    }

    // --- Помощници ------------------------------------------------------

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static ProduktSvoystvoTyalo Edno(SvoystvaTyalo svoystva, Guid atribut) =>
        svoystva.Specs.Single(svoystvo => svoystvo.AttributeId == atribut);

    private static SvoystvoStoynostTyalo Edna(SvoystvaTyalo svoystva, Guid atribut) =>
        Edno(svoystva, atribut).Values.Single();

    private static async Task<ProduktDetailTyalo> ProduktAsync(
        HttpClient klient,
        string token,
        string prefiks,
        string? sku = null)
    {
        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = $"Марка {prefiks}", slug = $"{prefiks}-marka" });

        return await SazdayAsync<ProduktDetailTyalo>(
            klient, token, "/api/products",
            new
            {
                name = $"Продукт {prefiks}",
                slug = $"{prefiks}-produkt",
                kind = "Instrument",
                categoryId = kategoriya.Id,
                brandId = marka.Id,
                shortDescription = "Писалка със златно перо.",
                description = "<p>Описание за този магазин.</p>",
                manufacturerName = "Newell Brands",
                manufacturerAddress = "Atlanta, GA, USA",
                euResponsibleName = "Newell Europe",
                euResponsibleAddress = "Hoofddorp, Nederland",
                sku,
                price = 749.00m,
                stock = 2,
            });
    }

    private static async Task<Guid> SazdayGrupaAsync(HttpClient klient, string token, string ime)
    {
        var grupa = await SazdayAsync<GrupaTyalo>(
            klient, token, "/api/attribute-groups", new { name = ime });

        return grupa.Id;
    }

    private static async Task<(Guid Atribut, Guid[] Stoynosti)> SazdayAtributAsync(
        HttpClient klient,
        string token,
        string slug,
        string vid,
        int broyStoynosti = 0,
        Guid? grupa = null)
    {
        var atribut = await SazdayAsync<AtributDetailTyalo>(
            klient, token, "/api/attributes",
            new
            {
                name = $"Атрибут {slug}",
                slug,
                inputKind = vid,
                attributeGroupId = grupa,
                isVariantAxis = false,
                isFilterable = true,
                helpText = "Какво значи това свойство за купувача.",
            });

        var stoynosti = new List<Guid>();

        for (var nomer = 1; nomer <= broyStoynosti; nomer++)
        {
            var stoynost = await SazdayAsync<StoynostTyalo>(
                klient, token, $"/api/attributes/{atribut.Id}/values",
                new { name = $"Стойност {slug} {nomer}", slug = $"{slug}-{nomer}" });

            stoynosti.Add(stoynost.Id);
        }

        return (atribut.Id, stoynosti.ToArray());
    }

    private static async Task NaborAsync(
        HttpClient klient,
        string token,
        Guid kategoriya,
        Guid[] atributi)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/categories/{kategoriya}/attributes",
            new
            {
                attributes = atributi
                    .Select(atribut => new { attributeId = atribut, isCollapsed = false })
                    .ToArray(),
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private static async Task<T> SazdayAsync<T>(
        HttpClient klient,
        string token,
        string pat,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(HttpMethod.Post, pat, telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException($"{pat} не върна тяло.");
    }

    private static async Task<ProduktDetailTyalo> ProchetiAsync(
        HttpClient klient,
        string token,
        ProduktDetailTyalo produkt)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt.Id}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<ProduktDetailTyalo>()
            ?? throw new InvalidOperationException("Продуктът не върна тяло.");
    }

    private static async Task<SnimkaTyalo[]> GaleriyaAsync(
        HttpClient klient,
        string token,
        ProduktDetailTyalo produkt)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt.Id}/images", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SnimkaTyalo[]>() ?? [];
    }

    private static async Task<SnimkaTyalo[]> ZapishiGaleriyaAsync(
        HttpClient klient,
        string token,
        ProduktDetailTyalo produkt,
        object[] snimki)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/products/{produkt.Id}/images",
            new { images = snimki },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SnimkaTyalo[]>() ?? [];
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayGaleriyaAsync(
        HttpClient klient,
        string token,
        ProduktDetailTyalo produkt,
        object[] snimki)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/products/{produkt.Id}/images",
            new { images = snimki },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<VariantTyalo[]> VariantiAsync(
        HttpClient klient,
        string token,
        ProduktDetailTyalo produkt)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt.Id}/variants", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<VariantTyalo[]>() ?? [];
    }

    private static async Task PromeniVariantAsync(
        HttpClient klient,
        string token,
        VariantTyalo variant,
        Guid snimka)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/variants/{variant.Id}",
            new
            {
                sku = variant.Sku,
                price = variant.Price,
                stock = variant.Stock,
                productImageId = snimka,
                isActive = true,
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private static async Task<SvoystvaTyalo> SvoystvaAsync(
        HttpClient klient,
        string token,
        Guid produkt)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt}/specs", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SvoystvaTyalo>()
            ?? throw new InvalidOperationException("Спецификациите не върнаха тяло.");
    }

    private static async Task<SvoystvaTyalo> ZapishiSvoystvaAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        object[] svoystva)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put, $"/api/products/{produkt}/specs", new { specs = svoystva }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SvoystvaTyalo>()
            ?? throw new InvalidOperationException("Спецификациите не върнаха тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitaySvoystvaAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        object[] svoystva)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put, $"/api/products/{produkt}/specs", new { specs = svoystva }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<SavmestimostTyalo> SavmestimostAsync(
        HttpClient klient,
        string token,
        Guid produkt)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/products/{produkt}/compatibility", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SavmestimostTyalo>()
            ?? throw new InvalidOperationException("Съвместимостта не върна тяло.");
    }

    private static async Task<SavmestimostTyalo> ZapishiSavmestimostAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        Guid[] pasvaNa,
        Guid[] konsumativi)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/products/{produkt}/compatibility",
            new { fitsOn = pasvaNa, consumables = konsumativi },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SavmestimostTyalo>()
            ?? throw new InvalidOperationException("Съвместимостта не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitaySavmestimostAsync(
        HttpClient klient,
        string token,
        Guid produkt,
        Guid[] pasvaNa,
        Guid[] konsumativi)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/products/{produkt}/compatibility",
            new { fitsOn = pasvaNa, consumables = konsumativi },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }
}
