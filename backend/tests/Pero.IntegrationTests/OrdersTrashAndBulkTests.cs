using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Email;
using Pero.Application.Orders;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Задача „Поръчки“: кошчето (Р232), броячите, филтрите по клиент, масовите
/// действия и настройките на писмата (Р233). Единичните тестове пазят
/// правилата; тук се пази, че екранните договори — частичен успех, скрито
/// кошче, изключено писмо — важат през HTTP.
/// </summary>
[Collection(ApiCollection.Ime)]
public class OrdersTrashAndBulkTests
{
    private readonly PeroApiFactory _fabrika;

    public OrdersTrashAndBulkTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Кошчето и броячите (Етап 1) -------------------------------------------

    /// <summary>
    /// Критерий 1: поръчка в кошчето не се вижда никъде другаде, а броячите
    /// я местят от „Всички“ към „Кошче“. Сравняват се разлики, не абсолютни
    /// числа: базата е обща за набора тестове.
    /// </summary>
    [Fact]
    public async Task Koshcheto_skriva_porachkata_i_mesti_broyachite()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        var predi = await ChetiAsync<OrderAdminCounts>(admin, "/api/orders/admin/counts");

        var rezultat = await BulkAsync(admin, "trash", [napravena.Id]);

        Assert.Equal([napravena.Id], rezultat.Succeeded);
        Assert.Empty(rezultat.Skipped);

        var sled = await ChetiAsync<OrderAdminCounts>(admin, "/api/orders/admin/counts");

        Assert.Equal(predi.All - 1, sled.All);
        Assert.Equal(predi.Trashed + 1, sled.Trashed);

        // Списъкът по подразбиране не я вижда — и търсенето също.
        var spisak = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?q={napravena.Number}");

        Assert.Empty(spisak.Items);

        // Табът „Кошче“ я вижда, отбелязана като в кошчето.
        var koshche = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?q={napravena.Number}&trashed=true");

        var red = Assert.Single(koshche.Items);

        Assert.Equal(napravena.Number, red.Number);
        Assert.True(red.Trashed);
    }

    [Fact]
    public async Task Filtarat_po_imeyl_vrashta_samo_negovite_porachki()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var negovata = await PorachayAsync();

        // Чужда поръчка, за да има какво да НЕ се върне.
        await PorachayAsync();

        var spisak = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?email={Uri.EscapeDataString(negovata.Email)}&pageSize=200");

        Assert.NotEmpty(spisak.Items);
        Assert.All(spisak.Items, red => Assert.Equal(negovata.Email, red.Email));
        Assert.Contains(spisak.Items, red => red.Number == negovata.Number);
    }

    /// <summary>
    /// Критерий 6: подредбата по „Общо“ е на сървъра. Невалидно поле не е
    /// грешка, а подразбирането.
    /// </summary>
    [Fact]
    public async Task Podredbata_po_suma_idva_ot_servera()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        // Две поръчки с различни суми, за да има какво да се подрежда.
        await PorachayAsync(broy: 1);
        await PorachayAsync(broy: 3);

        var nadolu = await ChetiAsync<OrderAdminPage>(
            admin,
            "/api/orders/admin?sort=total&desc=true&pageSize=200");

        var sumi = nadolu.Items.Select(red => red.Total).ToList();

        Assert.True(sumi.Count >= 2);
        Assert.Equal(sumi.OrderByDescending(suma => suma), sumi);

        var nagore = await ChetiAsync<OrderAdminPage>(
            admin,
            "/api/orders/admin?sort=total&desc=false&pageSize=200");

        Assert.Equal(
            nagore.Items.Select(red => red.Total).OrderBy(suma => suma),
            nagore.Items.Select(red => red.Total));

        using var izmisleno = await admin.GetAsync("/api/orders/admin?sort=izmisleno");

        Assert.Equal(HttpStatusCode.OK, izmisleno.StatusCode);
    }

    /// <summary>
    /// Критерий 5: търсачката на клиенти намира и ГОСТ по част от името или
    /// имейла — тя търси в самите поръчки (решение 6).
    /// </summary>
    [Fact]
    public async Task Tarsachkata_na_klienti_namira_gost_po_ime_i_imeyl()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var belezhka = Guid.CreateVersion7().ToString("N")[..10];
        var napravena = await PorachayAsync(ime: $"Гост Търсанов {belezhka}");

        var poIme = await ChetiAsync<List<OrderCustomerRow>>(
            admin,
            $"/api/orders/admin/customers?q={Uri.EscapeDataString($"Търсанов {belezhka}")}");

        var klient = Assert.Single(poIme);

        Assert.Equal(napravena.Email, klient.Email);
        Assert.Equal(1, klient.Orders);

        // Частта от имейла е уникалният гуид — друг клиент няма как да излезе.
        var poImeyl = await ChetiAsync<List<OrderCustomerRow>>(
            admin,
            $"/api/orders/admin/customers?q={napravena.Email[..20]}");

        Assert.Contains(poImeyl, red => red.Email == napravena.Email);
    }

    /// <summary>
    /// „Купувал“ (Р234): брои се по имейл, а отказаната излиза от броя.
    /// </summary>
    [Fact]
    public async Task Kupuval_broi_po_imeyl_i_bez_otkazanite()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var imeyl = $"kupuval-{Guid.CreateVersion7():N}@pero.test";

        var parva = await PorachayAsync(imeyl: imeyl);
        await PorachayAsync(imeyl: imeyl);

        var dve = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?email={Uri.EscapeDataString(imeyl)}");

        Assert.Equal(2, dve.Items.Count);
        Assert.All(dve.Items, red => Assert.Equal(2, red.CustomerOrdersCount));

        using var otkaz = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{parva.Id}/status",
            new ChangeOrderStatusRequest(OrderStatus.Otkazana, "Проба"));

        Assert.Equal(HttpStatusCode.OK, otkaz.StatusCode);

        var sled = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?email={Uri.EscapeDataString(imeyl)}");

        Assert.All(sled.Items, red => Assert.Equal(1, red.CustomerOrdersCount));
    }

    // --- Масовите действия (Етап 2) ---------------------------------------------

    /// <summary>
    /// Критерий 2: смесеният пакет дава ЧАСТИЧЕН успех — успелите минават,
    /// пропуснатите носят номер и човешка причина.
    /// </summary>
    [Fact]
    public async Task Smesen_paket_dava_chastichen_uspeh_s_prichini()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var novata = await PorachayAsync();
        var dostavenata = await DostaviAsync(admin);

        var rezultat = await BulkStatusAsync(
            admin,
            [novata.Id, dostavenata.Id],
            OrderStatus.Prieta);

        Assert.Equal([novata.Id], rezultat.Succeeded);

        var propusnata = Assert.Single(rezultat.Skipped);

        Assert.Equal(dostavenata.Id, propusnata.Id);
        Assert.Equal(dostavenata.Number, propusnata.Number);
        Assert.Contains("може само да бъде върната", propusnata.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    /// Кошчето НЕ пипа склада (Р232), а връщането от него връща поръчката в
    /// таба на статуса ѝ — критерият на Етап 2.
    /// </summary>
    [Fact]
    public async Task Koshcheto_ne_pipa_sklada_a_restore_vrashta_v_statusa()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var izpratena = await IzpratiAsync(admin, broy: 2);

        var predi = await NalichnostAsync(izpratena.Variant);
        var pismaPredi = await PismaAsync(izpratena.Email);

        var vKoshcheto = await BulkAsync(admin, "trash", [izpratena.Id]);

        Assert.Equal([izpratena.Id], vKoshcheto.Succeeded);

        // Складът и писмата са непокътнати: кошчето е само скриване.
        Assert.Equal(predi, await NalichnostAsync(izpratena.Variant));
        Assert.Equal(pismaPredi.Count, (await PismaAsync(izpratena.Email)).Count);

        var skrit = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?status={OrderStatus.Izpratena}&q={izpratena.Number}");

        Assert.Empty(skrit.Items);

        var varnat = await BulkAsync(admin, "restore", [izpratena.Id]);

        Assert.Equal([izpratena.Id], varnat.Succeeded);

        // Пак си е в „Изпратени“: кошчето не ѝ е пипало статуса.
        var vidim = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?status={OrderStatus.Izpratena}&q={izpratena.Number}");

        Assert.Single(vidim.Items);
        Assert.Equal(predi, await NalichnostAsync(izpratena.Variant));
    }

    [Fact]
    public async Task Prazniyat_spisak_dava_400()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.PostAsJsonAsync(
            "/api/orders/admin/bulk/trash",
            new BulkOrderIdsRequest([]));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    /// <summary>„Изпратена“ и „Върната“ не са масови (решение 3).</summary>
    [Theory]
    [InlineData(OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Vrasteno)]
    public async Task Masoviyat_status_ne_priema_nemasovite_celi(string status)
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var otgovor = await admin.PostAsJsonAsync(
            "/api/orders/admin/bulk/status",
            new BulkOrderStatusRequest([napravena.Id], status, null));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains(
            "bulk_status_not_allowed",
            await otgovor.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Porachka_v_koshcheto_ne_se_obrabotva()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        await BulkAsync(admin, "trash", [napravena.Id]);

        // Масово: пропусната с причина.
        var masovo = await BulkStatusAsync(admin, [napravena.Id], OrderStatus.Prieta);

        Assert.Empty(masovo.Succeeded);
        Assert.Contains("кошчето", Assert.Single(masovo.Skipped).Reason, StringComparison.Ordinal);

        // Единично: 409 със същия код.
        using var edinichno = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/status",
            new ChangeOrderStatusRequest(OrderStatus.Prieta, null));

        Assert.Equal(HttpStatusCode.Conflict, edinichno.StatusCode);
        Assert.Contains(
            "order.trashed",
            await edinichno.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Масовият отказ носи ЕДНА причина за всички — и тя стига до писмото и
    /// до склада на всяка поръчка, както при единичната смяна.
    /// </summary>
    [Fact]
    public async Task Masoviyat_otkaz_vrashta_sklada_i_prashta_pismata()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var parva = await PorachayAsync(broy: 2);
        var vtora = await PorachayAsync(broy: 1);

        var prediParva = await NalichnostAsync(parva.Variant);

        var rezultat = await BulkStatusAsync(
            admin,
            [parva.Id, vtora.Id],
            OrderStatus.Otkazana,
            "Магазинът затваря за инвентаризация.");

        Assert.Equal(2, rezultat.Succeeded.Count);
        Assert.Empty(rezultat.Skipped);

        // Двете поръчки са от ЕДИН вариант (сцената има един), затова отказът
        // връща 2 + 1 бройки на същото място.
        Assert.Equal(prediParva + 3, await NalichnostAsync(parva.Variant));

        var pismo = await PosledoPismoAsync(parva.Email);

        Assert.NotNull(pismo);
        Assert.Equal("order.cancelled", pismo.Kind);
        Assert.Contains(
            "Магазинът затваря за инвентаризация.",
            pismo.HtmlBody,
            StringComparison.Ordinal);
    }

    // --- Настройките на писмата (Етап 3) ------------------------------------------

    /// <summary>Критерий 3: изключен от „Маркетинг“ вид не нарежда писмо.</summary>
    [Fact]
    public async Task Izklyuchen_vid_ne_narezhda_pismo()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        using var izklyuchi = await admin.PostAsJsonAsync(
            "/api/marketing/emails/order.accepted",
            new SetMarketingEmailRequest(false));

        Assert.Equal(HttpStatusCode.OK, izklyuchi.StatusCode);

        try
        {
            var napravena = await PorachayAsync();

            using var priemi = await admin.PostAsJsonAsync(
                $"/api/orders/admin/{napravena.Id}/status",
                new ChangeOrderStatusRequest(OrderStatus.Prieta, null));

            Assert.Equal(HttpStatusCode.OK, priemi.StatusCode);

            Assert.DoesNotContain("order.accepted", await PismaAsync(napravena.Email));
        }
        finally
        {
            using var vklyuchi = await admin.PostAsJsonAsync(
                "/api/marketing/emails/order.accepted",
                new SetMarketingEmailRequest(true));

            Assert.Equal(HttpStatusCode.OK, vklyuchi.StatusCode);
        }
    }

    /// <summary>Критерий 3: „нулиране на парола“ не се изключва — 409.</summary>
    [Fact]
    public async Task Zaklyucheno_pismo_ne_se_izklyuchva()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.PostAsJsonAsync(
            "/api/marketing/emails/user.password_reset",
            new SetMarketingEmailRequest(false));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Contains(
            "marketing.locked",
            await otgovor.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    /// <summary>Критерий „preview връща 200 с html за всеки вид“.</summary>
    [Fact]
    public async Task Pregledat_pokazva_vsyako_pismo_s_primerni_danni()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var pisma = await ChetiAsync<List<MarketingEmailRow>>(admin, "/api/marketing/emails");

        Assert.Contains(pisma, red => red.Kind == "order.delivered");
        Assert.Contains(pisma, red => red.Kind == "user.password_reset" && red.Locked);

        foreach (var pismo in pisma)
        {
            using var otgovor = await admin.GetAsync(
                $"/api/marketing/emails/{pismo.Kind}/preview");

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
            Assert.Equal("text/html", otgovor.Content.Headers.ContentType?.MediaType);

            var html = await otgovor.Content.ReadAsStringAsync();

            Assert.Contains("Перо", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Redaktorat_ne_vizhda_marketinga()
    {
        var redaktor = await KatoAsync(PeroApiFactory.RedaktorImeyl);

        using var otgovor = await redaktor.GetAsync("/api/marketing/emails");

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    // --- Помощници -----------------------------------------------------------------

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

    private static async Task<BulkOrderResult> BulkAsync(
        HttpClient klient,
        string deystvie,
        Guid[] ids)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/orders/admin/bulk/{deystvie}",
            new BulkOrderIdsRequest(ids));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<BulkOrderResult>())!;
    }

    private static async Task<BulkOrderResult> BulkStatusAsync(
        HttpClient klient,
        Guid[] ids,
        string status,
        string? note = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/orders/admin/bulk/status",
            new BulkOrderStatusRequest(ids, status, note));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<BulkOrderResult>())!;
    }

    /// <summary>Поръчка, докарана до „Доставена“ през целия път.</summary>
    private async Task<NapravenaPorachka> DostaviAsync(HttpClient admin)
    {
        var izpratena = await IzpratiAsync(admin);

        await StatusAsync(admin, izpratena.Id, OrderStatus.Dostavena);

        return izpratena;
    }

    /// <summary>Поръчка, докарана до „Изпратена“: приета, с товарителница.</summary>
    private async Task<NapravenaPorachka> IzpratiAsync(HttpClient admin, int broy = 1)
    {
        var napravena = await PorachayAsync(broy: broy);

        await StatusAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var tovaritelnica = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/tracking",
            new SetTrackingRequest("BK555777", null));

        Assert.Equal(HttpStatusCode.OK, tovaritelnica.StatusCode);

        await StatusAsync(admin, napravena.Id, OrderStatus.Izpratena);

        return napravena;
    }

    private static async Task StatusAsync(HttpClient admin, Guid id, string kam)
    {
        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{id}/status",
            new ChangeOrderStatusRequest(kam, null));

        if (!otgovor.IsSuccessStatusCode)
        {
            var problem = await otgovor.ProblemAsync();

            Assert.Fail($"Преходът до „{kam}“ падна: {problem?.Code} — {problem?.Title}");
        }
    }

    /// <summary>
    /// Поръчка от гост през истинския поток, с наличност, зададена от теста.
    /// </summary>
    private async Task<NapravenaPorachka> PorachayAsync(
        int broy = 1,
        string? ime = null,
        string? imeyl = null)
    {
        var variant = await VariantAsync(50);
        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();
        var adres = imeyl ?? $"koshche-{Guid.NewGuid():N}@pero.test";

        using var dobavyane = await kupuvach.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = broy });

        dobavyane.EnsureSuccessStatusCode();

        using var opcii = await kupuvach.GetAsync("/api/checkout/options");

        opcii.EnsureSuccessStatusCode();

        var izbor = (await opcii.Content.ReadFromJsonAsync<OpciiTyalo>())!;

        var ochakvano = izbor.Subtotal
            + izbor.Shipping.Single(metod => metod.Code == ShippingCodes.DoAdres).Price;

        using var otgovor = await kupuvach.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = Guid.NewGuid().ToString("N"),
            email = adres,
            phone = "0888 123 456",
            customerName = ime ?? "Проба Кошчева",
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

        var tyalo = (await otgovor.Content.ReadFromJsonAsync<PorachkaTyalo>())!;

        return new NapravenaPorachka(tyalo.Id, tyalo.Number, tyalo.Token, adres, variant);
    }

    private async Task<Guid> VariantAsync(int nalichnost)
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);

        return await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var variant = await baza.ProductVariants
                .FirstAsync(red => red.Sku == scena.SkuCherenEF);

            variant.Stock = nalichnost;

            await baza.SaveChangesAsync();

            return variant.Id;
        });
    }

    private Task<int> NalichnostAsync(Guid variant) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .ProductVariants
                .Where(red => red.Id == variant)
                .Select(red => red.Stock)
                .FirstAsync());

    private Task<List<string>> PismaAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .Where(red => red.To == imeyl)
                .Select(red => red.Kind)
                .ToListAsync());

    private Task<PismoRed?> PosledoPismoAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var pismo = await dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .Where(red => red.To == imeyl)
                .OrderByDescending(red => red.CreatedAt)
                .FirstOrDefaultAsync();

            return pismo is null ? null : new PismoRed(pismo.Kind, pismo.Subject, pismo.HtmlBody);
        });

    private record PismoRed(string Kind, string Subject, string HtmlBody);

    private record NapravenaPorachka(Guid Id, string Number, string Token, string Email, Guid Variant);

    private record PorachkaTyalo(Guid Id, string Number, string Token);

    private record OpciiTyalo(decimal Subtotal, IReadOnlyList<MetodTyalo> Shipping);

    private record MetodTyalo(string Code, decimal Price);
}
