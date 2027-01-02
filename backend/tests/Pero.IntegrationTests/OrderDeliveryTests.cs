using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Common;
using Pero.Domain.Shipping;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Къде отива пратката и колко струва — по HTTP, от количката до поръчката
/// (задача „Доставка“, решения 3, 4, 5, 11 и 14).
///
/// Всеки тест си прави свои офиси в свой град: сеедът на тестовете няма демо
/// офиси, а град, споделен между тестове, прави броячите зависими от реда.
/// </summary>
[Collection(ApiCollection.Ime)]
public class OrderDeliveryTests
{
    private const string Ekont = "Еконт";
    private const string Spidi = "Спиди";

    private readonly PeroApiFactory _fabrika;

    public OrderDeliveryTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Офисите според метода (решение 3) ----------------------------------------

    /// <summary>Без метод търсенето работи както досега: всички активни офиси в града.</summary>
    [Fact]
    public async Task Bez_metod_izlizat_vsichki_ofisi()
    {
        var ofisi = await OfisiAsync();
        var klient = await _fabrika.KlientAsync();

        var namereni = await TarsiAsync(klient, ofisi.Grad, null);

        Assert.Equal(4, namereni.Count);
    }

    [Fact]
    public async Task Do_ofis_predlaga_samo_gisheta()
    {
        var ofisi = await OfisiAsync();
        var klient = await _fabrika.KlientAsync();

        var namereni = await TarsiAsync(klient, ofisi.Grad, ShippingCodes.DoOfis);

        Assert.Equal(2, namereni.Count);
        Assert.All(namereni, ofis => Assert.False(ofis.IsAutomat));
    }

    /// <summary>
    /// `locker` с превозвач (свой избор на търговеца): само автоматите на този
    /// превозвач. Засетият `locker` вече е без превозвач (Р317), затова тестът
    /// му слага „Еконт“ и го връща след себе си.
    /// </summary>
    [Fact]
    public async Task Do_avtomat_predlaga_samo_avtomatite_na_prevozvacha()
    {
        var ofisi = await OfisiAsync();
        var klient = await _fabrika.KlientAsync();
        var predishen = await PrevozvachNaAvtomataAsync(Ekont);

        try
        {
            var namereni = await TarsiAsync(klient, ofisi.Grad, ShippingCodes.DoAvtomat);

            var edinstven = Assert.Single(namereni);

            Assert.True(edinstven.IsAutomat);
            Assert.Equal(Ekont, edinstven.Carrier);
        }
        finally
        {
            await PrevozvachNaAvtomataAsync(predishen);
        }
    }

    /// <summary>Засетият `locker` е за двата куриера (Р317): автоматите и на Еконт, и на Спиди.</summary>
    [Fact]
    public async Task Zasetiyat_avtomat_priema_avtomatite_na_dvata_kuriera()
    {
        var ofisi = await OfisiAsync();
        var klient = await _fabrika.KlientAsync();

        var namereni = await TarsiAsync(klient, ofisi.Grad, ShippingCodes.DoAvtomat);

        Assert.Equal(2, namereni.Count);
        Assert.All(namereni, ofis => Assert.True(ofis.IsAutomat));
        Assert.Equal([Ekont, Spidi], namereni.Select(ofis => ofis.Carrier).Order(StringComparer.Ordinal));

        foreach (var avtomat in new[] { ofisi.EkontAvtomat, ofisi.SpidiAvtomat })
        {
            var sKolichka = await KolichkaAsync();
            var tyalo = await PorachkaAsync(sKolichka, ShippingCodes.DoAvtomat, PaymentCodes.BankovPrevod);

            tyalo["courierOfficeId"] = avtomat;

            var porachka = await NapraviAsync(sKolichka, tyalo);

            Assert.False(string.IsNullOrWhiteSpace(porachka.GetProperty("officeLabel").GetString()));
        }
    }

    [Fact]
    public async Task Nepoznat_kod_ne_filtrira()
    {
        var ofisi = await OfisiAsync();
        var klient = await _fabrika.KlientAsync();

        var namereni = await TarsiAsync(klient, ofisi.Grad, "nyama-takav-metod");

        Assert.Equal(4, namereni.Count);
    }

    // --- Поръчката: офисът, градът, адресът (Н1–Н3) ----------------------------------

    /// <summary>
    /// Н1: поръчка до адрес никога не носи офис, дори витрината да го прати
    /// (стар избор след смяна на метода). Превозвачът е на метода.
    /// </summary>
    [Fact]
    public async Task Porachka_do_adres_ne_nosi_ofis()
    {
        var ofisi = await OfisiAsync();
        var klient = await KolichkaAsync();

        var tyalo = await PorachkaAsync(klient, ShippingCodes.DoAdres, PaymentCodes.NalozhenPlatezh);

        tyalo["courierOfficeId"] = ofisi.EkontGishe;
        tyalo["city"] = "София";
        tyalo["street"] = "ул. Раковски 12";
        tyalo["postalCode"] = "1000";

        var porachka = await NapraviAsync(klient, tyalo);

        Assert.Null(porachka.GetProperty("officeLabel").GetString());
        Assert.Null(porachka.GetProperty("carrier").GetString());
        Assert.Equal("София", porachka.GetProperty("city").GetString());
        Assert.Equal("ул. Раковски 12", porachka.GetProperty("street").GetString());
        Assert.Equal("1000", porachka.GetProperty("postalCode").GetString());

        Assert.Null(await OfisNaPorachkataAsync(porachka.GetProperty("number").GetString()!));
    }

    /// <summary>
    /// Н3: градът на поръчка до офис е градът на офиса, не написаното в
    /// търсачката; улица и пощенски код не се пазят (решение 5).
    /// </summary>
    [Fact]
    public async Task Porachka_do_ofis_nosi_grada_na_ofisa()
    {
        var ofisi = await OfisiAsync();
        var klient = await KolichkaAsync();

        var tyalo = await PorachkaAsync(klient, ShippingCodes.DoOfis, PaymentCodes.NalozhenPlatezh);

        tyalo["courierOfficeId"] = ofisi.EkontGishe;
        tyalo["city"] = ofisi.Grad[..^2];
        tyalo["street"] = "ул. Запазена 5";
        tyalo["postalCode"] = "4000";

        var porachka = await NapraviAsync(klient, tyalo);

        Assert.Equal(ofisi.Grad, porachka.GetProperty("city").GetString());
        Assert.Null(porachka.GetProperty("street").GetString());
        Assert.Null(porachka.GetProperty("postalCode").GetString());
        Assert.Equal(Ekont, porachka.GetProperty("carrier").GetString());
        Assert.False(string.IsNullOrWhiteSpace(porachka.GetProperty("officeLabel").GetString()));
    }

    /// <summary>Н2: `office` не приема автомат — дори с плащане, което с автомат върви.</summary>
    [Fact]
    public async Task Do_ofis_ne_priema_avtomat()
    {
        var ofisi = await OfisiAsync();
        var klient = await KolichkaAsync();

        var tyalo = await PorachkaAsync(klient, ShippingCodes.DoOfis, PaymentCodes.BankovPrevod);

        tyalo["courierOfficeId"] = ofisi.EkontAvtomat;

        using var otgovor = await klient.PostAsJsonAsync("/api/orders", tyalo);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("checkout.office_mismatch", (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Н2: `locker` с превозвач „Еконт“ — автомат на Спиди не минава. Превозвачът е
    /// сложен от теста (засетият е без превозвач, Р317) и се връща след него.
    /// </summary>
    [Fact]
    public async Task Do_avtomat_ne_priema_chuzhd_prevozvach()
    {
        var ofisi = await OfisiAsync();
        var klient = await KolichkaAsync();
        var predishen = await PrevozvachNaAvtomataAsync(Ekont);

        try
        {
            var tyalo = await PorachkaAsync(klient, ShippingCodes.DoAvtomat, PaymentCodes.BankovPrevod);

            tyalo["courierOfficeId"] = ofisi.SpidiAvtomat;

            using var otgovor = await klient.PostAsJsonAsync("/api/orders", tyalo);

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
            Assert.Equal("checkout.office_mismatch", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await PrevozvachNaAvtomataAsync(predishen);
        }
    }

    /// <summary>
    /// Решение 4: наложен платеж не върви с автомат, какъвто и да е кодът —
    /// собствен метод с офис, без превозвач, приема и автомати, но не и пари.
    /// </summary>
    [Fact]
    public async Task Nalozhen_platezh_kam_avtomat_se_otkazva_i_pri_sobstven_metod()
    {
        var ofisi = await OfisiAsync();
        var kod = $"ofisen-{Guid.NewGuid():N}"[..18];
        var metod = await SobstvenMetodAsync(kod);

        try
        {
            var klient = await KolichkaAsync();
            var tyalo = await PorachkaAsync(klient, kod, PaymentCodes.NalozhenPlatezh);

            tyalo["courierOfficeId"] = ofisi.SpidiAvtomat;

            using var otgovor = await klient.PostAsJsonAsync("/api/orders", tyalo);

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
            Assert.Equal("checkout.incompatible_payment", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await IztriyMetodAsync(metod);
        }
    }

    // --- Сумата (решения 11 и 14) -------------------------------------------------------

    /// <summary>
    /// Н11: опциите носят общата сума и левовете ѝ, сметнати от сървъра.
    /// Браузърът не събира закръглени левове.
    /// </summary>
    [Fact]
    public async Task Opciite_nosyat_obshtata_suma_i_levovete_i()
    {
        var klient = await KolichkaAsync();

        using var otgovor = await klient.GetAsync("/api/checkout/options");

        otgovor.EnsureSuccessStatusCode();

        using var dokument = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());

        var mezhdinna = dokument.RootElement.GetProperty("subtotal").GetDecimal();

        foreach (var metod in dokument.RootElement.GetProperty("shipping").EnumerateArray())
        {
            Assert.True(metod.TryGetProperty("total", out var obshto), "Методът няма total.");
            Assert.True(metod.TryGetProperty("totalLeva", out var leva), "Методът няма totalLeva.");

            var ochakvano = mezhdinna + metod.GetProperty("price").GetDecimal();

            Assert.Equal(ochakvano, obshto.GetDecimal());
            Assert.Equal(Money.Leva(ochakvano), leva.GetDecimal());
        }
    }

    /// <summary>Н13: една стотинка разлика е друга сума, не допуск (решение 14).</summary>
    [Fact]
    public async Task Stotinka_razlika_otkazva_porachkata()
    {
        var klient = await KolichkaAsync();
        var tyalo = await PorachkaAsync(klient, ShippingCodes.DoAdres, PaymentCodes.NalozhenPlatezh);

        tyalo["expectedTotal"] = tyalo["expectedTotal"]!.GetValue<decimal>() + 0.01m;

        using var otgovor = await klient.PostAsJsonAsync("/api/orders", tyalo);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("order.price_changed", (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Опашката на числата от браузъра (`51.980000000000004`) не е разлика:
    /// сверката закръглява до стотинка, преди да сравни.
    /// </summary>
    [Fact]
    public async Task Opashkata_na_chisloto_ot_brauzara_ne_e_razlika()
    {
        var klient = await KolichkaAsync();
        var tyalo = await PorachkaAsync(klient, ShippingCodes.DoAdres, PaymentCodes.NalozhenPlatezh);

        tyalo["expectedTotal"] = tyalo["expectedTotal"]!.GetValue<decimal>() + 0.000000000000004m;

        await NapraviAsync(klient, tyalo);
    }

    // --- Помощници ------------------------------------------------------------------

    private sealed record Ofisi(string Grad, Guid EkontGishe, Guid EkontAvtomat, Guid SpidiGishe, Guid SpidiAvtomat);

    private sealed record OfisTyalo(Guid Id, string Carrier, string City, bool IsAutomat);

    /// <summary>
    /// Четири офиса в свой град: гише и автомат на Еконт, гише и автомат на
    /// Спиди. `Guid.NewGuid`, не версия 7: отрязаната версия 7 е еднаква в
    /// рамките на дни.
    /// </summary>
    private async Task<Ofisi> OfisiAsync()
    {
        var grad = $"Дост{Guid.NewGuid():N}"[..12];

        CourierOffice Ofis(string prevozvach, bool avtomat) => new()
        {
            Id = Guid.CreateVersion7(),
            Carrier = prevozvach,
            ExternalId = $"d-{Guid.NewGuid():N}"[..16],
            Name = avtomat ? $"Автомат {prevozvach} · Проба" : $"{prevozvach} „Проба“",
            City = grad,
            Address = avtomat ? "бул. Пробен 2" : "ул. Пробна 1",
            OpeningHours = avtomat ? "24/7" : "09:00–18:00",
            IsAutomat = avtomat,
            IsActive = true,
        };

        var ekontGishe = Ofis(Ekont, false);
        var ekontAvtomat = Ofis(Ekont, true);
        var spidiGishe = Ofis(Spidi, false);
        var spidiAvtomat = Ofis(Spidi, true);

        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            baza.CourierOffices.AddRange(ekontGishe, ekontAvtomat, spidiGishe, spidiAvtomat);

            await baza.SaveChangesAsync();
        });

        return new Ofisi(grad, ekontGishe.Id, ekontAvtomat.Id, spidiGishe.Id, spidiAvtomat.Id);
    }

    private static async Task<List<OfisTyalo>> TarsiAsync(HttpClient klient, string grad, string? metod)
    {
        var adres = $"/api/checkout/offices?city={Uri.EscapeDataString(grad)}";

        if (metod is not null)
        {
            adres += $"&method={Uri.EscapeDataString(metod)}";
        }

        using var otgovor = await klient.GetAsync(adres);

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<List<OfisTyalo>>())!;
    }

    /// <summary>Гост с една писалка в количката и гарантирана наличност.</summary>
    private async Task<HttpClient> KolichkaAsync()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);

        var variant = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var red = await baza.ProductVariants.FirstAsync(variant => variant.Sku == scena.SkuCherenEF);

            red.Stock = 20;
            await baza.SaveChangesAsync();

            return red.Id;
        });

        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = 1 });

        otgovor.EnsureSuccessStatusCode();

        return klient;
    }

    /// <summary>
    /// Тялото на поръчката със сумата, която екранът вижда: междинната сума
    /// плюс цената на метода, както ги дава сървърът.
    /// </summary>
    private static async Task<JsonObject> PorachkaAsync(HttpClient klient, string metod, string plashtane)
    {
        using var otgovor = await klient.GetAsync("/api/checkout/options");

        otgovor.EnsureSuccessStatusCode();

        using var dokument = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());

        var mezhdinna = dokument.RootElement.GetProperty("subtotal").GetDecimal();
        var cena = dokument.RootElement.GetProperty("shipping").EnumerateArray()
            .Single(red => red.GetProperty("code").GetString() == metod)
            .GetProperty("price")
            .GetDecimal();

        return new JsonObject
        {
            ["idempotencyKey"] = Guid.NewGuid().ToString("N"),
            ["email"] = $"dostavka-{Guid.NewGuid():N}@pero.test",
            ["phone"] = "0888 123 456",
            ["customerName"] = "Иван Петров",
            ["shippingCode"] = metod,
            ["courierOfficeId"] = null,
            ["city"] = "София",
            ["street"] = "ул. Раковски 12",
            ["postalCode"] = "1000",
            ["note"] = null,
            ["paymentCode"] = plashtane,
            ["couponCode"] = null,
            ["wantsInvoice"] = false,
            ["companyName"] = null,
            ["vatNumber"] = null,
            ["companyDetails"] = null,
            ["acceptedTerms"] = true,
            ["expectedTotal"] = mezhdinna + cena,
        };
    }

    /// <summary>Прави поръчката и я чете обратно, както „Готово“.</summary>
    private async Task<JsonElement> NapraviAsync(HttpClient klient, JsonObject tyalo)
    {
        using var otgovor = await klient.PostAsJsonAsync("/api/orders", tyalo);

        if (!otgovor.IsSuccessStatusCode)
        {
            var problem = await otgovor.ProblemAsync();

            Assert.Fail($"Поръчката падна: {problem?.Code} — {problem?.Title}");
        }

        using var sazdadena = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());

        var nomer = sazdadena.RootElement.GetProperty("number").GetString();
        var token = sazdadena.RootElement.GetProperty("token").GetString();

        var chetec = await _fabrika.KlientAsync();

        using var porachka = await chetec.GetAsync($"/api/orders/{nomer}?token={token}");

        porachka.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await porachka.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private Task<Guid?> OfisNaPorachkataAsync(string nomer) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Orders
                .Where(red => red.Number == nomer)
                .Select(red => red.CourierOfficeId)
                .FirstAsync());

    /// <summary>Свой метод с офис, без превозвач, включен само за този тест.</summary>
    private async Task<Guid> SobstvenMetodAsync(string kod)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        using var otgovor = await klient.PostAsJsonAsync("/api/shipping/methods", new
        {
            code = kod,
            name = "Собствен до офис",
            description = "само за теста",
            carrier = (string?)null,
            price = 3.40m,
            freeOver = (decimal?)null,
            leadTimeDaysMin = 1,
            leadTimeDaysMax = 1,
            requiresOffice = true,
            isActive = true,
            sortOrder = 98,
        });

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        using var dokument = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());

        return dokument.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Слага превозвач на вградения `locker` и връща предишния — за `finally`:
    /// методът е общ за всички тестове на базата.
    /// </summary>
    private Task<string?> PrevozvachNaAvtomataAsync(string? prevozvach) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var metod = await baza.ShippingMethods.SingleAsync(red => red.Code == ShippingCodes.DoAvtomat);
            var predishen = metod.Carrier;

            metod.Carrier = prevozvach;
            await baza.SaveChangesAsync();

            return predishen;
        });

    /// <summary>
    /// Направо в базата: ако сегашният код е пуснал поръчката, услугата би
    /// отказала изтриването (методът се ползва). Връзката е `SetNull`.
    /// </summary>
    private Task IztriyMetodAsync(Guid id) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            await dostavchik.GetRequiredService<PeroDbContext>()
                .ShippingMethods
                .Where(red => red.Id == id)
                .ExecuteDeleteAsync();
        });
}
