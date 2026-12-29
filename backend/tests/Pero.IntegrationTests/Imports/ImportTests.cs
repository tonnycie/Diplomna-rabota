using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Imports;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Imports;

/// <summary>
/// Импортът (задача „Експорт/импорт“, Етап 2): реалният WooCommerce файл като
/// фикстура, официалните Magento примери, идемпотентността, валутата,
/// чистенето на описанията и правата — критерий 3 от промпта и матрицата от
/// `11-plan-za-testove.md`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ImportTests
{
    private readonly PeroApiFactory _fabrika;

    public ImportTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Реалният WooCommerce файл -------------------------------------------

    [Fact]
    public async Task Realniyat_WC_fayl_se_razpoznava_i_pregledat_kazva_13_novi()
    {
        var (klient, token) = await AdminAsync();

        var kachen = await KachiAsync(klient, token, WcFikstura(), "wc-export.csv");

        Assert.Equal("WooCommerce", kachen.Source);
        Assert.Equal(13, kachen.TotalRows);

        // Предложеното съпоставяне: имената от файла към нашите полета.
        Assert.Contains(kachen.Columns, kolona =>
            kolona is { Header: "Име", SuggestedField: "name" });
        Assert.Contains(kachen.Columns, kolona =>
            kolona is { Header: "Редовна цена:", SuggestedField: "price" });

        // Данъците и чуждото SEO — „Не импортирай“ (решения 10, 19).
        Assert.Contains(kachen.Columns, kolona =>
            kolona.Header == "Състояние на таксата" && kolona.SuggestedField is null);
        Assert.Contains(kachen.Columns, kolona =>
            kolona.Header.StartsWith("Мета: rank_math", StringComparison.Ordinal)
            && kolona.SuggestedField is null);

        // Прегледът с примери: колоната „Име“ носи реални стойности.
        var ime = kachen.Columns.First(kolona => kolona.Header == "Име");

        Assert.NotEmpty(ime.Samples);

        var broyPredi = await BroyProduktiAsync();

        var pregled = await DryRunAsync(klient, token, kachen.RunId, BezSnimki(kachen));

        // Съседният тест може вече да е внесъл файла: тогава прегледът казва
        // „обновяване“, не „ново“ — но сборът и чистотата са същите.
        Assert.Equal(13, pregled.TotalProducts);
        Assert.Equal(13, pregled.WillCreate + pregled.WillUpdate);
        Assert.Equal(0, pregled.RowErrors);

        // Прегледът казва какво ще се създаде покрай продуктите (решение 6) —
        // само докато го няма.
        if (pregled.WillCreate == 13)
        {
            Assert.Contains(pregled.NewCategories, pat =>
                pat.Contains("Коледни комплекти", StringComparison.Ordinal));
        }

        // Нищо не е писано — договорът на dry run.
        Assert.Equal(broyPredi, await BroyProduktiAsync());
    }

    [Fact]
    public async Task Realniyat_WC_fayl_vliza_kato_chernovi_a_vtoriyat_pusk_dava_0_novi()
    {
        var (klient, token) = await AdminAsync();

        // Първи пуск.
        var parvi = await PalenImportAsync(klient, token, WcFikstura(), "wc-export.csv");

        Assert.Equal("Done", parvi.Status);
        Assert.Equal(13, parvi.Created);
        Assert.Equal(0, parvi.Errors);

        // Черновите: нищо не е публикувано (решение 5).
        var chernova = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Products
                .AsNoTracking()
                .Include(red => red.Variants)
                .FirstOrDefaultAsync(red => red.Name == "Грижа за лицето  Комплект");
        });

        Assert.NotNull(chernova);
        Assert.Equal(ProductStatus.Draft, chernova!.Status);

        // Цената от файла; наличността е неследена „в наличност“ (файлът няма число).
        var variant = Assert.Single(chernova.Variants);

        Assert.Equal(62.22m, variant.Price);
        Assert.Equal(49.78m, variant.SalePrice);
        Assert.False(variant.TrackStock);

        // Категориите са създадени СКРИТИ (решение 6).
        var kategoriya = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(red => red.Name == "Коледни комплекти");
        });

        Assert.NotNull(kategoriya);
        Assert.False(kategoriya!.IsActive);
        Assert.False(kategoriya.ShowInMenu);

        // Отчетът ги изброява.
        Assert.NotNull(parvi.Report);
        Assert.Contains(parvi.Report!.CreatedCategories, pat =>
            pat.StartsWith("Коледни комплекти", StringComparison.Ordinal));

        // Одитният ред.
        var odit = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.AuditLogs
                .AsNoTracking()
                .Where(red => red.Action == AuditActions.ProductsImported)
                .OrderByDescending(red => red.OccurredAt)
                .FirstOrDefaultAsync();
        });

        Assert.NotNull(odit);

        // Втори пуск на СЪЩИЯ файл: 0 нови (критерий 3) — продуктите се
        // намират по адреса от името, защото файлът няма SKU и GTIN.
        var broyPredi = await BroyProduktiAsync();

        var vtori = await PalenImportAsync(klient, token, WcFikstura(), "wc-export.csv");

        Assert.Equal(0, vtori.Created);
        Assert.Equal(13, vtori.Updated);
        Assert.Equal(broyPredi, await BroyProduktiAsync());
    }

    // --- Magento --------------------------------------------------------------

    [Fact]
    public async Task Oficialniyat_Magento_fayl_vliza_i_e_idempotenten()
    {
        var (klient, token) = await AdminAsync();

        var fayl = Fikstura("magento-products-to-import.csv");

        var kachen = await KachiAsync(klient, token, fayl, "magento.csv");

        Assert.Equal("Magento", kachen.Source);
        Assert.Equal(3, kachen.TotalRows);

        var parvi = await PalenImportAsync(klient, token, fayl, "magento.csv");

        Assert.Equal(3, parvi.Created);
        Assert.Equal(0, parvi.Errors);

        var produkt = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Products
                .AsNoTracking()
                .Include(red => red.Variants)
                .FirstOrDefaultAsync(red => red.Name == "simple 1");
        });

        Assert.NotNull(produkt);
        Assert.Equal(ProductStatus.Draft, produkt!.Status);
        Assert.Equal(25m, Assert.Single(produkt.Variants).Price);
        Assert.Equal("simple1", produkt.Variants.First().Sku);

        // „Default Category“ е коренът на Magento, не наша категория.
        var kategorii = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Categories
                .AsNoTracking()
                .Where(red => red.Name == "Default Category" || red.Name == "Category 1")
                .Select(red => red.Name)
                .ToListAsync();
        });

        Assert.Contains("Category 1", kategorii);
        Assert.DoesNotContain("Default Category", kategorii);

        // Втори пуск: мачване по SKU → 0 нови.
        var vtori = await PalenImportAsync(klient, token, fayl, "magento.csv");

        Assert.Equal(0, vtori.Created);
        Assert.Equal(3, vtori.Updated);
    }

    [Fact]
    public async Task Magento_configurable_stava_produkt_s_varianti_po_osite()
    {
        var (klient, token) = await AdminAsync();

        var rezultat = await PalenImportAsync(
            klient, token, Fikstura("magento-import-configurable.csv"), "magento-conf.csv");

        // Двата simple реда са погълнати от конфигуребъла: един продукт.
        Assert.Equal(1, rezultat.Created);
        Assert.Equal(0, rezultat.Errors);

        var produkt = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Products
                .AsNoTracking()
                .Include(red => red.Variants)
                    .ThenInclude(variant => variant.Values)
                        .ThenInclude(stoynost => stoynost.AttributeValue)
                .FirstOrDefaultAsync(red => red.Name == "Configurable 1");
        });

        Assert.NotNull(produkt);
        Assert.Equal(2, produkt!.Variants.Count);

        var parvi = produkt.Variants.First(red => red.Sku == "Configurable 1-Option 1");

        // Оста от configurable_variations: test_configurable=Option 1.
        var os = Assert.Single(parvi.Values);

        Assert.Equal("Option 1", os.AttributeValue!.Name);

        // Числото от файла е влязло като следена наличност.
        Assert.True(parvi.TrackStock);
        Assert.Equal(99999, parvi.Stock);
    }

    // --- Правилата на четенето ---------------------------------------------------

    [Fact]
    public async Task Valutata_BGN_se_prevalutira_po_fiksirania_kurs()
    {
        var (klient, token) = await AdminAsync();

        var csv = "Име,Код,Редовна цена\r\nЛевов продукт im1,IM1-LEV,19.56\r\n";

        var rezultat = await PalenImportAsync(
            klient,
            token,
            Encoding.UTF8.GetBytes(csv),
            "levove.csv",
            currency: "BGN");

        Assert.Equal(1, rezultat.Created);

        var cena = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.ProductVariants
                .AsNoTracking()
                .Where(red => red.Sku == "IM1-LEV")
                .Select(red => red.Price)
                .FirstAsync();
        });

        // 19,56 лв / 1,95583 = 10,00 € (закръглено до стотинка).
        Assert.Equal(10.00m, cena);
    }

    [Fact]
    public async Task Opisanieto_se_chisti_ot_Gutenberg_i_opasen_HTML()
    {
        var (klient, token) = await AdminAsync();

        var opisanie = "<!-- wp:paragraph --><p>Чист текст.</p><!-- /wp:paragraph -->"
            + "<script>alert(1)</script>";

        var csv = "Име,Код,Описание\r\nЧистен im1,IM1-CHIST,\"" + opisanie + "\"\r\n";

        await PalenImportAsync(klient, token, Encoding.UTF8.GetBytes(csv), "opisanie.csv");

        var zapisano = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Products
                .AsNoTracking()
                .Where(red => red.Name == "Чистен im1")
                .Select(red => red.Description)
                .FirstAsync();
        });

        Assert.Contains("<p>Чист текст.</p>", zapisano, StringComparison.Ordinal);
        Assert.DoesNotContain("wp:paragraph", zapisano, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", zapisano, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Prazna_kletka_ne_trie_stoynost()
    {
        var (klient, token) = await AdminAsync();

        // Продукт с описание и цена…
        var parvi = "Име,Код,Описание,Редовна цена\r\nПазен im1,IM1-PAZEN,<p>Описание.</p>,50\r\n";

        await PalenImportAsync(klient, token, Encoding.UTF8.GetBytes(parvi), "parvi.csv");

        // …после файл със СЪЩИЯ код, празно описание и нова цена.
        var vtori = "Име,Код,Описание,Редовна цена\r\nПазен im1,IM1-PAZEN,,60\r\n";

        var rezultat = await PalenImportAsync(klient, token, Encoding.UTF8.GetBytes(vtori), "vtori.csv");

        Assert.Equal(1, rezultat.Updated);

        var (opisanie, cena) = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var red = await baza.ProductVariants
                .AsNoTracking()
                .Include(variant => variant.Product)
                .Where(variant => variant.Sku == "IM1-PAZEN")
                .FirstAsync();

            return (red.Product!.Description, red.Price);
        });

        Assert.Equal("<p>Описание.</p>", opisanie);
        Assert.Equal(60m, cena);
    }

    [Fact]
    public async Task Grouped_i_external_se_propuskat_s_preduprezhdenie()
    {
        var (klient, token) = await AdminAsync();

        var csv = "Вид,Име,Код\r\n"
            + "simple,Прост im1,IM1-PROST\r\n"
            + "grouped,Групиран im1,IM1-GRUPA\r\n"
            + "external,Външен im1,IM1-VANSHEN\r\n";

        var rezultat = await PalenImportAsync(klient, token, Encoding.UTF8.GetBytes(csv), "grouped.csv");

        Assert.Equal(1, rezultat.Created);
        Assert.Equal(2, rezultat.Skipped);
        Assert.Equal(0, rezultat.Errors);

        var greshki = await GreshkiAsync(klient, token, rezultat.Id);

        Assert.Contains(greshki, red => red.Warning
            && red.Message.Contains("grouped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Variacii_v_nash_format_se_sglabyat_po_roditelya()
    {
        var (klient, token) = await AdminAsync();

        // Номерът е нарочно огромен: в споделената база малък номер може да
        // уцели истински продукт и мачването по наше ID да превърне
        // създаването в обновяване.
        var csv = new StringBuilder()
            .AppendLine("№,Вид,Код,Име,Редовна цена,Родителски,Име на атрибута 1,Стойност(и) на атрибута 1")
            .AppendLine("913077,variable,,Сглобен im1,,,Цвят im1,Черен | Син")
            .AppendLine(",variation,IM1-SG-CH,,100,id:913077,Цвят im1,Черен")
            .AppendLine(",variation,IM1-SG-SI,,110,id:913077,Цвят im1,Син")
            .ToString();

        var rezultat = await PalenImportAsync(klient, token, Encoding.UTF8.GetBytes(csv), "variacii.csv");

        Assert.Equal(1, rezultat.Created);
        Assert.Equal(0, rezultat.Errors);

        var produkt = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Products
                .AsNoTracking()
                .Include(red => red.Variants)
                .FirstOrDefaultAsync(red => red.Name == "Сглобен im1");
        });

        Assert.NotNull(produkt);
        Assert.Equal(2, produkt!.Variants.Count);
        Assert.NotEqual(
            produkt.Variants.First().AxisKey,
            produkt.Variants.Last().AxisKey);
    }

    [Fact]
    public async Task Variaciya_bez_roditel_e_greshka_po_red()
    {
        var (klient, token) = await AdminAsync();

        var csv = "Вид,Код,Име,Родителски\r\nvariation,IM1-SIRAK,Сирак im1,id:999999\r\n";

        var rezultat = await PalenImportAsync(klient, token, Encoding.UTF8.GetBytes(csv), "sirak.csv");

        Assert.Equal(0, rezultat.Created);
        Assert.Equal(1, rezultat.Errors);
    }

    // --- Границите и правата -------------------------------------------------------

    [Fact]
    public async Task Golyam_fayl_se_otkazva_s_yasna_greshka()
    {
        // През услугата, не по HTTP: 50 MB в тест са 50 MB мрежа за нищо.
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var import = dostavchik.GetRequiredService<IProductImportService>();

            using var prazen = new MemoryStream([1, 2, 3]);

            var rezultat = await import.UploadAsync(
                "ogromen.csv",
                Pero.Domain.Imports.ImportLimits.MaxFileBytes + 1,
                prazen);

            Assert.False(rezultat.Succeeded);
            Assert.Equal("import.too_large", rezultat.Code);
            Assert.Contains("50", rezultat.Error, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Redaktorat_nyama_dostap_do_importa()
    {
        var klient = await _fabrika.KlientAsync();
        var redaktor = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var forma = Forma(Encoding.UTF8.GetBytes("А,Б\r\n1,2\r\n"), "x.csv");
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/import/upload", accessToken: redaktor.AccessToken);

        zayavka.Content = forma;

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Pusnat_import_ne_se_puska_vtori_pat()
    {
        var (klient, token) = await AdminAsync();

        var csv = Encoding.UTF8.GetBytes("Име,Код\r\nЕднократен im1,IM1-EDIN\r\n");
        var kachen = await KachiAsync(klient, token, csv, "edin.csv");

        await StartirayAsync(klient, token, kachen.RunId, Mapvane(kachen));
        await IzpalniAsync(kachen.RunId);

        using var povtoren = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/import-runs/{kachen.RunId}/start",
            new { },
            token));

        Assert.Equal(HttpStatusCode.Conflict, povtoren.StatusCode);
    }

    // --- Помощници (общи и за другите импортни тестове) -----------------------------

    internal sealed record KolonaTyalo(int Index, string Header, string? SuggestedField, string[] Samples);

    internal sealed record PoleTyalo(string Key, string Label);

    internal sealed record UploadTyalo(
        Guid RunId,
        string FileName,
        string Source,
        int TotalRows,
        KolonaTyalo[] Columns,
        PoleTyalo[] Fields);

    internal sealed record PreviewTyalo(int RowNumber, string Action, string Name, string? Sku, string? Note);

    internal sealed record GreshkaTyalo(int RowNumber, string Message, bool Warning, string RawRow);

    internal sealed record DryRunTyalo(
        int TotalRows,
        int TotalProducts,
        int WillCreate,
        int WillUpdate,
        int WillSkip,
        int RowErrors,
        PreviewTyalo[] Preview,
        GreshkaTyalo[] Errors,
        string[] NewCategories,
        string[] NewBrands,
        string[] NewTags);

    internal sealed record OtchetTyalo(
        string[] CreatedCategories,
        string[] CreatedBrands,
        string[] CreatedTags,
        string[] CreatedSeries);

    internal sealed record RunTyalo(
        Guid Id,
        string Source,
        string FileName,
        string Status,
        string Currency,
        DateTimeOffset CreatedAt,
        DateTimeOffset? StartedAt,
        DateTimeOffset? FinishedAt,
        int TotalRows,
        int TotalProducts,
        int Created,
        int Updated,
        int Skipped,
        int Errors,
        int ImagesDownloaded,
        int ImagesFailed,
        int Processed,
        OtchetTyalo? Report);

    internal static byte[] Fikstura(string ime) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", ime));

    internal static byte[] WcFikstura() => Fikstura("wc-product-export-28-12-2026.csv");

    internal static MultipartFormDataContent Forma(byte[] bajtove, string ime)
    {
        var forma = new MultipartFormDataContent();
        var fayl = new ByteArrayContent(bajtove);

        fayl.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        forma.Add(fayl, "file", ime);

        return forma;
    }

    internal static async Task<UploadTyalo> KachiAsync(
        HttpClient klient,
        string token,
        byte[] bajtove,
        string ime)
    {
        using var forma = Forma(bajtove, ime);
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/import/upload", accessToken: token);

        zayavka.Content = forma;

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<UploadTyalo>())!;
    }

    /// <summary>Предложеното съпоставяне, както прозорецът би го пратил.</summary>
    internal static object Mapvane(UploadTyalo kachen, string? currency = null) => new
    {
        currency,
        mapping = kachen.Columns
            .Select(kolona => new { index = kolona.Index, field = kolona.SuggestedField })
            .ToArray(),
    };

    /// <summary>Същото, но снимките са „Не импортирай“ — тестът няма мрежа.</summary>
    internal static object BezSnimki(UploadTyalo kachen, string? currency = null) => new
    {
        currency,
        mapping = kachen.Columns
            .Select(kolona => new
            {
                index = kolona.Index,
                field = kolona.SuggestedField == "images" ? null : kolona.SuggestedField,
            })
            .ToArray(),
    };

    internal static async Task<DryRunTyalo> DryRunAsync(
        HttpClient klient,
        string token,
        Guid runId,
        object nastroyki)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/import-runs/{runId}/dry-run", nastroyki, token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<DryRunTyalo>())!;
    }

    internal static async Task StartirayAsync(
        HttpClient klient,
        string token,
        Guid runId,
        object nastroyki)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/import-runs/{runId}/start", nastroyki, token));

        Assert.Equal(HttpStatusCode.Accepted, otgovor.StatusCode);
    }

    /// <summary>
    /// Изпълнява фоновата задача направо, без Hangfire — моделът на
    /// насроченото публикуване.
    /// </summary>
    private Task IzpalniAsync(Guid runId) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var izpalnitel = dostavchik.GetRequiredService<ImportRunner>();

            await izpalnitel.RunAsync(runId);
        });

    internal static async Task<RunTyalo> SastoyanieAsync(HttpClient klient, string token, Guid runId)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/import-runs/{runId}", accessToken: token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<RunTyalo>())!;
    }

    internal static async Task<GreshkaTyalo[]> GreshkiAsync(HttpClient klient, string token, Guid runId)
    {
        using var otgovor = await klient.SendAsync(TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/import-runs/{runId}/errors", accessToken: token));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<GreshkaTyalo[]>())!;
    }

    /// <summary>Качва, пуска, изпълнява и връща крайното състояние.</summary>
    private async Task<RunTyalo> PalenImportAsync(
        HttpClient klient,
        string token,
        byte[] bajtove,
        string ime,
        string? currency = null)
    {
        var kachen = await KachiAsync(klient, token, bajtove, ime);

        await StartirayAsync(klient, token, kachen.RunId, BezSnimki(kachen, currency));
        await IzpalniAsync(kachen.RunId);

        var sastoyanie = await SastoyanieAsync(klient, token, kachen.RunId);

        Assert.True(
            sastoyanie.Status is "Done" or "Cancelled",
            $"Импортът завърши като {sastoyanie.Status}.");

        return sastoyanie;
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private Task<int> BroyProduktiAsync() =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.Products.CountAsync();
        });
}
