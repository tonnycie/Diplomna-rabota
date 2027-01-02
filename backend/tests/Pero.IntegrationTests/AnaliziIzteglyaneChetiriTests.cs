using System.Net;
using System.Net.Http.Json;
using System.Text;
using Pero.Domain.Audit;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Файловете на „Поръчки“, „Вариации“, „Категории“ и „Кодове за отстъпка“
/// (задача „Анализи → четири справки“, Етап 5): готовият механизъм —
/// параметрите на справката, подредба, формат, колони; редовете от таблицата
/// на заданието за декември 2024.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziIzteglyaneChetiriTests
{
    private readonly PeroApiFactory _fabrika;

    public AnaliziIzteglyaneChetiriTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    private static Dictionary<string, object?> Dekemvri(string format, Dictionary<string, object?>? oshte = null)
    {
        var tyalo = new Dictionary<string, object?> { ["preset"] = "custom", ["from"] = "2024-12-01", ["to"] = "2024-12-30", ["format"] = format };

        foreach (var (klyuch, stoynost) in oshte ?? [])
        {
            tyalo[klyuch] = stoynost;
        }

        return tyalo;
    }

    public static TheoryData<string, string> Spravkite() => new()
    {
        { "/api/reports/orders/export", "porachki" },
        { "/api/reports/variations/export", "variacii" },
        { "/api/reports/categories/export", "kategorii" },
        { "/api/reports/coupons/export", "kodove" },
    };

    // --- Редовете от таблицата ----------------------------------------------------------

    [Fact]
    public async Task Porachki_csv()
    {
        var (admin, s) = await ScenaAsync();

        var redove = await CsvAsync(admin, "/api/reports/orders/export", Dekemvri("csv"));

        Assert.Equal("Дата;Поръчка;Тип на клиента;Продукти;Разпродадени продукти;Код за отстъпка;Чисти продажби (без ДДС)", redove[0]);
        Assert.Contains($"2024-12-05;{s.Nomera["S2"]};Връщащ се;Справочна писалка А | Справочна писалка Б × 3;4;SPR10;97,50", redove);
        Assert.Contains($"2024-12-02;{s.Nomera["S1"]};Нов;Справочна писалка А;1;;83,33", redove);
        Assert.Equal("Общо: 7 поръчки;;;;15;;473,37", redove[^1]);
        Assert.Equal(9, redove.Count);
    }

    [Fact]
    public async Task Variacii_csv()
    {
        var (admin, _) = await ScenaAsync();

        var redove = await CsvAsync(admin, "/api/reports/variations/export", Dekemvri("csv"));

        Assert.Equal("Заглавие на продукта;Код;Разпродадени продукти;Чисти продажби (без ДДС);Поръчки;Статус;Наличност", redove[0]);
        Assert.Contains("Справочна писалка А;SP-A;3;250,07;3;На привършване;3", redove);
        Assert.Contains("Справочна писалка В;SP-V;4;159,11;3;В наличност;Не се следи", redove);
        Assert.Equal("Общо: 2 вариации;;7;409,18;6;;", redove[^1]);
    }

    [Fact]
    public async Task Kategorii_csv()
    {
        var (admin, _) = await ScenaAsync();

        var redove = await CsvAsync(admin, "/api/reports/categories/export", Dekemvri("csv"));

        Assert.Equal("Категория;Разпродадени продукти;Чисти продажби (без ДДС);Продукти;Поръчки", redove[0]);
        Assert.Contains("Сцена писане › Сцена писалки;10;305,07;2;5", redove);
        Assert.Equal("Без категория;1;9,19;1;1", redove[^2]);
        Assert.Equal("Общо: 4 категории;15;473,37;4;7", redove[^1]);
    }

    [Fact]
    public async Task Kodove_csv()
    {
        var (admin, _) = await ScenaAsync();

        var redove = await CsvAsync(admin, "/api/reports/coupons/export", Dekemvri("csv"));

        Assert.Equal("Код;Поръчки;Върнати;Намаление (без ДДС);Валидност;Вид", redove[0]);
        Assert.Contains("SPR10;2;1;20,00;1–31 дек. 2024 (изтекъл);Процент · 10%", redove);
        Assert.Contains("SPRSTAR;1;0;4,17;;", redove);
        Assert.Equal("Общо: 2 кода;3;1;24,17;;", redove[^1]);
    }

    /// <summary>Филтърът важи и за файла: „С код за отстъпка“ и изборът на категории.</summary>
    [Fact]
    public async Task Filtarat_vazhi_i_za_fayla()
    {
        var (admin, s) = await ScenaAsync();

        var sKod = await CsvAsync(admin, "/api/reports/orders/export", Dekemvri("csv", new() { ["show"] = "coupon" }));
        var kategorii = await CsvAsync(admin, "/api/reports/categories/export", Dekemvri("csv", new()
        {
            ["categoryIds"] = new[] { s.Pisalki, s.Podaratsi },
        }));
        var model = await CsvAsync(admin, "/api/reports/variations/export", Dekemvri("csv", new() { ["modelOf"] = s.A }));

        Assert.Equal("Общо: 3 поръчки;;;;8;;189,98", sKod[^1]);
        Assert.Equal("Общо: 2 категории;10;305,07;2;5", kategorii[^1]);
        Assert.Equal("Общо: 3 вариации;;7;409,18;6;;", model[^1]);
        Assert.Contains("Справочна писалка Г;SP-G;0;0,00;0;Изчерпан;0", model);
    }

    /// <summary>Подредбата е тази на екрана, а първата колона е винаги вътре.</summary>
    [Fact]
    public async Task Podredbata_i_izbranite_koloni()
    {
        var (admin, s) = await ScenaAsync();

        var redove = await CsvAsync(admin, "/api/reports/orders/export", Dekemvri("csv", new()
        {
            ["sort"] = "net",
            ["desc"] = false,
            ["columns"] = new[] { "number", "net" },
        }));

        Assert.Equal("Дата;Поръчка;Чисти продажби (без ДДС)", redove[0]);
        Assert.Equal($"2024-12-30;{s.Nomera["S10"]};25,00", redove[1]);
        Assert.Equal("Общо: 7 поръчки;;473,37", redove[^1]);
    }

    // --- Трите формата, достъпът и отказите -------------------------------------------------

    [Theory]
    [MemberData(nameof(Spravkite))]
    public async Task Trite_formata_i_imeto(string adres, string ime)
    {
        var (admin, _) = await ScenaAsync();

        foreach (var (format, vid) in new[]
        {
            ("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            ("csv", "text/csv"),
            ("pdf", "application/pdf"),
        })
        {
            using var otgovor = await admin.PostAsJsonAsync(adres, Dekemvri(format));

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
            Assert.Equal(vid, otgovor.Content.Headers.ContentType?.MediaType);
            Assert.Equal($"analizi-{ime}-2024-12-01-2024-12-30.{format}", otgovor.Content.Headers.ContentDisposition?.FileNameStar
                ?? otgovor.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            Assert.True(int.Parse(otgovor.Headers.GetValues("X-Export-Rows").Single()) > 0);
        }
    }

    [Theory]
    [InlineData("/api/reports/orders/export", "Поръчки")]
    [InlineData("/api/reports/variations/export", "Вариации")]
    [InlineData("/api/reports/categories/export", "Категории")]
    [InlineData("/api/reports/coupons/export", "Кодове за отстъпка")]
    public async Task Imeto_na_lista_v_excel(string adres, string list)
    {
        var (admin, _) = await ScenaAsync();

        using var otgovor = await admin.PostAsJsonAsync(adres, Dekemvri("xlsx"));
        using var arhiv = new System.IO.Compression.ZipArchive(await otgovor.Content.ReadAsStreamAsync());
        using var chetec = new StreamReader(arhiv.GetEntry("xl/workbook.xml")!.Open());

        Assert.Contains($"<sheet name=\"{list}\"", await chetec.ReadToEndAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Spravkite))]
    public async Task Bez_vhod_401_redaktor_403_upravitel_200(string adres, string ime)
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

        Assert.NotEmpty(ime);
    }

    [Theory]
    [MemberData(nameof(Spravkite))]
    public async Task Otkazite(string adres, string ime)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await OtkazAsync(admin, adres, Dekemvri("docx"), "report.unknown_format");
        await OtkazAsync(admin, adres, Dekemvri("csv", new() { ["columns"] = new[] { "cena" } }), "report.unknown_column");
        await OtkazAsync(admin, adres, Dekemvri("csv", new() { ["sort"] = "cena" }), "report.unknown_sort");
        await OtkazAsync(admin, adres, new Dictionary<string, object?> { ["preset"] = "decade", ["format"] = "csv" }, "report.invalid_period");
        await OtkazAsync(admin, adres, new Dictionary<string, object?> { ["compare"] = "decade", ["format"] = "csv" }, "report.unknown_comparison");

        var (klyuch, mnogo, kod) = ime switch
        {
            "porachki" => ("show", (object)"vip", "report.unknown_show"),
            "variacii" => ("productIds", Enumerable.Range(0, 6).Select(_ => Guid.CreateVersion7()).ToArray(), "report.too_many_products"),
            "kategorii" => ("categoryIds", Enumerable.Range(0, 6).Select(_ => Guid.CreateVersion7()).ToArray(), "report.too_many_categories"),
            _ => ("keys", Enumerable.Range(0, 6).Select(index => $"k{index}").ToArray(), "report.too_many_coupons"),
        };

        await OtkazAsync(admin, adres, Dekemvri("csv", new() { [klyuch] = mnogo }), kod);

        if (ime != "porachki")
        {
            await OtkazAsync(admin, adres, Dekemvri("csv", new() { ["q"] = new string('а', 101) }), "validation_failed");
        }
    }

    /// <summary>Изтеглянето оставя ред в дневника, както на другите справки.</summary>
    [Theory]
    [MemberData(nameof(Spravkite))]
    public async Task Redat_v_dnevnika(string adres, string ime)
    {
        var (admin, _) = await ScenaAsync();

        using (var otgovor = await admin.PostAsJsonAsync(adres, Dekemvri("pdf")))
        {
            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }

        var stranica = await admin.GetFromJsonAsync<AuditStranicaTyalo>(
            $"/api/audit?action={AuditActions.ReportExported}&entityType=report&entityId={ime}&pageSize=1");
        var red = Assert.Single(stranica!.Items);

        Assert.Contains("\"format\":\"pdf\"", red.Changes, StringComparison.Ordinal);
        Assert.Contains($"analizi-{ime}-2024-12-01-2024-12-30.pdf", red.Changes, StringComparison.Ordinal);
        Assert.Contains("\"period\":{\"ot\":\"2024-12-01\",\"do\":\"2024-12-30\"}", red.Changes, StringComparison.Ordinal);
    }

    /// <summary>Критерий 10: име, имейл и телефон няма и във файловете.</summary>
    [Theory]
    [MemberData(nameof(Spravkite))]
    public async Task Lichnite_danni_ne_vlizat_vav_fayla(string adres, string ime)
    {
        var (admin, _) = await ScenaAsync();

        foreach (var format in new[] { "csv", "xlsx" })
        {
            using var otgovor = await admin.PostAsJsonAsync(adres, Dekemvri(format));
            var baytove = await otgovor.Content.ReadAsByteArrayAsync();
            var tekst = format == "csv" ? Encoding.UTF8.GetString(baytove) : XlsxTekst(baytove);

            Assert.DoesNotContain(SpravkiScena.Imeyl, tekst, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Справки Тестов", tekst, StringComparison.Ordinal);
            Assert.DoesNotContain("0888123456", tekst, StringComparison.Ordinal);
        }

        Assert.NotEmpty(ime);
    }

    // --- Помощни ----------------------------------------------------------------------

    private async Task<(HttpClient Admin, SpravkiScena Scena)> ScenaAsync()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (admin, await SpravkiScenata.VzemiAsync(_fabrika));
    }

    private static async Task<List<string>> CsvAsync(HttpClient klient, string adres, object tyalo)
    {
        using var otgovor = await klient.PostAsJsonAsync(adres, tyalo);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return Encoding.UTF8.GetString(await otgovor.Content.ReadAsByteArrayAsync())
            .TrimStart('\uFEFF')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }

    private static async Task OtkazAsync(HttpClient klient, string adres, object tyalo, string kod)
    {
        using var otgovor = await klient.PostAsJsonAsync(adres, tyalo);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal(kod, (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!.Code);
    }

    /// <summary>Целият текст на листа и споделените низове — за търсене в Excel файла.</summary>
    private static string XlsxTekst(byte[] baytove)
    {
        using var arhiv = new System.IO.Compression.ZipArchive(new MemoryStream(baytove));

        return string.Concat(arhiv.Entries
            .Where(chast => chast.FullName.EndsWith(".xml", StringComparison.Ordinal))
            .Select(chast =>
            {
                using var chetec = new StreamReader(chast.Open());

                return chetec.ReadToEnd();
            }));
    }
}
