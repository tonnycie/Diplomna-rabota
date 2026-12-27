using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

/// <summary>Текстът на отказа, когато снимката се ползва (Р189).</summary>
public class MediaUsageTests
{
    private const string Nachalo = "Снимката се ползва и не може да се изтрие: ";

    private static string[] Mesta(int broy) =>
        [.. Enumerable.Range(1, broy).Select(nomer => $"място {nomer}")];

    [Theory]
    [InlineData(1, "място 1.")]
    [InlineData(2, "място 1 и място 2.")]
    [InlineData(5, "място 1, място 2, място 3, място 4 и място 5.")]
    [InlineData(6, "място 1, място 2, място 3, място 4, място 5 и още 1 място.")]
    [InlineData(7, "място 1, място 2, място 3, място 4, място 5 и още 2 места.")]
    public void Izbroyavat_se_do_pet_mesta(int broy, string kray)
    {
        Assert.Equal(Nachalo + kray, MediaUsage.Otkaz(Mesta(broy), broy));
    }

    [Fact]
    public void Broyat_e_na_vsichki_ne_samo_na_podadenite()
    {
        // Снимка може да е в хиляди поръчки: услугата носи няколко имена и
        // броя, а не всички редове.
        Assert.Equal(
            Nachalo + "място 1, място 2, място 3, място 4, място 5 и още 2995 места.",
            MediaUsage.Otkaz(Mesta(5), 3000));
    }

    [Fact]
    public void Vsyako_myasto_si_ima_ime()
    {
        Assert.Equal("продукт „Монограм“", MediaUsage.Produkt("Монограм", vKoshcheto: false));
        Assert.Equal(
            "продукт „Монограм“ (в кошчето)", MediaUsage.Produkt("Монограм", vKoshcheto: true));
        Assert.Equal("категория „Писалки“", MediaUsage.Kategoriya("Писалки"));
        Assert.Equal("марка „Перо“", MediaUsage.Marka("Перо"));
        Assert.Equal("серия „Сонет“", MediaUsage.Seriya("Сонет"));
        Assert.Equal("етикет „Подарък“", MediaUsage.Etiket("Подарък"));
        Assert.Equal("стойност „Златно“ на „Цвят“", MediaUsage.Stoynost("Златно", "Цвят"));
        Assert.Equal("логото в SEO настройките", MediaUsage.Logo);
        Assert.Equal("поръчка PERO-2026-000123", MediaUsage.Porachka("PERO-2026-000123"));
    }
}
