using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Pero.Domain.Audit;
using Pero.Domain.Reports;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Общото изтегляне на справките (задача „Анализи → Приходи“, Етап 4) през
/// „Приходи“ с контролните поръчки от 3.1. Продуктовата страна е в
/// `AnaliziProduktiTests` — там е сцената ѝ.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziIzteglyaneTests
{
    private const string Adres = "/api/reports/revenue/export";

    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly PeroApiFactory _fabrika;

    public AnaliziIzteglyaneTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    private static object Dekemvri(string format, string[]? koloni = null, string? sort = null, bool desc = true) =>
        new { preset = "custom", from = "2021-12-01", to = "2021-12-30", format, columns = koloni, sort, desc };

    // --- Достъп ----------------------------------------------------------------

    [Theory]
    [InlineData("/api/reports/revenue/export")]
    [InlineData("/api/reports/products/export")]
    public async Task Bez_vhod_e_401_a_za_redaktor_403(string adres)
    {
        var gost = await _fabrika.KlientAsync();

        using (var otgovor = await gost.PostAsJsonAsync(adres, new { format = "csv" }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        }

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using (var otgovor = await redaktor.PostAsJsonAsync(adres, new { format = "csv" }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
        }

        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using (var otgovor = await upravitel.PostAsJsonAsync(adres, new { format = "csv" }))
        {
            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }
    }

    // --- Трите формата ------------------------------------------------------------

    [Theory]
    [InlineData("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "PK")]
    [InlineData("csv", "text/csv", "\uFEFF")]
    [InlineData("pdf", "application/pdf", "%PDF")]
    public async Task Trite_formata_s_tip_i_ime(string format, string vid, string nachalo)
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsJsonAsync(Adres, Dekemvri(format));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal(vid, otgovor.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"analizi-prihodi-2021-12-01-2021-12-30.{format}", ImeNaFayla(otgovor));
        Assert.Equal("30", otgovor.Headers.GetValues("X-Export-Rows").Single());

        var baytove = await otgovor.Content.ReadAsByteArrayAsync();

        Assert.StartsWith(nachalo, Encoding.UTF8.GetString(baytove, 0, Math.Min(4, baytove.Length)), StringComparison.Ordinal);
    }

    // --- Редовете и „Общо“ ----------------------------------------------------------

    /// <summary>
    /// Всички 30 реда, макар страницата да е по 25; „Общо“ = картите и сборният
    /// ред; най-новото е отгоре; денят в CSV е ISO.
    /// </summary>
    [Fact]
    public async Task Vsichki_redove_i_obshto_sa_kartite()
    {
        var admin = await AdminAsync();

        var redove = await CsvAsync(admin, Dekemvri("csv"));

        Assert.Equal(
            "Дата;Поръчки;Брутни продажби (без ДДС);Върнати (без ДДС);Отстъпки от купони (без ДДС);Чисти продажби (без ДДС);ДДС;Доставка (без ДДС);Общо продажби (с ДДС)",
            redove[0]);
        Assert.Equal(32, redove.Count);
        Assert.Equal("2021-12-30;1;8,33;0,00;0,00;8,33;2,49;4,08;14,90", redove[1]);
        Assert.Equal("2021-12-01;2;208,31;0,00;0,00;208,31;42,48;4,08;254,87", redove[30]);
        Assert.Equal("Общо: 30 дни;6;666,69;37,50;20,82;608,37;114,24;14,53;737,14", redove[^1]);

        using var spravka = await admin.GetAsync("/api/reports/revenue?preset=custom&from=2021-12-01&to=2021-12-30");
        var danni = (await spravka.Content.ReadFromJsonAsync<Pero.Application.Reports.RevenueReportSummary>())!;

        Assert.Equal(608.37m, danni.Cards.Net.Value);
        Assert.Equal(737.14m, danni.Totals.Total);
    }

    /// <summary>Избраните колони в реда на екрана; датата е вътре, и да не е поискана.</summary>
    [Fact]
    public async Task Izbranite_koloni_i_redat_im()
    {
        var admin = await AdminAsync();

        var redove = await CsvAsync(admin, Dekemvri("csv", ["total", "orders"]));

        Assert.Equal("Дата;Поръчки;Общо продажби (с ДДС)", redove[0]);
        Assert.Equal("Общо: 30 дни;6;737,14", redove[^1]);
    }

    /// <summary>Подредбата е от екрана; при равенство по-новата дата е първа.</summary>
    [Fact]
    public async Task Podredbata_e_ot_ekrana()
    {
        var admin = await AdminAsync();

        var redove = await CsvAsync(admin, Dekemvri("csv", ["total"], sort: "total"));

        Assert.Equal(
            ["2021-12-01;254,87", "2021-12-02;200,00", "2021-12-10;164,89", "2021-12-15;102,48", "2021-12-30;14,90", "2021-12-29;0,00"],
            redove.Skip(1).Take(6));

        var vazhodyashto = await CsvAsync(admin, Dekemvri("csv", ["total"], sort: "date", desc: false));

        Assert.Equal("2021-12-01;254,87", vazhodyashto[1]);
    }

    /// <summary>По седмици първата колона е „Седмица“ с текста от екрана.</summary>
    [Fact]
    public async Task Po_sedmici_parvata_kolona_e_tekst()
    {
        var admin = await AdminAsync();

        var redove = await CsvAsync(admin, new
        {
            preset = "custom",
            from = "2021-12-01",
            to = "2021-12-30",
            group = "week",
            format = "csv",
            columns = new[] { "net" },
        });

        Assert.Equal(["Седмица;Чисти продажби (без ДДС)", "27–30 дек. 2021;8,33"], redove.Take(2));
        Assert.Equal("1–5 дек. 2021;374,98", redove[5]);
        Assert.Equal("Общо: 5 седмици;608,37", redove[^1]);
    }

    // --- Excel ------------------------------------------------------------------------

    [Fact]
    public async Task Excel_se_chete_kato_zip_i_xml()
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsJsonAsync(Adres, Dekemvri("xlsx"));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        using var arhiv = new ZipArchive(new MemoryStream(await otgovor.Content.ReadAsByteArrayAsync()), ZipArchiveMode.Read);

        string Chast(string pat)
        {
            using var chetec = new StreamReader(arhiv.GetEntry(pat)!.Open(), Encoding.UTF8);

            return chetec.ReadToEnd();
        }

        var list = XDocument.Parse(Chast("xl/worksheets/sheet1.xml"));
        var kletki = list.Descendants(S + "c").ToDictionary(kletka => (string)kletka.Attribute("r")!);

        // A2 е 30.12.2021 като истинска дата; C2 — брутните като пари; I32 — общото.
        Assert.Equal(XlsxWriter.SerienNomer(new DateOnly(2021, 12, 30)).ToString(), kletki["A2"].Element(S + "v")!.Value);
        Assert.Equal("3", (string?)kletki["A2"].Attribute("s"));
        Assert.Equal("8.33", kletki["C2"].Element(S + "v")!.Value);
        Assert.Equal("2", (string?)kletki["C2"].Attribute("s"));
        Assert.Equal("737.14", kletki["I32"].Element(S + "v")!.Value);
        Assert.Equal("Общо: 30 дни", kletki["A32"].Value);

        Assert.Equal("frozen", (string?)list.Descendants(S + "pane").Single().Attribute("state"));
        Assert.Contains("#,##0.00 &quot;€&quot;", Chast("xl/styles.xml"), StringComparison.Ordinal);
        Assert.Contains("<sheet name=\"Приходи\"", Chast("xl/workbook.xml"), StringComparison.Ordinal);
    }

    // --- Отказите ------------------------------------------------------------------

    [Theory]
    [InlineData("""{"format":"docx"}""", "report.unknown_format")]
    [InlineData("""{}""", "report.unknown_format")]
    [InlineData("""{"format":"csv","columns":["date","price"]}""", "report.unknown_column")]
    [InlineData("""{"format":"csv","sort":"price"}""", "report.unknown_sort")]
    [InlineData("""{"format":"csv","preset":"decade"}""", "report.invalid_period")]
    [InlineData("""{"format":"pdf","preset":"custom","from":"2020-01-01","to":"2021-12-31"}""", "report.period_too_long")]
    [InlineData("""{"format":"csv","compare":"decade"}""", "report.unknown_comparison")]
    public async Task Otkazite(string tyalo, string kod)
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync(Adres, new StringContent(tyalo, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal(kod, (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!.Code);
    }

    // --- Дневникът ---------------------------------------------------------------

    /// <summary>Всяко изтегляне е ред в дневника с подробностите; отказът — не.</summary>
    [Fact]
    public async Task Redat_v_dnevnika()
    {
        var admin = await AdminAsync();
        var predi = await BroyVDnevnikaAsync(admin);

        using (var otgovor = await admin.PostAsJsonAsync(Adres, Dekemvri("pdf", ["net"])))
        {
            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }

        using (var otkaz = await admin.PostAsJsonAsync(Adres, Dekemvri("docx")))
        {
            Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
        }

        var stranica = await admin.GetFromJsonAsync<AuditStranicaTyalo>(
            $"/api/audit?action={AuditActions.ReportExported}&entityType=report&entityId=prihodi&pageSize=1");

        Assert.Equal(predi + 1, stranica!.Total);

        var red = Assert.Single(stranica.Items);

        Assert.Equal(PeroApiFactory.AdminImeyl, red.UserEmail);
        Assert.Contains("\"format\":\"pdf\"", red.Changes, StringComparison.Ordinal);
        Assert.Contains("analizi-prihodi-2021-12-01-2021-12-30.pdf", red.Changes, StringComparison.Ordinal);
        Assert.Contains("\"redove\":30", red.Changes, StringComparison.Ordinal);
        Assert.Contains("\"koloni\":[\"date\",\"net\"]", red.Changes, StringComparison.Ordinal);
        Assert.Contains("\"period\":{\"ot\":\"2021-12-01\",\"do\":\"2021-12-30\"}", red.Changes, StringComparison.Ordinal);
    }

    // --- Помощни ----------------------------------------------------------------

    private async Task<HttpClient> AdminAsync()
    {
        await PrihodiScenata.VzemiAsync(_fabrika);

        return await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
    }

    private static async Task<List<string>> CsvAsync(HttpClient klient, object tyalo)
    {
        using var otgovor = await klient.PostAsJsonAsync(Adres, tyalo);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return Encoding.UTF8.GetString(await otgovor.Content.ReadAsByteArrayAsync())
            .TrimStart('\uFEFF')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }

    private static async Task<int> BroyVDnevnikaAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<AuditStranicaTyalo>(
            $"/api/audit?action={AuditActions.ReportExported}&entityType=report&entityId=prihodi&pageSize=1"))!.Total;

    private static string? ImeNaFayla(HttpResponseMessage otgovor) =>
        otgovor.Content.Headers.ContentDisposition?.FileNameStar
        ?? otgovor.Content.Headers.ContentDisposition?.FileName?.Trim('"');
}
