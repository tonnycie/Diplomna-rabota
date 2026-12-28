using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Поръчката, отказът и връщането срещу склада (Р205, Р206; Д1, Д8).
///
/// Едновременните случаи се пускат по двайсет пъти, с отделни клиенти: един
/// успешен път не казва нищо за състезание.
/// </summary>
[Collection(ApiCollection.Ime)]
public class InventoryOrdersTests
{
    private const int Pati = 20;

    private readonly PeroApiFactory _fabrika;

    public InventoryOrdersTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Всичко или нищо --------------------------------------------------------

    /// <summary>Д1: вторият продукт не стига, а първият оставаше свален без поръчка.</summary>
    [Fact]
    public async Task Vtoriyat_ne_stiga_i_nishto_ne_e_pipnato()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var parvi = await scena.ProduktAsync(10);
        var vtori = await scena.ProduktAsync(5);
        var kupon = await KuponAsync();
        var kupuvach = await scena.KupuvachAsync((parvi.Variant, 2), (vtori.Variant, 3));

        // Колега отписва, докато купувачът попълва адреса.
        await OtpishiAsync(scena, vtori.Variant, 4);

        var klyuch = Guid.NewGuid().ToString("N");
        var imeyl = $"inv-{klyuch}@pero.test";
        var suma = await SumataSKuponAsync(kupuvach);

        using (var otkaz = await SkladScena.ZayaviAsync(
            kupuvach, suma, klyuch, imeyl: imeyl, kupon: kupon.Code))
        {
            Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
            Assert.Equal("order.out_of_stock", (await otkaz.ProblemAsync())!.Code);
        }

        Assert.Equal(10, await scena.StockAsync(parvi.Variant));
        Assert.Equal(["Initial +10"], await scena.KnigataAsync(parvi.Variant));
        Assert.Equal(["Initial +5", "Writeoff -4"], await scena.KnigataAsync(vtori.Variant));

        var kolichka = (await kupuvach.GetFromJsonAsync<Kolichka>("/api/cart"))!;

        Assert.Equal([2, 3], kolichka.Items.Select(red => red.Quantity).Order());
        Assert.Equal((0, 0, 0, 0), await SleditiAsync(klyuch, imeyl, kupon.Id));

        // Същата заявка, със същия ключ, но с намалено количество минава.
        var red = kolichka.Items.Single(edin => edin.ProductVariantId == vtori.Variant);

        using (var namaleno = await kupuvach.PutAsJsonAsync(
            $"/api/cart/items/{red.Id}", new { quantity = 1 }))
        {
            namaleno.EnsureSuccessStatusCode();
        }

        using (var uspeh = await SkladScena.ZayaviAsync(
            kupuvach, await SumataSKuponAsync(kupuvach), klyuch, imeyl: imeyl, kupon: kupon.Code))
        {
            Assert.True(uspeh.IsSuccessStatusCode, await uspeh.Content.ReadAsStringAsync());
        }

        Assert.Equal((1, 1, 1, 1), await SleditiAsync(klyuch, imeyl, kupon.Id));
        Assert.Equal(8, await scena.StockAsync(parvi.Variant));
        Assert.Equal(0, await scena.StockAsync(vtori.Variant));
        await _fabrika.SkladatENaredAsync(parvi.Variant, vtori.Variant);
    }

    /// <summary>
    /// Първо наличността, после парите. Сумата завършва на една стотинка, тоест
    /// симулираният доставчик би отказал: `payment_declined` тук значи, че
    /// картата е питана за нещо, което го няма.
    /// </summary>
    [Fact]
    public async Task Kartata_ne_se_taksuva_za_lipsvashto()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var proben = await scena.KupuvachAsync(((await scena.ProduktAsync(1, 60m)).Variant, 1));
        var stotinki = (int)(await SkladScena.SumataAsync(proben) * 100m) % 10;
        var produkt = await scena.ProduktAsync(3, 60m + ((11 - stotinki) % 10 / 100m));

        var kupuvach = await scena.KupuvachAsync((produkt.Variant, 1));
        var suma = await SkladScena.SumataAsync(kupuvach);

        Assert.Equal(1, (int)(suma * 100m) % 10);

        // Докато го има, наистина отказва банката.
        using (var banka = await SkladScena.ZayaviAsync(kupuvach, suma, plashtane: PaymentCodes.Karta))
        {
            Assert.Equal("order.payment_declined", (await banka.ProblemAsync())!.Code);
        }

        await OtpishiAsync(scena, produkt.Variant, 3);

        using var otkaz = await SkladScena.ZayaviAsync(kupuvach, suma, plashtane: PaymentCodes.Karta);

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
        Assert.Equal("order.out_of_stock", (await otkaz.ProblemAsync())!.Code);
    }

    // --- Без следене ---------------------------------------------------------------

    /// <summary>
    /// Поръчка без следене не сваля и не връща нищо, а „Изчерпан“ я спира, макар
    /// старото число да е голямо.
    /// </summary>
    [Fact]
    public async Task Bez_sledene_porachkata_ne_pipa_sklada()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(2);

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);

        var porachka = await scena.PorachkaAsync((produkt.Variant, 7));

        await scena.MiniPrezAsync(porachka.Id, OrderStatus.Otkazana);

        Assert.Equal(2, await scena.StockAsync(produkt.Variant));
        Assert.Equal(["Initial +2"], await scena.KnigataAsync(produkt.Variant));
        await _fabrika.SkladatENaredAsync(produkt.Variant);

        var kupuvach = await scena.KupuvachAsync((produkt.Variant, 1));

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.OutOfStock);

        using var otkaz = await SkladScena.ZayaviAsync(kupuvach, await SkladScena.SumataAsync(kupuvach));

        Assert.Equal("order.out_of_stock", (await otkaz.ProblemAsync())!.Code);
    }

    /// <summary>
    /// Поръчката е свалила бройки, после следенето е спряно. Отказът пак ги
    /// връща: иначе книгата остава с поръчка, която държи бройки завинаги.
    /// </summary>
    [Fact]
    public async Task Otkazat_vrashta_i_sled_kato_sledeneto_e_spryano()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);
        var porachka = await scena.PorachkaAsync((produkt.Variant, 3));

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);
        await scena.MiniPrezAsync(porachka.Id, OrderStatus.Otkazana);

        Assert.Equal(["Initial +10", "Order -3", "Cancel +3"], await scena.KnigataAsync(produkt.Variant));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    // --- Едновременно ----------------------------------------------------------------

    /// <summary>
    /// Една бройка, двама купувачи. Загубилият има и втори продукт в поръчката:
    /// от него не бива да остане свалено нищо.
    /// </summary>
    [Fact]
    public async Task Poslednata_broyka_se_prodava_vednazh()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var mnogo = await scena.ProduktAsync(200);
        var minali = 0;

        for (var pat = 0; pat < Pati; pat++)
        {
            var posledna = await scena.ProduktAsync(1);
            var otgovori = await EdnovremennoAsync(
                await ZayavkaAsync(scena, (mnogo.Variant, 1), (posledna.Variant, 1)),
                await ZayavkaAsync(scena, (posledna.Variant, 1), (mnogo.Variant, 1)));

            Assert.Equal(
                ["201", "409 order.out_of_stock"],
                (await Task.WhenAll(otgovori.Select(IzhodAsync))).Order());

            minali++;
            Assert.Equal(0, await scena.StockAsync(posledna.Variant));
            Assert.Equal(200 - minali, await scena.StockAsync(mnogo.Variant));
            await _fabrika.SkladatENaredAsync(posledna.Variant, mnogo.Variant);
        }
    }

    /// <summary>
    /// Двойно натискане: един ключ, една поръчка, свалено веднъж. Половината
    /// пъти бройката е последната: тогава втората заявка се спъва в наличността,
    /// а не в ключа, и пак трябва да върне приетата поръчка.
    /// </summary>
    [Fact]
    public async Task Edin_klyuch_ednovremenno_e_edna_porachka()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);

        for (var pat = 0; pat < Pati; pat++)
        {
            var nalichnost = pat % 2 == 0 ? 1 : 5;
            var produkt = await scena.ProduktAsync(nalichnost);
            var kupuvach = await scena.KupuvachAsync((produkt.Variant, 1));
            var suma = await SkladScena.SumataAsync(kupuvach);
            var klyuch = Guid.NewGuid().ToString("N");
            var imeyl = $"inv-{klyuch}@pero.test";

            var otgovori = await EdnovremennoAsync(
                () => SkladScena.ZayaviAsync(kupuvach, suma, klyuch, imeyl: imeyl),
                () => SkladScena.ZayaviAsync(kupuvach, suma, klyuch, imeyl: imeyl));

            var porachki = new List<SkladPorachka>();

            foreach (var otgovor in otgovori)
            {
                Assert.True(
                    otgovor.IsSuccessStatusCode,
                    $"Път {pat}: {await otgovor.Content.ReadAsStringAsync()}");
                porachki.Add((await otgovor.Content.ReadFromJsonAsync<SkladPorachka>())!);
            }

            Assert.Equal(porachki[0].Number, porachki[1].Number);
            Assert.Equal(nalichnost - 1, await scena.StockAsync(produkt.Variant));
            Assert.Equal(1, await _fabrika.VBazataAsync(baza =>
                baza.Orders.CountAsync(red => red.Email == imeyl)));
            await _fabrika.SkladatENaredAsync(produkt.Variant);
        }
    }

    /// <summary>Д8: продажба между четенето и записа на корекцията се губеше.</summary>
    [Fact]
    public async Task Korekciya_i_porachka_ednovremenno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);

        for (var pat = 0; pat < Pati; pat++)
        {
            var produkt = await scena.ProduktAsync(10);
            var otgovori = await EdnovremennoAsync(
                await ZayavkaAsync(scena, (produkt.Variant, 3)),
                () => scena.Admin.PostAsJsonAsync(
                    $"/api/stock/{produkt.Variant}/adjust",
                    new { newStock = 9, reason = "Преброено" }));

            Assert.All(otgovori, otgovor => Assert.True(otgovor.IsSuccessStatusCode));

            // Рафтът е 9, колкото е преброен, а поръчката е взела своите 3. Редът
            // на двете не го сменя.
            Assert.Equal(6, await scena.StockAsync(produkt.Variant));
            await _fabrika.SkladatENaredAsync(produkt.Variant);
        }
    }

    /// <summary>Двама служители отказват една поръчка: бройките се връщат веднъж.</summary>
    [Fact]
    public async Task Dva_otkaza_vrashtat_vednazh()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        for (var pat = 0; pat < Pati; pat++)
        {
            var parvi = await scena.ProduktAsync(10);
            var vtori = await scena.ProduktAsync(10);
            var porachka = await scena.PorachkaAsync((parvi.Variant, 3), (vtori.Variant, 2));

            var otgovori = await EdnovremennoAsync(
                () => scena.SmeniAsync(porachka.Id, OrderStatus.Otkazana),
                () => scena.SmeniAsync(porachka.Id, OrderStatus.Otkazana, upravitel));

            Assert.Equal(
                ["200", "409 order.invalid_transition"],
                (await Task.WhenAll(otgovori.Select(IzhodAsync))).Order());

            foreach (var (produkt, broy) in new[] { (parvi, 3), (vtori, 2) })
            {
                Assert.Equal(
                    ["Initial +10", $"Order -{broy}", $"Cancel +{broy}"],
                    await scena.KnigataAsync(produkt.Variant));
            }

            await _fabrika.SkladatENaredAsync(parvi.Variant, vtori.Variant);
        }
    }

    /// <summary>
    /// Две поръчки с едни и същи два продукта, добавени в обратен ред. Без общ
    /// ред на заключване едната чака другата и базата убива една от тях.
    /// </summary>
    [Fact]
    public async Task Obratniyat_red_ne_se_zaklyuchva_vzaimno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var parvi = await scena.ProduktAsync(500);
        var vtori = await scena.ProduktAsync(500);

        for (var pat = 0; pat < Pati; pat++)
        {
            var otgovori = await EdnovremennoAsync(
                await ZayavkaAsync(scena, (parvi.Variant, 1), (vtori.Variant, 1)),
                await ZayavkaAsync(scena, (vtori.Variant, 1), (parvi.Variant, 1)),
                await ZayavkaAsync(scena, (parvi.Variant, 1), (vtori.Variant, 1)),
                await ZayavkaAsync(scena, (vtori.Variant, 1), (parvi.Variant, 1)));

            Assert.All(otgovori, otgovor => Assert.True(otgovor.IsSuccessStatusCode));
        }

        Assert.Equal(500 - (Pati * 4), await scena.StockAsync(parvi.Variant));
        await _fabrika.SkladatENaredAsync(parvi.Variant, vtori.Variant);
    }

    // --- Помощници ----------------------------------------------------------------------

    /// <summary>
    /// Подготвя поръчката изцяло: количка и сума. Връща само последната крачка,
    /// за да се застъпят именно заявките за поръчка.
    /// </summary>
    private static async Task<Func<Task<HttpResponseMessage>>> ZayavkaAsync(
        SkladScena scena, params (Guid Variant, int Broy)[] redove)
    {
        var kupuvach = await scena.KupuvachAsync(redove);
        var suma = await SkladScena.SumataAsync(kupuvach);

        return () => SkladScena.ZayaviAsync(kupuvach, suma);
    }

    private static Task<HttpResponseMessage[]> EdnovremennoAsync(
        params Func<Task<HttpResponseMessage>>[] zayavki) =>
        Task.WhenAll(zayavki.Select(zayavka => Task.Run(zayavka)));

    private static async Task<string> IzhodAsync(HttpResponseMessage otgovor) =>
        otgovor.IsSuccessStatusCode
            ? $"{(int)otgovor.StatusCode}"
            : $"{(int)otgovor.StatusCode} {(await otgovor.ProblemAsync())?.Code}";

    private static async Task OtpishiAsync(SkladScena scena, Guid variant, int broy)
    {
        using var otgovor = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{variant}/write-off", new { quantity = broy, reason = "Счупени" });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
    }

    /// <summary>Купон за десет евро без условия.</summary>
    private Task<Coupon> KuponAsync() =>
        _fabrika.VBazataAsync(async baza =>
        {
            var kupon = new Coupon
            {
                Id = Guid.CreateVersion7(),
                Code = $"INV{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
                Kind = CouponKind.Suma,
                Value = 10m,
                IsActive = true,
            };

            baza.Coupons.Add(kupon);
            await baza.SaveChangesAsync();

            return kupon;
        });

    private static async Task<decimal> SumataSKuponAsync(HttpClient kupuvach) =>
        await SkladScena.SumataAsync(kupuvach) - 10m;

    /// <summary>Поръчки, писма, ключове и използвания на купона след една заявка.</summary>
    private Task<(int Porachki, int Pisma, int Klyuchove, int Kuponi)> SleditiAsync(
        string klyuch, string imeyl, Guid kupon) =>
        _fabrika.VBazataAsync(async baza => (
            await baza.Orders.CountAsync(red => red.Email == imeyl),
            await baza.EmailOutbox.CountAsync(red => red.To == imeyl),
            await baza.IdempotencyKeys.CountAsync(red => red.Key == klyuch),
            await baza.CouponRedemptions.CountAsync(red => red.CouponId == kupon)));

    private sealed record Kolichka(KolichkaRed[] Items);

    private sealed record KolichkaRed(Guid Id, Guid ProductVariantId, int Quantity);
}
