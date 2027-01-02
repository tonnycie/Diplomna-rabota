using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Carts;
using Pero.Application.Catalog;
using Pero.Application.Checkout;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Класовете за доставка (задача „Доставка с карта и класове …“, Етап 4): крайните
/// точки, продуктът, количката, чекаутът, поръчката и купонът.
///
/// Всеки тест си прави свои продукти и класове: надбавка на общ продукт би
/// оскъпила доставката в чужди тестове на общата база. Класовете се трият в
/// `finally`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class KlasoveZaDostavkaTests
{
    private const string Pat = "/api/shipping/classes";

    private readonly PeroApiFactory _fabrika;

    public KlasoveZaDostavkaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Крайните точки ---------------------------------------------------------------

    [Fact]
    public async Task Klasat_se_sazdava_chete_smenya_i_trie()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var ime = NovoIme("Чупливо");

        using var sazdaden = await admin.PostAsJsonAsync(Pat, Klas(ime, 1.50m, "Стъкло и керамика", 3));

        Assert.Equal(HttpStatusCode.Created, sazdaden.StatusCode);

        var red = (await sazdaden.Content.ReadFromJsonAsync<JsonObject>())!;
        var id = (Guid)red["id"]!;

        try
        {
            Assert.Equal(
                ["id", "name", "description", "surcharge", "sortOrder", "productCount"],
                red.Select(pole => pole.Key));
            Assert.Equal(ime, (string)red["name"]!);
            Assert.Equal(1.50m, (decimal)red["surcharge"]!);
            Assert.Equal(0, (int)red["productCount"]!);

            var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
            var spisak = (await redaktor.GetFromJsonAsync<JsonArray>(Pat))!;

            Assert.Contains(spisak, element => (Guid)element!["id"]! == id);

            using var smenen = await admin.PutAsJsonAsync($"{Pat}/{id}", Klas(ime, 0m, null, 1));

            Assert.Equal(HttpStatusCode.OK, smenen.StatusCode);
            Assert.Equal(0m, (decimal)(await smenen.Content.ReadFromJsonAsync<JsonObject>())!["surcharge"]!);

            using var iztrit = await admin.DeleteAsync($"{Pat}/{id}");

            Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);

            using var lipsva = await admin.PutAsJsonAsync($"{Pat}/{id}", Klas(ime, 1m, null, 0));

            Assert.Equal(HttpStatusCode.NotFound, lipsva.StatusCode);
            Assert.Equal("shipping_class.not_found", (await lipsva.ProblemAsync())?.Code);
        }
        finally
        {
            await IztriyKlasoveAsync(id);
        }
    }

    [Fact]
    public async Task Redaktorat_chete_no_ne_pishe()
    {
        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
        var gost = await _fabrika.KlientAsync();

        using (var chete = await redaktor.GetAsync(Pat))
        {
            Assert.Equal(HttpStatusCode.OK, chete.StatusCode);
        }

        using (var anonimen = await gost.GetAsync(Pat))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, anonimen.StatusCode);
        }

        using var sazdava = await redaktor.PostAsJsonAsync(Pat, Klas(NovoIme("Редакторски"), 1m, null, 0));
        using var smenya = await redaktor.PutAsJsonAsync($"{Pat}/{Guid.NewGuid()}", Klas("х", 1m, null, 0));
        using var trie = await redaktor.DeleteAsync($"{Pat}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Forbidden, sazdava.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, smenya.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, trie.StatusCode);
    }

    [Theory]
    [InlineData("name", "", "Name")]
    [InlineData("name", "#61", "Name")]
    [InlineData("description", "#201", "Description")]
    [InlineData("surcharge", null, "Surcharge")]
    [InlineData("surcharge", "-0.01", "Surcharge")]
    [InlineData("surcharge", "1000", "Surcharge")]
    [InlineData("surcharge", "1.999", "Surcharge")]
    [InlineData("sortOrder", "10000", "SortOrder")]
    public async Task Poletata_se_otkazvat_do_poleto(string pole, string? stoynost, string kluch)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var tyalo = Klas(NovoIme("Лош"), 1m, null, 0);

        tyalo[pole] = stoynost switch
        {
            null => null,
            "" => "",
            ['#', .. var broy] => new string('Я', int.Parse(broy, System.Globalization.CultureInfo.InvariantCulture)),
            _ when pole is "surcharge" or "sortOrder" => JsonValue.Create(decimal.Parse(stoynost, System.Globalization.CultureInfo.InvariantCulture)),
            _ => stoynost,
        };

        using var otgovor = await admin.PostAsJsonAsync(Pat, tyalo);

        await IztriyAkoESazdadenAsync(otgovor);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.True(
            problem?.Errors?.ContainsKey(kluch) == true,
            $"Грешката трябва да е до „{kluch}“, а е до: {string.Join(", ", problem?.Errors?.Keys.ToArray() ?? [])}");
    }

    [Fact]
    public async Task Nulata_e_pozvolena()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var id = await SazdayKlasAsync(admin, NovoIme("Стандартно"), 0m);

        await IztriyKlasoveAsync(id);
    }

    [Fact]
    public async Task Imeto_e_unikalno()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var ime = NovoIme("Двойно");
        var parvi = await SazdayKlasAsync(admin, ime, 1m);
        var vtori = await SazdayKlasAsync(admin, NovoIme("Друго"), 1m);

        try
        {
            using var sazdava = await admin.PostAsJsonAsync(Pat, Klas(ime, 2m, null, 0));
            using var preimenuva = await admin.PutAsJsonAsync($"{Pat}/{vtori}", Klas(ime, 2m, null, 0));

            Assert.Equal(HttpStatusCode.Conflict, sazdava.StatusCode);
            Assert.Equal("shipping_class.name_taken", (await sazdava.ProblemAsync())?.Code);
            Assert.Equal(HttpStatusCode.Conflict, preimenuva.StatusCode);
            Assert.Equal("shipping_class.name_taken", (await preimenuva.ProblemAsync())?.Code);
        }
        finally
        {
            await IztriyKlasoveAsync(parvi, vtori);
        }
    }

    [Fact]
    public async Task Izpolzvan_klas_ne_se_trie()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Ползван"), 1.50m);

        try
        {
            await ProduktAsync(admin, "kl39-trie-1", 10m, klas);
            await ProduktAsync(admin, "kl39-trie-2", 10m, klas);

            var spisak = (await admin.GetFromJsonAsync<JsonArray>(Pat))!;

            Assert.Equal(2, (int)spisak.Single(red => (Guid)red!["id"]! == klas)!["productCount"]!);

            using var otgovor = await admin.DeleteAsync($"{Pat}/{klas}");
            var problem = await otgovor.ProblemAsync();

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Equal("shipping_class.in_use", problem?.Code);
            Assert.Equal("Класът е на 2 продукта. Първо им избери друг.", problem?.Title);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    /// <summary>
    /// Продукт взима класа между проверката и триенето: базата отказва
    /// (`Restrict`), а отговорът пак е `in_use`, не 500. Прихващачът закача
    /// продукта от друга връзка точно преди `DELETE`-а.
    /// </summary>
    [Fact]
    public async Task Produkt_vzel_klasa_predi_trieneto_e_pak_in_use()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Надбягване"), 1m);
        var produkt = await ProduktAsync(admin, "kl39-nadbyagvane", 10m, klasId: null);
        var variant = await _fabrika.VariantNaAsync(produkt);

        try
        {
            var prechka = new ZakachaPrediTriene(klas, variant);

            var rezultat = await _fabrika.SObhvatAsync(async dostavchik =>
            {
                var vrazka = Environment.GetEnvironmentVariable("ConnectionStrings__PeroDb")!;
                var nastroyki = new DbContextOptionsBuilder<PeroDbContext>()
                    .UseSqlServer(vrazka)
                    .AddInterceptors(prechka)
                    .Options;

                await using var baza = new PeroDbContext(
                    nastroyki,
                    dostavchik.GetRequiredService<IDateTime>(),
                    dostavchik.GetRequiredService<ICurrentUser>());

                return await new ShippingClassService(baza).DeleteAsync(klas);
            });

            Assert.True(prechka.Zakachil);
            Assert.False(rezultat.Succeeded);
            Assert.Equal("shipping_class.in_use", rezultat.Code);
            Assert.Equal("Класът е на 1 продукт. Първо му избери друг.", rezultat.Error);
            Assert.True(await _fabrika.VBazataAsync(baza => baza.ShippingClasses.AnyAsync(red => red.Id == klas)));
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    // --- Продуктът --------------------------------------------------------------------

    [Fact]
    public async Task Klasat_na_produkta_se_zapisva_i_se_izchistva()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Продуктов"), 1m);
        var produkt = await ProduktAsync(admin, "kl39-produkt", 10m, klasId: null);

        try
        {
            var bezKlas = (await admin.GetFromJsonAsync<JsonObject>($"/api/products/{produkt}"))!;

            // Без клас полето го няма: старият отговор остава буква по буква същият.
            Assert.False(bezKlas["shipping"]!.AsObject().ContainsKey("shippingClassId"));

            var sKlas = await ZapishiDostavkataAsync(admin, produkt, klas);

            Assert.Equal(klas, (Guid)sKlas["shipping"]!["shippingClassId"]!);

            var prochetena = (await admin.GetFromJsonAsync<JsonObject>($"/api/products/{produkt}"))!;

            Assert.Equal(klas, (Guid)prochetena["shipping"]!["shippingClassId"]!);

            // Редакторът също го чете — политиката на продукта е `Staff`.
            var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
            var zaRedaktora = (await redaktor.GetFromJsonAsync<JsonObject>($"/api/products/{produkt}"))!;

            Assert.Equal(klas, (Guid)zaRedaktora["shipping"]!["shippingClassId"]!);

            var izchisten = await ZapishiDostavkataAsync(admin, produkt, null);

            Assert.False(izchisten["shipping"]!.AsObject().ContainsKey("shippingClassId"));
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    [Fact]
    public async Task Nepoznat_klas_se_otkazva_do_poleto()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await ProduktAsync(admin, "kl39-nepoznat", 10m, klasId: null);

        using var otgovor = await ZapishiDostavkataSurovoAsync(admin, produkt, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("product.shipping_class_unknown", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Kopieto_vzima_klasa_no_ne_i_dostavnata_cena()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Копиран"), 2m);
        var osnova = await admin.OsnovaAsync("kl39k");
        var original = await admin.ProduktAsync(osnova, "Оригинал kl39", "kl39-original");

        try
        {
            await _fabrika.VBazataAsync(async baza =>
            {
                var variant = await baza.ProductVariants.SingleAsync(red => red.ProductId == original.Id);
                variant.ShippingClassId = klas;
                variant.CostPrice = 42.00m;

                return await baza.SaveChangesAsync();
            });

            var kopie = await admin.SazdayAsync<ProduktDetailTyalo>(
                "/api/products",
                ProduktPomoshtnitsi.TyaloNaProdukt(osnova, "Копие kl39", "kl39-kopie", kopieOt: original.Id));

            var (klasNaKopieto, cenaNaKopieto) = await _fabrika.VBazataAsync(async baza =>
            {
                var variant = await baza.ProductVariants.AsNoTracking().SingleAsync(red => red.ProductId == kopie.Id);

                return (variant.ShippingClassId, variant.CostPrice);
            });

            Assert.Equal(klas, klasNaKopieto);
            Assert.Null(cenaNaKopieto);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    // --- Количката, чекаутът, поръчката, купонът ----------------------------------------

    /// <summary>
    /// Надбавката е една и съща на трите места, които смятат доставка: изгледа на
    /// чекаута, поръчката и проверката на купон. Пропусната на едното, поръчката
    /// пада с `order.price_changed`.
    /// </summary>
    [Fact]
    public async Task Nadbavkata_e_ednakva_v_chekauta_kupona_i_porachkata()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var ime = NovoIme("Чупливо");
        var klas = await SazdayKlasAsync(admin, ime, 1.50m);

        try
        {
            var produkt = await ProduktAsync(admin, "kl39-edno", 23.80m, klas);
            var klient = await KolichkaAsync(produkt);

            var kolichka = (await klient.GetFromJsonAsync<JsonObject>("/api/cart"))!;

            Assert.Equal(1.50m, (decimal)kolichka["surcharge"]!);
            Assert.Equal(ime, (string)kolichka["surchargeName"]!);

            var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;
            var doAdres = Metod(opcii, ShippingCodes.DoAdres);

            // 2,50 + 1,50; общото 27,80 с ДДС 20% — 4,63 данък.
            Assert.Equal(4.00m, (decimal)doAdres["price"]!);
            Assert.Equal(4.00m, (decimal)doAdres["fullPrice"]!);
            Assert.Equal(27.80m, (decimal)doAdres["total"]!);
            Assert.Equal(1.50m, (decimal)doAdres["surcharge"]!);
            Assert.Equal(ime, (string)doAdres["surchargeName"]!);
            Assert.Equal(4.63m, (decimal)doAdres["vatAmount"]!);

            using var kupon = await klient.PostAsJsonAsync(
                "/api/orders/coupon", new { code = "NYAMA-TAKAV-KL39", shippingCode = ShippingCodes.DoAdres });
            var pregled = (await kupon.Content.ReadFromJsonAsync<JsonObject>())!;

            Assert.Equal(4.00m, (decimal)pregled["shippingCost"]!);
            Assert.Equal(27.80m, (decimal)pregled["total"]!);

            var porachka = await PorachayAsync(klient, ShippingCodes.DoAdres, 27.80m);

            Assert.Equal(4.00m, porachka.GetProperty("shippingCost").GetDecimal());
            Assert.Equal(27.80m, porachka.GetProperty("total").GetDecimal());

            var (nadbavka, imeNaKlasa) = await NadbavkaNaPorachkataAsync(porachka);

            Assert.Equal(1.50m, nadbavka);
            Assert.Equal(ime, imeNaKlasa);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    [Fact]
    public async Task Dva_klasa_v_edna_kolichka_plashtat_nay_visokiya()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var chuplivo = await SazdayKlasAsync(admin, NovoIme("Чупливо"), 1.50m);
        var obemno = NovoIme("Обемно");
        var obemnoId = await SazdayKlasAsync(admin, obemno, 3.00m);

        try
        {
            var parvi = await ProduktAsync(admin, "kl39-dva-1", 20.00m, chuplivo);
            var vtori = await ProduktAsync(admin, "kl39-dva-2", 20.00m, obemnoId);
            var klient = await KolichkaAsync(parvi, vtori);

            var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;
            var doOfis = Metod(opcii, ShippingCodes.DoOfis);

            // 40,00 + 1,99 + 3,00 = 44,99 (третият ред на 2.1).
            Assert.Equal(4.99m, (decimal)doOfis["price"]!);
            Assert.Equal(44.99m, (decimal)doOfis["total"]!);
            Assert.Equal(obemno, (string)doOfis["surchargeName"]!);
        }
        finally
        {
            await IztriyKlasoveAsync(chuplivo, obemnoId);
        }
    }

    [Fact]
    public async Task Nad_praga_nadbavka_nyama()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Над прага"), 1.50m);

        try
        {
            var produkt = await ProduktAsync(admin, "kl39-prag", 60.00m, klas);
            var klient = await KolichkaAsync(produkt);

            var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;
            var doAdres = Metod(opcii, ShippingCodes.DoAdres);

            // Безплатна докрай (Р320): цена 0, зачертано 2,50 + 1,50, надбавка 0.
            Assert.Equal(0m, (decimal)doAdres["price"]!);
            Assert.Equal(4.00m, (decimal)doAdres["fullPrice"]!);
            Assert.Equal(0m, (decimal)doAdres["surcharge"]!);
            Assert.True((bool)doAdres["free"]!);

            var porachka = await PorachayAsync(klient, ShippingCodes.DoAdres, 60.00m);

            Assert.Equal(0m, porachka.GetProperty("shippingCost").GetDecimal());
            Assert.Equal(0m, (await NadbavkaNaPorachkataAsync(porachka)).Nadbavka);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    /// <summary>Купон, който сваля поръчката под прага: доставката се плаща с надбавката (5-ият ред на 2.1).</summary>
    [Fact]
    public async Task Kupon_koyto_svalya_praga_vrashta_nadbavkata()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("С купон"), 1.50m);
        var kod = $"KL39{Guid.NewGuid():N}"[..14].ToUpperInvariant();
        var kuponId = await KuponAsync(admin, kod);

        try
        {
            var produkt = await ProduktAsync(admin, "kl39-kupon", 55.00m, klas);
            var klient = await KolichkaAsync(produkt);

            using var kupon = await klient.PostAsJsonAsync(
                "/api/orders/coupon", new { code = kod, shippingCode = ShippingCodes.DoOfis });
            var pregled = (await kupon.Content.ReadFromJsonAsync<JsonObject>())!;

            Assert.True((bool)pregled["applies"]!);
            Assert.True((bool)pregled["thresholdLost"]!);
            Assert.Equal(3.49m, (decimal)pregled["shippingCost"]!);
            Assert.Equal(48.49m, (decimal)pregled["total"]!);

            var porachka = await PorachayAsync(klient, ShippingCodes.DoOfis, 48.49m, kod, sOfis: true);

            Assert.Equal(3.49m, porachka.GetProperty("shippingCost").GetDecimal());
            Assert.Equal(1.50m, (await NadbavkaNaPorachkataAsync(porachka)).Nadbavka);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
            await _fabrika.VBazataAsync(baza => baza.Coupons.Where(red => red.Id == kuponId)
                .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.IsActive, false)));
        }
    }

    [Fact]
    public async Task Sumata_bez_nadbavkata_se_otkazva_s_price_changed()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Проверка"), 1.50m);

        try
        {
            var produkt = await ProduktAsync(admin, "kl39-promenena", 23.80m, klas);
            var klient = await KolichkaAsync(produkt);

            using var otgovor = await klient.PostAsJsonAsync("/api/orders", Tyalo(ShippingCodes.DoAdres, 26.30m));

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Equal("order.price_changed", (await otgovor.ProblemAsync())?.Code);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    /// <summary>Класът се чете в същата заявка на количката: броят SQL заявки не се сменя.</summary>
    [Fact]
    public async Task Kolichkata_ne_pravi_poveche_zayavki()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var klas = await SazdayKlasAsync(admin, NovoIme("Заявки"), 1.50m);

        try
        {
            var bezKlas = await ProduktAsync(admin, "kl39-zayavki-1", 10m, klasId: null);
            var sKlas = await ProduktAsync(admin, "kl39-zayavki-2", 10m, klas);

            var broyBez = await ZayavkiNaKolichkataAsync(bezKlas);
            var broyS = await ZayavkiNaKolichkataAsync(sKlas);

            // Колкото преди задачата (премерено на непроменения код): количката,
            // редовете, етикетите, снимките и прагът.
            Assert.Equal(ZayavkiPrediZadachata, broyBez);
            Assert.Equal(ZayavkiPrediZadachata, broyS);
        }
        finally
        {
            await IztriyKlasoveAsync(klas);
        }
    }

    /// <summary>Премерено с непроменения `IzgledAsync` (02.01.2027).</summary>
    private const int ZayavkiPrediZadachata = 5;

    // --- Помощници ------------------------------------------------------------------

    private static string NovoIme(string ime) => $"{ime} {Guid.NewGuid():N}"[..(ime.Length + 9)];

    private static JsonObject Klas(string ime, decimal? nadbavka, string? opisanie, int podredba) =>
        new()
        {
            ["name"] = ime,
            ["description"] = opisanie,
            ["surcharge"] = nadbavka,
            ["sortOrder"] = podredba,
        };

    private static async Task<Guid> SazdayKlasAsync(HttpClient admin, string ime, decimal nadbavka)
    {
        using var otgovor = await admin.PostAsJsonAsync(Pat, Klas(ime, nadbavka, null, 0));

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (Guid)(await otgovor.Content.ReadFromJsonAsync<JsonObject>())!["id"]!;
    }

    private async Task IztriyAkoESazdadenAsync(HttpResponseMessage otgovor)
    {
        if (otgovor.StatusCode == HttpStatusCode.Created)
        {
            await IztriyKlasoveAsync((Guid)(await otgovor.Content.ReadFromJsonAsync<JsonObject>())!["id"]!);
        }
    }

    /// <summary>Откача продуктите и трие класовете — направо в базата, след теста.</summary>
    private Task IztriyKlasoveAsync(params Guid[] klasove) =>
        _fabrika.VBazataAsync(async baza =>
        {
            await baza.ProductVariants
                .Where(red => red.ShippingClassId != null && klasove.Contains(red.ShippingClassId.Value))
                .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.ShippingClassId, (Guid?)null));

            return await baza.ShippingClasses.Where(red => klasove.Contains(red.Id)).ExecuteDeleteAsync();
        });

    /// <summary>Публикуван продукт с наличност, цена и клас.</summary>
    private async Task<Guid> ProduktAsync(HttpClient admin, string slug, decimal cena, Guid? klasId)
    {
        var osnova = await admin.OsnovaAsync(slug);
        var produkt = await admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, $"Продукт {slug}", slug, slug.ToUpperInvariant(), cena, 20, kratko: "Клас."));

        await _fabrika.PublikuvayAsync(admin, produkt.Id);

        if (klasId is not null)
        {
            await _fabrika.VBazataAsync(baza => baza.ProductVariants
                .Where(red => red.ProductId == produkt.Id)
                .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.ShippingClassId, klasId)));
        }

        return produkt.Id;
    }

    private static async Task<JsonObject> ZapishiDostavkataAsync(HttpClient admin, Guid produkt, Guid? klas)
    {
        using var otgovor = await ZapishiDostavkataSurovoAsync(admin, produkt, klas);

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        return (await otgovor.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    /// <summary>Тялото на панела: записаното, с непипани цена и инвентар, и доставка с класа.</summary>
    private static async Task<HttpResponseMessage> ZapishiDostavkataSurovoAsync(HttpClient admin, Guid produkt, Guid? klas)
    {
        var telo = (await admin.GetFromJsonAsync<JsonObject>($"/api/products/{produkt}"))!;

        telo["pricing"] = null;
        telo["inventory"] = null;
        telo["sortOrder"] = null;
        telo["shipping"] = new JsonObject
        {
            ["weightGrams"] = null,
            ["lengthCm"] = null,
            ["widthCm"] = null,
            ["heightCm"] = null,
            ["shippingClassId"] = klas,
        };

        return await admin.PutAsJsonAsync($"/api/products/{produkt}", telo);
    }

    private async Task<HttpClient> KolichkaAsync(params Guid[] produkti)
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        foreach (var produkt in produkti)
        {
            var variant = await _fabrika.VariantNaAsync(produkt);

            using var otgovor = await klient.PostAsJsonAsync("/api/cart/items", new { productVariantId = variant, quantity = 1 });

            otgovor.EnsureSuccessStatusCode();
        }

        return klient;
    }

    private static JsonObject Metod(JsonObject opcii, string kod) =>
        opcii["shipping"]!.AsArray().Single(red => (string)red!["code"]! == kod)!.AsObject();

    private static JsonObject Tyalo(string metod, decimal obshto, string? kupon = null) =>
        new()
        {
            ["idempotencyKey"] = Guid.NewGuid().ToString("N"),
            ["email"] = $"klas-{Guid.NewGuid():N}@pero.test",
            ["phone"] = "0888 123 456",
            ["customerName"] = "Клас Класов",
            ["shippingCode"] = metod,
            ["courierOfficeId"] = null,
            ["city"] = "София",
            ["street"] = "ул. Раковски 12",
            ["postalCode"] = "1000",
            ["note"] = null,
            ["paymentCode"] = PaymentCodes.BankovPrevod,
            ["couponCode"] = kupon,
            ["wantsInvoice"] = false,
            ["companyName"] = null,
            ["vatNumber"] = null,
            ["companyDetails"] = null,
            ["acceptedTerms"] = true,
            ["expectedTotal"] = obshto,
        };

    private async Task<JsonElement> PorachayAsync(
        HttpClient klient,
        string metod,
        decimal obshto,
        string? kupon = null,
        bool sOfis = false)
    {
        var tyalo = Tyalo(metod, obshto, kupon);

        if (sOfis)
        {
            tyalo["courierOfficeId"] = await GisheAsync();
        }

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

    /// <summary>Свое гише в свой град — за метода „До офис“.</summary>
    private Task<Guid> GisheAsync() =>
        _fabrika.VBazataAsync(async baza =>
        {
            var ofis = new CourierOffice
            {
                Id = Guid.CreateVersion7(),
                Carrier = "Еконт",
                ExternalId = $"kl-{Guid.NewGuid():N}"[..16],
                Name = "Еконт „Клас“",
                City = $"Клас{Guid.NewGuid():N}"[..12],
                Address = "ул. Пробна 1",
                OpeningHours = "09:00–18:00",
                IsActive = true,
            };

            baza.CourierOffices.Add(ofis);
            await baza.SaveChangesAsync();

            return ofis.Id;
        });

    private Task<(decimal Nadbavka, string? Ime)> NadbavkaNaPorachkataAsync(JsonElement porachka)
    {
        var nomer = porachka.GetProperty("number").GetString();

        return _fabrika.VBazataAsync(async baza =>
        {
            var red = await baza.Orders.AsNoTracking().SingleAsync(pole => pole.Number == nomer);

            return (red.ShippingSurcharge, red.ShippingClassName);
        });
    }

    private static async Task<Guid> KuponAsync(HttpClient admin, string kod)
    {
        using var otgovor = await admin.PostAsJsonAsync("/api/coupons", new
        {
            code = kod,
            name = (string?)null,
            kind = CouponKind.Suma,
            value = 10.00m,
            minimumSubtotal = 0m,
            validFrom = (DateTimeOffset?)null,
            validTo = (DateTimeOffset?)null,
            maxRedemptions = 0,
            maxPerCustomer = 0,
            scope = CouponScope.Vsichko,
            scopeId = (Guid?)null,
            isActive = true,
        });

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (Guid)(await otgovor.Content.ReadFromJsonAsync<JsonObject>())!["id"]!;
    }

    /// <summary>Броят SQL заявки на `GetAsync` на количката с един ред от продукта.</summary>
    private async Task<int> ZayavkiNaKolichkataAsync(Guid produkt)
    {
        var variant = await _fabrika.VariantNaAsync(produkt);
        var klyuch = Guid.NewGuid();

        await _fabrika.VBazataAsync(async baza =>
        {
            // Гостът се познава по ид-то на количката си (бисквитката носи него).
            var kolichka = new Pero.Domain.Carts.Cart { Id = klyuch, LastActivityAt = DateTimeOffset.UtcNow };

            baza.Carts.Add(kolichka);
            baza.CartItems.Add(new Pero.Domain.Carts.CartItem
            {
                Id = Guid.CreateVersion7(),
                CartId = kolichka.Id,
                ProductVariantId = variant,
                Quantity = 1,
                PriceAtAdd = 10m,
            });

            return await baza.SaveChangesAsync();
        });

        return await BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
        {
            // Каталожните карти са за предложенията; изгледът на количката не ги ползва.
            var usluga = new CartService(baza, chasovnik, null!);

            brayach.Broy = 0;

            var izgled = await usluga.GetAsync(CartOwner.Gost(klyuch));

            Assert.True(izgled.Succeeded);
            Assert.Single(izgled.Value!.Items);

            return brayach.Broy;
        });
    }

    /// <summary>
    /// Закача варианта за класа от ДРУГА връзка точно преди `DELETE`-а на класа —
    /// продукт, взел класа между проверката и триенето.
    /// </summary>
    private sealed class ZakachaPrediTriene(Guid klas, Guid variant) : DbCommandInterceptor
    {
        public bool Zakachil { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await ZakachiAsync(command, cancellationToken);

            return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await ZakachiAsync(command, cancellationToken);

            return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        private async Task ZakachiAsync(DbCommand command, CancellationToken cancellationToken)
        {
            if (Zakachil || !command.CommandText.Contains("DELETE FROM [ShippingClasses]", StringComparison.Ordinal))
            {
                return;
            }

            Zakachil = true;

            await using var vrazka = new SqlConnection(Environment.GetEnvironmentVariable("ConnectionStrings__PeroDb"));
            await vrazka.OpenAsync(cancellationToken);
            await using var zakachi = vrazka.CreateCommand();
            zakachi.CommandText = "UPDATE ProductVariants SET ShippingClassId = @klas WHERE Id = @variant";
            zakachi.Parameters.AddWithValue("@klas", klas);
            zakachi.Parameters.AddWithValue("@variant", variant);
            await zakachi.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
