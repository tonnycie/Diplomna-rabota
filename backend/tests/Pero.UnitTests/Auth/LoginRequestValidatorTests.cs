using Pero.Application.Auth;

namespace Pero.UnitTests.Auth;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    private static LoginRequest Zayavka(string email, string parola) =>
        new() { Email = email, Password = parola };

    [Fact]
    public void Validen_vhod_minava()
    {
        var rezultat = _validator.Validate(Zayavka("admin@pero.bg", "Test-Parola-123"));

        Assert.True(rezultat.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Prazen_imeyl_ne_minava(string email)
    {
        var rezultat = _validator.Validate(Zayavka(email, "Test-Parola-123"));

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(LoginRequest.Email));
    }

    /// <summary>
    /// Полето приема и потребителско име (решение 5), затова форматът на
    /// имейл НЕ се проверява: „nyama-kucheto“ е законно име за вход, а
    /// счупен имейл просто не намира никого и дава неутралния отказ.
    /// </summary>
    [Theory]
    [InlineData("nyama-kucheto")]
    [InlineData("dve@@pero.bg")]
    [InlineData("@pero.bg")]
    public void Potrebitelsko_ime_ili_krivo_napisan_imeyl_minavat(string email)
    {
        var rezultat = _validator.Validate(Zayavka(email, "Test-Parola-123"));

        Assert.True(rezultat.IsValid);
    }

    [Fact]
    public void Prazna_parola_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka("admin@pero.bg", ""));

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(LoginRequest.Password));
    }

    [Fact]
    public void Prekaleno_dalag_imeyl_ne_minava()
    {
        var dalag = new string('a', 250) + "@pero.bg";

        var rezultat = _validator.Validate(Zayavka(dalag, "Test-Parola-123"));

        Assert.False(rezultat.IsValid);
    }

    [Fact]
    public void Validatorat_ne_proveryava_silata_na_parolata()
    {
        // Нарочно. Силата се проверява при ЗАДАВАНЕ на парола, не при вход.
        // Ако формата за вход отхвърляше „123“ като слаба, щеше да отговаря
        // на въпрос, който никой не ѝ е задавал, и да дава на опитващия
        // напосоки обратна връзка преди самата проверка на паролата.
        var rezultat = _validator.Validate(Zayavka("admin@pero.bg", "123"));

        Assert.True(rezultat.IsValid);
    }
}