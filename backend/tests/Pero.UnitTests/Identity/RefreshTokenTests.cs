using Pero.Domain.Identity;

namespace Pero.UnitTests.Identity;

/// <summary>
/// Правилото „този токен използваем ли е“ живее в домейна, не в AuthService.
/// Затова и тестът е тук — без база, без Identity, без часовник на системата:
/// времето влиза като аргумент, което прави теста повторим.
/// </summary>
public class RefreshTokenTests
{
    private static readonly DateTimeOffset Sega = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static RefreshToken Token(DateTimeOffset iztichaNa) => new()
    {
        UserId = Guid.CreateVersion7(),
        TokenHash = "hash",
        CreatedAt = Sega.AddDays(-1),
        ExpiresAt = iztichaNa,
    };

    [Fact]
    public void Nov_token_e_izpolzvaem()
    {
        var token = Token(Sega.AddDays(14));

        Assert.False(token.IsRevoked);
        Assert.False(token.IsExpired(Sega));
        Assert.True(token.IsUsable(Sega));
    }

    [Fact]
    public void Iztekal_token_ne_e_izpolzvaem()
    {
        var token = Token(Sega.AddMinutes(-1));

        Assert.True(token.IsExpired(Sega));
        Assert.False(token.IsUsable(Sega));
    }

    [Fact]
    public void Token_s_iztichane_tochno_sega_veche_e_iztekal()
    {
        // Границата е нарочно затворена: ExpiresAt <= now значи изтекъл.
        // Отворена граница оставя един миг, в който токенът е и жив, и мъртъв.
        var token = Token(Sega);

        Assert.True(token.IsExpired(Sega));
        Assert.False(token.IsUsable(Sega));
    }

    [Fact]
    public void Otmenen_token_ne_e_izpolzvaem_dori_da_ne_e_iztekal()
    {
        // Това е носещата проверка за ротацията: при повторна употреба
        // AuthService отменя цялата верига и всичко в нея трябва да падне
        // веднага, независимо че датата на изтичане е още далеч.
        var token = Token(Sega.AddDays(14));
        token.RevokedAt = Sega.AddMinutes(-5);

        Assert.True(token.IsRevoked);
        Assert.False(token.IsExpired(Sega));
        Assert.False(token.IsUsable(Sega));
    }

    [Fact]
    public void Id_se_generira_sam()
    {
        var parvi = new RefreshToken();
        var vtori = new RefreshToken();

        Assert.NotEqual(Guid.Empty, parvi.Id);
        Assert.NotEqual(Guid.Empty, vtori.Id);
        Assert.NotEqual(parvi.Id, vtori.Id);
    }
}