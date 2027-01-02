using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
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
    [InlineData("""{"format":"pdf","preset":"custom","from":"2010-01-01","to":"2021-12-31"}""", "report.period_too_long")]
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

    // --- Видът на реда (задача „Анализи → От началото“, Етап 2) ------------------

    private const string Ochakvan = ";11;1116,68;204,17;20,82;891,69;172,55;22,69;1086,93";

    private static object DveGodini(string? grupa, string format = "csv") =>
        new { preset = "custom", from = "2020-01-01", to = "2021-12-31", group = grupa, format };

    /// <summary>
    /// Две години по ден, седмица и месец: редовете са 731, 105 и 24, „Общо“ е
    /// едно и също, а без вид ред е както на екрана — по месеци.
    /// </summary>
    [Theory]
    [InlineData("day", "2021-12-31;1;58,33;0,00;0,00;58,33;12,49;4,08;74,90", "Общо: 731 дни", 731, "-po-dni")]
    [InlineData("week", "27–31 дек. 2021;2;66,66;0,00;0,00;66,66;14,98;8,16;89,80", "Общо: 105 седмици", 105, "-po-sedmici")]
    [InlineData("month", "декември 2021;7;725,02;37,50;20,82;666,70;126,73;18,61;812,04", "Общо: 24 месеца", 24, "-po-meseci")]
    [InlineData(null, "декември 2021;7;725,02;37,50;20,82;666,70;126,73;18,61;812,04", "Общо: 24 месеца", 24, "-po-meseci")]
    public async Task Vidat_na_reda_za_dve_godini(string? grupa, string parvi, string obshto, int broy, string naslavka)
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsJsonAsync(Adres, DveGodini(grupa));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var redove = await RedoveAsync(otgovor);

        Assert.Equal(parvi, redove[1]);
        Assert.Equal(obshto + Ochakvan, redove[^1]);
        Assert.Equal(broy, redove.Count - 2);
        Assert.Equal(broy.ToString(), otgovor.Headers.GetValues("X-Export-Rows").Single());

        // По дни името е старото; иначе казва вида на реда (Р279).
        var ime = naslavka == "-po-dni" ? string.Empty : naslavka;

        Assert.Equal($"analizi-prihodi-2020-01-01-2021-12-31{ime}.csv", ImeNaFayla(otgovor));
    }

    [Fact]
    public async Task Edin_mesec_i_edin_den()
    {
        var admin = await AdminAsync();

        var mesec = await CsvAsync(admin, new { preset = "custom", from = "2021-12-01", to = "2021-12-30", group = "month", format = "csv" });

        Assert.Equal(3, mesec.Count);
        Assert.Equal("1–30 дек. 2021;6;666,69;37,50;20,82;608,37;114,24;14,53;737,14", mesec[1]);
        Assert.Equal("Общо: 1 месец;6;666,69;37,50;20,82;608,37;114,24;14,53;737,14", mesec[2]);

        var den = await CsvAsync(admin, new { preset = "custom", from = "2021-12-10", to = "2021-12-10", group = "day", format = "csv" });

        Assert.Equal(3, den.Count);
        Assert.Equal("2021-12-10;1;149,99;0,00;16,65;133,34;27,47;4,08;164,89", den[1]);
        Assert.Equal("Общо: 1 ден;1;149,99;0,00;16,65;133,34;27,47;4,08;164,89", den[2]);
    }

    /// <summary>Непозволен вид ред е отказ, не тиха замяна (Р277): човек, поискал часове, не получава дни.</summary>
    [Theory]
    [InlineData("2021-12-01", "2021-12-30", "hour", "Непознат вид ред. Възможните за този период са: ден · седмица · месец.")]
    [InlineData("2021-12-01", "2021-12-30", "decade", "Непознат вид ред. Възможните за този период са: ден · седмица · месец.")]
    [InlineData("2021-12-10", "2021-12-10", "week", "Непознат вид ред. Възможните за този период са: час · ден.")]
    public async Task Nepozvolen_vid_red_e_otkaz(string ot, string doKoga, string grupa, string tekst)
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsJsonAsync(Adres, new { preset = "custom", from = ot, to = doKoga, group = grupa, format = "csv" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!;

        Assert.Equal("report.unknown_group", problem.Code);
        Assert.Equal(tekst, problem.Title);
    }

    /// <summary>Отговорът на страницата казва позволените видове с броя им — прозорецът не смята.</summary>
    [Fact]
    public async Task Spravkata_kazva_vidovete_s_broya_im()
    {
        var admin = await AdminAsync();

        using var dveGodini = await admin.GetAsync("/api/reports/revenue?preset=custom&from=2020-01-01&to=2021-12-31");
        using var edinDen = await admin.GetAsync("/api/reports/revenue?preset=custom&from=2021-12-10&to=2021-12-10");

        var a = (await dveGodini.Content.ReadFromJsonAsync<Pero.Application.Reports.RevenueReportSummary>())!;
        var b = (await edinDen.Content.ReadFromJsonAsync<Pero.Application.Reports.RevenueReportSummary>())!;

        Assert.Equal(
            new Pero.Application.Reports.ReportFileGroup[] { new("day", 731), new("week", 105), new("month", 24) },
            a.FileGroups);
        Assert.Equal(
            new Pero.Application.Reports.ReportFileGroup[] { new("hour", 24), new("day", 1) },
            b.FileGroups);
    }

    /// <summary>Панелът и API-то на различни адреси: трите заглавки се виждат от браузъра.</summary>
    [Fact]
    public async Task Zaglavkite_se_iznasyat_prez_cors()
    {
        var admin = await AdminAsync();

        using var zayavka = new HttpRequestMessage(HttpMethod.Post, Adres)
        {
            Content = JsonContent.Create(Dekemvri("csv")),
        };

        zayavka.Headers.Add("Origin", "http://localhost:5174");

        using var otgovor = await admin.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var iznoseni = otgovor.Headers.GetValues("Access-Control-Expose-Headers")
            .SelectMany(stoynost => stoynost.Split(',', StringSplitOptions.TrimEntries))
            .ToList();

        Assert.Contains("Content-Disposition", iznoseni);
        Assert.Contains("X-Export-Rows", iznoseni);
        Assert.Contains("X-Export-Products", iznoseni);
    }

    /// <summary>Редът в дневника носи и вида на реда.</summary>
    [Fact]
    public async Task Dnevnikat_kazva_vida_na_reda()
    {
        var admin = await AdminAsync();

        foreach (var grupa in new[] { "day", "week" })
        {
            using (var otgovor = await admin.PostAsJsonAsync(Adres, DveGodini(grupa)))
            {
                Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
            }

            var stranica = await admin.GetFromJsonAsync<AuditStranicaTyalo>(
                $"/api/audit?action={AuditActions.ReportExported}&entityType=report&entityId=prihodi&pageSize=1");

            Assert.Contains($"\"grupa\":\"{grupa}\"", Assert.Single(stranica!.Items).Changes, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Границата от 5000 реда за PDF е по избрания вид ред: „От началото“ с
    /// поръчка от 2012 г. е над 5000 дни, но под 200 месеца. Поръчката се маха накрая.
    /// </summary>
    [Fact]
    public async Task Granicata_za_pdf_e_po_vida_na_reda()
    {
        var admin = await AdminAsync();
        var scena = await PrihodiScenata.VzemiAsync(_fabrika);
        var variant = await _fabrika.VariantNaAsync(scena.B);
        var id = Guid.CreateVersion7();

        await _fabrika.VBazataAsync(async baza =>
        {
            baza.Orders.Add(new Pero.Domain.Orders.Order
            {
                Id = id,
                Number = $"PR12-{Guid.NewGuid():N}"[..21],
                AccessToken = Guid.NewGuid().ToString("N"),
                Status = Pero.Domain.Orders.OrderStatus.Dostavena,
                Email = "prihodi@pero.test",
                CustomerName = "Приходи Тестов",
                Phone = "0888000000",
                Subtotal = 10.00m,
                Discount = 0m,
                ShippingCost = 0m,
                Total = 10.00m,
                VatRate = 0.20m,
                Items =
                [
                    new Pero.Domain.Orders.OrderItem
                    {
                        Id = Guid.CreateVersion7(),
                        ProductId = scena.B,
                        ProductVariantId = variant,
                        ProductName = "Приходна писалка Б",
                        Sku = "PR21-B",
                        Quantity = 1,
                        UnitPrice = 10.00m,
                        LineTotal = 10.00m,
                        VatRate = 0.20m,
                    },
                ],
            });

            await baza.SaveChangesAsync();

            return await baza.Orders
                .Where(red => red.Id == id)
                .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.CreatedAt, new DateTimeOffset(2012, 1, 2, 10, 0, 0, TimeSpan.Zero)));
        });

        try
        {
            using (var poDni = await admin.PostAsJsonAsync(Adres, new { preset = "all", group = "day", format = "pdf", columns = new[] { "total" } }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, poDni.StatusCode);
                Assert.Equal("report.pdf_too_long", (await poDni.Content.ReadFromJsonAsync<ProblemTyalo>())!.Code);
            }

            using var poMeseci = await admin.PostAsJsonAsync(Adres, new { preset = "all", group = "month", format = "pdf", columns = new[] { "total" } });

            Assert.Equal(HttpStatusCode.OK, poMeseci.StatusCode);
            Assert.True(int.Parse(poMeseci.Headers.GetValues("X-Export-Rows").Single()) is > 170 and < 5000);
            Assert.EndsWith("-po-meseci.pdf", ImeNaFayla(poMeseci), StringComparison.Ordinal);
        }
        finally
        {
            await _fabrika.VBazataAsync(async baza =>
            {
                await baza.OrderItems.Where(red => red.OrderId == id).ExecuteDeleteAsync();

                return await baza.Orders.Where(red => red.Id == id).ExecuteDeleteAsync();
            });
        }
    }

    // --- Помощни ----------------------------------------------------------------

    private static async Task<List<string>> RedoveAsync(HttpResponseMessage otgovor) =>
        Encoding.UTF8.GetString(await otgovor.Content.ReadAsByteArrayAsync())
            .TrimStart('\uFEFF')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .ToList();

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
