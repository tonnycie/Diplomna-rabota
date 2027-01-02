using Pero.Application.Auth;

namespace Pero.UnitTests.Auth;

public class ChangePasswordRequestValidatorTests
{
    private readonly ChangePasswordRequestValidator _validator = new();

    private static ChangePasswordRequest Zayavka(string tekushta, string nova) =>
        new() { CurrentPassword = tekushta, NewPassword = nova };

    [Fact]
    public void Validna_zayavka_minava()
    {
        var rezultat = _validator.Validate(Zayavka("Stara-Parola-1", "Nova-Parola-2"));

        Assert.True(rezultat.IsValid);
    }

    [Fact]
    public void Prazna_tekushta_parola_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka("", "Nova-Parola-2"));

        Assert.Contains(
            rezultat.Errors,
            g => g.PropertyName == nameof(ChangePasswordRequest.CurrentPassword));
    }

    [Fact]
    public void Nova_parola_ravna_na_tekushtata_ne_minava()
    {
        // Иначе формата приема смяна, която не сменя нищо, и после известието
        // по имейл твърди, че паролата е сменена.
        var rezultat = _validator.Validate(Zayavka("Edna-i-sashta-1", "Edna-i-sashta-1"));

        Assert.Contains(
            rezultat.Errors,
            g => g.PropertyName == nameof(ChangePasswordRequest.NewPassword));
    }

    [Theory]
    [InlineData("")]
    [InlineData("kratka")]
    [InlineData("devet-zna")]
    public void Prekaleno_kratka_nova_parola_ne_minava(string nova)
    {
        var rezultat = _validator.Validate(Zayavka("Stara-Parola-1", nova));

        Assert.False(rezultat.IsValid);
    }

    [Fact]
    public void Deset_znaka_minavat()
    {
        // Границата е включваща и трябва да съвпада с RequiredLength в
        // AddIdentityCore — иначе валидаторът пуска парола, която Identity
        // после отхвърля, и съобщението идва два пъти.
        var rezultat = _validator.Validate(Zayavka("Stara-Parola-1", "deset-zna1"));

        Assert.True(rezultat.IsValid);
    }

    [Fact]
    public void Prekaleno_dalga_nova_parola_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka("Stara-Parola-1", new string('a', 129)));

        Assert.Contains(
            rezultat.Errors,
            g => g.PropertyName == nameof(ChangePasswordRequest.NewPassword));
    }

    [Fact]
    public void Validatorat_ne_proveryava_silata()
    {
        // Силата е работа на Identity. Ако и двете я проверяваха, правилата
        // живеят на две места и мълчаливо се разминават.
        var rezultat = _validator.Validate(Zayavka("Stara-Parola-1", "samo-malki-bukvi"));

        Assert.True(rezultat.IsValid);
    }
}

public class ForgotPasswordRequestValidatorTests
{
    private readonly ForgotPasswordRequestValidator _validator = new();

    [Fact]
    public void Validen_imeyl_minava()
    {
        var rezultat = _validator.Validate(new ForgotPasswordRequest { Email = "ivan@pero.bg" });

        Assert.True(rezultat.IsValid);
    }

    /// <summary>
    /// Полето приема и потребителско име (решение 14) — само празното се
    /// отказва. Непознатата стойност получава неутралния 204 от услугата.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Praznoto_ne_minava(string imeyl)
    {
        var rezultat = _validator.Validate(new ForgotPasswordRequest { Email = imeyl });

        Assert.False(rezultat.IsValid);
    }

    [Theory]
    [InlineData("nyama-kucheto")]
    [InlineData("@pero.bg")]
    public void Potrebitelsko_ime_minava(string imeyl)
    {
        var rezultat = _validator.Validate(new ForgotPasswordRequest { Email = imeyl });

        Assert.True(rezultat.IsValid);
    }
}

public class ResetPasswordRequestValidatorTests
{
    private readonly ResetPasswordRequestValidator _validator = new();

    private static ResetPasswordRequest Zayavka(
        string imeyl = "ivan@pero.bg",
        string token = "validen-token",
        string nova = "Nova-Parola-2") =>
        new() { Email = imeyl, Token = token, NewPassword = nova };

    [Fact]
    public void Validna_zayavka_minava()
    {
        Assert.True(_validator.Validate(Zayavka()).IsValid);
    }

    [Fact]
    public void Prazen_token_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka(token: ""));

        Assert.Contains(
            rezultat.Errors,
            g => g.PropertyName == nameof(ResetPasswordRequest.Token));
    }

    [Fact]
    public void Prekaleno_dalag_token_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka(token: new string('t', 1025)));

        Assert.Contains(
            rezultat.Errors,
            g => g.PropertyName == nameof(ResetPasswordRequest.Token));
    }

    [Fact]
    public void Kratka_nova_parola_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka(nova: "kratka"));

        Assert.Contains(
            rezultat.Errors,
            g => g.PropertyName == nameof(ResetPasswordRequest.NewPassword));
    }

    [Fact]
    public void Nevaliden_imeyl_ne_minava()
    {
        Assert.False(_validator.Validate(Zayavka(imeyl: "nyama-kucheto")).IsValid);
    }
}
