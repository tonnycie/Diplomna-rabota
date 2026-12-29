using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Audit;
using Pero.Domain.Reports;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Exports;

/// <summary>
/// Стандартният експорт (задача „Експорт/импорт“, Етап 1): крайната точка,
/// двата CSV диалекта, TSV и XLSX, схемата родител/вариация, филтрите,
/// профилите и правата — матрицата от `11-plan-za-testove.md` за експортната
/// част.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ExportTests
{
    private readonly PeroApiFactory _fabrika;

    public ExportTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Форматите -----------------------------------------------------------

    [Fact]
    public async Task Excel_dialektat_ima_BOM_tochka_i_zapetaya_i_desetichna_zapetaya()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (otgovor, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "ExcelBg",
        });

        Assert.Equal("text/csv", otgovor.Content.Headers.ContentType?.MediaType);
        Assert.Contains(".csv", ImeNaFayla(otgovor), StringComparison.Ordinal);

        // BOM-ът се проверява по байтовете: четенето като текст го маха тихо.
        var baytove = await otgovor.Content.ReadAsByteArrayAsync();

        Assert.Equal(0xEF, baytove[0]);
        Assert.Equal(0xBB, baytove[1]);
        Assert.Equal(0xBF, baytove[2]);

        Assert.StartsWith("№;Системно ID;", tekst, StringComparison.Ordinal);

        // Цената на пълния продукт — с десетична запетая.
        var red = RedSas(tekst, scena.SkuPalen);

        Assert.Contains("100,00", red, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mashinniyat_dialekt_e_bez_BOM_sas_zapetaya_i_tochka()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "WooCommerce",
            format = "StandardCsv",
        });

        Assert.False(tekst.StartsWith(CsvWriter.Bom, StringComparison.Ordinal));

        // Заглавният ред е WooCommerce: ID, Вид, Код, GTIN (с кавички — носи
        // запетаи)…
        Assert.StartsWith(
            "ID,Вид,Код,\"GTIN, UPC, EAN, or ISBN\",Име,Публикувано,",
            tekst,
            StringComparison.Ordinal);

        var red = RedSas(tekst, scena.SkuPalen);

        Assert.Contains("100.00", red, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tsv_deli_s_tabulaciya()
    {
        var (klient, token, _) = await ScenaAsync();

        var (otgovor, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "Tsv",
        });

        Assert.Contains(".tsv", ImeNaFayla(otgovor), StringComparison.Ordinal);
        Assert.StartsWith("№\tСистемно ID\t", tekst, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Xlsx_e_ZIP_s_pravilniya_tip()
    {
        var (klient, token, _) = await ScenaAsync();

        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products/export",
            new { template = "Nash", format = "Xlsx" },
            token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal(XlsxWriter.ContentType, otgovor.Content.Headers.ContentType?.MediaType);

        var baytove = await otgovor.Content.ReadAsByteArrayAsync();

        Assert.Equal(0x50, baytove[0]);
        Assert.Equal(0x4B, baytove[1]);
    }

    // --- Редовете: родител и вариации ----------------------------------------

    [Fact]
    public async Task Produkt_s_varianti_e_red_variable_plus_redove_variation()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "WooCommerce",
            format = "StandardCsv",
        });

        var roditel = RedSas(tekst, $"{scena.VariantenNomer},variable,");

        Assert.Contains("Вариантен ei1", roditel, StringComparison.Ordinal);

        // Родителят изброява всички стойности на оста, без цена.
        Assert.Contains("Черен | Син", roditel, StringComparison.Ordinal);

        // Търси се „,variation,{SKU}“, не само SKU-то: то стои и в колоната
        // „По-скъпи“ на пълния продукт.
        var cheren = RedSas(tekst, $",variation,{scena.SkuCheren}");
        var sin = RedSas(tekst, $",variation,{scena.SkuSin}");

        Assert.Contains($"id:{scena.VariantenNomer}", cheren, StringComparison.Ordinal);
        Assert.Contains("110.00", cheren, StringComparison.Ordinal);
        Assert.Contains("Цвят ei1,Черен", cheren, StringComparison.Ordinal);
        Assert.Contains($"id:{scena.VariantenNomer}", sin, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Prostiyat_produkt_e_edin_red_simple()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "WooCommerce",
            format = "StandardCsv",
        });

        var red = RedSas(tekst, scena.SkuPalen);

        Assert.Contains($"{scena.PalenNomer},simple,", red, StringComparison.Ordinal);

        // Категориите са път с „ > “, двете категории със запетая (в кавички).
        Assert.Contains("Пишещи ei1 > Писалки ei1", red, StringComparison.Ordinal);
        Assert.Contains("Подаръци ei1", red, StringComparison.Ordinal);

        // Снимките: абсолютни адреси към /media, главната първа.
        Assert.Contains($"/media/{scena.PalenSnimkaMediaId}", red, StringComparison.Ordinal);

        // „По-скъпи“ сочи първото SKU на свързания.
        Assert.Contains(scena.SkuCheren, red, StringComparison.Ordinal);
    }

    // --- Кирилица и специални знаци -------------------------------------------

    [Fact]
    public async Task Spetsialnite_znaci_se_ekranirat_i_ostavat_cheti_mi()
    {
        var (klient, token, _) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "ExcelBg",
        });

        // Името носи кавички и „;“ → цялото поле е в кавички, кавичката вътре
        // е удвоена.
        Assert.Contains(
            "\"Спец \"\"кавички\"\"; и запетая, ei1\"",
            tekst,
            StringComparison.Ordinal);

        // Многоредовото описание е в кавички и редовете му са вътре.
        Assert.Contains("Ред първи.\nРед втори ei1.", tekst, StringComparison.Ordinal);
    }

    // --- Филтрите --------------------------------------------------------------

    [Fact]
    public async Task Prazna_kategoriya_dava_samo_zaglavniya_red()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            filters = new { categoryIds = new[] { scena.KategoriyaPrazna } },
        });

        var redove = tekst.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Single(redove);
        Assert.StartsWith("№,", redove[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Filtarat_po_kategoriya_hvashta_i_podkategoriite()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            filters = new { categoryIds = new[] { scena.KategoriyaPishteshti } },
        });

        // „Писалки“ е дете на „Пишещи“ — продуктите в него влизат.
        Assert.Contains(scena.SkuPalen, tekst, StringComparison.Ordinal);

        // „Изчерпан“ е само в „Подаръци“ — вън.
        Assert.DoesNotContain(scena.SkuIzcherpan, tekst, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Koshcheto_ne_izliza_nikoga_a_chernovata_samo_pri_all()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, vsichko) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
        });

        Assert.Contains("Чернова ei1", vsichko, StringComparison.Ordinal);
        Assert.DoesNotContain("Кошче ei1", vsichko, StringComparison.Ordinal);

        var (_, publikuvani) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            filters = new { status = "published" },
        });

        Assert.DoesNotContain("Чернова ei1", publikuvani, StringComparison.Ordinal);
        Assert.Contains("Пълен ei1", publikuvani, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Filtarat_po_vid_vzima_samo_nego()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            filters = new { kinds = new[] { "Consumable" } },
        });

        Assert.Contains(scena.SkuIzcherpan, tekst, StringComparison.Ordinal);
        Assert.DoesNotContain(scena.SkuPalen, tekst, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Izklyuchvaneto_na_izcherpanite_mahva_i_izcherpaniya_variant()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            filters = new { includeOutOfStock = false },
        });

        // Целият изчерпан продукт е вън; от вариантния е вън само синият.
        Assert.DoesNotContain(scena.SkuIzcherpan, tekst, StringComparison.Ordinal);
        Assert.DoesNotContain(scena.SkuSin, tekst, StringComparison.Ordinal);
        Assert.Contains(scena.SkuCheren, tekst, StringComparison.Ordinal);
    }

    // --- Мета колоните -----------------------------------------------------------

    [Fact]
    public async Task Meta_kolonite_vlizat_samo_pri_meta_da()
    {
        var (klient, token, _) = await ScenaAsync();

        var (_, bez) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
        });

        Assert.DoesNotContain("Мета заглавие", bez, StringComparison.Ordinal);

        var (_, sas) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            includeMeta = true,
        });

        Assert.Contains("Мета заглавие", sas, StringComparison.Ordinal);
        Assert.Contains("SEO заглавие ei1", sas, StringComparison.Ordinal);
    }

    // --- Колоните: списък и преименуване -------------------------------------------

    [Fact]
    public async Task Spisakat_s_koloni_nosi_imenata_na_shablona()
    {
        var (klient, token, _) = await ScenaAsync();

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            "/api/products/export/columns?template=WooCommerce",
            accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var koloni = await otgovor.Content.ReadFromJsonAsync<KolonaTyalo[]>();

        Assert.NotNull(koloni);
        Assert.Contains(koloni!, kolona => kolona is { Key: "product_number", Name: "ID" });
        Assert.Contains(koloni!, kolona => kolona is { Key: "attributes", Dynamic: true });
    }

    [Fact]
    public async Task Preimenuvanata_kolona_izliza_s_novoto_ime_i_izborat_se_spazva()
    {
        var (klient, token, scena) = await ScenaAsync();

        var (_, tekst) = await EksportAsync(klient, token, new
        {
            template = "Nash",
            format = "StandardCsv",
            columns = new object[]
            {
                new { key = "product_number", fileName = "Product_ID", included = true },
                new { key = "name", fileName = "Име", included = true },
                new { key = "sku", fileName = "Код", included = false },
            },
        });

        var redove = tekst.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        // Преименуваното име, само включените колони, без атрибутни колони.
        Assert.Equal("Product_ID,Име", redove[0]);
        Assert.Contains(redove, red => red.StartsWith(
            $"{scena.PalenNomer},Пълен ei1", StringComparison.Ordinal));
    }

    // --- Профилите ------------------------------------------------------------------

    [Fact]
    public async Task Profilat_se_pazi_zarezhda_i_pomni_preimenuvaniyata()
    {
        var (klient, token, scena) = await ScenaAsync();

        // Създаване.
        using var sazdavane = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/export-profiles",
            new
            {
                name = "Счетоводство ei1",
                template = "Nash",
                format = "StandardCsv",
                columns = new object[]
                {
                    new { key = "product_number", fileName = "ID", included = true },
                    new { key = "name", fileName = "Продукт", included = true },
                },
                includeMeta = false,
            },
            token));

        Assert.Equal(HttpStatusCode.Created, sazdavane.StatusCode);

        var profil = await sazdavane.Content.ReadFromJsonAsync<ProfilTyalo>();

        Assert.NotNull(profil);

        // Списъкът го вижда.
        using var spisak = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/export-profiles", accessToken: token);

        using var spisakOtgovor = await klient.SendAsync(spisak);
        var profili = await spisakOtgovor.Content.ReadFromJsonAsync<ProfilTyalo[]>();

        Assert.Contains(profili!, red => red.Id == profil!.Id);

        // Експорт по профила: заглавията са преименуваните.
        var (_, tekst) = await EksportAsync(klient, token, new { profileId = profil!.Id });

        var redove = tekst.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("ID,Продукт", redove[0]);

        // Промяна: друго име на колоната.
        using var promyana = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/export-profiles/{profil.Id}",
            new
            {
                name = "Счетоводство ei1",
                template = "Nash",
                format = "StandardCsv",
                columns = new object[]
                {
                    new { key = "product_number", fileName = "Номер", included = true },
                },
                includeMeta = false,
            },
            token));

        Assert.Equal(HttpStatusCode.OK, promyana.StatusCode);

        var (_, tekst2) = await EksportAsync(klient, token, new { profileId = profil.Id });

        Assert.StartsWith("Номер\r\n", tekst2, StringComparison.Ordinal);

        // Изтриване.
        using var triene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/export-profiles/{profil.Id}", accessToken: token);

        using var otgovorTriene = await klient.SendAsync(triene);

        Assert.Equal(HttpStatusCode.OK, otgovorTriene.StatusCode);

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/export-profiles/{profil.Id}", accessToken: token);

        using var otgovorSled = await klient.SendAsync(sled);

        Assert.Equal(HttpStatusCode.NotFound, otgovorSled.StatusCode);
    }

    [Fact]
    public async Task Profil_s_nepoznata_kolona_se_otkazva()
    {
        var (klient, token, _) = await ScenaAsync();

        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/export-profiles",
            new
            {
                name = "Счупен ei1",
                template = "Nash",
                format = "StandardCsv",
                columns = new object[]
                {
                    new { key = "nyama_takava", fileName = "X", included = true },
                },
                includeMeta = false,
            },
            token));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Zayavka_bez_profil_i_bez_shablon_se_otkazva()
    {
        var (klient, token, _) = await ScenaAsync();

        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products/export",
            new { },
            token));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    // --- Правата и одитът --------------------------------------------------------------

    [Fact]
    public async Task Redaktorat_nyama_dostap_do_eksporta_i_profilite()
    {
        await ScenaAsync();

        var klient = await _fabrika.KlientAsync();
        var redaktor = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var eksport = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products/export",
            new { template = "Nash", format = "StandardCsv" },
            redaktor.AccessToken));

        Assert.Equal(HttpStatusCode.Forbidden, eksport.StatusCode);

        using var profili = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/export-profiles", accessToken: redaktor.AccessToken);

        using var otgovorProfili = await klient.SendAsync(profili);

        Assert.Equal(HttpStatusCode.Forbidden, otgovorProfili.StatusCode);
    }

    [Fact]
    public async Task Eksportat_pishe_red_v_odita()
    {
        var (klient, token, _) = await ScenaAsync();

        await EksportAsync(klient, token, new { template = "Nash", format = "StandardCsv" });

        var red = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.AuditLogs
                .AsNoTracking()
                .Where(zapis => zapis.Action == AuditActions.ProductsExported)
                .OrderByDescending(zapis => zapis.OccurredAt)
                .FirstOrDefaultAsync();
        });

        Assert.NotNull(red);
        Assert.Equal(PeroApiFactory.AdminImeyl, red!.UserEmail);
        Assert.Contains("Nash", red.Changes ?? string.Empty, StringComparison.Ordinal);
    }

    // --- Помощници ---------------------------------------------------------------------

    private sealed record KolonaTyalo(string Key, string Name, bool Meta, bool Dynamic);

    private sealed record ProfilTyalo(
        Guid Id,
        string Name,
        string Template,
        string Format,
        bool IncludeMeta);

    private async Task<(HttpClient Klient, string Token, ExportScena Scena)> ScenaAsync()
    {
        var scena = await ExportScenata.Vzemi(_fabrika);
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken, scena);
    }

    private static async Task<(HttpResponseMessage Otgovor, string Tekst)> EksportAsync(
        HttpClient klient,
        string token,
        object tyalo)
    {
        var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/products/export",
            tyalo,
            token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (otgovor, await otgovor.Content.ReadAsStringAsync());
    }

    private static string ImeNaFayla(HttpResponseMessage otgovor) =>
        otgovor.Content.Headers.ContentDisposition?.FileNameStar
        ?? otgovor.Content.Headers.ContentDisposition?.FileName
        ?? string.Empty;

    /// <summary>Първият ред (логически — сцената няма нови редове в тези полета), който съдържа низа.</summary>
    private static string RedSas(string tekst, string tarsen)
    {
        var red = tekst
            .Split("\r\n")
            .FirstOrDefault(red => red.Contains(tarsen, StringComparison.Ordinal));

        Assert.False(red is null, $"Няма ред, съдържащ „{tarsen}“.");

        return red!;
    }
}
