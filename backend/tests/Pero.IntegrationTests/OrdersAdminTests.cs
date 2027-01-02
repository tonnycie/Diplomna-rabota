using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Auth;
using Pero.Application.Orders;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Orders;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Обработката на поръчката по HTTP (Етап 13).
///
/// Единичните тестове пазят машината на състоянията; тук се пази онова, което
/// тя не вижда: че преходът, дневникът и складът стават ЗАЕДНО, и че отказан
/// преход не оставя половин свършена работа.
/// </summary>
[Collection(ApiCollection.Ime)]
public class OrdersAdminTests
{
    private readonly PeroApiFactory _fabrika;

    public OrdersAdminTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Право на достъп ----------------------------------------------------

    [Fact]
    public async Task Bez_vhod_spisakat_ne_se_chete()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/orders/admin");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    /// <summary>
    /// Поръчките носят имена, адреси и телефони. Редакторът пише съдържание
    /// (Р157).
    /// </summary>
    [Fact]
    public async Task Redaktorat_ne_vizhda_porachkite()
    {
        var klient = await KatoAsync(PeroApiFactory.RedaktorImeyl);

        using var otgovor = await klient.GetAsync("/api/orders/admin");

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    // --- Списък и филтри -----------------------------------------------------

    [Fact]
    public async Task Tarseneto_namira_porachkata_po_nomer_i_po_imeyl()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        var poNomer = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?q={napravena.Number}");

        Assert.Single(poNomer.Items);
        Assert.Equal(napravena.Number, poNomer.Items[0].Number);

        var poImeyl = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?q={Uri.EscapeDataString(napravena.Email)}");

        Assert.Contains(poImeyl.Items, red => red.Number == napravena.Number);
    }

    [Fact]
    public async Task Filtarat_po_sastoyanie_izklyuchva_drugite()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        await PorachayAsync();

        var novi = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?status={OrderStatus.Nova}&pageSize=200");

        Assert.NotEmpty(novi.Items);
        Assert.All(novi.Items, red => Assert.Equal(OrderStatus.Nova, red.Status));
    }

    /// <summary>
    /// Денят се брои ЦЯЛ: поръчка отпреди минута трябва да влезе във филтър
    /// „до днес“. Филтър, който реже в полунощ, кара търговеца да избира
    /// утрешния ден, за да види днешния.
    /// </summary>
    [Fact]
    public async Task Periodat_do_dnes_vklyuchva_dneshnata_porachka()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        // Денят е българският (Д54): между 00:00 и 02:00 българско време
        // датата по UTC е още вчерашната.
        var dnes = ShopTime.DateOf(DateTimeOffset.UtcNow);

        var stranica = await ChetiAsync<OrderAdminPage>(
            admin,
            $"/api/orders/admin?q={napravena.Number}&from={dnes:yyyy-MM-dd}&to={dnes:yyyy-MM-dd}");

        Assert.Single(stranica.Items);
    }

    /// <summary>
    /// Д54: денят във филтъра е българският. 23:30 UTC на 1 декември е 01:30
    /// на 2 декември в България — поръчката е от 2 декември. А 21:59 и 22:00
    /// UTC на 1 декември (23:59 и 00:00 българско време) са в различни дни.
    /// </summary>
    [Fact]
    public async Task Filtarat_po_period_broi_balgarskiya_den()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var noshtna = await PorachayAsync();
        var predPolunosht = await PorachayAsync();
        var vPolunosht = await PorachayAsync();

        await ZadaiMomentAsync(noshtna.Id, new DateTimeOffset(2026, 12, 1, 23, 30, 0, TimeSpan.Zero));
        await ZadaiMomentAsync(predPolunosht.Id, new DateTimeOffset(2026, 12, 1, 21, 59, 0, TimeSpan.Zero));
        await ZadaiMomentAsync(vPolunosht.Id, new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.Zero));

        async Task<bool> NamiraAsync(NapravenaPorachka porachka, string den)
        {
            var stranica = await ChetiAsync<OrderAdminPage>(
                admin,
                $"/api/orders/admin?q={porachka.Number}&from={den}&to={den}");

            return stranica.Items.Count == 1;
        }

        Assert.True(await NamiraAsync(noshtna, "2026-12-02"));
        Assert.False(await NamiraAsync(noshtna, "2026-12-01"));

        Assert.True(await NamiraAsync(predPolunosht, "2026-12-01"));
        Assert.False(await NamiraAsync(predPolunosht, "2026-12-02"));

        Assert.True(await NamiraAsync(vPolunosht, "2026-12-02"));
        Assert.False(await NamiraAsync(vPolunosht, "2026-12-01"));
    }

    private Task ZadaiMomentAsync(Guid porachka, DateTimeOffset moment) =>
        _fabrika.SObhvatAsync(dostavchik => dostavchik.GetRequiredService<PeroDbContext>()
            .Orders
            .Where(red => red.Id == porachka)
            .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.CreatedAt, moment)));

    // --- Детайл ---------------------------------------------------------------

    /// <summary>
    /// Критерий 9: детайлът носи редовете, сумите, клиента, дневника И
    /// възможните преходи. Последното е важното: панелът рисува бутоните от
    /// този списък, вместо да държи свой препис на таблицата.
    /// </summary>
    [Fact]
    public async Task Detailat_nosi_razkaza_i_vazmozhnite_prehodi()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        var detail = await ChetiAsync<OrderAdminDetail>(
            admin,
            $"/api/orders/admin/{napravena.Id}");

        Assert.Equal(napravena.Number, detail.Red.Number);
        Assert.NotEmpty(detail.Redove);
        Assert.Equal(detail.Red.Total, detail.Sumi.Total);
        Assert.Equal(napravena.Email, detail.Klient.Email);

        // Раждането е първият ред на дневника: „отникъде“ → „Нова“.
        var rozhdenie = Assert.Single(detail.Istoriya);

        Assert.Equal(string.Empty, rozhdenie.FromStatus);
        Assert.Equal(OrderStatus.Nova, rozhdenie.ToStatus);

        Assert.Equal(
            [OrderStatus.Prieta, OrderStatus.Otkazana],
            detail.Vazmozhni);

        // Новата поръчка още няма фактура (Р149): документ за сделка, която
        // може да не се състои, е по-лош от липсващ документ.
        Assert.Null(detail.InvoiceNumber);

        // Движението от поръчката е в таба „Обработка“.
        Assert.Contains(detail.Dvizheniya, red => red.Kind == StockMovementKind.Order);
    }

    [Fact]
    public async Task Nesashtestvuvashta_porachka_dava_404()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.GetAsync($"/api/orders/admin/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    // --- Преходи ----------------------------------------------------------------

    [Fact]
    public async Task Priemaneto_pishe_red_v_dnevnika_i_dava_faktura()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        var detail = await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        Assert.Equal(OrderStatus.Prieta, detail.Red.Status);
        Assert.Equal(2, detail.Istoriya.Count);
        Assert.Equal(OrderStatus.Nova, detail.Istoriya[1].FromStatus);
        Assert.Equal(PeroApiFactory.AdminImeyl, detail.Istoriya[1].UserEmail);

        // Приетата поръчка вече има фактура.
        Assert.False(string.IsNullOrWhiteSpace(detail.InvoiceNumber));
    }

    /// <summary>
    /// Критерий 10: изпращане БЕЗ номер на товарителница се отказва. Иначе
    /// клиентът получава писмо „пратката тръгна“ и няма какво да попита.
    /// </summary>
    [Fact]
    public async Task Izprashtane_bez_tovaritelnica_se_otkazva()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/status",
            new ChangeOrderStatusRequest(OrderStatus.Izpratena, null));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Contains(
            "tracking_required",
            await otgovor.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        // Състоянието НЕ е мръднало: половин преход е по-лош от никакъв.
        var detail = await ChetiAsync<OrderAdminDetail>(
            admin,
            $"/api/orders/admin/{napravena.Id}");

        Assert.Equal(OrderStatus.Prieta, detail.Red.Status);
    }

    [Fact]
    public async Task S_tovaritelnica_izprashtaneto_minava_i_dava_vrazka()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        var predishen = await NastroykaAsync(ShopSettingKeys.ShablonZaProsledyavane);

        await ZadaiNastroykaAsync(
            ShopSettingKeys.ShablonZaProsledyavane,
            "https://kurier.test/track/{number}");

        try
        {
            await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

            using var tovaritelnica = await admin.PostAsJsonAsync(
                $"/api/orders/admin/{napravena.Id}/tracking",
                new SetTrackingRequest("AB123456789", "Еконт"));

            Assert.Equal(HttpStatusCode.OK, tovaritelnica.StatusCode);

            var detail = await PrehodAsync(admin, napravena.Id, OrderStatus.Izpratena);

            Assert.Equal(OrderStatus.Izpratena, detail.Red.Status);
            Assert.Equal("AB123456789", detail.Dostavka.TrackingNumber);
            Assert.Equal(
                "https://kurier.test/track/AB123456789",
                detail.Dostavka.TrackingUrl);
            Assert.NotNull(detail.Dostavka.ShippedAt);
        }
        finally
        {
            await ZadaiNastroykaAsync(ShopSettingKeys.ShablonZaProsledyavane, predishen);
        }
    }

    /// <summary>
    /// Изпратена поръчка не може да остане без номер: обещанието за
    /// проследяване вече е дадено на клиента.
    /// </summary>
    [Fact]
    public async Task Izpratena_porachka_ne_ostava_bez_nomer()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var slozhen = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/tracking",
            new SetTrackingRequest("CD987654321", null));

        Assert.Equal(HttpStatusCode.OK, slozhen.StatusCode);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Izpratena);

        using var mahnat = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/tracking",
            new SetTrackingRequest(null, null));

        Assert.Equal(HttpStatusCode.Conflict, mahnat.StatusCode);
    }

    [Fact]
    public async Task Prehod_prez_stapka_se_otkazva()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/status",
            new ChangeOrderStatusRequest(OrderStatus.Dostavena, null));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Contains(
            "invalid_transition",
            await otgovor.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    // --- Отказ и наличност --------------------------------------------------------

    /// <summary>
    /// Критерий 11 — най-важният в етапа: отказът ВРЪЩА бройките в склада и
    /// пише движение за това.
    ///
    /// Това е грешката, заради която складът изобщо получи книга: наличност,
    /// която само пада, държи бройките на отказаната поръчка завинаги и
    /// мълчаливо.
    /// </summary>
    [Fact]
    public async Task Otkazat_varsha_nalichnostta_i_pishe_dvizhenie()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync(broy: 3);

        var sledPorachkata = await NalichnostAsync(napravena.Variant);

        var detail = await PrehodAsync(
            admin,
            napravena.Id,
            OrderStatus.Otkazana,
            "Клиентът се отказа по телефона.");

        Assert.Equal(OrderStatus.Otkazana, detail.Red.Status);
        Assert.Equal("Клиентът се отказа по телефона.", detail.Dostavka.CancelReason);
        Assert.NotNull(detail.Dostavka.CancelledAt);

        Assert.Equal(sledPorachkata + 3, await NalichnostAsync(napravena.Variant));

        var vrashtane = Assert.Single(
            detail.Dvizheniya,
            red => red.Kind == StockMovementKind.Cancel);

        Assert.Equal(3, vrashtane.Quantity);

        // Отказаната поръчка няма фактура.
        Assert.Null(detail.InvoiceNumber);
    }

    [Fact]
    public async Task Otkazana_porachka_e_priklyuchila()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        var detail = await PrehodAsync(admin, napravena.Id, OrderStatus.Otkazana, "Проба");

        Assert.Empty(detail.Vazmozhni);

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/status",
            new ChangeOrderStatusRequest(OrderStatus.Prieta, null));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
    }

    /// <summary>
    /// Връщането след доставка също вдига наличността — но с ДРУГ вид
    /// движение. Два различни въпроса: „върна ли се“ и „става ли за продажба“.
    /// </summary>
    [Fact]
    public async Task Vrashtaneto_sled_dostavka_vdiga_nalichnostta()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync(broy: 2);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var tovaritelnica = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/tracking",
            new SetTrackingRequest("EF555", null));

        Assert.Equal(HttpStatusCode.OK, tovaritelnica.StatusCode);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Izpratena);
        await PrehodAsync(admin, napravena.Id, OrderStatus.Dostavena);

        var predi = await NalichnostAsync(napravena.Variant);

        var detail = await PrehodAsync(admin, napravena.Id, OrderStatus.Vrasteno, "Не хареса цвета.");

        Assert.Equal(OrderStatus.Vrasteno, detail.Red.Status);
        Assert.Equal(predi + 2, await NalichnostAsync(napravena.Variant));
        Assert.NotNull(detail.Dostavka.ReturnedAt);

        Assert.Contains(detail.Dvizheniya, red => red.Kind == StockMovementKind.Return);
    }

    // --- Плащане и бележки ----------------------------------------------------------

    [Fact]
    public async Task Sastoyanieto_na_plashtaneto_se_smenya_rachno()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/payment-status",
            new ChangePaymentStateRequest(PaymentStatus.Plateno, "Постъпи по сметката."));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var detail = (await otgovor.Content.ReadFromJsonAsync<OrderAdminDetail>())!;

        Assert.Equal(PaymentStatus.Plateno, detail.Plashtane.PaymentState);

        // Плащането НЕ влиза в дневника на състоянията: онзи дневник разказва
        // пътя на стоката и смесването прави разказа нечетим.
        Assert.Single(detail.Istoriya);
    }

    [Fact]
    public async Task Nepoznato_sastoyanie_na_plashtaneto_se_otkazva()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/payment-status",
            new ChangePaymentStateRequest("Измислено", null));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Belezhkata_se_dobavya_s_avtor()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/notes",
            new AddOrderNoteRequest("Клиентът ще я вземе в събота."));

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var detail = (await otgovor.Content.ReadFromJsonAsync<OrderAdminDetail>())!;

        var belezhka = Assert.Single(detail.Belezhki);

        Assert.Equal("Клиентът ще я вземе в събота.", belezhka.Text);
        Assert.Equal(PeroApiFactory.AdminImeyl, belezhka.UserEmail);
    }

    [Fact]
    public async Task Prazna_belezhka_se_otkazva()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/notes",
            new AddOrderNoteRequest("   "));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    // --- Писмата при смяна на състоянието -------------------------------------------

    /// <summary>
    /// Критерий 3 на задачата „Поръчки“ (Р233, отменя Р152): ВСЕКИ преход
    /// праща писмо — приемане, изпращане, доставка и връщане.
    /// </summary>
    [Fact]
    public async Task Vseki_prehod_prashta_pismo()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        var sledPriemane = await PismaAsync(napravena.Email);

        Assert.Contains("order.accepted", sledPriemane);

        using var tovaritelnica = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/tracking",
            new SetTrackingRequest("GH777", null));

        Assert.Equal(HttpStatusCode.OK, tovaritelnica.StatusCode);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Izpratena);

        var sledIzprashtane = await PismaAsync(napravena.Email);

        Assert.Contains("order.shipped", sledIzprashtane);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Dostavena);

        var sledDostavka = await PismaAsync(napravena.Email);

        Assert.Contains("order.delivered", sledDostavka);
        Assert.Equal(sledIzprashtane.Count + 1, sledDostavka.Count);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Vrasteno, "Върната от офиса.");

        var sledVrashtane = await PismaAsync(napravena.Email);

        Assert.Contains("order.returned", sledVrashtane);
    }

    [Fact]
    public async Task Otkazat_prashta_pismo_s_prichinata()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Otkazana, "Нямаме я на склад.");

        var pismo = await PosledoPismoAsync(napravena.Email);

        Assert.NotNull(pismo);
        Assert.Equal("order.cancelled", pismo.Kind);
        Assert.Contains("Нямаме я на склад.", pismo.HtmlBody, StringComparison.Ordinal);
    }

    /// <summary>
    /// Отказан преход не оставя писмо: клиент, който прочете „пратката тръгна“
    /// за поръчка, която още чака, не вярва на следващото писмо.
    /// </summary>
    [Fact]
    public async Task Otkazan_prehod_ne_ostavya_pismo()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        var predi = await PismaAsync(napravena.Email);

        using var otgovor = await admin.PostAsJsonAsync(
            $"/api/orders/admin/{napravena.Id}/status",
            new ChangeOrderStatusRequest(OrderStatus.Izpratena, null));

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

        var sled = await PismaAsync(napravena.Email);

        Assert.Equal(predi.Count, sled.Count);
    }

    // --- Отмяна от клиента ------------------------------------------------------

    /// <summary>
    /// Критерий 14: клиентът отменя сам, докато поръчката е нова — и
    /// наличността се връща.
    ///
    /// Страницата „Готово“ обещава точно това; обещание без бутон зад себе си
    /// е по-лошо от липсващо обещание.
    /// </summary>
    [Fact]
    public async Task Klientat_otmenya_sam_i_nalichnostta_se_varsha()
    {
        var variant = await VariantAsync(20);
        var (klient, imeyl) = await KlientSProfilAsync();

        var napravena = await PorachayKatoVlyazalAsync(klient, variant, imeyl, broy: 2);

        var predi = await NalichnostAsync(variant);

        using var otkaz = await klient.PostAsync(
            $"/api/account/orders/{napravena.Number}/cancel",
            null);

        Assert.Equal(HttpStatusCode.NoContent, otkaz.StatusCode);
        Assert.Equal(predi + 2, await NalichnostAsync(variant));

        var pismo = await PosledoPismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Equal("order.cancelled", pismo.Kind);
    }

    /// <summary>
    /// След приемането прозорецът се затваря: поръчка, която се обработва, е в
    /// нечии ръце. Съобщението казва какво да направи клиентът вместо това.
    /// </summary>
    [Fact]
    public async Task Sled_priemane_klientat_veche_ne_mozhe_sam()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var variant = await VariantAsync(20);
        var (klient, imeyl) = await KlientSProfilAsync();

        var napravena = await PorachayKatoVlyazalAsync(klient, variant, imeyl);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var otkaz = await klient.PostAsync(
            $"/api/account/orders/{napravena.Number}/cancel",
            null);

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
        Assert.Contains(
            "cancel_too_late",
            await otkaz.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Чужда поръчка не се отменя — и отговорът е 404, не 403: кой какво е
    /// поръчал не е нещо, което непознат бива да научи от кода на отказа.
    /// </summary>
    [Fact]
    public async Task Chuzhda_porachka_ne_se_otmenya()
    {
        var variant = await VariantAsync(20);
        var (sobstvenik, imeyl) = await KlientSProfilAsync();

        var napravena = await PorachayKatoVlyazalAsync(sobstvenik, variant, imeyl);

        var (chuzhd, _) = await KlientSProfilAsync();

        using var otkaz = await chuzhd.PostAsync(
            $"/api/account/orders/{napravena.Number}/cancel",
            null);

        Assert.Equal(HttpStatusCode.NotFound, otkaz.StatusCode);
    }

    [Fact]
    public async Task Bez_vhod_otmyanata_ne_stava()
    {
        var klient = await _fabrika.KlientAsync();

        using var otkaz = await klient.PostAsync(
            "/api/account/orders/PERO-2026-000001/cancel",
            null);

        Assert.Equal(HttpStatusCode.Unauthorized, otkaz.StatusCode);
    }

    // --- Фактурата ---------------------------------------------------------------

    /// <summary>
    /// Критерий 15: фактурата е печатаема страница, не JSON.
    ///
    /// Проверява се и че тя НЕ се издава на нова поръчка (Р149): документ за
    /// сделка, която може да не се състои, е по-лош от липсващ документ.
    /// </summary>
    [Fact]
    public async Task Fakturata_se_izdava_sled_priemane()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var gost = await _fabrika.KlientAsync();
        var napravena = await PorachayAsync();

        using var rano = await gost.GetAsync(
            $"/api/orders/{napravena.Number}/faktura?token={napravena.Token}");

        Assert.Equal(HttpStatusCode.Conflict, rano.StatusCode);
        Assert.Contains(
            "invoice_not_due",
            await rano.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var otgovor = await gost.GetAsync(
            $"/api/orders/{napravena.Number}/faktura?token={napravena.Token}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("text/html", otgovor.Content.Headers.ContentType?.MediaType);

        var stranica = await otgovor.Content.ReadAsStringAsync();

        // Номерът на фактурата е номерът на поръчката без представката (Р149):
        // годината и поредният номер. Годината е тази на ПОРЪЧКАТА, не буквално
        // „2026“ — така тестът падаше при всяко пускане от 01.01.2027 (Д55).
        var godinaNaPorachkata = napravena.Number.Split('-')[1];

        Assert.Contains(godinaNaPorachkata + napravena.Number[^6..], stranica, StringComparison.Ordinal);
        Assert.Contains(napravena.Number, stranica, StringComparison.Ordinal);
        Assert.Contains("Проба Обработкова", stranica, StringComparison.Ordinal);

        // Печатът е целта: страницата носи бутона и правилата за принтер.
        Assert.Contains("window.print()", stranica, StringComparison.Ordinal);
        Assert.Contains("@media print", stranica, StringComparison.Ordinal);

        // Документът казва какво НЕ е.
        Assert.Contains("не е данъчна фактура", stranica, StringComparison.Ordinal);

        // Номерът на поръчката не бива да влиза в търсачка (Р123).
        Assert.Contains("noindex", stranica, StringComparison.Ordinal);
        Assert.Equal(
            "noindex, nofollow",
            otgovor.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    public async Task Bez_token_fakturata_dava_404()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var gost = await _fabrika.KlientAsync();
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Prieta);

        using var otgovor = await gost.GetAsync($"/api/orders/{napravena.Number}/faktura");

        // 404, не 403: „нямаш право“ потвърждава, че номерът е познат.
        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    [Fact]
    public async Task Otkazana_porachka_nyama_faktura()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var gost = await _fabrika.KlientAsync();
        var napravena = await PorachayAsync();

        await PrehodAsync(admin, napravena.Id, OrderStatus.Otkazana, "Проба");

        using var otgovor = await gost.GetAsync(
            $"/api/orders/{napravena.Number}/faktura?token={napravena.Token}");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
    }

    // --- Свързване на поръчките с профил ---------------------------------------

    /// <summary>
    /// Критерий 16: поръчка на гост се връзва за профила при ПОТВЪРЖДАВАНЕ на
    /// имейла (Р155), не при регистрация.
    ///
    /// Разликата не е формална: регистрация с чужд имейл е безплатна, а
    /// поръчките носят имена, адреси и телефони.
    /// </summary>
    [Fact]
    public async Task Porachkite_na_gost_se_svarzvat_pri_potvarzhdavane_na_imeyla()
    {
        var variant = await VariantAsync(20);
        var gost = await _fabrika.KlientSBiskvitkiAsync();
        var imeyl = $"svarzvane-{Guid.CreateVersion7():N}@pero.bg";

        var napravena = await PorachayKatoVlyazalAsync(gost, variant, imeyl);

        // Регистрацията сама по себе си НЕ връзва нищо.
        var (klient, _) = await KlientSProfilAsync(imeyl);

        var predi = await ChetiAsync<MoyaPorachka[]>(klient, "/api/account/orders");

        Assert.DoesNotContain(predi, red => red.Number == napravena.Number);

        await PotvardiImeylAsync(imeyl);

        var sled = await ChetiAsync<MoyaPorachka[]>(klient, "/api/account/orders");

        Assert.Contains(sled, red => red.Number == napravena.Number);
    }

    /// <summary>
    /// Чужда поръчка не се присвоява: поръчка, която вече сочи към някого, си
    /// остава негова, дори имейлът да съвпада.
    /// </summary>
    [Fact]
    public async Task Chuzhda_porachka_ne_se_prisvoyava_pri_potvarzhdavane()
    {
        var variant = await VariantAsync(20);
        var (parviyat, imeyl) = await KlientSProfilAsync();

        var negovata = await PorachayKatoVlyazalAsync(parviyat, variant, imeyl);

        // Втори профил със СЪЩИЯ имейл не може да има; затова проверката е
        // обратната: потвърждаване на друг имейл не пипа тази поръчка.
        var (vtoriyat, drugImeyl) = await KlientSProfilAsync();

        await PotvardiImeylAsync(drugImeyl);

        var negovite = await ChetiAsync<MoyaPorachka[]>(vtoriyat, "/api/account/orders");

        Assert.DoesNotContain(negovite, red => red.Number == negovata.Number);
    }

    // --- Помощници -----------------------------------------------------------------

    /// <summary>
    /// Потвърждава имейла направо в базата.
    ///
    /// През HTTP би трябвало токенът от писмото, а писмата в тестовете не се
    /// пращат. Предметът на проверката е последицата — кои поръчки се връзват
    /// — затова тук се вика услугата, не крайната точка.
    /// </summary>
    private Task PotvardiImeylAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var upravitel = dostavchik
                .GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<AppUser>>();

            var user = await upravitel.FindByEmailAsync(imeyl);
            var token = await upravitel.GenerateEmailConfirmationTokenAsync(user!);

            var auth = dostavchik.GetRequiredService<IAuthService>();

            var izhod = await auth.ConfirmEmailAsync(
                new ConfirmEmailRequest { Email = imeyl, Token = token });

            Assert.True(izhod.Succeeded);
        });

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

    private static async Task<OrderAdminDetail> PrehodAsync(
        HttpClient klient,
        Guid id,
        string kam,
        string? belezhka = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/orders/admin/{id}/status",
            new ChangeOrderStatusRequest(kam, belezhka));

        if (!otgovor.IsSuccessStatusCode)
        {
            var problem = await otgovor.ProblemAsync();

            Assert.Fail($"Преходът до „{kam}“ падна: {problem?.Code} — {problem?.Title}");
        }

        return (await otgovor.Content.ReadFromJsonAsync<OrderAdminDetail>())!;
    }

    /// <summary>
    /// Поръчка от гост, направена през истинския поток — и наличността се
    /// ЗАДАВА от самия тест, за да не зависи от реда на пускане.
    /// </summary>
    private async Task<NapravenaPorachka> PorachayAsync(int broy = 1)
    {
        var variant = await VariantAsync(20);
        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();
        var imeyl = $"obrabotka-{Guid.NewGuid():N}@pero.test";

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
            email = imeyl,
            phone = "0888 123 456",
            customerName = "Проба Обработкова",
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

        return new NapravenaPorachka(tyalo.Id, tyalo.Number, tyalo.Token, imeyl, variant);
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

    private Task<string> NastroykaAsync(string klyuch) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var red = await dostavchik.GetRequiredService<PeroDbContext>()
                .SiteSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(nastroyka => nastroyka.Key == klyuch);

            return red?.Value ?? string.Empty;
        });

    private Task ZadaiNastroykaAsync(string klyuch, string stoynost) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var red = await baza.SiteSettings.FirstOrDefaultAsync(
                nastroyka => nastroyka.Key == klyuch);

            if (red is null)
            {
                baza.SiteSettings.Add(new SiteSetting { Key = klyuch, Value = stoynost });
            }
            else
            {
                red.Value = stoynost;
            }

            await baza.SaveChangesAsync();
        });

    /// <summary>
    /// Нов клиент с профил и вече влязъл — свой за всеки тест, за да не си
    /// пречат поръчките.
    /// </summary>
    private async Task<(HttpClient Klient, string Imeyl)> KlientSProfilAsync(string? saImeyl = null)
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var imeyl = saImeyl ?? $"otmyana-{Guid.CreateVersion7():N}@pero.bg";

        using var registraciya = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = imeyl,
                password = "Mastilo7-Pero!",
                firstName = "Иван",
                lastName = "Иванов",
                username = $"otmyana-{Guid.CreateVersion7():N}"[..30],
                acceptTerms = true,
                acceptPrivacy = true,
            });

        registraciya.EnsureSuccessStatusCode();

        var tyalo = (await registraciya.Content.ReadFromJsonAsync<VhodTyalo>())!;

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo.AccessToken);

        return (klient, imeyl);
    }

    private async Task<NapravenaPorachka> PorachayKatoVlyazalAsync(
        HttpClient klient,
        Guid variant,
        string imeyl,
        int broy = 1)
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
            email = imeyl,
            phone = "0888 123 456",
            customerName = "Иван Иванов",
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

        return new NapravenaPorachka(tyalo.Id, tyalo.Number, tyalo.Token, imeyl, variant);
    }

    /// <summary>Видовете на всички писма до този адрес — броят им е проверката.</summary>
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

    private record VhodTyalo(string AccessToken);

    private record NapravenaPorachka(Guid Id, string Number, string Token, string Email, Guid Variant);

    private record MoyaPorachka(string Number, string Status);

    private record PorachkaTyalo(Guid Id, string Number, string Token);

    private record OpciiTyalo(decimal Subtotal, IReadOnlyList<MetodTyalo> Shipping);

    private record MetodTyalo(string Code, decimal Price);
}
