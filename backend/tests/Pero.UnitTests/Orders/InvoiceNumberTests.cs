using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

public class InvoiceNumberTests
{
    [Theory]
    [InlineData("PERO-2026-000123", "2026000123")]
    [InlineData("PERO-2026-000001", "2026000001")]
    [InlineData("PERO-2027-999999", "2027999999")]
    public void Nomerat_e_godina_plyus_poreden(string porachka, string ochakvan) =>
        Assert.Equal(ochakvan, InvoiceNumber.Ot(porachka));

    /// <summary>
    /// Законът иска десет разряда. Схемата ги дава по строеж — четири за
    /// годината и шест за поредния — и това се твърди, за да не го развали
    /// бъдеща промяна в броя нули.
    /// </summary>
    [Fact]
    public void Nomerat_e_vinagi_deset_razryada() =>
        Assert.All(
            new[] { "PERO-2026-000001", "PERO-2026-123456", "PERO-2099-000999" },
            porachka => Assert.Equal(10, InvoiceNumber.Ot(porachka).Length));

    /// <summary>
    /// Номерът расте заедно с номера на поръчката. Това е цялата причина да
    /// няма втори брояч: две поредици рано или късно се разминават.
    /// </summary>
    [Fact]
    public void Nomerat_raste_zaedno_s_porachkata()
    {
        var parvi = InvoiceNumber.Ot("PERO-2026-000007");
        var vtori = InvoiceNumber.Ot("PERO-2026-000008");

        Assert.True(string.CompareOrdinal(parvi, vtori) < 0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("izmisleno")]
    [InlineData("PERO-26-1")]
    public void Bez_porachka_nyama_faktura(string? nomer) =>
        Assert.Empty(InvoiceNumber.Ot(nomer!));

    /// <summary>
    /// Фактура се полага на поръчка, която се е състояла. Документ за сделка,
    /// която е отказана, е по-лош от липсващ документ.
    /// </summary>
    [Theory]
    [InlineData(OrderStatus.Prieta, true)]
    [InlineData(OrderStatus.Izpratena, true)]
    [InlineData(OrderStatus.Dostavena, true)]
    [InlineData(OrderStatus.Nova, false)]
    [InlineData(OrderStatus.Otkazana, false)]
    [InlineData(OrderStatus.Vrasteno, false)]
    public void Faktura_se_polaga_samo_na_sastoyala_se_porachka(string sastoyanie, bool ochakvano) =>
        Assert.Equal(ochakvano, InvoiceNumber.Polaga(sastoyanie));
}
