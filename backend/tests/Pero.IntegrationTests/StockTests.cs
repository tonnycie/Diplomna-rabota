using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Stock;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Jobs;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Складът по HTTP (Етап 13).
///
/// Предметът е трояк: кой има право да пипа бройките, че корекцията сменя И
/// числото, И книгата с едно действие, и че книгата помни поръчката.
/// Единичните тестове пазят сметката; тук се пази, че сметката стига до
/// базата.
/// </summary>
[Collection(ApiCollection.Ime)]
public class StockTests
{
    private readonly PeroApiFactory _fabrika;

    public StockTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Право на достъп ----------------------------------------------------

    [Fact]
    public async Task Bez_vhod_skladat_ne_se_chete()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/stock");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    /// <summary>
    /// Редакторът пише съдържание и няма работа с бройките: наличността решава
    /// какво се продава, а това е търговско решение.
    /// </summary>
    [Fact]
    public async Task Redaktorat_ne_pipa_sklada()
    {
        var klient = await KatoAsync(PeroApiFactory.RedaktorImeyl);

        using var otgovor = await klient.GetAsync("/api/stock");

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Upravitelyat_chete_sklada()
    {
        var klient = await KatoAsync(PeroApiFactory.UpravitelImeyl);

        var stranica = await ChetiAsync<StockPage>(klient, "/api/stock?pageSize=5");

        Assert.NotEmpty(stranica.Items);
        Assert.True(stranica.Total >= stranica.Items.Count);
    }

    // --- Корекция -----------------------------------------------------------

    /// <summary>
    /// Критерий 4: корекцията сменя числото И пише ред в книгата. Двете са
    /// едно действие — наличност, която се е сменила без ред, е точно онова,
    /// което книгата съществува да изключи.
    /// </summary>
    [Fact]
    public async Task Korekciyata_smenya_chisloto_i_pishe_red()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(7);

        var red = await KorigirayAsync(klient, variant, 12, "Преброено в склада");

        Assert.Equal(12, red.Stock);
        Assert.Equal(12, await NalichnostAsync(variant));

        var kniga = await ChetiAsync<StockMovementView[]>(
            klient,
            $"/api/stock/{variant}/movements");

        var posledno = kniga[0];

        Assert.Equal(StockMovementKind.Adjustment, posledno.Kind);
        Assert.Equal(5, posledno.Quantity);
        Assert.Equal(12, posledno.StockAfter);
        Assert.Equal("Преброено в склада", posledno.Reason);
        Assert.Equal(PeroApiFactory.AdminImeyl, posledno.UserEmail);
    }

    /// <summary>
    /// Корекция НАДОЛУ дава отрицателна промяна — знакът е на движението, не
    /// на желаната наличност.
    /// </summary>
    [Fact]
    public async Task Korekciya_nadolu_dava_otricatelna_promyana()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(9);

        await KorigirayAsync(klient, variant, 4, "Две счупени при разопаковане");

        var kniga = await ChetiAsync<StockMovementView[]>(
            klient,
            $"/api/stock/{variant}/movements");

        Assert.Equal(-5, kniga[0].Quantity);
        Assert.Equal(4, kniga[0].StockAfter);
    }

    [Fact]
    public async Task Korekciya_bez_prichina_se_otkazva()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(5);

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{variant}/adjust",
            new AdjustStockRequest(8, "   "));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal(5, await NalichnostAsync(variant));
    }

    /// <summary>
    /// Корекция към същото число не е движение: ред „от 5 на 5“ е шум в книга,
    /// която се чете, за да обясни разлика.
    /// </summary>
    [Fact]
    public async Task Korekciya_kam_sashtoto_chislo_ne_pishe_red()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(6);

        var predi = (await ChetiAsync<StockMovementView[]>(
            klient,
            $"/api/stock/{variant}/movements")).Length;

        var red = await KorigirayAsync(klient, variant, 6, "Преброено, съвпада");

        Assert.Equal(6, red.Stock);

        var sled = await ChetiAsync<StockMovementView[]>(
            klient,
            $"/api/stock/{variant}/movements");

        Assert.Equal(predi, sled.Length);
    }

    // --- Отписване ----------------------------------------------------------

    [Fact]
    public async Task Otpisvaneto_svalya_nalichnostta()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(10);

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{variant}/write-off",
            new WriteOffStockRequest(3, "Повредена опаковка"));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal(7, await NalichnostAsync(variant));

        var kniga = await ChetiAsync<StockMovementView[]>(
            klient,
            $"/api/stock/{variant}/movements");

        Assert.Equal(StockMovementKind.Writeoff, kniga[0].Kind);
        Assert.Equal(-3, kniga[0].Quantity);
    }

    /// <summary>
    /// Отписване под нулата е 409, не 400: заявката е наред, състоянието на
    /// склада я отказва. Разликата личи в екрана — 400 се чете като „сбъркал
    /// си полето“, а полето е вярно.
    /// </summary>
    [Fact]
    public async Task Otpisvane_pod_nulata_dava_409()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(2);

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{variant}/write-off",
            new WriteOffStockRequest(5, "Изгубена пратка"));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Contains(
            "negative_result",
            await otgovor.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        Assert.Equal(2, await NalichnostAsync(variant));
    }

    [Fact]
    public async Task Nesashtestvuvasht_variant_dava_404()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{Guid.CreateVersion7()}/adjust",
            new AdjustStockRequest(3, "Проба"));

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    // --- Филтри и ниска наличност -------------------------------------------

    [Fact]
    public async Task Filtarat_izcherpani_vrashta_samo_nuli()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(0);

        var stranica = await ChetiAsync<StockPage>(klient, "/api/stock?outOfStock=true&pageSize=200");

        Assert.Contains(stranica.Items, red => red.ProductVariantId == variant);
        Assert.All(stranica.Items, red => Assert.Equal(0, red.Stock));
        Assert.All(stranica.Items, red => Assert.True(red.Izcherpan));
    }

    /// <summary>
    /// Критерий 5: вариантът под прага влиза в списъка с етикета си, за да се
    /// вижда КОЙ вариант е на привършване, а не само кой продукт.
    /// </summary>
    [Fact]
    public async Task Pod_praga_vliza_v_spisaka_s_etiket()
    {
        var klient = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(1, prag: 5);

        try
        {
            var redove = await ChetiAsync<LowStockRow[]>(klient, "/api/stock/low");
            var stranica = await ChetiAsync<StockPage>(klient, "/api/stock?lowStock=true&pageSize=200");

            var red = Assert.Single(stranica.Items, x => x.ProductVariantId == variant);

            Assert.True(red.PodPraga);
            Assert.False(string.IsNullOrWhiteSpace(red.VariantLabel));
            Assert.Contains(redove, x => x.Sku == red.Sku && x.Prag == 5);
        }
        finally
        {
            await MahniPragaAsync(variant);
        }
    }

    // --- Книгата и поръчката -------------------------------------------------

    /// <summary>
    /// Критерий 6: поръчката пише движение, вързано за себе си.
    ///
    /// Това е смисълът на книгата: числото в склада може да бъде обяснено с
    /// ред, който сочи към документа, заради който е паднало.
    /// </summary>
    [Fact]
    public async Task Porachkata_pishe_dvizhenie_s_nomera_si()
    {
        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(20);

        var predi = await NalichnostAsync(variant);

        var nomer = await PorachayAsync(kupuvach, variant, 2);

        var kniga = await ChetiAsync<StockMovementView[]>(
            admin,
            $"/api/stock/{variant}/movements");

        var red = kniga[0];

        Assert.Equal(StockMovementKind.Order, red.Kind);
        Assert.Equal(-2, red.Quantity);
        Assert.Equal(predi - 2, red.StockAfter);
        Assert.Equal(nomer, red.OrderNumber);
        Assert.Null(red.Reason);
    }

    // --- Дневното напомняне --------------------------------------------------

    /// <summary>
    /// Критерий 17: дневната задача праща ЕДНО писмо със списък, и то до
    /// хората, които могат да поръчат стока.
    ///
    /// Втори пробег в същия ден мълчи: напомняне, получено два пъти, учи
    /// човека да не го чете.
    /// </summary>
    [Fact]
    public async Task Dnevnata_zadacha_prashta_edno_pismo_na_den()
    {
        var variant = await VariantAsync(1, prag: 5);

        try
        {
            await ZabraviPosledniyaDenAsync();

            var predi = await BroyPismaAsync(PeroApiFactory.AdminImeyl);

            await PusniZadachataAsync();

            var sled = await BroyPismaAsync(PeroApiFactory.AdminImeyl);

            Assert.Equal(predi + 1, sled);

            var pismo = await PosledoPismoAsync(PeroApiFactory.AdminImeyl);

            Assert.NotNull(pismo);
            Assert.Equal("stock.low", pismo.Kind);

            // Управителят също получава: той поръчва стока.
            Assert.True(await BroyPismaAsync(PeroApiFactory.UpravitelImeyl) > 0);

            // Редакторът НЕ получава — няма какво да направи с числото.
            Assert.Equal(0, await BroyPismaAsync(PeroApiFactory.RedaktorImeyl));

            // Втори пробег в същия ден мълчи.
            await PusniZadachataAsync();

            Assert.Equal(sled, await BroyPismaAsync(PeroApiFactory.AdminImeyl));
        }
        finally
        {
            await MahniPragaAsync(variant);
            await ZabraviPosledniyaDenAsync();
        }
    }

    /// <summary>Празен списък МЪЛЧИ: писмо „нищо не привършва“ прави следващото невидимо.</summary>
    [Fact]
    public async Task Prazen_spisak_ne_prashta_pismo()
    {
        // Праговете на ЦЕЛИЯ каталог се махат за малко: празен списък не може
        // да се направи с един вариант, защото сеедът има и други следени.
        // Старите стойности се връщат в `finally` — тест, който оставя след
        // себе си, чупи следващия.
        var pragove = await MahniPragoveteAsync();

        try
        {
            await ZabraviPosledniyaDenAsync();

            var predi = await BroyPismaAsync(PeroApiFactory.AdminImeyl);

            await PusniZadachataAsync();

            Assert.Equal(predi, await BroyPismaAsync(PeroApiFactory.AdminImeyl));
        }
        finally
        {
            await VarniPragoveteAsync(pragove);
            await ZabraviPosledniyaDenAsync();
        }
    }

    private Task<Dictionary<Guid, int?>> MahniPragoveteAsync() =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var varianti = await baza.ProductVariants
                .Where(red => red.LowStockThreshold != null)
                .ToListAsync();

            var pragove = varianti.ToDictionary(red => red.Id, red => red.LowStockThreshold);

            foreach (var variant in varianti)
            {
                variant.LowStockThreshold = null;
            }

            await baza.SaveChangesAsync();

            return pragove;
        });

    private Task VarniPragoveteAsync(Dictionary<Guid, int?> pragove) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            foreach (var (id, prag) in pragove)
            {
                var variant = await baza.ProductVariants.FirstOrDefaultAsync(red => red.Id == id);

                if (variant is not null)
                {
                    variant.LowStockThreshold = prag;
                }
            }

            await baza.SaveChangesAsync();
        });

    // --- Помощници за напомнянето ---------------------------------------------

    private Task PusniZadachataAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<LowStockNoticeJob>().RunAsync());

    /// <summary>
    /// Маха деня на последното писмо, за да може тестът да започне от чисто.
    ///
    /// Пази се ДЕН, не списък редове (виж коментара на задачата) — затова и
    /// изчистването е един ред.
    /// </summary>
    private Task ZabraviPosledniyaDenAsync() =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            await baza.SiteSettings
                .Where(red => red.Key == LowStockNoticeJob.KlyuchPosledno)
                .ExecuteDeleteAsync();
        });

    private Task<int> BroyPismaAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .CountAsync(red => red.To == imeyl && red.Kind == "stock.low"));

    private Task<PismoRed?> PosledoPismoAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var pismo = await dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .Where(red => red.To == imeyl)
                .OrderByDescending(red => red.CreatedAt)
                .FirstOrDefaultAsync();

            return pismo is null ? null : new PismoRed(pismo.Kind, pismo.Subject);
        });

    private record PismoRed(string Kind, string Subject);

    // --- Помощници -----------------------------------------------------------

    private async Task<HttpClient> KatoAsync(string imeyl)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    private static async Task<T> ChetiAsync<T>(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<StockRow> KorigirayAsync(
        HttpClient klient,
        Guid variant,
        int zhelana,
        string prichina)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{variant}/adjust",
            new AdjustStockRequest(zhelana, prichina));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<StockRow>())!;
    }

    /// <summary>
    /// СВОЙ вариант за всеки тест, през API-то и с начално движение. На общ
    /// вариант поръчките, които другите класове оставят нови, са запазени бройки
    /// (Р205) и местят числата според реда на пускане.
    /// </summary>
    private async Task<Guid> VariantAsync(int nalichnost, int? prag = null)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(nalichnost, etiket: true);

        if (prag is not null)
        {
            await scena.PragAsync(produkt.Variant, prag);
        }

        return produkt.Variant;
    }

    /// <summary>Вариант под прага остава в дневното писмо на следващия тест.</summary>
    private async Task MahniPragaAsync(Guid variant) =>
        await (await SkladScena.VzemiAsync(_fabrika)).PragAsync(variant, null);

    private Task<int> NalichnostAsync(Guid variant) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .ProductVariants
                .Where(red => red.Id == variant)
                .Select(red => red.Stock)
                .FirstAsync());

    private static async Task<string> PorachayAsync(HttpClient klient, Guid variant, int broy)
    {
        using var dobavyane = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = broy });

        dobavyane.EnsureSuccessStatusCode();

        using var opcii = await klient.GetAsync("/api/checkout/options");

        opcii.EnsureSuccessStatusCode();

        var izbor = (await opcii.Content.ReadFromJsonAsync<OpciiTyalo>())!;

        var ochakvano = izbor.Subtotal
            + izbor.Shipping.Single(metod => metod.Code == ShippingCodes.DoAdres).Price;

        using var otgovor = await klient.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = Guid.NewGuid().ToString("N"),
            email = $"sklad-{Guid.NewGuid():N}@pero.test",
            phone = "0888 123 456",
            customerName = "Проба Складова",
            shippingCode = ShippingCodes.DoAdres,
            courierOfficeId = (Guid?)null,
            city = "София",
            street = "ул. Пробна 1",
            postalCode = "1000",
            note = (string?)null,
            paymentCode = PaymentCodes.NalozhenPlatezh,
            couponCode = (string?)null,
            wantsInvoice = false,
            companyName = (string?)null,
            vatNumber = (string?)null,
            companyDetails = (string?)null,
            acceptedTerms = true,
            expectedTotal = ochakvano,
        });

        if (!otgovor.IsSuccessStatusCode)
        {
            var problem = await otgovor.ProblemAsync();

            Assert.Fail($"Поръчката падна: {problem?.Code} — {problem?.Title}");
        }

        var tyalo = await otgovor.Content.ReadFromJsonAsync<PorachkaNomer>();

        return tyalo!.Number;
    }

    private record PorachkaNomer(string Number);

    private record OpciiTyalo(decimal Subtotal, IReadOnlyList<MetodTyalo> Shipping);

    private record MetodTyalo(string Code, decimal Price);
}
