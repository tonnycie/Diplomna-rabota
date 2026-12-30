using Pero.Application.Email;
using Pero.Domain.Orders;

namespace Pero.UnitTests.Email;

/// <summary>
/// Писмата при смяна на състоянието (Р233, отмени Р152): клиентът узнава за
/// ВСЯКА смяна, затова всяко от петте състояния след „Нова“ има писмо — а
/// тестовете пазят двете места (правилото и съдържанието) да казват едно и
/// също.
/// </summary>
public class OrderStatusEmailTests
{
    private static SastoyanieFakti Fakti(
        string? tovaritelnica = null,
        string? vrazka = null,
        string? prichina = null) =>
        new(
            "PERO-2026-000123",
            "Иван Петров",
            "https://pero.test/porachka/PERO-2026-000123?token=abc",
            tovaritelnica,
            vrazka,
            prichina);

    // --- Кои състояния говорят -------------------------------------------------

    [Theory]
    [InlineData(OrderStatus.Prieta, OrderStatusEmail.AcceptedKind)]
    [InlineData(OrderStatus.Izpratena, OrderStatusEmail.ShippedKind)]
    [InlineData(OrderStatus.Dostavena, OrderStatusEmail.DeliveredKind)]
    [InlineData(OrderStatus.Otkazana, OrderStatusEmail.CancelledKind)]
    [InlineData(OrderStatus.Vrasteno, OrderStatusEmail.ReturnedKind)]
    public void Pette_novini_imat_pismo(string sastoyanie, string vid)
    {
        var pismo = OrderStatusEmail.Za(sastoyanie, Fakti());

        Assert.NotNull(pismo);
        Assert.Equal(vid, pismo.Kind);
    }

    /// <summary>Към „Нова“ преход няма — раждането си има `order.placed`.</summary>
    [Fact]
    public void Novata_malchi()
    {
        Assert.Null(OrderStatusEmail.Za(OrderStatus.Nova, Fakti()));
    }

    /// <summary>
    /// Същото правило, както го казва домейнът. Двете места трябва да дават
    /// един и същ отговор: писмо без разрешение от правилото е писмо, което
    /// никой не е поискал.
    /// </summary>
    [Theory]
    [InlineData(OrderStatus.Nova)]
    [InlineData(OrderStatus.Prieta)]
    [InlineData(OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Dostavena)]
    [InlineData(OrderStatus.Otkazana)]
    [InlineData(OrderStatus.Vrasteno)]
    public void Pismoto_i_praviloto_kazvat_edno_i_sashto(string sastoyanie)
    {
        var imaPismo = OrderStatusEmail.Za(sastoyanie, Fakti()) is not null;

        Assert.Equal(OrderWorkflow.PrashtaLiPismo(sastoyanie), imaPismo);
    }

    // --- Приета ---------------------------------------------------------------

    [Fact]
    public void Prietata_nosi_nomera_i_obeshtava_vtoro_pismo()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Prieta, Fakti())!;

        Assert.Contains("PERO-2026-000123", pismo.Subject, StringComparison.Ordinal);
        Assert.Contains("Иван Петров", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("второ писмо", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("второ писмо", pismo.TextBody, StringComparison.Ordinal);
    }

    // --- Изпратена ------------------------------------------------------------

    [Fact]
    public void Izpratenata_pokazva_tovaritelnicata_i_vrazkata()
    {
        var pismo = OrderStatusEmail.Za(
            OrderStatus.Izpratena,
            Fakti("AB123456789", "https://kurier.test/track/AB123456789"))!;

        Assert.Contains("AB123456789", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("kurier.test/track/AB123456789", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("AB123456789", pismo.TextBody, StringComparison.Ordinal);
        Assert.Contains("kurier.test/track/AB123456789", pismo.TextBody, StringComparison.Ordinal);
    }

    /// <summary>
    /// Номерът се показва и БЕЗ връзка: магазин без договор с куриера пак дава
    /// на клиента какво да каже по телефона (Р154).
    /// </summary>
    [Fact]
    public void Bez_vrazka_nomerat_pak_se_pokazva()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Izpratena, Fakti("CD987654321"))!;

        Assert.Contains("CD987654321", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Проследи пратката", pismo.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Bez_tovaritelnica_kutiyata_ya_nyama()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Izpratena, Fakti())!;

        Assert.DoesNotContain("Товарителница", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Товарителница", pismo.TextBody, StringComparison.Ordinal);
    }

    // --- Отказана -------------------------------------------------------------

    [Fact]
    public void Otkazanata_kazva_prichinata()
    {
        var pismo = OrderStatusEmail.Za(
            OrderStatus.Otkazana,
            Fakti(prichina: "Продуктът се оказа изчерпан."))!;

        Assert.Contains("Продуктът се оказа изчерпан.", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Продуктът се оказа изчерпан.", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Bez_prichina_pismoto_pak_e_palno()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Otkazana, Fakti())!;

        Assert.DoesNotContain("Причина:", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("отказана", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("парите се връщат", pismo.TextBody, StringComparison.Ordinal);
    }

    /// <summary>
    /// Отказаното писмо НЕ благодари за поръчката — това е причината трите
    /// новини да са три писма, а не едно с подменено изречение.
    /// </summary>
    [Fact]
    public void Otkazanata_ne_blagodari()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Otkazana, Fakti())!;

        Assert.DoesNotContain("Благодарим", pismo.HtmlBody, StringComparison.Ordinal);
    }

    // --- Доставена (Р233) --------------------------------------------------------

    [Fact]
    public void Dostavenata_napomnya_za_14_te_dni()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Dostavena, Fakti())!;

        Assert.Contains("PERO-2026-000123", pismo.Subject, StringComparison.Ordinal);
        Assert.Contains("доставена", pismo.Subject, StringComparison.Ordinal);
        Assert.Contains("14 дни", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("14 дни", pismo.TextBody, StringComparison.Ordinal);
    }

    // --- Върната (Р233) ----------------------------------------------------------

    [Fact]
    public void Varnatata_kazva_prichinata_kogato_ya_ima()
    {
        var pismo = OrderStatusEmail.Za(
            OrderStatus.Vrasteno,
            Fakti(prichina: "Клиентът върна пратката от офиса."))!;

        Assert.Contains("връщане", pismo.Subject, StringComparison.Ordinal);
        Assert.Contains("Клиентът върна пратката от офиса.", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Клиентът върна пратката от офиса.", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Varnatata_bez_prichina_pak_e_palna()
    {
        var pismo = OrderStatusEmail.Za(OrderStatus.Vrasteno, Fakti())!;

        Assert.DoesNotContain("Причина:", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("връщане", pismo.HtmlBody, StringComparison.Ordinal);
    }

    // --- Общи -------------------------------------------------------------------

    [Theory]
    [InlineData(OrderStatus.Prieta)]
    [InlineData(OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Dostavena)]
    [InlineData(OrderStatus.Otkazana)]
    [InlineData(OrderStatus.Vrasteno)]
    public void Vsyako_pismo_vodi_kam_porachkata(string sastoyanie)
    {
        var pismo = OrderStatusEmail.Za(sastoyanie, Fakti())!;

        Assert.Contains(
            "porachka/PERO-2026-000123?token=abc",
            pismo.HtmlBody,
            StringComparison.Ordinal);

        Assert.Contains("token=abc", pismo.TextBody, StringComparison.Ordinal);
    }

    /// <summary>
    /// Опасният текст се обезврежда: име с кавички и ъглови скоби не бива да
    /// се превърне в разметка в чужда поща.
    /// </summary>
    [Fact]
    public void Opasniyat_tekst_se_obezvrezhda()
    {
        var fakti = Fakti(prichina: "<script>alert(1)</script>");

        var pismo = OrderStatusEmail.Za(OrderStatus.Otkazana, fakti)!;

        Assert.DoesNotContain("<script>", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", pismo.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(OrderStatus.Prieta)]
    [InlineData(OrderStatus.Izpratena)]
    [InlineData(OrderStatus.Dostavena)]
    [InlineData(OrderStatus.Otkazana)]
    [InlineData(OrderStatus.Vrasteno)]
    public void Vsyako_pismo_ima_i_tekstova_versiya(string sastoyanie)
    {
        var pismo = OrderStatusEmail.Za(sastoyanie, Fakti())!;

        Assert.False(string.IsNullOrWhiteSpace(pismo.TextBody));
        Assert.DoesNotContain("<", pismo.TextBody, StringComparison.Ordinal);
    }
}
