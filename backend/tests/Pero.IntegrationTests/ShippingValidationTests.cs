using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Какво приемат методите на доставка, начините на плащане и търговските
/// настройки (задача „Доставка“, таблицата „Какво приема всяко поле“).
///
/// Телата са `JsonObject`, не типовете от Application: тестът трябва да може
/// да прати и ЛИПСВАЩО поле, а запис с позиционни параметри винаги го праща.
/// Липсата е точно случаят, в който цената ставаше нула (Н4).
///
/// Всеки тест, който пипа вграден метод или настройка `Shop.*`, го връща в
/// `finally`: базата е обща, а метод със срок три милиона дни, забравен в нея,
/// чупи `/api/checkout/options` за всички следващи тестове.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ShippingValidationTests
{
    private readonly PeroApiFactory _fabrika;

    public ShippingValidationTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Метод на доставка: какво се отказва ------------------------------------

    /// <summary>
    /// Лошото число е 400 с грешка до полето, не тихо поправено (решение 2).
    /// Стойност `null` в данните значи „полето липсва в тялото“; `#N` е низ от
    /// N латински знака — за таваните на текстовете (Н6), които сега дават 500.
    /// </summary>
    [Theory]
    [InlineData("price", "-1", "Price")]
    [InlineData("price", null, "Price")]
    [InlineData("price", "1000", "Price")]
    [InlineData("price", "1.999", "Price")]
    [InlineData("freeOver", "-5", "FreeOver")]
    [InlineData("freeOver", "10000.01", "FreeOver")]
    [InlineData("freeOver", "1.555", "FreeOver")]
    [InlineData("leadTimeDaysMin", "-1", "LeadTimeDaysMin")]
    [InlineData("leadTimeDaysMin", "91", "LeadTimeDaysMin")]
    [InlineData("leadTimeDaysMin", null, "LeadTimeDaysMin")]
    [InlineData("leadTimeDaysMax", "3000000", "LeadTimeDaysMax")]
    [InlineData("leadTimeDaysMax", null, "LeadTimeDaysMax")]
    [InlineData("sortOrder", "10000", "SortOrder")]
    [InlineData("sortOrder", "-1", "SortOrder")]
    [InlineData("code", "\"кирилица\"", "Code")]
    [InlineData("code", "\"-abc\"", "Code")]
    [InlineData("code", "\"a b\"", "Code")]
    [InlineData("code", "#41", "Code")]
    [InlineData("name", "\"\"", "Name")]
    [InlineData("name", "#121", "Name")]
    [InlineData("description", "#301", "Description")]
    [InlineData("carrier", "#61", "Carrier")]
    public async Task Metod_s_losha_stoynost_se_otkazva_do_poleto(string pole, string? stoynost, string kluch)
    {
        var klient = await AdminAsync();
        var tyalo = Metod(NovKod());

        Smeni(tyalo, pole, stoynost);

        using var otgovor = await klient.PostAsJsonAsync("/api/shipping/methods", tyalo);

        await IztriyAkoESazdadenAsync(klient, otgovor, "/api/shipping/methods");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.NotNull(problem?.Errors);
        Assert.True(
            problem!.Errors!.ContainsKey(kluch),
            $"Грешката трябва да е до „{kluch}“, а е до: {string.Join(", ", problem.Errors.Keys)}");
    }

    /// <summary>
    /// Таванът и нулата се ПРИЕМАТ. Иначе валидаторът би бил по-строг от
    /// таблицата и екранът би отказвал стойности, които сървърът иска.
    /// </summary>
    [Theory]
    [InlineData("price", "0")]
    [InlineData("price", "999.99")]
    [InlineData("freeOver", "0")]
    [InlineData("freeOver", "10000")]
    [InlineData("leadTimeDaysMin", "0")]
    [InlineData("leadTimeDaysMax", "90")]
    [InlineData("sortOrder", "9999")]
    [InlineData("carrier", "#60")]
    [InlineData("name", "#120")]
    [InlineData("description", "#300")]
    public async Task Metod_s_granichna_stoynost_se_zapisva(string pole, string stoynost)
    {
        var klient = await AdminAsync();
        var tyalo = Metod(NovKod());

        Smeni(tyalo, pole, stoynost);

        using var otgovor = await klient.PostAsJsonAsync("/api/shipping/methods", tyalo);

        await IztriyAkoESazdadenAsync(klient, otgovor, "/api/shipping/methods");

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);
    }

    /// <summary>
    /// Критерий 3: стойност, приета от панела, не води до 500 в опциите.
    /// Срокът 90 дни плюс гравирането е най-далечната дата, която сървърът
    /// може да изпише.
    /// </summary>
    [Fact]
    public async Task Srok_90_dni_s_gravirane_ne_chupi_opciite()
    {
        var klient = await AdminAsync();
        var tyalo = Metod(NovKod());

        tyalo["leadTimeDaysMin"] = 90;
        tyalo["leadTimeDaysMax"] = 90;
        tyalo["isActive"] = true;

        using var sazdaden = await klient.PostAsJsonAsync("/api/shipping/methods", tyalo);

        Assert.Equal(HttpStatusCode.Created, sazdaden.StatusCode);

        var id = await IdAsync(sazdaden);

        try
        {
            var gost = await _fabrika.KlientSBiskvitkiAsync();
            var scena = await ProduktScenata.Vzemi(_fabrika);

            using var dobaveno = await gost.PostAsJsonAsync(
                "/api/cart/items",
                new { productVariantId = await VariantAsync(scena.SkuCherenEF), quantity = 1, engravingText = "Перо" });

            dobaveno.EnsureSuccessStatusCode();

            using var opcii = await gost.GetAsync("/api/checkout/options");

            Assert.Equal(HttpStatusCode.OK, opcii.StatusCode);
        }
        finally
        {
            using var _ = await klient.DeleteAsync($"/api/shipping/methods/{id}");
        }
    }

    /// <summary>
    /// Н5: три милиона дни не се записват. Ако се запишат, доказателството
    /// влиза в съобщението: какво дава тогава `/api/checkout/options`.
    /// </summary>
    [Fact]
    public async Task Ogromen_srok_ne_se_zapisva()
    {
        var klient = await AdminAsync();
        var tyalo = Metod(NovKod());

        tyalo["leadTimeDaysMin"] = 3_000_000;
        tyalo["leadTimeDaysMax"] = 3_000_000;
        tyalo["isActive"] = true;

        using var otgovor = await klient.PostAsJsonAsync("/api/shipping/methods", tyalo);

        if (otgovor.StatusCode == HttpStatusCode.Created)
        {
            var id = await IdAsync(otgovor);

            try
            {
                var gost = await _fabrika.KlientAsync();
                using var opcii = await gost.GetAsync("/api/checkout/options");

                Assert.Fail(
                    "Срок от 3 000 000 дни се записа; /api/checkout/options дава "
                    + $"{(int)opcii.StatusCode}.");
            }
            finally
            {
                using var _ = await klient.DeleteAsync($"/api/shipping/methods/{id}");
            }
        }

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    // --- Заключените кодове и правилото за офиса (решения 3 и 9) -------------------

    [Theory]
    [InlineData("office")]
    [InlineData("address")]
    [InlineData("locker")]
    public async Task Vgraden_kod_ne_se_smenya(string kod)
    {
        var klient = await AdminAsync();
        var predi = await VgradenAsync(klient, "/api/shipping/methods", kod);

        var tyalo = predi.DeepClone().AsObject();
        tyalo.Remove("id");
        tyalo["code"] = $"{kod}-drug";

        try
        {
            using var otgovor = await klient.PutAsJsonAsync($"/api/shipping/methods/{predi["id"]}", tyalo);

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Equal("shipping.code_locked", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await VarniAsync(klient, "/api/shipping/methods", predi);
        }
    }

    [Theory]
    [InlineData("cod")]
    [InlineData("bank")]
    [InlineData("card")]
    public async Task Vgraden_kod_na_plashtane_ne_se_smenya(string kod)
    {
        var klient = await AdminAsync();
        var predi = await VgradenAsync(klient, "/api/payment/methods", kod);

        var tyalo = predi.DeepClone().AsObject();
        tyalo.Remove("id");
        tyalo["code"] = $"{kod}-drug";

        try
        {
            using var otgovor = await klient.PutAsJsonAsync($"/api/payment/methods/{predi["id"]}", tyalo);

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Equal("payment.code_locked", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await VarniAsync(klient, "/api/payment/methods", predi);
        }
    }

    /// <summary>Записът със СЪЩИЯ код минава: заключено е смяната, не редакцията.</summary>
    [Fact]
    public async Task Vgraden_metod_se_redaktira_sas_sashtiya_kod()
    {
        var klient = await AdminAsync();
        var predi = await VgradenAsync(klient, "/api/shipping/methods", "address");

        var tyalo = predi.DeepClone().AsObject();
        tyalo.Remove("id");
        tyalo["name"] = "До адрес, преименуван за теста";

        try
        {
            using var otgovor = await klient.PutAsJsonAsync($"/api/shipping/methods/{predi["id"]}", tyalo);

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }
        finally
        {
            await VarniAsync(klient, "/api/shipping/methods", predi);
        }
    }

    [Theory]
    [InlineData("office", false)]
    [InlineData("locker", false)]
    [InlineData("address", true)]
    public async Task Vgraden_kod_ima_zadadeno_iskane_za_ofis(string kod, bool iskaOfis)
    {
        var klient = await AdminAsync();
        var predi = await VgradenAsync(klient, "/api/shipping/methods", kod);

        var tyalo = predi.DeepClone().AsObject();
        tyalo.Remove("id");
        tyalo["requiresOffice"] = iskaOfis;

        try
        {
            using var otgovor = await klient.PutAsJsonAsync($"/api/shipping/methods/{predi["id"]}", tyalo);

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
            Assert.Equal("shipping.office_rule", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await VarniAsync(klient, "/api/shipping/methods", predi);
        }
    }

    /// <summary>Друг код решава сам дали иска офис.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sobstven_kod_izbira_dali_iska_ofis(bool iskaOfis)
    {
        var klient = await AdminAsync();
        var tyalo = Metod(NovKod());

        tyalo["requiresOffice"] = iskaOfis;

        using var otgovor = await klient.PostAsJsonAsync("/api/shipping/methods", tyalo);

        await IztriyAkoESazdadenAsync(klient, otgovor, "/api/shipping/methods");

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);
    }

    // --- Начин на плащане ----------------------------------------------------

    [Theory]
    [InlineData("surcharge", "2", "Surcharge")]
    [InlineData("surcharge", "-1", "Surcharge")]
    [InlineData("code", "\"кирилица\"", "Code")]
    [InlineData("code", "#41", "Code")]
    [InlineData("name", "#121", "Name")]
    [InlineData("description", "#301", "Description")]
    [InlineData("sortOrder", "10000", "SortOrder")]
    public async Task Plashtane_s_losha_stoynost_se_otkazva_do_poleto(string pole, string? stoynost, string kluch)
    {
        var klient = await AdminAsync();
        var tyalo = Plashtane(NovKod());

        Smeni(tyalo, pole, stoynost);

        using var otgovor = await klient.PostAsJsonAsync("/api/payment/methods", tyalo);

        await IztriyAkoESazdadenAsync(klient, otgovor, "/api/payment/methods");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.NotNull(problem?.Errors);
        Assert.True(
            problem!.Errors!.ContainsKey(kluch),
            $"Грешката трябва да е до „{kluch}“, а е до: {string.Join(", ", problem.Errors.Keys)}");
    }

    /// <summary>Липсващата надценка е нула, не грешка (решение 8).</summary>
    [Fact]
    public async Task Plashtane_bez_nadcenka_se_zapisva_s_nula()
    {
        var klient = await AdminAsync();
        var tyalo = Plashtane(NovKod());

        tyalo.Remove("surcharge");

        using var otgovor = await klient.PostAsJsonAsync("/api/payment/methods", tyalo);

        await IztriyAkoESazdadenAsync(klient, otgovor, "/api/payment/methods");

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);
    }

    // --- Търговските настройки (решение 13) ------------------------------------

    /// <summary>
    /// Н12: запис само с прага не пипа другото. Сега липсващите полета
    /// пристигат като нула и празно и минават проверките.
    /// </summary>
    [Fact]
    public async Task Zapis_samo_s_praga_pazi_ostanalite_nastroyki()
    {
        var klient = await AdminAsync();
        var predi = await NastroykiAsync(klient);

        try
        {
            var poznati = predi.DeepClone().AsObject();

            poznati["bankName"] = "Пробна банка";
            poznati["bankIban"] = "BG80BNBG96611020345678";
            poznati["bankBic"] = "BNBGBGSF";
            poznati["bankHolder"] = "Перо ООД";
            poznati["googleProductCategory"] = "Office Supplies";

            using var podgotovka = await klient.PutAsJsonAsync("/api/shop/settings", poznati);

            podgotovka.EnsureSuccessStatusCode();

            using var otgovor = await klient.PutAsJsonAsync(
                "/api/shop/settings",
                new JsonObject { ["freeShippingThreshold"] = 61.50m });

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

            var sled = await NastroykiAsync(klient);

            Assert.Equal(61.50m, sled["freeShippingThreshold"]!.GetValue<decimal>());
            Assert.Equal(predi["vatRate"]!.GetValue<decimal>(), sled["vatRate"]!.GetValue<decimal>());
            Assert.Equal(predi["cutOffHour"]!.GetValue<int>(), sled["cutOffHour"]!.GetValue<int>());
            Assert.Equal("Пробна банка", sled["bankName"]!.GetValue<string>());
            Assert.Equal("BG80BNBG96611020345678", sled["bankIban"]!.GetValue<string>());
            Assert.Equal("BNBGBGSF", sled["bankBic"]!.GetValue<string>());
            Assert.Equal("Перо ООД", sled["bankHolder"]!.GetValue<string>());
            Assert.Equal("Office Supplies", sled["googleProductCategory"]!.GetValue<string>());
        }
        finally
        {
            using var _ = await klient.PutAsJsonAsync("/api/shop/settings", predi);
        }
    }

    /// <summary>Празен низ в текстово поле го ИЗЧИСТВА — различно от липсата.</summary>
    [Fact]
    public async Task Prazen_niz_izchistva_tekstovo_pole()
    {
        var klient = await AdminAsync();
        var predi = await NastroykiAsync(klient);

        try
        {
            var poznati = predi.DeepClone().AsObject();

            poznati["googleProductCategory"] = "Office Supplies";

            using var podgotovka = await klient.PutAsJsonAsync("/api/shop/settings", poznati);

            podgotovka.EnsureSuccessStatusCode();

            using var otgovor = await klient.PutAsJsonAsync(
                "/api/shop/settings",
                new JsonObject { ["googleProductCategory"] = string.Empty });

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

            var sled = await NastroykiAsync(klient);

            Assert.Equal(string.Empty, sled["googleProductCategory"]!.GetValue<string>());
            Assert.Equal(predi["vatRate"]!.GetValue<decimal>(), sled["vatRate"]!.GetValue<decimal>());
        }
        finally
        {
            using var _ = await klient.PutAsJsonAsync("/api/shop/settings", predi);
        }
    }

    [Fact]
    public async Task Prag_s_tri_znaka_se_otkazva()
    {
        var klient = await AdminAsync();
        var predi = await NastroykiAsync(klient);

        var tyalo = predi.DeepClone().AsObject();
        tyalo["freeShippingThreshold"] = 50.005m;

        try
        {
            using var otgovor = await klient.PutAsJsonAsync("/api/shop/settings", tyalo);

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
            Assert.Equal("shop.threshold_precision", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            using var _ = await klient.PutAsJsonAsync("/api/shop/settings", predi);
        }
    }

    /// <summary>Ставка нула е позволена: кодът я приема (поправката в `docs/api.md`).</summary>
    [Fact]
    public async Task Stavka_nula_se_priema()
    {
        var klient = await AdminAsync();
        var predi = await NastroykiAsync(klient);

        var tyalo = predi.DeepClone().AsObject();
        tyalo["vatRate"] = 0m;

        try
        {
            using var otgovor = await klient.PutAsJsonAsync("/api/shop/settings", tyalo);

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }
        finally
        {
            using var _ = await klient.PutAsJsonAsync("/api/shop/settings", predi);
        }
    }

    // --- Помощници ------------------------------------------------------------

    private async Task<HttpClient> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    private Task<Guid> VariantAsync(string sku) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var variant = await baza.ProductVariants.FirstAsync(red => red.Sku == sku);

            variant.Stock = 20;
            await baza.SaveChangesAsync();

            return variant.Id;
        });

    private static string NovKod() => $"proba-{Guid.NewGuid():N}"[..18];

    /// <summary>
    /// Неактивен по подразбиране: тест, чийто метод сървърът погрешно приеме,
    /// не бива да го покаже на витрината за следващите тестове.
    /// </summary>
    private static JsonObject Metod(string kod) => new()
    {
        ["code"] = kod,
        ["name"] = "Пробен метод",
        ["description"] = "само за теста",
        ["carrier"] = null,
        ["price"] = 3.40m,
        ["freeOver"] = null,
        ["leadTimeDaysMin"] = 1,
        ["leadTimeDaysMax"] = 2,
        ["requiresOffice"] = false,
        ["isActive"] = false,
        ["sortOrder"] = 99,
    };

    private static JsonObject Plashtane(string kod) => new()
    {
        ["code"] = kod,
        ["name"] = "Пробен начин",
        ["description"] = "само за теста",
        ["surcharge"] = 0m,
        ["isActive"] = false,
        ["sortOrder"] = 99,
    };

    /// <summary>`null` маха полето; `#N` е низ от N знака; другото е JSON литерал.</summary>
    private static void Smeni(JsonObject tyalo, string pole, string? stoynost)
    {
        if (stoynost is null)
        {
            tyalo.Remove(pole);
        }
        else if (stoynost.StartsWith('#'))
        {
            tyalo[pole] = new string('x', int.Parse(stoynost[1..], CultureInfo.InvariantCulture));
        }
        else
        {
            tyalo[pole] = JsonNode.Parse(stoynost);
        }
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage otgovor)
    {
        using var dokument = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());

        return dokument.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Сървър, който погрешно прие записа, не бива да остави ред в базата.</summary>
    private static async Task IztriyAkoESazdadenAsync(
        HttpClient klient,
        HttpResponseMessage otgovor,
        string adres)
    {
        if (otgovor.StatusCode != HttpStatusCode.Created)
        {
            return;
        }

        using var _ = await klient.DeleteAsync($"{adres}/{await IdAsync(otgovor)}");
    }

    private static async Task<JsonObject> VgradenAsync(HttpClient klient, string adres, string kod)
    {
        using var otgovor = await klient.GetAsync(adres);

        otgovor.EnsureSuccessStatusCode();

        var spisak = JsonNode.Parse(await otgovor.Content.ReadAsStringAsync())!.AsArray();

        return spisak
            .Select(red => red!.AsObject())
            .Single(red => red["code"]!.GetValue<string>() == kod)
            .DeepClone()
            .AsObject();
    }

    /// <summary>
    /// Връща вградения ред, какъвто е бил. Пише направо в базата, не по HTTP:
    /// след поправката същият PUT би бил отказан (заключен код), а редът пак
    /// трябва да се върне, ако сегашният код го е сменил.
    /// </summary>
    private async Task VarniAsync(HttpClient klient, string adres, JsonObject predi)
    {
        var id = predi["id"]!.GetValue<Guid>();
        var tyalo = predi.DeepClone().AsObject();

        tyalo.Remove("id");

        using var otgovor = await klient.PutAsJsonAsync($"{adres}/{id}", tyalo);

        if (otgovor.IsSuccessStatusCode)
        {
            return;
        }

        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            if (adres.Contains("shipping", StringComparison.Ordinal))
            {
                var red = await baza.ShippingMethods.SingleAsync(metod => metod.Id == id);

                red.Code = predi["code"]!.GetValue<string>();
                red.Name = predi["name"]!.GetValue<string>();
                red.RequiresOffice = predi["requiresOffice"]!.GetValue<bool>();
            }
            else
            {
                var red = await baza.PaymentMethods.SingleAsync(metod => metod.Id == id);

                red.Code = predi["code"]!.GetValue<string>();
            }

            await baza.SaveChangesAsync();
        });
    }

    private static async Task<JsonObject> NastroykiAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/shop/settings");

        otgovor.EnsureSuccessStatusCode();

        return JsonNode.Parse(await otgovor.Content.ReadAsStringAsync())!.AsObject();
    }
}
