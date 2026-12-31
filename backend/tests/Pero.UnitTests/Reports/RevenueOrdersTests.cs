using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Коя поръчка се брои (Р160 и кошчето, задача „Анализи“, 1.5). Изразът за
/// базата и функцията за прочетен ред трябва да казват едно и също.
/// </summary>
public class RevenueOrdersTests
{
    public static TheoryData<string, bool> Vsichki()
    {
        var danni = new TheoryData<string, bool>();

        foreach (var sastoyanie in OrderStatus.Vsichki)
        {
            danni.Add(sastoyanie, false);
            danni.Add(sastoyanie, true);
        }

        return danni;
    }

    [Theory]
    [MemberData(nameof(Vsichki))]
    public void Izrazat_i_funkciyata_sa_edno_i_sashto(string sastoyanie, bool vKoshcheto)
    {
        var porachka = new Order
        {
            Status = sastoyanie,
            TrashedAt = vKoshcheto ? DateTimeOffset.UtcNow : null,
        };

        Assert.Equal(
            RevenueOrders.Broi(porachka.Status, porachka.TrashedAt),
            RevenueOrders.ZaZayavka.Compile()(porachka));
    }

    [Theory]
    [InlineData(OrderStatus.Nova, true)]
    [InlineData(OrderStatus.Prieta, true)]
    [InlineData(OrderStatus.Izpratena, true)]
    [InlineData(OrderStatus.Dostavena, true)]
    [InlineData(OrderStatus.Otkazana, false)]
    [InlineData(OrderStatus.Vrasteno, false)]
    public void Bez_kosheto_se_broi_vsichko_osven_otkazanoto_i_varnatoto(string sastoyanie, bool broi)
    {
        Assert.Equal(broi, RevenueOrders.Broi(sastoyanie, null));
    }

    [Fact]
    public void Porachka_v_koshcheto_ne_se_broi_nikoga()
    {
        Assert.All(OrderStatus.Vsichki, sastoyanie =>
            Assert.False(RevenueOrders.Broi(sastoyanie, DateTimeOffset.UtcNow)));
    }
}
