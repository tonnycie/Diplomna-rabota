using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Orders;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Офисът, избран от картата на куриера (задача „Доставка с карта …“, 5.5, Р314–Р317):
/// поръчката го пази като стойности, правилата са тези на локалния офис.
/// </summary>
[Collection(ApiCollection.Ime)]
public class KartaNaKurieraTests
{
    private const string Ekont = "Еконт";
    private const string Spidi = "Спиди";

    private static JsonObject SpidiOfis() => Ofis(Spidi, "867", "ПЛОВДИВ - МАРИЯ ЛУИЗА", avtomat: false, "Пловдив", "ул. Гео Милев No 10");

    private static JsonObject Ekontomat() =>
        Ofis(Ekont, "4089", "Пловдив Еконтомат 24/7 BILLA Димитър Талев", avtomat: true, "Пловдив", "ул. Димитър Талев №132А");

    private readonly PeroApiFactory _fabrika;

    public KartaNaKurieraTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Ofis_na_spidi_ot_kartata_vliza_v_porachkata_kato_stoynosti()
    {
        var klient = await KolichkaAsync();
        var tyalo = await TyaloAsync(klient, ShippingCodes.DoOfis, PaymentCodes.NalozhenPlatezh);

        tyalo["carrierOffice"] = SpidiOfis();

        var porachka = await NapraviAsync(klient, tyalo);

        Assert.Equal(Spidi, porachka.GetProperty("carrier").GetString());
        Assert.Equal("Спиди ПЛОВДИВ - МАРИЯ ЛУИЗА (867) — ул. Гео Милев No 10", porachka.GetProperty("officeLabel").GetString());
        Assert.Equal("Пловдив", porachka.GetProperty("city").GetString());
        Assert.Equal(JsonValueKind.Null, porachka.GetProperty("street").ValueKind);
        Assert.Equal(JsonValueKind.Null, porachka.GetProperty("postalCode").ValueKind);

        var (ofisId, kod) = await OfisNaPorachkataAsync(porachka);

        Assert.Null(ofisId);
        Assert.Equal("867", kod);
    }

    [Fact]
    public async Task Ekontomat_ot_kartata_pri_do_avtomat()
    {
        var klient = await KolichkaAsync();
        var tyalo = await TyaloAsync(klient, ShippingCodes.DoAvtomat, PaymentCodes.BankovPrevod);

        tyalo["carrierOffice"] = Ekontomat();

        var porachka = await NapraviAsync(klient, tyalo);

        Assert.Equal(Ekont, porachka.GetProperty("carrier").GetString());
        Assert.Equal(
            "Еконт Пловдив Еконтомат 24/7 BILLA Димитър Талев (4089) — ул. Димитър Талев №132А",
            porachka.GetProperty("officeLabel").GetString());
    }

    [Fact]
    public async Task Avtomat_s_nalozhen_platezh_se_otkazva()
    {
        var otgovor = await OtkazAsync(ShippingCodes.DoAvtomat, PaymentCodes.NalozhenPlatezh, tyalo => tyalo["carrierOffice"] = Ekontomat());

        Assert.Equal("checkout.incompatible_payment", otgovor);
    }

    [Fact]
    public async Task Avtomat_pri_do_ofis_se_otkazva()
    {
        var otgovor = await OtkazAsync(ShippingCodes.DoOfis, PaymentCodes.BankovPrevod, tyalo => tyalo["carrierOffice"] = Ekontomat());

        Assert.Equal("checkout.office_mismatch", otgovor);
    }

    [Fact]
    public async Task Ofis_na_spidi_kam_metod_samo_na_ekont_se_otkazva()
    {
        var kod = $"ekont-{Guid.NewGuid():N}"[..16];
        var metod = await SvoyMetodAsync(kod, Ekont);

        try
        {
            var otgovor = await OtkazAsync(kod, PaymentCodes.BankovPrevod, tyalo => tyalo["carrierOffice"] = SpidiOfis());

            Assert.Equal("checkout.office_mismatch", otgovor);
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.ShippingMethods.Where(red => red.Id == metod).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task Dvata_vida_ofis_navednazh_sa_dvusmisleni()
    {
        var gishe = await GisheAsync();

        var otgovor = await OtkazAsync(ShippingCodes.DoOfis, PaymentCodes.BankovPrevod, tyalo =>
        {
            tyalo["courierOfficeId"] = gishe;
            tyalo["carrierOffice"] = SpidiOfis();
        });

        Assert.Equal("checkout.office_ambiguous", otgovor);
    }

    [Theory]
    [InlineData("carrier", "ДХЛ")]
    [InlineData("carrier", "Speedy")]
    [InlineData("name", "#161")]
    [InlineData("code", "86 7")]
    [InlineData("address", "")]
    [InlineData("city", "Пловдив\nСофия")]
    public async Task Loshi_danni_za_ofisa_se_otkazvat(string pole, string stoynost)
    {
        var otgovor = await OtkazAsync(ShippingCodes.DoOfis, PaymentCodes.BankovPrevod, tyalo =>
        {
            var ofis = SpidiOfis();

            ofis[pole] = stoynost.StartsWith('#')
                ? new string('Я', int.Parse(stoynost[1..], System.Globalization.CultureInfo.InvariantCulture))
                : stoynost;
            tyalo["carrierOffice"] = ofis;
        });

        Assert.Equal("checkout.office_invalid", otgovor);
    }

    [Fact]
    public async Task Metod_do_adres_prenebregva_ofisa_ot_kartata()
    {
        var klient = await KolichkaAsync();
        var tyalo = await TyaloAsync(klient, ShippingCodes.DoAdres, PaymentCodes.NalozhenPlatezh);

        tyalo["carrierOffice"] = SpidiOfis();

        var porachka = await NapraviAsync(klient, tyalo);

        Assert.Equal(JsonValueKind.Null, porachka.GetProperty("officeLabel").ValueKind);
        Assert.Equal(JsonValueKind.Null, porachka.GetProperty("carrier").ValueKind);
        Assert.Equal("ул. Раковски 12", porachka.GetProperty("street").GetString());
        Assert.Null((await OfisNaPorachkataAsync(porachka)).Kod);
    }

    [Fact]
    public async Task Kupon_plyus_ofis_ot_kartata()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var kupon = $"KK39{Guid.NewGuid():N}"[..14].ToUpperInvariant();

        using (var sazdaden = await admin.PostAsJsonAsync("/api/coupons", new
        {
            code = kupon,
            name = (string?)null,
            kind = CouponKind.Suma,
            value = 1.00m,
            minimumSubtotal = 0m,
            validFrom = (DateTimeOffset?)null,
            validTo = (DateTimeOffset?)null,
            maxRedemptions = 0,
            maxPerCustomer = 0,
            scope = CouponScope.Vsichko,
            scopeId = (Guid?)null,
            isActive = true,
        }))
        {
            Assert.Equal(HttpStatusCode.Created, sazdaden.StatusCode);
        }

        var klient = await KolichkaAsync();
        var tyalo = await TyaloAsync(klient, ShippingCodes.DoOfis, PaymentCodes.NalozhenPlatezh, kupon);

        tyalo["carrierOffice"] = SpidiOfis();

        var porachka = await NapraviAsync(klient, tyalo);

        Assert.Equal(1.00m, porachka.GetProperty("discount").GetDecimal());
        Assert.Equal(Spidi, porachka.GetProperty("carrier").GetString());
    }

    /// <summary>
    /// HTML в името излиза като текст в писмото, фактурата и товарителницата, а
    /// най-дългият текст (160 + 20 + 300 знака) се побира навсякъде.
    /// </summary>
    [Fact]
    public async Task Html_v_imeto_e_tekst_v_pismoto_fakturata_i_tovaritelnicata()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klient = await KolichkaAsync();
        var tyalo = await TyaloAsync(klient, ShippingCodes.DoOfis, PaymentCodes.NalozhenPlatezh);
        var ime = "<b>Офис</b> & " + new string('Я', 146);
        var adres = "<img src=x onerror=alert(1)>" + new string('Ж', 272);

        tyalo["carrierOffice"] = Ofis(Spidi, new string('9', 20), ime, avtomat: false, "Пловдив", adres);

        var porachka = await NapraviAsync(klient, tyalo);
        var nomer = porachka.GetProperty("number").GetString()!;
        var tekst = porachka.GetProperty("officeLabel").GetString()!;

        Assert.Equal(160, ime.Length);
        Assert.Equal(300, adres.Length);
        Assert.Equal($"Спиди {ime} ({new string('9', 20)}) — {adres}", tekst);

        // Писмото: екранирано в HTML, както е в текстовата версия.
        var pismo = await _fabrika.VBazataAsync(baza => baza.EmailOutbox.AsNoTracking()
            .Where(red => red.To == tyalo["email"]!.GetValue<string>())
            .OrderByDescending(red => red.CreatedAt)
            .FirstAsync());

        Assert.DoesNotContain("<b>Офис</b>", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<img src=x", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Офис&lt;/b&gt; &amp;", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(tekst, pismo.TextBody, StringComparison.Ordinal);

        // Фактурата — след приемане.
        var id = porachka.GetProperty("id").GetGuid();

        using (var priemane = await admin.PostAsJsonAsync($"/api/orders/admin/{id}/status", new ChangeOrderStatusRequest(OrderStatus.Prieta, null)))
        {
            Assert.True(priemane.IsSuccessStatusCode);
        }

        var token = await _fabrika.VBazataAsync(baza => baza.Orders.Where(red => red.Id == id).Select(red => red.AccessToken).SingleAsync());
        var faktura = await (await _fabrika.KlientAsync()).GetStringAsync($"/api/orders/{nomer}/faktura?token={token}");

        Assert.DoesNotContain("<b>Офис</b>", faktura, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Офис&lt;/b&gt;", faktura, StringComparison.Ordinal);

        // Товарителницата: PDF, в който текстът е текст — документът се сглобява.
        using var tovaritelnica = await admin.GetAsync($"/api/orders/admin/{id}/waybill");

        Assert.Equal(HttpStatusCode.OK, tovaritelnica.StatusCode);
        Assert.Equal("application/pdf", tovaritelnica.Content.Headers.ContentType?.MediaType);

        // Детайлът в панела носи целия текст, с номера на офиса в него.
        var detayl = (await admin.GetFromJsonAsync<JsonObject>($"/api/orders/admin/{id}"))!;

        Assert.Equal(tekst, (string)detayl["dostavka"]!["officeLabel"]!);
    }

    // --- Помощници ------------------------------------------------------------------

    private static JsonObject Ofis(string prevozvach, string kod, string ime, bool avtomat, string grad, string adres) =>
        new()
        {
            ["carrier"] = prevozvach,
            ["code"] = kod,
            ["name"] = ime,
            ["isAutomat"] = avtomat,
            ["city"] = grad,
            ["address"] = adres,
        };

    private async Task<HttpClient> KolichkaAsync()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);

        var variant = await _fabrika.VBazataAsync(async baza =>
        {
            var red = await baza.ProductVariants.FirstAsync(variant => variant.Sku == scena.SkuCherenEF);

            red.Stock = 20;
            await baza.SaveChangesAsync();

            return red.Id;
        });

        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/cart/items", new { productVariantId = variant, quantity = 1 });

        otgovor.EnsureSuccessStatusCode();

        return klient;
    }

    /// <summary>Тялото със сумата, която екранът вижда — цената на метода от сървъра.</summary>
    private static async Task<JsonObject> TyaloAsync(HttpClient klient, string metod, string plashtane, string? kupon = null)
    {
        var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;
        var mezhdinna = (decimal)opcii["subtotal"]!;
        var cena = (decimal)opcii["shipping"]!.AsArray().Single(red => (string)red!["code"]! == metod)!["price"]!;

        if (kupon is not null)
        {
            using var pregled = await klient.PostAsJsonAsync("/api/orders/coupon", new { code = kupon, shippingCode = metod });
            var otgovor = (await pregled.Content.ReadFromJsonAsync<JsonObject>())!;

            mezhdinna = (decimal)otgovor["total"]! - cena;
        }

        return new JsonObject
        {
            ["idempotencyKey"] = Guid.NewGuid().ToString("N"),
            ["email"] = $"karta-{Guid.NewGuid():N}@pero.test",
            ["phone"] = "0888 123 456",
            ["customerName"] = "Карта Картова",
            ["shippingCode"] = metod,
            ["courierOfficeId"] = null,
            ["city"] = "София",
            ["street"] = "ул. Раковски 12",
            ["postalCode"] = "1000",
            ["note"] = null,
            ["paymentCode"] = plashtane,
            ["couponCode"] = kupon,
            ["wantsInvoice"] = false,
            ["companyName"] = null,
            ["vatNumber"] = null,
            ["companyDetails"] = null,
            ["acceptedTerms"] = true,
            ["expectedTotal"] = mezhdinna + cena,
        };
    }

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

        using var porachka = await (await _fabrika.KlientAsync()).GetAsync($"/api/orders/{nomer}?token={token}");

        porachka.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await porachka.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    /// <summary>Отказът на поръчката — кодът му.</summary>
    private async Task<string?> OtkazAsync(string metod, string plashtane, Action<JsonObject> promeni)
    {
        var klient = await KolichkaAsync();
        var tyalo = await TyaloAsync(klient, metod, plashtane);

        promeni(tyalo);

        using var otgovor = await klient.PostAsJsonAsync("/api/orders", tyalo);

        Assert.False(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        return (await otgovor.ProblemAsync())?.Code;
    }

    private Task<(Guid? OfisId, string? Kod)> OfisNaPorachkataAsync(JsonElement porachka)
    {
        var nomer = porachka.GetProperty("number").GetString();

        return _fabrika.VBazataAsync(async baza =>
        {
            var red = await baza.Orders.AsNoTracking().SingleAsync(pole => pole.Number == nomer);

            return (red.CourierOfficeId, red.OfficeCode);
        });
    }

    private Task<Guid> GisheAsync() =>
        _fabrika.VBazataAsync(async baza =>
        {
            var ofis = new CourierOffice
            {
                Id = Guid.CreateVersion7(),
                Carrier = Ekont,
                ExternalId = $"kk-{Guid.NewGuid():N}"[..16],
                Name = "Еконт „Карта“",
                City = $"Карта{Guid.NewGuid():N}"[..12],
                Address = "ул. Пробна 1",
                OpeningHours = "09:00–18:00",
                IsActive = true,
            };

            baza.CourierOffices.Add(ofis);
            await baza.SaveChangesAsync();

            return ofis.Id;
        });

    /// <summary>Свой метод с офис и превозвач — включен само за теста.</summary>
    private Task<Guid> SvoyMetodAsync(string kod, string prevozvach) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var metod = new ShippingMethod
            {
                Id = Guid.CreateVersion7(),
                Code = kod,
                Name = "Свой до офис",
                Price = 3.40m,
                LeadTimeDaysMin = 1,
                LeadTimeDaysMax = 1,
                RequiresOffice = true,
                Carrier = prevozvach,
                IsActive = true,
                SortOrder = 97,
            };

            baza.ShippingMethods.Add(metod);
            await baza.SaveChangesAsync();

            return metod.Id;
        });
}
