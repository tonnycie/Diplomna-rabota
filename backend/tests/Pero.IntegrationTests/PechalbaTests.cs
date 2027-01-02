using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.Domain.Taxes;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Печалба“ (задача „… данъци и „Печалба““, Етап 8): контролната сцена по
/// HTTP — картата, точките, сметката, таблицата и файлът; данъците; липсващите данни;
/// „Попълни липсващите“; правата.
///
/// Сцената е в март 2022 г. — месец, който никой друг тест не ползва (проверено с
/// търсене); датите и числата са тези на заданието (там е 2027).
/// </summary>
[Collection(ApiCollection.Ime)]
public class PechalbaTests
{
    private const string Mart = "preset=custom&from=2022-03-01&to=2022-03-31";

    private readonly PeroApiFactory _fabrika;

    public PechalbaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Kontrolnata_scena_v_kartata_tochkite_smetkata_i_faila()
    {
        await PechalbaScenata.VzemiAsync(_fabrika);
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        var otgovor = (await admin.GetFromJsonAsync<JsonObject>($"/api/reports/profit?{Mart}"))!;

        Assert.Equal(
            ["today", "period", "comparison", "group", "allowedGroups", "fileGroups", "cards", "points", "comparisonPoints", "totals", "taxes", "vat", "missing"],
            otgovor.Select(pole => pole.Key));

        var sbor = otgovor["totals"]!.AsObject();

        Assert.Equal(236.66m, (decimal)sbor["net"]!);
        Assert.Equal(23.33m, (decimal)sbor["netWithoutCost"]!);
        Assert.Equal(1.66m, (decimal)sbor["shipping"]!);
        Assert.Equal(93.00m, (decimal)sbor["cost"]!);
        Assert.Equal(12.80m, (decimal)sbor["courier"]!);
        Assert.Equal(109.19m, (decimal)sbor["profit"]!);
        Assert.Equal(2, (int)sbor["orders"]!);

        // Картата = сборът = сборът на точките.
        Assert.Equal(109.19m, (decimal)otgovor["cards"]!["profit"]!["value"]!);
        Assert.Equal(109.19m, otgovor["points"]!.AsArray().Sum(tochka => (decimal)tochka!["profit"]!));

        // Сметката: фирма 10% и 5% (подразбирането за 2022).
        var danatsi = otgovor["taxes"]!.AsObject();

        Assert.Equal(10.92m, (decimal)danatsi["profitTax"]!);
        Assert.Equal(4.91m, (decimal)danatsi["dividendTax"]!);
        Assert.Equal(93.36m, (decimal)danatsi["left"]!);

        var godina = danatsi["years"]!.AsArray().Single()!.AsObject();

        Assert.Equal(2022, (int)godina["year"]!);
        Assert.Equal(LegalForms.Firma, (string)godina["legalForm"]!);
        Assert.True((bool)godina["isDefault"]!);

        // Липсващото: тетрадката без доставна цена.
        var lipsi = otgovor["missing"]!.AsObject();

        Assert.Equal(1, (int)lipsi["lines"]!);
        Assert.Equal(23.33m, (decimal)lipsi["net"]!);
        Assert.Equal(1, (int)lipsi["productCount"]!);
        Assert.Equal("Тетрадка pe22", (string)lipsi["products"]!.AsArray().Single()!["name"]!);
        Assert.Equal(0, (int)lipsi["ordersWithoutCourier"]!);

        // „Чисти продажби“, „Доставка“ и ДДС — същите числа като в „Приходи“.
        var prihodi = (await admin.GetFromJsonAsync<JsonObject>($"/api/reports/revenue?{Mart}"))!;

        Assert.Equal((decimal)prihodi["totals"]!["net"]!, (decimal)sbor["net"]!);
        Assert.Equal((decimal)prihodi["totals"]!["shipping"]!, (decimal)sbor["shipping"]!);
        Assert.Equal((decimal)prihodi["totals"]!["vat"]!, (decimal)otgovor["vat"]!);

        // Файлът: същите колони и „Общо“.
        using var fayl = await admin.PostAsJsonAsync("/api/reports/profit/export", new
        {
            preset = "custom",
            from = "2022-03-01",
            to = "2022-03-31",
            format = "csv",
        });

        Assert.Equal(HttpStatusCode.OK, fayl.StatusCode);

        var csv = Encoding.UTF8.GetString(await fayl.Content.ReadAsByteArrayAsync());
        var redove = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(
            "Дата;Поръчки;Чисти продажби (без ДДС);Без доставна цена (без ДДС);Доставка (без ДДС);Себестойност (без ДДС);Платено на куриера (без ДДС);Печалба преди данъци",
            redove[0].TrimStart('\uFEFF').TrimEnd('\r'));
        Assert.Contains(redove, red => red.StartsWith("Общо", StringComparison.Ordinal)
            && red.TrimEnd('\r').EndsWith(";2;236,66;23,33;1,66;93,00;12,80;109,19", StringComparison.Ordinal));

        using var xlsx = await admin.PostAsJsonAsync("/api/reports/profit/export", new
        {
            preset = "custom",
            from = "2022-03-01",
            to = "2022-03-31",
            format = "xlsx",
        });

        Assert.Equal(HttpStatusCode.OK, xlsx.StatusCode);
    }

    [Fact]
    public async Task Et_s_15_procenta()
    {
        await PechalbaScenata.VzemiAsync(_fabrika);
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        try
        {
            await _fabrika.VBazataAsync(async baza =>
            {
                baza.TaxYears.Add(new TaxYear { Year = 2022, LegalForm = LegalForms.Et, ProfitRate = 0.15m, DividendRate = 0m });

                return await baza.SaveChangesAsync();
            });

            var danatsi = (await admin.GetFromJsonAsync<JsonObject>($"/api/reports/profit?{Mart}"))!["taxes"]!.AsObject();

            Assert.Equal(16.38m, (decimal)danatsi["profitTax"]!);
            Assert.Equal(0m, (decimal)danatsi["dividendTax"]!);
            Assert.Equal(92.81m, (decimal)danatsi["left"]!);
            Assert.False((bool)danatsi["years"]!.AsArray().Single()!["isDefault"]!);
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.TaxYears.Where(red => red.Year == 2022).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task Upravitelyat_vizhda_a_redaktorat_ne()
    {
        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using var mozhe = await upravitel.GetAsync($"/api/reports/profit?{Mart}");
        using var ne = await redaktor.GetAsync($"/api/reports/profit?{Mart}");
        using var nePopalva = await redaktor.PostAsync("/api/reports/profit/fill-missing", null);

        Assert.Equal(HttpStatusCode.OK, mozhe.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ne.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, nePopalva.StatusCode);
    }

    /// <summary>
    /// „Попълни липсващите“: днешната цена само в празните полета; попълненото не се
    /// сменя; ред с изтрит вариант остава празен; в дневника — броят, без числата.
    /// </summary>
    [Fact]
    public async Task Popalni_lipsvashtite_pishe_samo_v_praznite()
    {
        var scena = await PechalbaScenata.VzemiAsync(_fabrika);
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (porachka, red, iztritRed, variant) = await PechalbaScenata.PorachkaSLipsiAsync(_fabrika, scena);

        try
        {
            // Цената идва СЛЕД продажбата — „днешната“, която попълването записва.
            await _fabrika.VBazataAsync(baza => baza.ProductVariants.Where(pole => pole.Id == variant)
                .ExecuteUpdateAsync(pole => pole.SetProperty(x => x.CostPrice, 9.50m)));

            using var otgovor = await admin.PostAsync("/api/reports/profit/fill-missing", null);

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

            var rezultat = (await otgovor.Content.ReadFromJsonAsync<JsonObject>())!;

            Assert.True((int)rezultat["lines"]! >= 1);
            Assert.True((int)rezultat["orders"]! >= 1);

            var (cena, iztrita, kurier, pisalka) = await _fabrika.VBazataAsync(async baza =>
            {
                var redove = await baza.OrderItems.AsNoTracking().Where(item => item.OrderId == porachka).ToListAsync();
                var nasha = await baza.Orders.AsNoTracking().SingleAsync(pole => pole.Id == porachka);

                return (
                    redove.Single(item => item.Id == red).UnitCost,
                    redove.Single(item => item.Id == iztritRed).UnitCost,
                    nasha.CourierCost,
                    redove.Single(item => item.Id != red && item.Id != iztritRed).UnitCost);
            });

            Assert.Equal(9.5000m, cena);
            Assert.Null(iztrita);
            Assert.Equal(4.10m, kurier);

            // Попълненото преди не се сменя: писалката е продадена при 42,00.
            Assert.Equal(42.0000m, pisalka);

            var dnevnik = await _fabrika.VBazataAsync(baza => baza.AuditLogs.AsNoTracking()
                .Where(log => log.Action == "report.costs_filled")
                .OrderByDescending(log => log.OccurredAt)
                .Select(log => log.Changes)
                .FirstAsync());

            Assert.DoesNotContain("9.5", dnevnik ?? string.Empty, StringComparison.Ordinal);
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.Orders.Where(pole => pole.Id == porachka)
                .ExecuteUpdateAsync(pole => pole.SetProperty(x => x.TrashedAt, DateTimeOffset.UtcNow)));
        }
    }
}

/// <summary>Продуктите на сцената на „Печалба“ и поръчките А–Г (март 2022).</summary>
public sealed record PechalbaScena(Guid VariantPisalka, Guid VariantMastilo, Guid VariantTetradka, Guid Metod);

public static class PechalbaScenata
{
    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static PechalbaScena? _scena;

    public static async Task<PechalbaScena> VzemiAsync(PeroApiFactory fabrika)
    {
        if (_scena is not null)
        {
            return _scena;
        }

        await Vrata.WaitAsync();

        try
        {
            return _scena ??= await PostroiAsync(fabrika);
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static async Task<PechalbaScena> PostroiAsync(PeroApiFactory fabrika)
    {
        var admin = await fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await admin.OsnovaAsync("pe22");

        async Task<Guid> VariantAsync(string ime, string slug, decimal cena)
        {
            var produkt = await admin.SazdayAsync<ProduktDetailTyalo>(
                "/api/products",
                ProduktPomoshtnitsi.TyaloNaProdukt(osnova, ime, slug, slug.ToUpperInvariant(), cena, 5, kratko: "Печалба."));

            return await fabrika.VariantNaAsync(produkt.Id);
        }

        var pisalka = await VariantAsync("Писалка pe22", "pe22-pisalka", 120.00m);
        var mastilo = await VariantAsync("Мастило pe22", "pe22-mastilo", 12.00m);
        var tetradka = await VariantAsync("Тетрадка pe22", "pe22-tetradka", 30.00m);

        // Изключен метод с платено на куриера — за „Попълни липсващите“.
        var metod = await fabrika.VBazataAsync(async baza =>
        {
            var nov = new ShippingMethod
            {
                Id = Guid.CreateVersion7(),
                Code = $"pe22-{Guid.NewGuid():N}"[..14],
                Name = "Печалба pe22",
                Price = 1.99m,
                LeadTimeDaysMin = 1,
                LeadTimeDaysMax = 1,
                IsActive = false,
                CourierCost = 4.10m,
            };

            baza.ShippingMethods.Add(nov);
            await baza.SaveChangesAsync();

            return nov.Id;
        });

        var scena = new PechalbaScena(pisalka, mastilo, tetradka, metod);
        static DateTimeOffset Den(int d) => new(2022, 3, d, 10, 0, 0, TimeSpan.Zero);

        await DobaviAsync(fabrika, scena, "А", Den(10), OrderStatus.Dostavena, 0m, 1.99m, 3.20m,
            [(pisalka, "Писалка pe22", 1, 120.00m, 42.00m), (mastilo, "Мастило pe22", 2, 12.00m, 4.50m)]);
        await DobaviAsync(fabrika, scena, "Б", Den(11), OrderStatus.Dostavena, 10.00m, 0m, 3.20m,
            [(pisalka, "Писалка pe22", 1, 120.00m, 42.00m), (tetradka, "Тетрадка pe22", 1, 30.00m, null)]);
        await DobaviAsync(fabrika, scena, "В", Den(12), OrderStatus.Vrasteno, 0m, 1.99m, 6.40m,
            [(pisalka, "Писалка pe22", 1, 120.00m, 42.00m)]);
        await DobaviAsync(fabrika, scena, "Г", Den(13), OrderStatus.Otkazana, 0m, 1.99m, 3.20m,
            [(pisalka, "Писалка pe22", 1, 120.00m, null)]);

        return scena;
    }

    /// <summary>
    /// Поръчка извън периода на сцената (май 2022), със свой продукт без цена, ред с
    /// изтрит вариант и без куриер — за „Попълни липсващите“. Свой продукт, за да не
    /// пипне попълването контролната сцена. Връща поръчката, двата реда и варианта.
    /// </summary>
    public static async Task<(Guid Porachka, Guid Red, Guid IztritRed, Guid Variant)> PorachkaSLipsiAsync(PeroApiFactory fabrika, PechalbaScena scena)
    {
        var admin = await fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await admin.OsnovaAsync($"pe22p{Guid.NewGuid():N}"[..10]);
        var slug = $"pe22-popalvane-{Guid.NewGuid():N}"[..24];
        var produkt = await admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, "Попълване pe22", slug, slug.ToUpperInvariant(), 30.00m, 5, kratko: "Печалба."));
        var variant = await fabrika.VariantNaAsync(produkt.Id);

        var red = Guid.CreateVersion7();
        var iztrit = Guid.CreateVersion7();
        var id = await DobaviAsync(fabrika, scena, $"Л{Guid.NewGuid():N}"[..6], new DateTimeOffset(2022, 5, 5, 10, 0, 0, TimeSpan.Zero),
            OrderStatus.Dostavena, 0m, 1.99m, null,
            [(scena.VariantPisalka, "Писалка pe22", 1, 120.00m, 42.00m), (variant, "Попълване pe22", 1, 30.00m, null), (null, "Изтрит pe22", 1, 5.00m, null)],
            [null, red, iztrit]);

        return (id, red, iztrit, variant);
    }

    private static async Task<Guid> DobaviAsync(
        PeroApiFactory fabrika,
        PechalbaScena scena,
        string ime,
        DateTimeOffset moment,
        string sastoyanie,
        decimal otstapka,
        decimal dostavka,
        decimal? kurier,
        (Guid? Variant, string Ime, int Broy, decimal Cena, decimal? Dostavna)[] redove,
        Guid?[]? ida = null)
    {
        var id = Guid.CreateVersion7();
        var elementi = redove.Select((red, i) => new OrderItem
        {
            Id = ida?[i] ?? Guid.CreateVersion7(),
            ProductVariantId = red.Variant,
            ProductName = red.Ime,
            Quantity = red.Broy,
            UnitPrice = red.Cena,
            LineTotal = red.Cena * red.Broy,
            VatRate = 0.20m,
            UnitCost = red.Dostavna,
        }).ToList();

        var mezhdinna = elementi.Sum(red => red.LineTotal);

        await fabrika.VBazataAsync(async baza =>
        {
            baza.Orders.Add(new Order
            {
                Id = id,
                Number = $"PE22-{Guid.NewGuid():N}"[..13] + ime,
                AccessToken = Guid.NewGuid().ToString("N"),
                Status = sastoyanie,
                Email = "pechalba@pero.test",
                CustomerName = "Печалба Тестова",
                Phone = "0888000018",
                ShippingMethodId = scena.Metod,
                Subtotal = mezhdinna,
                Discount = otstapka,
                ShippingCost = dostavka,
                Total = mezhdinna - otstapka + dostavka,
                VatRate = 0.20m,
                CourierCost = kurier,
                Items = elementi,
            });

            await baza.SaveChangesAsync();

            return await baza.Orders.Where(red => red.Id == id)
                .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.CreatedAt, moment));
        });

        return id;
    }
}
