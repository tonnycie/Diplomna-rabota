using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Orders;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Taxes;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Данъци“ (задача „… данъци и „Печалба““, Етап 6): `api/tax`, действащата ставка
/// на новите поръчки и текстовете при ставка 0. Всеки тест връща настройката и
/// данъчните години във `finally` — базата е обща.
/// </summary>
[Collection(ApiCollection.Ime)]
public class DanatsiTests
{
    private readonly PeroApiFactory _fabrika;

    public DanatsiTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Nastroykite_s_godinite_i_primera()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var nastroyki = (await admin.GetFromJsonAsync<JsonObject>("/api/tax/settings"))!;

        Assert.Equal(["vat", "years", "example"], nastroyki.Select(pole => pole.Key));
        Assert.Equal(["registered", "rate"], nastroyki["vat"]!.AsObject().Select(pole => pole.Key));

        var primer = nastroyki["example"]!.AsObject();
        var godina = (int)primer["year"]!;
        var zaGodinata = nastroyki["years"]!.AsArray().Single(red => (int)red!["year"]! == godina)!.AsObject();

        Assert.Equal(
            ["year", "legalForm", "profitRate", "dividendRate", "isDefault"],
            zaGodinata.Select(pole => pole.Key));

        // Подразбирането (решение 10): фирма, 10% и 5% — от 1 000 € остават 855.
        if ((bool)zaGodinata["isDefault"]!)
        {
            Assert.Equal(1000.00m, (decimal)primer["profit"]!);
            Assert.Equal(100.00m, (decimal)primer["profitTax"]!);
            Assert.Equal(45.00m, (decimal)primer["dividendTax"]!);
            Assert.Equal(855.00m, (decimal)primer["left"]!);
        }
    }

    [Fact]
    public async Task Samo_administratorat()
    {
        foreach (var imeyl in new[] { PeroApiFactory.UpravitelImeyl, PeroApiFactory.RedaktorImeyl })
        {
            var klient = await _fabrika.KatoAsync(imeyl);

            using var chete = await klient.GetAsync("/api/tax/settings");
            using var pishe = await klient.PutAsJsonAsync("/api/tax/vat", new { registered = true, rate = 0.20m });

            Assert.Equal(HttpStatusCode.Forbidden, chete.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, pishe.StatusCode);
        }
    }

    [Theory]
    [InlineData(true, "0", "tax.vat_rate_required")]
    [InlineData(true, "1", "tax.invalid_rate")]
    [InlineData(true, "-0.01", "tax.invalid_rate")]
    [InlineData(false, "0.12345", "tax.invalid_rate")]
    public async Task Stavkata_na_dds_se_proveryava(bool registrirana, string stavka, string kod)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.PutAsJsonAsync("/api/tax/vat", new
        {
            registered = registrirana,
            rate = decimal.Parse(stavka, System.Globalization.CultureInfo.InvariantCulture),
        });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal(kod, (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Без регистрация новата поръчка е с ДДС 0, а цената — същата; старата пази
    /// своята ставка. Писмото и фактурата казват, че ДДС не е начислен.
    /// </summary>
    [Fact]
    public async Task Bez_registraciya_novata_porachka_e_s_dds_nula()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var predi = await NastroykataAsync();

        try
        {
            var stara = await PorachayAsync();

            Assert.Equal(0.20m, stara.GetProperty("vatRate").GetDecimal());

            using (var izklyuchi = await admin.PutAsJsonAsync("/api/tax/vat", new { registered = false, rate = (decimal?)null }))
            {
                Assert.Equal(HttpStatusCode.OK, izklyuchi.StatusCode);

                var vat = (await izklyuchi.Content.ReadFromJsonAsync<JsonObject>())!["vat"]!;

                Assert.False((bool)vat["registered"]!);

                // Записаната ставка не се пипа: `rate: null`.
                Assert.Equal(0.20m, (decimal)vat["rate"]!);
            }

            // Дневникът: предишната и новата стойност.
            var red = await _fabrika.VBazataAsync(baza => baza.AuditLogs.AsNoTracking()
                .Where(log => log.Action == "tax.vat_changed")
                .OrderByDescending(log => log.OccurredAt)
                .FirstAsync());

            Assert.Contains("\"predi\"", red.Changes, StringComparison.Ordinal);
            Assert.Contains("\"sled\"", red.Changes, StringComparison.Ordinal);

            var klient = await KolichkaAsync();
            var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;

            Assert.Equal(0m, (decimal)opcii["vat"]!["rate"]!);
            Assert.All(opcii["shipping"]!.AsArray(), metod => Assert.Equal(0m, (decimal)metod!["vatAmount"]!));

            using (var kupon = await klient.PostAsJsonAsync("/api/orders/coupon", new { code = "NYAMA-DN39", shippingCode = ShippingCodes.DoAdres }))
            {
                Assert.Equal(0m, (decimal)(await kupon.Content.ReadFromJsonAsync<JsonObject>())!["vatAmount"]!);
            }

            var nova = await PorachayAsync(klient);

            Assert.Equal(0m, nova.GetProperty("vatRate").GetDecimal());
            Assert.Equal(0m, nova.GetProperty("taxAmount").GetDecimal());
            Assert.Equal(nova.GetProperty("total").GetDecimal(), nova.GetProperty("netAmount").GetDecimal());

            // Старата поръчка — същата ставка.
            Assert.Equal(0.20m, await _fabrika.VBazataAsync(baza => baza.Orders
                .Where(porachka => porachka.Number == stara.GetProperty("number").GetString())
                .Select(porachka => porachka.VatRate)
                .SingleAsync()));

            var pismo = await _fabrika.VBazataAsync(baza => baza.EmailOutbox.AsNoTracking()
                .Where(poshta => poshta.To == nova.GetProperty("email").GetString())
                .OrderByDescending(poshta => poshta.CreatedAt)
                .FirstAsync());

            Assert.Contains("ДДС не е начислен.", pismo.HtmlBody, StringComparison.Ordinal);
            Assert.Contains("ДДС не е начислен.", pismo.TextBody, StringComparison.Ordinal);
            Assert.DoesNotContain("с включено ДДС", pismo.HtmlBody, StringComparison.Ordinal);
            Assert.DoesNotContain("с включено ДДС", pismo.TextBody, StringComparison.Ordinal);

            var id = nova.GetProperty("id").GetGuid();

            using (var priemane = await admin.PostAsJsonAsync($"/api/orders/admin/{id}/status", new ChangeOrderStatusRequest(OrderStatus.Prieta, null)))
            {
                Assert.True(priemane.IsSuccessStatusCode);
            }

            var token = await _fabrika.VBazataAsync(baza => baza.Orders.Where(porachka => porachka.Id == id).Select(porachka => porachka.AccessToken).SingleAsync());
            var faktura = await (await _fabrika.KlientAsync())
                .GetStringAsync($"/api/orders/{nova.GetProperty("number").GetString()}/faktura?token={token}");

            Assert.Contains("ДДС не е начислен (чл. 113, ал. 9 от ЗДДС)", faktura, StringComparison.Ordinal);
            Assert.DoesNotContain("Данъчна основа", faktura, StringComparison.Ordinal);
        }
        finally
        {
            await VarniNastroykataAsync(predi);
        }
    }

    [Fact]
    public async Task Godinata_se_zapisva_chete_i_trie()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        const int Godina = 2093;

        try
        {
            using (var zapis = await admin.PutAsJsonAsync($"/api/tax/years/{Godina}", new
            {
                legalForm = LegalForms.Et,
                profitRate = 0.15m,
                dividendRate = 0m,
            }))
            {
                Assert.Equal(HttpStatusCode.OK, zapis.StatusCode);

                var godina = (await zapis.Content.ReadFromJsonAsync<JsonObject>())!["years"]!.AsArray()
                    .Single(red => (int)red!["year"]! == Godina)!;

                Assert.Equal(LegalForms.Et, (string)godina["legalForm"]!);
                Assert.Equal(0.15m, (decimal)godina["profitRate"]!);
                Assert.False((bool)godina["isDefault"]!);
            }

            using (var smyana = await admin.PutAsJsonAsync($"/api/tax/years/{Godina}", new
            {
                legalForm = LegalForms.Firma,
                profitRate = 0.10m,
                dividendRate = 0.05m,
            }))
            {
                Assert.Equal(HttpStatusCode.OK, smyana.StatusCode);
            }

            using (var iztrivane = await admin.DeleteAsync($"/api/tax/years/{Godina}"))
            {
                Assert.Equal(HttpStatusCode.OK, iztrivane.StatusCode);
            }

            Assert.False(await _fabrika.VBazataAsync(baza => baza.TaxYears.AnyAsync(red => red.Year == Godina)));

            var deystviya = await _fabrika.VBazataAsync(baza => baza.AuditLogs.AsNoTracking()
                .Where(red => red.EntityId == Godina.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    && red.Action.StartsWith("tax."))
                .OrderBy(red => red.OccurredAt)
                .Select(red => red.Action)
                .ToListAsync());

            Assert.Equal(["tax.year_changed", "tax.year_changed", "tax.year_deleted"], deystviya.TakeLast(3));
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.TaxYears.Where(red => red.Year == Godina).ExecuteDeleteAsync());
        }
    }

    [Theory]
    [InlineData(1999, "Company", "0.10", "tax.invalid_year")]
    [InlineData(2101, "Company", "0.10", "tax.invalid_year")]
    [InlineData(2094, "ООД", "0.10", "tax.unknown_legal_form")]
    [InlineData(2094, "Company", "1", "tax.invalid_rate")]
    [InlineData(2094, "Company", "0.00001", "tax.invalid_rate")]
    public async Task Godinata_se_proveryava(int godina, string vid, string stavka, string kod)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        try
        {
            using var otgovor = await admin.PutAsJsonAsync($"/api/tax/years/{godina}", new
            {
                legalForm = vid,
                profitRate = decimal.Parse(stavka, System.Globalization.CultureInfo.InvariantCulture),
                dividendRate = 0.05m,
            });

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
            Assert.Equal(kod, (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.TaxYears.Where(red => red.Year == godina).ExecuteDeleteAsync());
        }
    }

    /// <summary>
    /// Липсваща ставка е грешка, не нула (както Р239): иначе забравено поле би
    /// записало 0% данък. При ЕТ дивидентът не се пита — пази се 0.
    /// </summary>
    [Fact]
    public async Task Lipsvashtata_stavka_ne_e_nula()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        const int Godina = 2095;

        try
        {
            using (var bezPechalba = await admin.PutAsJsonAsync($"/api/tax/years/{Godina}", new { legalForm = LegalForms.Firma, dividendRate = 0.05m }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, bezPechalba.StatusCode);
                Assert.Equal("tax.invalid_rate", (await bezPechalba.ProblemAsync())?.Code);
            }

            using (var bezDivident = await admin.PutAsJsonAsync($"/api/tax/years/{Godina}", new { legalForm = LegalForms.Firma, profitRate = 0.10m }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, bezDivident.StatusCode);
                Assert.Equal("tax.invalid_rate", (await bezDivident.ProblemAsync())?.Code);
            }

            Assert.False(await _fabrika.VBazataAsync(baza => baza.TaxYears.AnyAsync(red => red.Year == Godina)));

            using (var et = await admin.PutAsJsonAsync($"/api/tax/years/{Godina}", new { legalForm = LegalForms.Et, profitRate = 0.15m }))
            {
                Assert.Equal(HttpStatusCode.OK, et.StatusCode);
            }

            Assert.Equal(0m, await _fabrika.VBazataAsync(baza => baza.TaxYears.Where(red => red.Year == Godina).Select(red => red.DividendRate).SingleAsync()));
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.TaxYears.Where(red => red.Year == Godina).ExecuteDeleteAsync());
        }
    }

    // --- Помощници ------------------------------------------------------------------

    private Task<string?> NastroykataAsync() =>
        _fabrika.VBazataAsync(baza => baza.SiteSettings
            .Where(red => red.Key == ShopSettingKeys.DdsRegistracia)
            .Select(red => red.Value)
            .FirstOrDefaultAsync());

    private Task VarniNastroykataAsync(string? predi) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var red = await baza.SiteSettings.FirstOrDefaultAsync(pole => pole.Key == ShopSettingKeys.DdsRegistracia);

            if (predi is null && red is not null)
            {
                baza.SiteSettings.Remove(red);
            }
            else if (red is not null)
            {
                red.Value = predi;
            }

            return await baza.SaveChangesAsync();
        });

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

    private async Task<JsonElement> PorachayAsync(HttpClient? klient = null)
    {
        klient ??= await KolichkaAsync();

        var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;
        var obshto = (decimal)opcii["shipping"]!.AsArray().Single(red => (string)red!["code"]! == ShippingCodes.DoAdres)!["total"]!;
        var imeyl = $"danak-{Guid.NewGuid():N}@pero.test";

        using var otgovor = await klient.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = Guid.NewGuid().ToString("N"),
            email = imeyl,
            phone = "0888 123 456",
            customerName = "Данък Данъчев",
            shippingCode = ShippingCodes.DoAdres,
            courierOfficeId = (Guid?)null,
            city = "София",
            street = "ул. Раковски 12",
            postalCode = "1000",
            note = (string?)null,
            paymentCode = PaymentCodes.BankovPrevod,
            couponCode = (string?)null,
            wantsInvoice = false,
            companyName = (string?)null,
            vatNumber = (string?)null,
            companyDetails = (string?)null,
            acceptedTerms = true,
            expectedTotal = obshto,
        });

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        using var sazdadena = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());
        var nomer = sazdadena.RootElement.GetProperty("number").GetString();
        var token = sazdadena.RootElement.GetProperty("token").GetString();

        using var porachka = await (await _fabrika.KlientAsync()).GetAsync($"/api/orders/{nomer}?token={token}");

        return JsonDocument.Parse(await porachka.Content.ReadAsStringAsync()).RootElement.Clone();
    }
}
