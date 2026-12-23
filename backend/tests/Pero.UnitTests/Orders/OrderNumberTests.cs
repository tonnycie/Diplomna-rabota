using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Номерът на поръчката (Р123).
///
/// Предметът е двоен: четимостта (човек го диктува по телефона) и обратимостта
/// (същият човек го изписва грешно, а панелът трябва да каже „това не е номер“,
/// преди да търси в базата).
/// </summary>
public class OrderNumberTests
{
    [Theory]
    [InlineData(2026, 1, "PERO-2026-000001")]
    [InlineData(2026, 123, "PERO-2026-000123")]
    [InlineData(2026, 999999, "PERO-2026-999999")]
    [InlineData(2030, 42, "PERO-2030-000042")]
    public void Nomerat_se_sastavya_s_vodeshti_nuli(int godina, int poreden, string ochakvan) =>
        Assert.Equal(ochakvan, OrderNumber.Sastavi(godina, poreden));

    /// <summary>
    /// Преливане над шест цифри НЕ гърми и НЕ се реже: номерът остава уникален,
    /// само по-дълъг. Изключение тук би спряло магазина в най-натоварения му
    /// ден, а дълъг номер пречи единствено на подравняването в таблица.
    /// </summary>
    [Fact]
    public void Nad_shest_cifri_nomerat_prosto_stava_po_dalag()
    {
        var nomer = OrderNumber.Sastavi(2026, 1_000_000);

        Assert.Equal("PERO-2026-1000000", nomer);
        Assert.True(OrderNumber.Prilicha(nomer));
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(10000)]
    public void Nelepa_godina_se_otkazva(int godina) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderNumber.Sastavi(godina, 1));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Poreden_pod_edinica_se_otkazva(int poreden) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderNumber.Sastavi(2026, poreden));

    // --- Разбор --------------------------------------------------------------

    [Fact]
    public void Razborat_varshta_godinata_i_porednia()
    {
        Assert.True(OrderNumber.OpitayRazbor("PERO-2026-000123", out var godina, out var poreden));
        Assert.Equal(2026, godina);
        Assert.Equal(123, poreden);
    }

    /// <summary>
    /// Човек, който преписва номер от писмо, пише с малки букви и оставя
    /// интервали. Това е същият номер.
    /// </summary>
    [Theory]
    [InlineData("pero-2026-000123")]
    [InlineData("  PERO-2026-000123  ")]
    [InlineData("Pero-2026-000123")]
    public void Regista_i_intervalite_ne_pravyat_drug_nomer(string vhod)
    {
        Assert.True(OrderNumber.OpitayRazbor(vhod, out var godina, out var poreden));
        Assert.Equal(2026, godina);
        Assert.Equal(123, poreden);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("PERO-2026")]
    [InlineData("PERO-2026-000123-7")]
    [InlineData("DRUG-2026-000123")]
    [InlineData("PERO-26-000123")]
    [InlineData("PERO-2026-000000")]
    [InlineData("PERO-2026-abc")]
    [InlineData("PERO-2026--5")]
    public void Vsichko_drugo_ne_e_nomer(string? vhod) => Assert.False(OrderNumber.Prilicha(vhod));

    /// <summary>
    /// Съставяне и разбор са едно и също нещо в двете посоки. Тестът минава по
    /// границите, не по средата: единица, последният тризначен, краят на
    /// шестте цифри.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    [InlineData(1000)]
    [InlineData(999_999)]
    public void Sastavyaneto_i_razborat_se_obrashtat(int poreden)
    {
        var nomer = OrderNumber.Sastavi(2026, poreden);

        Assert.True(OrderNumber.OpitayRazbor(nomer, out var godina, out var obraten));
        Assert.Equal(2026, godina);
        Assert.Equal(poreden, obraten);
    }
}
