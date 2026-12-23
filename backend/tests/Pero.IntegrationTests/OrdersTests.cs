using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Email;
using Pero.Domain.Orders;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Количката става поръчка — по HTTP, от край до край (Етап 12).
///
/// Проверява се онова, което единичните тестове не могат: че номерът е един
/// за една поръчка и при две заявки с един ключ, че наличността слиза, че
/// писмото влиза в опашката ЗАЕДНО с поръчката и че при отказано плащане не
/// остава нито едното, нито другото.
/// </summary>
[Collection(ApiCollection.Ime)]
public class OrdersTests
{
    private readonly PeroApiFactory _fabrika;

    public OrdersTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Porachkata_se_pravi_bez_vhod_i_nosi_nomer_i_token()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        await DobaviAsync(klient, variant, 1);

        var sazdadena = await PorachayAsync(klient);

        Assert.Matches(@"^PERO-\d{4}-\d{6}$", sazdadena.Number);
        Assert.False(string.IsNullOrWhiteSpace(sazdadena.Token));
        Assert.Equal(OrderStatus.Nova, sazdadena.Status);
    }

    /// <summary>
    /// Критерий 13: писмото влиза в опашката със същата транзакция.
    ///
    /// Проверява се чрез последицата: щом поръчката е записана, писмото е в
    /// опашката още преди задачата да е тръгвала, и в него стои номерът на
    /// тази поръчка. Обратната посока е в
    /// <see cref="Otkazano_plashtane_ne_ostavya_nito_porachka_nito_pismo"/>.
    /// </summary>
    [Fact]
    public async Task Pismoto_e_v_opashkata_zaedno_s_porachkata()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        await DobaviAsync(klient, variant, 1);

        var imeyl = Imeyl();
        var sazdadena = await PorachayAsync(klient, imeyl: imeyl);

        var pismo = await PismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Equal(OrderEmail.OrderPlacedKind, pismo!.Kind);
        Assert.Contains(sazdadena.Number, pismo.Subject, StringComparison.Ordinal);
        Assert.Contains(sazdadena.Number, pismo.HtmlBody, StringComparison.Ordinal);

        // Още не е пращано: писмото е РЕЗЕРВИРАНО при записа, а изпращането е
        // отделна задача (Етап 1). Ако тръгваше веднага, провалено изпращане
        // щеше да проваля и поръчката.
        Assert.Null(pismo.SentAt);
    }

    /// <summary>
    /// Отказаното плащане НЕ оставя нито поръчка, нито писмо.
    ///
    /// Това е същинската проверка на транзакцията: писмото е вътре в нея, а
    /// не след нея. Отказът се предизвиква със сума, завършваща на една
    /// стотинка — правилото на симулирания доставчик (Р120).
    /// </summary>
    [Fact]
    public async Task Otkazano_plashtane_ne_ostavya_nito_porachka_nito_pismo()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        var kolichka = await DobaviAsync(klient, variant, 1);

        var metod = await MetodAsync(ShippingCodes.DoAdres);
        var predishna = metod.Price;
        var predishenPrag = await NastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka);

        try
        {
            // Прагът се вдига, за да е платена доставката: иначе цената ѝ не
            // влиза в сметката и нагласянето отдолу няма ефект.
            await ZadaiNastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka, "1000000");

            // Доставката се нагажда така, че общото да свърши на 1 стотинка —
            // правилото за отказ на симулирания доставчик. По-честно е от
            // подправен доставчик: минава се през истинския код.
            var zhelano = Math.Floor(kolichka.Subtotal) + 10.01m;

            await ZadaiCenaAsync(metod.Id, zhelano - kolichka.Subtotal);

            var imeyl = Imeyl();
            var predi = await BroyPorachkiAsync();

            using var otgovor = await ZayavkaAsync(klient, imeyl: imeyl, ochakvano: zhelano);

            // 402, не 400: заявката е наред, отказът идва от банката.
            Assert.Equal(HttpStatusCode.PaymentRequired, otgovor.StatusCode);
            Assert.Equal("order.payment_declined", (await otgovor.ProblemAsync())!.Code);

            Assert.Equal(predi, await BroyPorachkiAsync());
            Assert.Null(await PismoAsync(imeyl));

            // Количката остава — клиентът да може да опита с друга карта,
            // вместо да събира избора си наново (Р136).
            Assert.True((await KolichkaAsync(klient)).ItemCount > 0);
        }
        finally
        {
            await ZadaiCenaAsync(metod.Id, predishna);
            await ZadaiNastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka, predishenPrag);
        }
    }

    [Fact]
    public async Task Edin_klyuch_pravi_edna_porachka()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        await DobaviAsync(klient, variant, 1);

        var klyuch = Guid.NewGuid().ToString("N");

        var parva = await PorachayAsync(klient, klyuch: klyuch);

        // Втората заявка идва със същия ключ — двойно натискане на бутона или
        // презареждане. Връща СЪЩАТА поръчка, не нова.
        var vtora = await PorachayAsync(klient, klyuch: klyuch);

        Assert.Equal(parva.Number, vtora.Number);
        Assert.Equal(parva.Id, vtora.Id);

        var broy = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Orders
                .CountAsync(red => red.Number == parva.Number));

        Assert.Equal(1, broy);
    }

    [Fact]
    public async Task Nalichnostta_sliza_a_kolichkata_se_izprazva()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        var predi = await NalichnostAsync(variant);

        await DobaviAsync(klient, variant, 2);
        await PorachayAsync(klient);

        Assert.Equal(predi - 2, await NalichnostAsync(variant));
        Assert.Equal(0, (await KolichkaAsync(klient)).ItemCount);
    }

    [Fact]
    public async Task Porachkata_se_chete_s_token_i_ne_se_chete_bez_nego()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        await DobaviAsync(klient, variant, 1);

        var sazdadena = await PorachayAsync(klient);

        var chuzhd = await _fabrika.KlientAsync();

        using var sToken = await chuzhd.GetAsync(
            $"/api/orders/{sazdadena.Number}?token={sazdadena.Token}");

        using var bezToken = await chuzhd.GetAsync($"/api/orders/{sazdadena.Number}");

        Assert.Equal(HttpStatusCode.OK, sToken.StatusCode);

        // 404, не 403: кодът 403 би потвърдил, че такъв номер съществува, а
        // номерата са предсказуеми.
        Assert.Equal(HttpStatusCode.NotFound, bezToken.StatusCode);
    }

    [Fact]
    public async Task Redovete_sa_snimka_a_ne_vrazka()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var variant = await VariantAsync();

        await DobaviAsync(klient, variant, 1, "Мария");

        var sazdadena = await PorachayAsync(klient);
        var porachka = await ProchetiAsync(sazdadena);

        var red = Assert.Single(porachka.Items);

        // Р122: името, артикулният номер и цената се преписват в поръчката.
        // Утрешна промяна на продукта не бива да мени вчерашния документ.
        Assert.False(string.IsNullOrWhiteSpace(red.ProductName));
        Assert.False(string.IsNullOrWhiteSpace(red.Sku));
        Assert.True(red.UnitPrice > 0m);
        Assert.Equal("Мария", red.EngravingText);
    }

    [Fact]
    public async Task Vlezliyat_vizhda_porachkata_v_moite_porachki()
    {
        var sesiya = await TestoviPomoshtnitsi.VlezAsync(
            await _fabrika.KlientAsync(),
            PeroApiFactory.AdminImeyl,
            PeroApiFactory.Parola);

        var klient = await _fabrika.KlientSBiskvitkiAsync();
        klient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        var variant = await VariantAsync();

        await DobaviAsync(klient, variant, 1);

        var sazdadena = await PorachayAsync(klient);

        using var otgovor = await klient.GetAsync("/api/account/orders");

        otgovor.EnsureSuccessStatusCode();

        var moite = (await otgovor.Content.ReadFromJsonAsync<PorachkaKratkoTyalo[]>())!;

        Assert.Contains(moite, red => red.Number == sazdadena.Number);
    }

    // --- Помощници ------------------------------------------------------------

    private static string Imeyl() => $"porachka-{Guid.NewGuid():N}@pero.test";

    private async Task<HttpResponseMessage> ZayavkaAsync(
        HttpClient klient,
        string? imeyl = null,
        string? klyuch = null,
        decimal? ochakvano = null)
    {
        // Сумата се взима оттам, откъдето я взима и екранът: от опциите, с
        // отчетен праг за безплатна доставка. Пресметната наново тук, тя би
        // се разминала с проверката на сървъра при всяка промяна на правилата.
        var ochakvanoOtEkrana = ochakvano ?? await SumataNaEkranaAsync(klient);

        return await klient.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = klyuch ?? Guid.NewGuid().ToString("N"),
            email = imeyl ?? Imeyl(),
            phone = "0888 123 456",
            customerName = "Иван Петров",
            shippingCode = ShippingCodes.DoAdres,
            courierOfficeId = (Guid?)null,
            city = "София",
            street = "ул. Раковски 12",
            postalCode = "1000",
            note = (string?)null,
            paymentCode = PaymentCodes.Karta,
            couponCode = (string?)null,
            wantsInvoice = false,
            companyName = (string?)null,
            vatNumber = (string?)null,
            companyDetails = (string?)null,
            acceptedTerms = true,
            expectedTotal = ochakvanoOtEkrana,
        });
    }

    /// <summary>
    /// Сумата, която клиентът вижда в „Доставка и плащане“: междинната сума
    /// плюс цената на избрания метод, както я връща самият сървър.
    /// </summary>
    private static async Task<decimal> SumataNaEkranaAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/checkout/options");

        otgovor.EnsureSuccessStatusCode();

        var opcii = (await otgovor.Content.ReadFromJsonAsync<OpciiKratkoTyalo>())!;

        return opcii.Subtotal
            + opcii.Shipping.Single(metod => metod.Code == ShippingCodes.DoAdres).Price;
    }

    private async Task<PorachkaSazdadenaTyalo> PorachayAsync(
        HttpClient klient,
        string? imeyl = null,
        string? klyuch = null)
    {
        using var otgovor = await ZayavkaAsync(klient, imeyl, klyuch);

        if (!otgovor.IsSuccessStatusCode)
        {
            var problem = await otgovor.ProblemAsync();

            Assert.Fail($"Поръчката падна: {problem?.Code} — {problem?.Title}");
        }

        return (await otgovor.Content.ReadFromJsonAsync<PorachkaSazdadenaTyalo>())!;
    }

    private async Task<PorachkaTyalo> ProchetiAsync(PorachkaSazdadenaTyalo sazdadena)
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/orders/{sazdadena.Number}?token={sazdadena.Token}");

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<PorachkaTyalo>())!;
    }

    private static async Task<KolichkaTyalo> DobaviAsync(
        HttpClient klient,
        Guid variant,
        int kolichestvo,
        string? gravirane = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = kolichestvo, engravingText = gravirane });

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;
    }

    private static async Task<KolichkaTyalo> KolichkaAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/cart");

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<KolichkaTyalo>())!;
    }

    /// <summary>
    /// Вариант с гарантирана наличност.
    ///
    /// Всяка поръчка тук свива наличността на споделената сцена, затова
    /// тестът, който я ползва, я и попълва. Иначе редът на пускане решава кой
    /// тест минава — а такъв тест не казва нищо за кода.
    /// </summary>
    private async Task<Guid> VariantAsync(int nalichnost = 20)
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

    private Task<int> BroyPorachkiAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().Orders.CountAsync());

    private Task<(Guid Id, decimal Price)> MetodAsync(string kod) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var metod = await dostavchik.GetRequiredService<PeroDbContext>()
                .ShippingMethods
                .AsNoTracking()
                .FirstAsync(red => red.Code == kod);

            return (metod.Id, metod.Price);
        });

    private Task ZadaiCenaAsync(Guid id, decimal cena) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var metod = await baza.ShippingMethods.FirstAsync(red => red.Id == id);

            metod.Price = cena;

            await baza.SaveChangesAsync();
        });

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

    private Task<PismoRed?> PismoAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var pismo = await dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .Where(red => red.To == imeyl)
                .OrderByDescending(red => red.CreatedAt)
                .FirstOrDefaultAsync();

            return pismo is null
                ? null
                : new PismoRed(pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.SentAt);
        });

    private sealed record PismoRed(
        string Kind,
        string Subject,
        string HtmlBody,
        DateTimeOffset? SentAt);

    private sealed record PorachkaSazdadenaTyalo(
        Guid Id,
        string Number,
        string Token,
        string Status,
        string PaymentState,
        decimal Total,
        string? PaymentMessage);

    private sealed record PorachkaTyalo(
        Guid Id,
        string Number,
        string Status,
        decimal Total,
        PorachkaRedTyalo[] Items);

    private sealed record PorachkaRedTyalo(
        string ProductName,
        string? Sku,
        int Quantity,
        decimal UnitPrice,
        decimal LineTotal,
        string? EngravingText);

    private sealed record PorachkaKratkoTyalo(
        Guid Id,
        string Number,
        string Status,
        decimal Total,
        int ItemCount);

    private sealed record KolichkaTyalo(int ItemCount, decimal Subtotal);

    private sealed record OpciiKratkoTyalo(decimal Subtotal, MetodKratkoTyalo[] Shipping);

    private sealed record MetodKratkoTyalo(string Code, decimal Price);
}
