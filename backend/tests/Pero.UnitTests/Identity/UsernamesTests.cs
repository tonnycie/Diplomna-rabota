using Pero.Domain.Identity;

namespace Pero.UnitTests.Identity;

/// <summary>
/// Правилата за потребителското име (решение 5): проверката на знаците,
/// извеждането от имейл (същото правило като миграцията) и наставката при
/// сблъсък.
/// </summary>
public class UsernamesTests
{
    [Theory]
    [InlineData("ana")]
    [InlineData("ana.ivanova_77")]
    [InlineData("a-b")]
    [InlineData("123456789012345678901234567890")] // точно 30
    public void Validnite_imena_minavat(string ime) =>
        Assert.True(Usernames.EValidno(ime));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")] // под 3
    [InlineData("1234567890123456789012345678901")] // 31
    [InlineData("Ana")] // главна буква
    [InlineData("ana@pero.bg")] // @ е знакът за имейл
    [InlineData("ана")] // кирилица
    [InlineData("ana ivanova")] // интервал
    public void Nevalidnite_imena_se_otkazvat(string? ime) =>
        Assert.False(Usernames.EValidno(ime));

    [Theory]
    [InlineData("ana@pero.bg", "ana")]
    [InlineData("Ana.Ivanova@pero.bg", "ana.ivanova")]
    [InlineData("ana+spam@pero.bg", "ana-spam")] // непозволеният знак става -
    [InlineData("Иван@pero.bg", "----")] // кирилицата няма латински образ
    [InlineData("a@pero.bg", "a00")] // под 3 се допълва
    [InlineData("bez-imeyl-znak", "bez-imeyl-znak")] // без @ — целият низ
    public void Imeto_se_izvezhda_ot_imeyla(string imeyl, string ochakvano) =>
        Assert.Equal(ochakvano, Usernames.OtImeyl(imeyl));

    [Fact]
    public void Prazna_mestna_chast_dava_rezervno_ime() =>
        Assert.Equal("potrebitel", Usernames.OtImeyl("@pero.bg"));

    [Fact]
    public void Dalgata_mestna_chast_se_reje_do_30()
    {
        var ime = Usernames.OtImeyl(new string('a', 40) + "@pero.bg");

        Assert.Equal(30, ime.Length);
        Assert.True(Usernames.EValidno(ime));
    }

    [Theory]
    [InlineData("ana", 2, "ana2")]
    [InlineData("ana", 10, "ana10")]
    public void Nastavkata_se_dobavya(string osnova, int nomer, string ochakvano) =>
        Assert.Equal(ochakvano, Usernames.SNastavka(osnova, nomer));

    [Fact]
    public void Nastavkata_ne_nadhvarlya_tavana()
    {
        var osnova = new string('a', 30);

        var sNastavka = Usernames.SNastavka(osnova, 12);

        Assert.Equal(30, sNastavka.Length);
        Assert.EndsWith("12", sNastavka, StringComparison.Ordinal);
        Assert.True(Usernames.EValidno(sNastavka));
    }

    /// <summary>Изведеното име винаги е валидно — това пази миграцията.</summary>
    [Theory]
    [InlineData("x@y.z")]
    [InlineData("много.странен+адрес@pero.bg")]
    [InlineData("UPPER.CASE@pero.bg")]
    [InlineData("___@pero.bg")]
    public void Izvedenoto_ime_vinagi_e_validno(string imeyl) =>
        Assert.True(Usernames.EValidno(Usernames.OtImeyl(imeyl)));
}
