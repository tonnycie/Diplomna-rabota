using Pero.Domain.Settings;

namespace Pero.UnitTests.Settings;

/// <summary>
/// Връзката за проследяване се СГЛОБЯВА от шаблон (Р154), не се вика API.
///
/// Предметът на тези тестове е кога връзка НЕ се дава: адрес, който води до
/// началната страница на куриера, е по-лош от липсваща връзка, защото клиентът
/// го натиска и не научава нищо.
/// </summary>
public class ProsledyavaneTests
{
    private const string Shablon = "https://kurier.test/track/{number}";

    [Fact]
    public void Nomerat_vliza_v_shablona()
    {
        var vrazka = ShopSettingKeys.Prosledyavane(Shablon, "AB123456789");

        Assert.Equal("https://kurier.test/track/AB123456789", vrazka);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Bez_shablon_nyama_vrazka(string? shablon)
    {
        Assert.Null(ShopSettingKeys.Prosledyavane(shablon, "AB123456789"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Bez_nomer_nyama_vrazka(string? nomer)
    {
        Assert.Null(ShopSettingKeys.Prosledyavane(Shablon, nomer));
    }

    /// <summary>
    /// Шаблон без мястото за номера е най-коварният случай: той е валиден
    /// адрес и би дал връзка, която не казва нищо за ТАЗИ пратка.
    /// </summary>
    [Fact]
    public void Shablon_bez_myasto_za_nomera_nyama_vrazka()
    {
        Assert.Null(ShopSettingKeys.Prosledyavane("https://kurier.test/track", "AB123456789"));
    }

    [Fact]
    public void Nomerat_se_pochistva_i_kodira()
    {
        var vrazka = ShopSettingKeys.Prosledyavane(Shablon, "  AB 123  ");

        Assert.Equal("https://kurier.test/track/AB%20123", vrazka);
    }

    [Fact]
    public void Myastoto_za_nomera_se_smenya_i_na_dve_mesta()
    {
        var vrazka = ShopSettingKeys.Prosledyavane(
            "https://kurier.test/{number}/status?ref={number}",
            "X9");

        Assert.Equal("https://kurier.test/X9/status?ref=X9", vrazka);
    }
}
