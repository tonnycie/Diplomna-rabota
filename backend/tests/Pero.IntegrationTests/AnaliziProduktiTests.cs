using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Application.Reports;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Продукти“ по HTTP (задача „Анализи“, Етап 2).
///
/// Контролните поръчки от 2.4 са върху ТРИ СОБСТВЕНИ продукта: базата е обща
/// и в нея има поръчки от други тестове, затова всяка проверка за точно число
/// е с `productIds` на своите продукти. Чужди поръчки не се трият.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziProduktiTests
{
    private const string Dekemvri = "preset=custom&from=2026-12-01&to=2026-12-30";

    private readonly PeroApiFactory _fabrika;

    public AnaliziProduktiTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Достъп ----------------------------------------------------------------

    [Theory]
    [InlineData("/api/reports/products/summary")]
    [InlineData("/api/reports/products")]
    [InlineData("/api/reports/products/export")]
    public async Task Bez_vhod_e_401_a_za_redaktor_403(string adres)
    {
        var gost = await _fabrika.KlientAsync();

        using (var otgovor = await ZayavkaAsync(gost, adres))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        }

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using (var otgovor = await ZayavkaAsync(redaktor, adres))
        {
            Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
        }
    }

    [Fact]
    public async Task Upravitelyat_vizhda_analizite()
    {
        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var otgovor = await upravitel.GetAsync("/api/reports/products/summary");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
    }

    // --- Контролните поръчки (2.4) -----------------------------------------

    [Fact]
    public async Task Kartite_s_predhodna_godina()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&compare=year&{s.Idta()}");

        Assert.Equal(new ReportRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 30)), obobshtenie.Period);
        Assert.Equal(new ReportRange(new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 30)), obobshtenie.Comparison);

        Assert.Equal(new ReportCard(14m, 5m, TrendKind.Nagore, 180), obobshtenie.Cards.Items);
        Assert.Equal(new ReportCard(608.37m, 108.33m, TrendKind.Nagore, 462), obobshtenie.Cards.Net);
        Assert.Equal(new ReportCard(6m, 2m, TrendKind.Nagore, 200), obobshtenie.Cards.Orders);
    }

    [Fact]
    public async Task Kartite_s_predhoden_period()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&compare=period&{s.Idta()}");

        Assert.Equal(new ReportRange(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)), obobshtenie.Comparison);
        Assert.Equal(new ReportCard(14m, 3m, TrendKind.Nagore, 367), obobshtenie.Cards.Items);
        Assert.Equal(new ReportCard(608.37m, 208.33m, TrendKind.Nagore, 192), obobshtenie.Cards.Net);
        Assert.Equal(new ReportCard(6m, 2m, TrendKind.Nagore, 200), obobshtenie.Cards.Orders);
    }

    [Fact]
    public async Task Redovete_na_tablicata_i_sborat()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, $"{Dekemvri}&{s.Idta()}");

        var a = Assert.Single(stranica.Items, red => red.ProductId == s.A);
        var b = Assert.Single(stranica.Items, red => red.ProductId == s.B);
        var v = Assert.Single(stranica.Items, red => red.ProductId == s.V);

        Assert.Equal((4, 324.08m, 3), (a.Items, a.Net, a.Orders));
        Assert.Equal((4, 30.56m, 2), (b.Items, b.Net, b.Orders));
        Assert.Equal((6, 253.73m, 3), (v.Items, v.Net, v.Orders));

        // „Поръчки“ в сбора са РАЗЛИЧНИ поръчки: 6, а не 3 + 2 + 3.
        Assert.Equal(new ProductReportTotals(3, 14, 608.37m, 6), stranica.Totals);

        // Подразбирането е по разпродадените, низходящо; при равенство — по име.
        Assert.Equal([s.V, s.A, s.B], stranica.Items.Select(red => red.ProductId!.Value));
    }

    [Fact]
    public async Task Tochkite_po_dni()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&{s.Idta()}");

        Assert.Equal(ReportGrouping.Den, obobshtenie.Group);
        Assert.Equal(["day", "week"], obobshtenie.AllowedGroups);
        Assert.Equal(30, obobshtenie.Points.Count);

        var poDen = obobshtenie.Points.ToDictionary(tochka => tochka.Start.Day);

        Assert.Equal((4, 208.31m, 2), (poDen[1].Items, poDen[1].Net, poDen[1].Orders));
        Assert.Equal((2, 166.67m, 1), (poDen[2].Items, poDen[2].Net, poDen[2].Orders));
        Assert.Equal((5, 133.34m, 1), (poDen[10].Items, poDen[10].Net, poDen[10].Orders));
        Assert.Equal((2, 91.72m, 1), (poDen[15].Items, poDen[15].Net, poDen[15].Orders));
        Assert.Equal((1, 8.33m, 1), (poDen[30].Items, poDen[30].Net, poDen[30].Orders));

        var ostanalite = obobshtenie.Points.Where(tochka => tochka.Start.Day is not (1 or 2 or 10 or 15 or 30)).ToList();

        Assert.Equal(25, ostanalite.Count);
        Assert.All(ostanalite, tochka => Assert.Equal((0, 0m, 0), (tochka.Items, tochka.Net, tochka.Orders)));

        // Сравнението е със същото групиране: 30 дни от декември 2025.
        Assert.Equal(30, obobshtenie.ComparisonPoints.Count);
        Assert.Equal(108.33m, obobshtenie.ComparisonPoints.Sum(tochka => tochka.Net));
    }

    [Fact]
    public async Task Tochkite_po_sedmici()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&group=week&{s.Idta()}");

        Assert.Equal(ReportGrouping.Sedmica, obobshtenie.Group);
        Assert.Equal([374.98m, 133.34m, 91.72m, 0m, 8.33m], obobshtenie.Points.Select(tochka => tochka.Net));
        Assert.Equal(new DateOnly(2026, 12, 1), obobshtenie.Points[0].Start);
        Assert.Equal(new DateOnly(2026, 12, 6), obobshtenie.Points[0].End);
        Assert.Equal(new DateOnly(2026, 12, 30), obobshtenie.Points[^1].End);
    }

    [Fact]
    public async Task Edin_den_e_po_chas()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(
            admin,
            $"preset=custom&from=2026-12-10&to=2026-12-10&group=day&{s.Idta()}");

        Assert.Equal(ReportGroups.Chas, obobshtenie.Group);
        Assert.Equal(["hour"], obobshtenie.AllowedGroups);
        Assert.Equal(24, obobshtenie.Points.Count);

        var chas12 = Assert.Single(obobshtenie.Points, tochka => tochka.Items > 0);

        Assert.Equal(12, chas12.Hour);
        Assert.Equal((5, 133.34m, 1), (chas12.Items, chas12.Net, chas12.Orders));
    }

    /// <summary>Излезе ли друго, отстъпката е разпределена СЛЕД филтъра.</summary>
    [Fact]
    public async Task Samo_produkt_B()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&productIds={s.B}");

        Assert.Equal(4m, obobshtenie.Cards.Items.Value);
        Assert.Equal(30.56m, obobshtenie.Cards.Net.Value);
        Assert.Equal(2m, obobshtenie.Cards.Orders.Value);
        Assert.Empty(obobshtenie.ProductSeries);
    }

    [Fact]
    public async Task Sravnenieto_na_tri_produkta_dava_po_liniya_za_vseki()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&{s.Idta()}");

        Assert.Equal([s.A, s.B, s.V], obobshtenie.ProductSeries.Select(seriya => seriya.ProductId));
        Assert.Equal([324.08m, 30.56m, 253.73m], obobshtenie.ProductSeries.Select(seriya => seriya.Net));
        Assert.All(obobshtenie.ProductSeries, seriya =>
        {
            Assert.Equal(30, seriya.Points.Count);
            Assert.Equal(seriya.Net, seriya.Points.Sum(tochka => tochka.Net));
        });
    }

    /// <summary>
    /// Критерий 3: картата = сборът на точките = сборният ред = редът „Общо“ във
    /// файла — с филтър и с търсене.
    /// </summary>
    [Theory]
    [InlineData("filtar")]
    [InlineData("tarsene")]
    public async Task Kartata_tochkite_sborat_i_faylat_savpadat(string vid)
    {
        var (admin, s) = await ScenaAsync();
        var filtar = vid == "filtar" ? s.Idta() : $"q={Uri.EscapeDataString(Scena.ObshtaDuma)}";

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&{filtar}");
        var stranica = await StranicaAsync(admin, $"{Dekemvri}&{filtar}");
        var obshto = PosledenRed(await FaylAsync(admin, $"{Dekemvri}&{filtar}"));

        Assert.Equal(14m, obobshtenie.Cards.Items.Value);
        Assert.Equal(608.37m, obobshtenie.Cards.Net.Value);
        Assert.Equal(obobshtenie.Cards.Items.Value, obobshtenie.Points.Sum(tochka => tochka.Items));
        Assert.Equal(obobshtenie.Cards.Net.Value, obobshtenie.Points.Sum(tochka => tochka.Net));
        Assert.Equal(obobshtenie.Cards.Items.Value, stranica.Totals.Items);
        Assert.Equal(obobshtenie.Cards.Net.Value, stranica.Totals.Net);
        Assert.Equal(obobshtenie.Cards.Orders.Value, stranica.Totals.Orders);

        Assert.Equal("Общо: 3 продукта", obshto[0]);
        Assert.Equal("14", obshto[2]);
        Assert.Equal("608,37", obshto[3]);
        Assert.Equal("6", obshto[4]);
    }

    // --- Файлът ----------------------------------------------------------------

    [Fact]
    public async Task Faylat_e_za_balgarski_excel()
    {
        var (admin, s) = await ScenaAsync();

        using var otgovor = await ZayavkaAsync(admin, $"/api/reports/products/export?{Dekemvri}&{s.Idta()}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("analizi-produkti-2026-12-01-2026-12-30.csv", otgovor.Content.Headers.ContentDisposition?.FileNameStar
            ?? otgovor.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var baytove = await otgovor.Content.ReadAsByteArrayAsync();

        Assert.Equal([0xEF, 0xBB, 0xBF], baytove.Take(3));

        var redove = Redove(baytove);

        Assert.Equal(
            "Заглавие на продукта;Код;Разпродадени продукти;Чисти продажби (без ДДС);Поръчки;Категории;Вариации;Наличност",
            redove[0]);
        Assert.Equal(5, redove.Count);
        Assert.StartsWith("Аналитична писалка В;AN-V;", redove[1]);
        Assert.Contains(";253,73;", redove[1]);
    }

    // --- Общото изтегляне (задача „Анализи → Приходи“, Етап 4) -------------------

    [Theory]
    [InlineData("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("csv", "text/csv")]
    [InlineData("pdf", "application/pdf")]
    public async Task Izteglyaneto_v_trite_formata(string format, string vid)
    {
        var (admin, s) = await ScenaAsync();

        using var otgovor = await admin.PostAsJsonAsync("/api/reports/products/export", new
        {
            preset = "custom",
            from = "2026-12-01",
            to = "2026-12-30",
            productIds = new[] { s.A, s.B, s.V },
            format,
        });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal(vid, otgovor.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"analizi-produkti-2026-12-01-2026-12-30.{format}", otgovor.Content.Headers.ContentDisposition?.FileNameStar
            ?? otgovor.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("3", otgovor.Headers.GetValues("X-Export-Rows").Single());
    }

    /// <summary>
    /// Файлът носи ВСИЧКИ редове на търсенето (30), не само страницата от 25;
    /// избраните колони са в реда на екрана, а заглавието е винаги вътре.
    /// </summary>
    [Fact]
    public async Task Izteglyaneto_nosi_vsichki_redove_i_izbranite_koloni()
    {
        var (admin, _) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, $"{Dekemvri}&q={Uri.EscapeDataString(Scena.DumaZaTrideset)}&pageSize=25");

        using var otgovor = await admin.PostAsJsonAsync("/api/reports/products/export", new
        {
            preset = "custom",
            from = "2026-12-01",
            to = "2026-12-30",
            q = Scena.DumaZaTrideset,
            sort = "name",
            desc = false,
            format = "csv",
            columns = new[] { "orders", "sku" },
        });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var redove = Redove(await otgovor.Content.ReadAsByteArrayAsync());

        Assert.Equal(25, stranica.Items.Count);
        Assert.Equal(30, stranica.Total);
        Assert.Equal(32, redove.Count);
        Assert.Equal("Заглавие на продукта;Код;Поръчки", redove[0]);
        Assert.Equal($"{Scena.DumaZaTrideset} 01;AN-T01;1", redove[1]);
        Assert.Equal("Общо: 30 продукта;;30", redove[^1]);
    }

    // --- Отказите --------------------------------------------------------------

    [Theory]
    [InlineData("preset=decade", "report.invalid_period")]
    [InlineData("preset=custom", "report.invalid_period")]
    [InlineData("preset=custom&from=2026-12-01", "report.invalid_period")]
    [InlineData("preset=custom&from=2026-12-10&to=2026-12-01", "report.invalid_period")]
    [InlineData("preset=custom&from=2010-01-01&to=2025-12-31", "report.period_too_long")]
    [InlineData("compare=decade", "report.unknown_comparison")]
    public async Task Otkazite_na_perioda_i_sravnenieto(string zapitvane, string kod)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        foreach (var adres in new[] { "/api/reports/products/summary", "/api/reports/products", "/api/reports/products/export" })
        {
            await OtkazAsync(admin, $"{adres}?{zapitvane}", kod);
        }
    }

    [Fact]
    public async Task Badesht_den_e_otkaz()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var utre = ShopTime.DateOf(DateTimeOffset.UtcNow).AddDays(1);

        await OtkazAsync(
            admin,
            $"/api/reports/products/summary?preset=custom&from=2026-12-01&to={utre:yyyy-MM-dd}",
            "report.invalid_period");
    }

    [Fact]
    public async Task Nepoznata_podredba_e_otkaz()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await OtkazAsync(admin, "/api/reports/products?sort=price", "report.unknown_sort");
        await OtkazAsync(admin, "/api/reports/products/export?sort=price", "report.unknown_sort");
    }

    [Fact]
    public async Task Nad_pet_produkta_e_otkaz()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var shest = string.Join("&", Enumerable.Range(0, 6).Select(_ => $"productIds={Guid.CreateVersion7()}"));

        var problem = await OtkazAsync(admin, $"/api/reports/products/summary?{shest}", "report.too_many_products");

        Assert.Equal("Сравняват се до 5 продукта.", problem.Title);
    }

    [Theory]
    [InlineData("/api/reports/products?pageSize=0")]
    [InlineData("/api/reports/products?pageSize=201")]
    [InlineData("/api/reports/products?page=0")]
    [InlineData("/api/reports/products/summary?preset=custom&from=abc&to=2026-12-01")]
    [InlineData("/api/reports/products?productIds=ne-e-id")]
    public async Task Necheetimoto_e_validation_failed(string adres)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await OtkazAsync(admin, adres, "validation_failed");
    }

    [Fact]
    public async Task Tarseneto_nad_sto_znaka_e_validation_failed()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await OtkazAsync(admin, $"/api/reports/products?q={new string('а', 101)}", "validation_failed");
    }

    // --- Подредба и страници ------------------------------------------------

    [Theory]
    [InlineData("items", true, "V,A,B")]
    [InlineData("items", false, "A,B,V")]
    [InlineData("net", true, "A,V,B")]
    [InlineData("net", false, "B,V,A")]
    [InlineData("orders", true, "A,V,B")]
    [InlineData("orders", false, "B,A,V")]
    [InlineData("name", false, "A,B,V")]
    [InlineData("name", true, "V,B,A")]
    [InlineData("sku", false, "A,B,V")]
    [InlineData("sku", true, "V,B,A")]
    [InlineData("stock", true, "B,A,V")]
    [InlineData("stock", false, "A,B,V")]
    public async Task Podredbata_po_shestte_poleta(string pole, bool nizhodyashto, string ochakvano)
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, $"{Dekemvri}&{s.Idta()}&sort={pole}&desc={nizhodyashto}");

        Assert.Equal(ochakvano.Split(',').Select(s.Po), stranica.Items.Select(red => red.ProductId!.Value));
    }

    [Fact]
    public async Task Stranicite_i_sborat_pri_edin_red_na_stranica()
    {
        var (admin, s) = await ScenaAsync();

        var parva = await StranicaAsync(admin, $"{Dekemvri}&{s.Idta()}&pageSize=1");
        var treta = await StranicaAsync(admin, $"{Dekemvri}&{s.Idta()}&pageSize=1&page=3");

        Assert.Single(parva.Items);
        Assert.Equal(3, parva.Total);
        Assert.Equal(s.V, parva.Items[0].ProductId);
        Assert.Equal(s.B, Assert.Single(treta.Items).ProductId);

        // Сборът е за ЦЕЛИЯ филтър, не за страницата.
        Assert.Equal(new ProductReportTotals(3, 14, 608.37m, 6), parva.Totals);
        Assert.Equal(parva.Totals, treta.Totals);
    }

    // --- Особените редове ------------------------------------------------------

    /// <summary>
    /// Изрично избран продукт без продажби излиза с нули; продуктът, който го
    /// няма в каталога, остава с името и кода от последната поръчка.
    /// </summary>
    [Fact]
    public async Task Izbran_bez_prodazhbi_i_iztrit_produkt()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, $"{Dekemvri}&productIds={s.BezProdazhbi}&productIds={s.Iztrit}");

        var bez = Assert.Single(stranica.Items, red => red.ProductId == s.BezProdazhbi);

        Assert.Equal((0, 0m, 0), (bez.Items, bez.Net, bez.Orders));
        Assert.True(bez.Exists);

        var iztrit = Assert.Single(stranica.Items, red => red.ProductId == s.Iztrit);

        Assert.False(iztrit.Exists);
        Assert.Equal("Изтрита аналитична писалка (нова)", iztrit.Name);
        Assert.Equal("AN-DEL-2", iztrit.Sku);
        Assert.Equal((3, 25m, 2), (iztrit.Items, iztrit.Net, iztrit.Orders));
        Assert.Empty(iztrit.Categories);
    }

    [Fact]
    public async Task Kategoriite_variaciite_i_nalichnostta()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, $"{Dekemvri}&{s.Idta()}");

        var a = Assert.Single(stranica.Items, red => red.ProductId == s.A);

        // Основната е първа и само веднъж; после другата, с пълния си път.
        Assert.Equal(2, a.Categories.Count);
        Assert.Equal(s.Kategoriya, a.Categories[0].Id);
        Assert.Equal(s.Podkategoriya, a.Categories[1].Id);
        Assert.Equal(["Категория an24", "Подкатегория an24"], a.Categories[1].Path);

        // А е в група с още двама — единият в кошчето не се брои.
        Assert.Equal(1, a.Variations);
        Assert.Equal(3, a.Stock);
        Assert.True(a.TracksStock);

        var v = Assert.Single(stranica.Items, red => red.ProductId == s.V);

        Assert.False(v.TracksStock);

        var fayl = Redove(await FaylAsync(admin, $"{Dekemvri}&{s.Idta()}"));
        var redV = fayl.Single(red => red.StartsWith("Аналитична писалка В;AN-V;", StringComparison.Ordinal)).Split(';');
        var redA = fayl.Single(red => red.StartsWith("Аналитична писалка А;AN-A;", StringComparison.Ordinal)).Split(';');

        Assert.Equal("Не се следи", redV[7]);
        Assert.Equal("Категория an24 | Категория an24 › Подкатегория an24", redA[5]);
        Assert.Equal("1", redA[6]);
    }

    /// <summary>Подразбирането (без филтър) не пада и сравнява с предходната година.</summary>
    [Fact]
    public async Task Bez_parametri_e_tozi_mesec_sreshtu_predhodna_godina()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var dnes = ShopTime.DateOf(DateTimeOffset.UtcNow);

        var obobshtenie = await ObobshtenieAsync(admin, string.Empty);

        Assert.Equal(dnes, obobshtenie.Today);
        Assert.Equal(new ReportRange(new DateOnly(dnes.Year, dnes.Month, 1), dnes), obobshtenie.Period);
        Assert.Equal(obobshtenie.Period.From.AddYears(-1), obobshtenie.Comparison!.From);
    }

    // --- Броят SQL заявки -----------------------------------------------------

    /// <summary>
    /// Критерий 13: еднакъв брой SQL заявки при 1 и при 30 продукта. Броячът е
    /// на ОТДЕЛЕН контекст към същата база — нова фабрика би изтрила базата.
    /// </summary>
    [Fact]
    public async Task Brayat_sql_zayavki_ne_zavisi_ot_broya_redove()
    {
        var (_, s) = await ScenaAsync();

        var edin = await BroyZayavkiAsync(new ProductReportQuery
        {
            Preset = ReportPreset.Personalen,
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 30),
            Q = Scena.DumaZaTrideset + " 01",
        });

        var trideset = await BroyZayavkiAsync(new ProductReportQuery
        {
            Preset = ReportPreset.Personalen,
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 30),
            Q = Scena.DumaZaTrideset,
        });

        Assert.Equal(1, edin.Redove);
        Assert.Equal(30, trideset.Redove);
        Assert.Equal(edin.Summary, trideset.Summary);
        Assert.Equal(edin.Tablica, trideset.Tablica);
        Assert.Equal(edin.Fayl, trideset.Fayl);
        Assert.True(trideset.Tablica <= 4, $"Таблицата прати {trideset.Tablica} заявки.");
        Assert.NotNull(s);
    }

    private async Task<(int Redove, int Summary, int Tablica, int Fayl)> BroyZayavkiAsync(ProductReportQuery zapitvane)
    {
        return await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var brayach = new BrayachNaZayavki();
            var vrazka = Environment.GetEnvironmentVariable("ConnectionStrings__PeroDb")!;
            var nastroyki = new DbContextOptionsBuilder<PeroDbContext>()
                .UseSqlServer(vrazka)
                .AddInterceptors(brayach)
                .Options;

            await using var baza = new PeroDbContext(
                nastroyki,
                dostavchik.GetRequiredService<IDateTime>(),
                dostavchik.GetRequiredService<ICurrentUser>());

            var usluga = new ProductReportService(baza, dostavchik.GetRequiredService<IDateTime>());

            brayach.Broy = 0;
            var summary = await usluga.SummaryAsync(zapitvane);
            var zaSummary = brayach.Broy;
            Assert.True(summary.Succeeded);

            brayach.Broy = 0;
            var stranica = await usluga.ListAsync(zapitvane);
            var zaTablica = brayach.Broy;

            brayach.Broy = 0;
            await usluga.AllAsync(zapitvane);
            var zaFayl = brayach.Broy;

            return (stranica.Value!.Total, zaSummary, zaTablica, zaFayl);
        });
    }

    private sealed class BrayachNaZayavki : DbCommandInterceptor
    {
        public int Broy;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Broy);

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    // --- Помощни ----------------------------------------------------------------

    private async Task<(HttpClient Admin, Scena Scena)> ScenaAsync()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (admin, await Scenata.Vzemi(_fabrika, admin));
    }

    private static async Task<ProductReportSummary> ObobshtenieAsync(HttpClient klient, string zapitvane)
    {
        using var otgovor = await klient.GetAsync($"/api/reports/products/summary?{zapitvane}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<ProductReportSummary>())!;
    }

    private static async Task<ProductReportPage> StranicaAsync(HttpClient klient, string zapitvane)
    {
        using var otgovor = await klient.GetAsync($"/api/reports/products?{zapitvane}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<ProductReportPage>())!;
    }

    private static async Task<byte[]> FaylAsync(HttpClient klient, string zapitvane)
    {
        using var otgovor = await ZayavkaAsync(klient, $"/api/reports/products/export?{zapitvane}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadAsByteArrayAsync();
    }

    /// <summary>
    /// Изтеглянето е `POST` с тяло (задача „Анализи → Приходи“, 4.2), а
    /// другите две са `GET`. Параметрите на изтеглянето се пишат като на
    /// другите адреси и тук стават тяло, с формат CSV.
    /// </summary>
    private static Task<HttpResponseMessage> ZayavkaAsync(HttpClient klient, string adres)
    {
        var chasti = adres.Split('?', 2);

        if (!chasti[0].EndsWith("/export", StringComparison.Ordinal))
        {
            return klient.GetAsync(adres);
        }

        var parametri = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(chasti.Length > 1 ? chasti[1] : string.Empty);
        var tyalo = new Dictionary<string, object?> { ["format"] = "csv" };

        foreach (var (klyuch, stoynosti) in parametri)
        {
            tyalo[klyuch] = klyuch switch
            {
                "productIds" => stoynosti.ToArray(),
                "desc" => bool.Parse(stoynosti.ToString()),
                _ => stoynosti.ToString(),
            };
        }

        return klient.PostAsJsonAsync(chasti[0], tyalo);
    }

    private static List<string> Redove(byte[] baytove) =>
        Encoding.UTF8.GetString(baytove)
            .TrimStart('\uFEFF')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .ToList();

    private static string[] PosledenRed(byte[] baytove) => Redove(baytove)[^1].Split(';');

    private static async Task<ProblemTyalo> OtkazAsync(HttpClient klient, string adres, string kod)
    {
        using var otgovor = await ZayavkaAsync(klient, adres);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!;

        Assert.Equal(kod, problem.Code);

        return problem;
    }

    // --- Сцената -------------------------------------------------------------------

    public sealed record Scena(
        Guid A,
        Guid B,
        Guid V,
        Guid BezProdazhbi,
        Guid Iztrit,
        Guid Kategoriya,
        Guid Podkategoriya)
    {
        public const string ObshtaDuma = "Аналитична писалка";

        public const string DumaZaTrideset = "Броячна тетрадка";

        public string Idta() => $"productIds={A}&productIds={B}&productIds={V}";

        public Guid Po(string bukva) => bukva switch
        {
            "A" => A,
            "B" => B,
            _ => V,
        };
    }

    private static class Scenata
    {
        private static readonly SemaphoreSlim Vrata = new(1, 1);
        private static Scena? _scena;

        public static async Task<Scena> Vzemi(PeroApiFactory fabrika, HttpClient admin)
        {
            if (_scena is not null)
            {
                return _scena;
            }

            await Vrata.WaitAsync();

            try
            {
                return _scena ??= await PostroiAsync(fabrika, admin);
            }
            finally
            {
                Vrata.Release();
            }
        }

        private static async Task<Scena> PostroiAsync(PeroApiFactory fabrika, HttpClient admin)
        {
            var osnova = await admin.OsnovaAsync("an24");
            var podkategoriya = await admin.SazdayAsync<KategoriyaDetailTyalo>(
                "/api/categories",
                new { name = "Подкатегория an24", slug = "an24-podkategoriya", parentId = osnova.Kategoriya });

            async Task<Guid> ProduktAsync(string ime, string slug, string sku, decimal cena, int nalichnost = 3) =>
                (await admin.SazdayAsync<ProduktDetailTyalo>(
                    "/api/products",
                    ProduktPomoshtnitsi.TyaloNaProdukt(osnova, ime, slug, sku, cena, nalichnost, kratko: "Тетрадка."))).Id;

            var a = await ProduktAsync("Аналитична писалка А", "an24-a", "AN-A", 100.00m, 3);
            var b = await ProduktAsync("Аналитична писалка Б", "an24-b", "AN-B", 10.00m, 5);
            var v = await ProduktAsync("Аналитична писалка В", "an24-v", "AN-V", 49.99m, 7);
            var bez = await ProduktAsync("Аналитичен молив без продажби", "an24-bez", "AN-BEZ", 5.00m);
            var sasedA = await ProduktAsync("Аналитична група 1", "an24-g1", "AN-G1", 1.00m);
            var vKoshchetoA = await ProduktAsync("Аналитична група 2", "an24-g2", "AN-G2", 1.00m);

            await admin.PremestiVKoshchetoAsync(vKoshchetoA);

            var trideset = new List<Guid>();

            for (var i = 1; i <= 30; i++)
            {
                trideset.Add(await ProduktAsync($"{Scena.DumaZaTrideset} {i:D2}", $"an24-t{i:D2}", $"AN-T{i:D2}", 2.00m));
            }

            var iztrit = Guid.CreateVersion7();
            var varianti = new Dictionary<Guid, Guid>();

            foreach (var id in new[] { a, b, v }.Concat(trideset))
            {
                varianti[id] = await fabrika.VariantNaAsync(id);
            }

            await fabrika.VBazataAsync(async baza =>
            {
                // А е и в подкатегорията; В не следи бройките.
                baza.ProductCategories.Add(new ProductCategory { ProductId = a, CategoryId = podkategoriya.Id });

                await baza.ProductVariants
                    .Where(variant => variant.ProductId == v)
                    .ExecuteUpdateAsync(variant => variant.SetProperty(pole => pole.TrackStock, false));

                var grupa = new VariantGroup { Id = Guid.CreateVersion7() };

                baza.VariantGroups.Add(grupa);
                baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = a, SortOrder = 0 });
                baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = sasedA, SortOrder = 1 });
                baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = vKoshchetoA, SortOrder = 2 });

                return await baza.SaveChangesAsync();
            });

            var porachki = new Porachki(fabrika, varianti, new Dictionary<Guid, (string Ime, string Sku, decimal Cena)>
            {
                [a] = ("Аналитична писалка А", "AN-A", 100.00m),
                [b] = ("Аналитична писалка Б", "AN-B", 10.00m),
                [v] = ("Аналитична писалка В", "AN-V", 49.99m),
            });

            static DateTimeOffset Utc(int g, int m, int d, int h, int min = 0) => new(g, m, d, h, min, 0, TimeSpan.Zero);

            await porachki.DobaviAsync("K1", Utc(2026, 12, 1, 21, 30), OrderStatus.Nova, 0m, 0.20m, false, (a, 1, null));
            await porachki.DobaviAsync("K2", Utc(2026, 12, 1, 22, 30), OrderStatus.Prieta, 0m, 0.20m, false, (a, 2, null));
            await porachki.DobaviAsync("K3", Utc(2026, 12, 10, 10), OrderStatus.Dostavena, 20.00m, 0.20m, false, (a, 1, null), (b, 3, null), (v, 1, null));
            await porachki.DobaviAsync("K4", Utc(2026, 12, 10, 12), OrderStatus.Otkazana, 0m, 0.20m, false, (a, 5, null));
            await porachki.DobaviAsync("K5", Utc(2026, 12, 11, 12), OrderStatus.Vrasteno, 0m, 0.20m, false, (b, 5, null));
            await porachki.DobaviAsync("K6", Utc(2026, 12, 12, 12), OrderStatus.Nova, 0m, 0.20m, true, (v, 5, null));
            await porachki.DobaviAsync("K7", Utc(2026, 12, 15, 9), OrderStatus.Izpratena, 0m, 0.09m, false, (v, 2, null));
            await porachki.DobaviAsync("K8", Utc(2026, 12, 30, 21, 59), OrderStatus.Nova, 0m, 0.20m, false, (b, 1, null));
            await porachki.DobaviAsync("K9", Utc(2026, 12, 30, 22, 0), OrderStatus.Nova, 0m, 0.20m, false, (b, 7, null));
            await porachki.DobaviAsync("L1", Utc(2025, 12, 2, 10), OrderStatus.Dostavena, 0m, 0.20m, false, (a, 1, 90.00m));
            await porachki.DobaviAsync("L2", Utc(2025, 12, 30, 21, 59), OrderStatus.Dostavena, 0m, 0.20m, false, (b, 4, null));
            await porachki.DobaviAsync("L3", Utc(2025, 12, 30, 22, 0), OrderStatus.Dostavena, 0m, 0.20m, false, (b, 9, null));
            await porachki.DobaviAsync("M1", Utc(2026, 11, 30, 21, 59), OrderStatus.Dostavena, 0m, 0.20m, false, (v, 1, null));
            await porachki.DobaviAsync("M2", Utc(2026, 11, 30, 22, 0), OrderStatus.Dostavena, 0m, 0.20m, false, (v, 3, null));
            await porachki.DobaviAsync("M3", Utc(2026, 11, 5, 10), OrderStatus.Dostavena, 0m, 0.20m, false, (a, 2, null));

            // Продукт, който вече го няма в каталога: две поръчки с различно
            // име; редът взима името и кода от ПОСЛЕДНАТА.
            await porachki.DobaviIztritAsync("D1", Utc(2026, 12, 5, 10), iztrit, "Изтрита аналитична писалка", "AN-DEL", 1, 12.00m);
            await porachki.DobaviIztritAsync("D2", Utc(2026, 12, 6, 10), iztrit, "Изтрита аналитична писалка (нова)", "AN-DEL-2", 2, 9.00m);

            // По една поръчка за всеки от трийсетте — за брояча на заявките.
            for (var i = 0; i < trideset.Count; i++)
            {
                porachki.Ceni[trideset[i]] = ($"{Scena.DumaZaTrideset} {i + 1:D2}", $"AN-T{i + 1:D2}", 2.00m);
                await porachki.DobaviAsync($"T{i + 1:D2}", Utc(2026, 12, 3, 10), OrderStatus.Nova, 0m, 0.20m, false, (trideset[i], 1, null));
            }

            return new Scena(a, b, v, bez, iztrit, osnova.Kategoriya, podkategoriya.Id);
        }
    }

    private sealed class Porachki(
        PeroApiFactory fabrika,
        Dictionary<Guid, Guid> varianti,
        Dictionary<Guid, (string Ime, string Sku, decimal Cena)> ceni)
    {
        private static readonly string Pusk = Guid.NewGuid().ToString("N")[..8];

        public Dictionary<Guid, (string Ime, string Sku, decimal Cena)> Ceni => ceni;

        public Task DobaviAsync(
            string ime,
            DateTimeOffset moment,
            string sastoyanie,
            decimal otstapka,
            decimal dds,
            bool vKoshcheto,
            params (Guid Produkt, int Broy, decimal? Cena)[] redove) =>
            ZapishiAsync(ime, moment, sastoyanie, otstapka, dds, vKoshcheto, redove.Select(red =>
            {
                var (imeNaProdukta, sku, cena) = ceni[red.Produkt];
                var edinichna = red.Cena ?? cena;

                return new OrderItem
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = red.Produkt,
                    ProductVariantId = varianti[red.Produkt],
                    ProductName = imeNaProdukta,
                    Sku = sku,
                    Quantity = red.Broy,
                    UnitPrice = edinichna,
                    LineTotal = edinichna * red.Broy,
                    VatRate = dds,
                };
            }).ToList());

        public Task DobaviIztritAsync(
            string ime,
            DateTimeOffset moment,
            Guid produkt,
            string imeNaProdukta,
            string sku,
            int broy,
            decimal cena) =>
            ZapishiAsync(ime, moment, OrderStatus.Dostavena, 0m, 0.20m, false,
            [
                new OrderItem
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = produkt,
                    ProductName = imeNaProdukta,
                    Sku = sku,
                    Quantity = broy,
                    UnitPrice = cena,
                    LineTotal = cena * broy,
                    VatRate = 0.20m,
                },
            ]);

        /// <summary>
        /// Записът слага `CreatedAt = сега`, затова моментът се задава СЛЕД
        /// него. Номерът и токенът са уникални в базата.
        /// </summary>
        private async Task ZapishiAsync(
            string ime,
            DateTimeOffset moment,
            string sastoyanie,
            decimal otstapka,
            decimal dds,
            bool vKoshcheto,
            List<OrderItem> redove)
        {
            var id = Guid.CreateVersion7();
            var mezhdinna = redove.Sum(red => red.LineTotal);

            await fabrika.VBazataAsync(async baza =>
            {
                baza.Orders.Add(new Order
                {
                    Id = id,
                    Number = $"AN-{Pusk}-{ime}",
                    AccessToken = Guid.NewGuid().ToString("N"),
                    Status = sastoyanie,
                    Email = "analizi@pero.test",
                    CustomerName = "Анализи Тестов",
                    Phone = "0888000000",
                    Subtotal = mezhdinna,
                    Discount = otstapka,
                    Total = mezhdinna - otstapka,
                    VatRate = dds,
                    Items = redove,
                });

                await baza.SaveChangesAsync();

                return await baza.Orders
                    .Where(red => red.Id == id)
                    .ExecuteUpdateAsync(red => red
                        .SetProperty(pole => pole.CreatedAt, moment)
                        .SetProperty(pole => pole.TrashedAt, vKoshcheto ? moment : null));
            });
        }
    }
}
