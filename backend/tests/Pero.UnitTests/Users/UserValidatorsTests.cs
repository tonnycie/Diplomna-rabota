using Pero.Application.Users;
using Pero.Domain.Common;

namespace Pero.UnitTests.Users;

public class UserQueryValidatorTests
{
    private readonly UserQueryValidator _validator = new();

    [Fact]
    public void Prazna_zayavka_minava()
    {
        // /api/users без параметри трябва да работи — първа страница, без
        // филтри. Ако подразбирането не минава, крайната точка е неизползваема.
        Assert.True(_validator.Validate(new UserQuery()).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Stranica_pod_edno_ne_minava(int stranica)
    {
        var rezultat = _validator.Validate(new UserQuery { Page = stranica });

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(UserQuery.Page));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void Razmer_izvan_granicite_ne_minava(int razmer)
    {
        var rezultat = _validator.Validate(new UserQuery { PageSize = razmer });

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(UserQuery.PageSize));
    }

    [Fact]
    public void Poznata_rolya_vav_filtara_minava()
    {
        Assert.All(Roles.All, rolya =>
            Assert.True(_validator.Validate(new UserQuery { Role = rolya }).IsValid));
    }

    /// <summary>
    /// Ролите са редове в базата (решение 8) и валидаторът не държи списък:
    /// всяка стойност минава, а непознатата просто дава празен списък.
    /// Филтърът в панела идва от броячите, които пращат само съществуващи.
    /// </summary>
    [Theory]
    [InlineData("Boss")]
    [InlineData("администратор")]
    public void Vsyaka_rolya_vav_filtara_minava(string rolya)
    {
        var rezultat = _validator.Validate(new UserQuery { Role = rolya });

        Assert.True(rezultat.IsValid);
    }

    [Fact]
    public void Prazna_rolya_se_tretira_kato_bez_filtar()
    {
        Assert.True(_validator.Validate(new UserQuery { Role = "" }).IsValid);
        Assert.True(_validator.Validate(new UserQuery { Role = "   " }).IsValid);
    }

    [Fact]
    public void Prekaleno_dalgo_tarsene_ne_minava()
    {
        var rezultat = _validator.Validate(new UserQuery { Search = new string('a', 257) });

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(UserQuery.Search));
    }
}

public class CreateUserRequestValidatorTests
{
    private readonly CreateUserRequestValidator _validator = new();

    private static CreateUserRequest Zayavka(
        string imeyl = "nov@pero.bg",
        string rolya = "Редактор") =>
        new() { Email = imeyl, Role = rolya };

    [Fact]
    public void Validna_zayavka_minava()
    {
        Assert.True(_validator.Validate(Zayavka(rolya: Roles.Editor)).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nyama-kucheto")]
    [InlineData("@pero.bg")]
    public void Nevaliden_imeyl_ne_minava(string imeyl)
    {
        var rezultat = _validator.Validate(Zayavka(imeyl, Roles.Editor));

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(CreateUserRequest.Email));
    }

    [Fact]
    public void Prazna_rolya_ne_minava()
    {
        var rezultat = _validator.Validate(Zayavka(rolya: ""));

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(CreateUserRequest.Role));
    }

    /// <summary>
    /// Дали ролята съществува, казва базата — проверката е в UserService
    /// (решение 8). Валидаторът пази само празното.
    /// </summary>
    [Fact]
    public void Vsyako_ime_na_rolya_minava_prez_validatora()
    {
        Assert.True(_validator.Validate(Zayavka(rolya: "Boss")).IsValid);
    }

    [Fact]
    public void Nyama_pole_za_parola()
    {
        // Решение Р9 в типа, не само в услугата: щом полето не съществува,
        // администраторът не може да зададе парола дори по погрешка.
        Assert.DoesNotContain(
            "Password",
            typeof(CreateUserRequest).GetProperties().Select(svoystvo => svoystvo.Name));
    }
}

public class UpdateUserRequestValidatorTests
{
    private readonly UpdateUserRequestValidator _validator = new();

    private static UpdateUserRequest Zayavka(
        string rolya,
        string? firstName = "Иван",
        string? lastName = "Петров") =>
        new() { Role = rolya, FirstName = firstName, LastName = lastName };

    [Fact]
    public void Validna_zayavka_minava()
    {
        Assert.True(_validator.Validate(Zayavka(Roles.Manager)).IsValid);
    }

    [Fact]
    public void Prazna_rolya_ne_minava()
    {
        // Ролята не е по избор: заявка без нея би оставила потребителя с
        // каквото е имал, а формата твърди, че го е променила.
        var rezultat = _validator.Validate(Zayavka(""));

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(UpdateUserRequest.Role));
    }

    /// <summary>Като при създаването: съществуването проверява услугата.</summary>
    [Fact]
    public void Vsyako_ime_na_rolya_minava_prez_validatora()
    {
        Assert.True(_validator.Validate(Zayavka("Boss")).IsValid);
    }

    [Fact]
    public void Vsyaka_ot_trite_roli_minava()
    {
        Assert.All(Roles.All, rolya => Assert.True(_validator.Validate(Zayavka(rolya)).IsValid));
    }

    [Fact]
    public void Prazni_imena_minavat()
    {
        // Имената са по избор — потребител само с имейл е допустим.
        Assert.True(_validator.Validate(Zayavka(Roles.Editor, null, null)).IsValid);
    }

    [Theory]
    [InlineData(101, 1)]
    [InlineData(1, 101)]
    public void Prekaleno_dalgo_ime_ne_minava(int dalzhinaNaImeto, int dalzhinaNaFamiliyata)
    {
        var rezultat = _validator.Validate(Zayavka(
            Roles.Editor,
            new string('a', dalzhinaNaImeto),
            new string('b', dalzhinaNaFamiliyata)));

        Assert.False(rezultat.IsValid);
    }
}
