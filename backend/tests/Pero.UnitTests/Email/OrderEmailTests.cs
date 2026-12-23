using Pero.Application.Email;
using Pero.Application.Orders;
using Pero.Domain.Shipping;

namespace Pero.UnitTests.Email;

public class OrderEmailTests
{
    [Fact]
    public void Zaglavieto_e_nomerat()
    {
        // Заглавието влиза в списъка с писма на клиента. Там номерът е
        // единственото, по което две поръчки се различават.
        var pismo = OrderEmail.Potvardena(Porachka(), Vrazka, default);

        Assert.Equal("Поръчка PERO-2026-000123", pismo.Subject);
        Assert.Equal(OrderEmail.OrderPlacedKind, pismo.Kind);
    }

    [Fact]
    public void Srokat_e_nad_redovete()
    {
        // Решение 8 на макета: срокът е по-важен от номера и от сумата.
        // Проверява се ПОДРЕДБАТА, не наличието — ако срокът слезе под
        // редовете, писмото губи онова, за което се отваря.
        var html = OrderEmail.Potvardena(Porachka(), Vrazka, default).HtmlBody;

        var srok = html.IndexOf("Очаквай доставката", StringComparison.Ordinal);
        var parviRed = html.IndexOf("Писалка Перо Класик", StringComparison.Ordinal);
        var obshto = html.IndexOf("Общо", StringComparison.Ordinal);

        Assert.True(srok >= 0, "Срокът липсва.");
        Assert.True(srok < parviRed, "Срокът е под редовете.");
        Assert.True(srok < obshto, "Срокът е под сумата.");
    }

    [Theory]
    [InlineData(2026, 11, 4, 2026, 11, 4, "в сряда, 4 ноември")]
    [InlineData(2026, 11, 3, 2026, 11, 3, "във вторник, 3 ноември")]
    [InlineData(2026, 11, 4, 2026, 11, 6, "4–6 ноември")]
    [InlineData(2026, 11, 30, 2026, 12, 2, "30 ноември – 2 декември")]
    public void Srokat_se_izpisva_kakto_na_vitrinata(
        int otG, int otM, int otD,
        int doG, int doM, int doD,
        string ochakvano)
    {
        // Същият формат като на витрината. Ако двете се разминат, клиентът
        // вижда едно обещание на екрана и друго в пощата си — а помни второто.
        var porachka = Porachka() with
        {
            DeliveryFrom = new DateOnly(otG, otM, otD),
            DeliveryTo = new DateOnly(doG, doM, doD),
        };

        Assert.Contains(
            ochakvano,
            OrderEmail.Potvardena(porachka, Vrazka, default).TextBody,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Gravirneto_se_izpisva()
    {
        // Гравирането не може да се поправи след изработката. Затова е в
        // писмото, докато още има време за обаждане — и в двете версии, защото
        // текстовата се чете, когато изображенията са изключени.
        var pismo = OrderEmail.Potvardena(Porachka(), Vrazka, default);

        Assert.Contains("Мария", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Мария", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Dvete_valuti_sa_v_pismoto()
    {
        // Р139: двойното обозначаване върви и в писмото, не само на екрана.
        var html = OrderEmail.Potvardena(Porachka(), Vrazka, default).HtmlBody;

        Assert.Contains("47,20 €", html, StringComparison.Ordinal);
        Assert.Contains("92,31 лв.", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Bankovite_danni_sa_samo_pri_prevod()
    {
        var banka = new BankoviDanni("Първа банка", "BG80BNBG96611020345678", "BNBGBGSD", "Перо ЕООД");

        var sPrevod = OrderEmail.Potvardena(
            Porachka() with { PaymentCode = PaymentCodes.BankovPrevod },
            Vrazka,
            banka);

        var sNalozhen = OrderEmail.Potvardena(
            Porachka() with { PaymentCode = PaymentCodes.NalozhenPlatezh },
            Vrazka,
            banka);

        Assert.Contains("BG80BNBG96611020345678", sPrevod.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("BG80BNBG96611020345678", sPrevod.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("BG80BNBG96611020345678", sNalozhen.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("BG80BNBG96611020345678", sNalozhen.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Osnovanieto_za_prevoda_e_nomerat()
    {
        // Без основание преводът пристига анонимен и някой трябва да го
        // свързва на ръка.
        var pismo = OrderEmail.Potvardena(
            Porachka() with { PaymentCode = PaymentCodes.BankovPrevod },
            Vrazka,
            new BankoviDanni("Първа банка", "BG80BNBG96611020345678", "BNBGBGSD", "Перо ЕООД"));

        var osnovanie = pismo.HtmlBody.IndexOf("Основание", StringComparison.Ordinal);

        Assert.True(osnovanie >= 0);
        Assert.Contains("PERO-2026-000123", pismo.HtmlBody[osnovanie..], StringComparison.Ordinal);
    }

    [Fact]
    public void Pri_nalozhen_platezh_sumata_e_zadacha_ne_razpiska()
    {
        // Решение 19 на макета: „Приготви“, не „Платено“. Поръчка с наложен
        // платеж НЕ е платена и писмото не бива да твърди обратното.
        var pismo = OrderEmail.Potvardena(
            Porachka() with { PaymentCode = PaymentCodes.NalozhenPlatezh },
            Vrazka,
            default);

        Assert.Contains("Приготви 47,20 €", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Платено", pismo.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Bezplatnata_dostavka_se_kazva_s_duma()
    {
        // „0,00 €“ до реда „Доставка“ изглежда като грешка. Безплатното се
        // изписва с дума, за да се чете като решение, а не като липсващо число.
        var html = OrderEmail.Potvardena(Porachka() with { ShippingCost = 0m }, Vrazka, default).HtmlBody;

        Assert.Contains("Безплатна", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Kuponat_se_imenuva_do_otstapkata()
    {
        var html = OrderEmail.Potvardena(
            Porachka() with { Discount = 7.08m, CouponCode = "ESEN15" },
            Vrazka,
            default).HtmlBody;

        Assert.Contains("ESEN15", html, StringComparison.Ordinal);
        Assert.Contains("−7,08 €", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Bez_otstapka_nyama_red_za_otstapka()
    {
        // Ред „Отстъпка: 0,00 €“ подсказва, че е имало и купон, който не е
        // хванал — а такъв не е въвеждан.
        var html = OrderEmail.Potvardena(Porachka(), Vrazka, default).HtmlBody;

        Assert.DoesNotContain("Отстъпка", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Imeto_na_ofisa_izmestva_adresa()
    {
        // При доставка до офис улицата е празна. Тогава на реда стои офисът,
        // не три запетайки една до друга.
        var pismo = OrderEmail.Potvardena(
            Porachka() with
            {
                OfficeLabel = "Офис Лозенец, бул. Черни връх 47",
                City = null,
                Street = null,
                PostalCode = null,
            },
            Vrazka,
            default);

        Assert.Contains("Офис Лозенец", pismo.HtmlBody, StringComparison.Ordinal);

        // И в текстовата версия: човек, избрал грешен офис, го хваща само ако
        // го види написан, а текстовата версия е онова, което показва пощенски
        // клиент с изключен HTML.
        Assert.Contains("Офис Лозенец", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Adresat_e_i_v_dvete_versii()
    {
        var pismo = OrderEmail.Potvardena(Porachka(), Vrazka, default);

        Assert.Contains("ул. Раковски 12", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("ул. Раковски 12", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Chuzhdiyat_tekst_se_ekranira()
    {
        // Името и гравирането идват от формуляра. Без екраниране разметка в
        // тях би станала част от разметката на писмото.
        var porachka = Porachka() with
        {
            CustomerName = "Иван <script>alert(1)</script>",
        };

        var html = OrderEmail.Potvardena(porachka, Vrazka, default).HtmlBody;

        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Vrazkata_e_v_dvete_versii()
    {
        var pismo = OrderEmail.Potvardena(Porachka(), Vrazka, default);

        Assert.Contains(Vrazka, pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(Vrazka, pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Tekstovata_versiya_e_bez_razmetka()
    {
        // Ако в текстовата версия влязат тагове, клиентът с изключен HTML
        // чете разметка вместо писмо.
        var tekst = OrderEmail.Potvardena(Porachka(), Vrazka, default).TextBody;

        Assert.DoesNotContain("<", tekst, StringComparison.Ordinal);
        Assert.DoesNotContain("&lt;", tekst, StringComparison.Ordinal);
    }

    [Fact]
    public void Dds_razbivkata_e_v_pismoto()
    {
        // Писмото е документът, който клиентът пази. Основата и данъкът са в
        // него, за да няма нужда да се смятат наобратно.
        var html = OrderEmail.Potvardena(Porachka(), Vrazka, default).HtmlBody;

        Assert.Contains("ДДС 20%", html, StringComparison.Ordinal);
        Assert.Contains("39,33 €", html, StringComparison.Ordinal);
        Assert.Contains("7,87 €", html, StringComparison.Ordinal);
    }

    // --- Подготовка ----------------------------------------------------------

    private const string Vrazka = "https://pero.bg/porachka/PERO-2026-000123?token=abc";

    private static OrderView Porachka() => new(
        Id: Guid.Empty,
        Number: "PERO-2026-000123",
        Status: "New",
        PaymentState: "Pending",
        CreatedAt: new DateTime(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc),
        Email: "ivan@example.com",
        Phone: "0888 123 456",
        CustomerName: "Иван Петров",
        ShippingCode: ShippingCodes.DoAdres,
        ShippingName: "Куриер до адрес",
        Carrier: "Спиди",
        OfficeLabel: null,
        City: "София",
        Street: "ул. Раковски 12",
        PostalCode: "1000",
        Note: null,
        DeliveryFrom: new DateOnly(2026, 11, 4),
        DeliveryTo: new DateOnly(2026, 11, 4),
        PaymentCode: PaymentCodes.Karta,
        PaymentName: "Карта",
        Subtotal: 44.70m,
        SubtotalLeva: 87.42m,
        Discount: 0m,
        ShippingCost: 2.50m,
        Total: 47.20m,
        TotalLeva: 92.31m,
        NetAmount: 39.33m,
        TaxAmount: 7.87m,
        VatRate: 0.20m,
        CouponCode: null,
        WantsInvoice: false,
        CompanyName: null,
        VatNumber: null,
        CompanyDetails: null,
        Items:
        [
            new OrderItemView(
                Id: Guid.Empty,
                ProductId: null,
                ProductVariantId: null,
                ProductName: "Писалка Перо Класик",
                ProductSlug: "pisalka-pero-klasik",
                VariantLabel: "Черна",
                Sku: "PRO-001-CH",
                ImageMediaAssetId: null,
                Quantity: 1,
                UnitPrice: 38.20m,
                UnitPriceLeva: 74.71m,
                LineTotal: 38.20m,
                LineTotalLeva: 74.71m,
                EngravingText: "Мария"),
            new OrderItemView(
                Id: Guid.Empty,
                ProductId: null,
                ProductVariantId: null,
                ProductName: "Мастило Перо Нощно синьо",
                ProductSlug: "mastilo-pero-noshtno-sinyo",
                VariantLabel: null,
                Sku: "MAS-014",
                ImageMediaAssetId: null,
                Quantity: 2,
                UnitPrice: 3.25m,
                UnitPriceLeva: 6.36m,
                LineTotal: 6.50m,
                LineTotalLeva: 12.71m,
                EngravingText: null),
        ]);
}
