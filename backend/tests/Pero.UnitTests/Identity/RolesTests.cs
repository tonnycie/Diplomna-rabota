using Pero.Domain.Common;

namespace Pero.UnitTests.Identity;

/// <summary>
/// `Roles.Vsichki` се подава на сеедъра, а константите — на `[Authorize]`.
/// Разминаване между двете значи роля, която съществува в кода, но не и в
/// базата: `[Authorize(Roles = ...)]` с нея не пуска никого и не дава грешка
/// при компилация. Оттук нататък разминаването пада на теста.
///
/// От Етап 9 наборите са два: `All` са СЛУЖЕБНИТЕ роли (онези, които
/// администраторът присвоява), `Vsichki` са всички, които трябва да ги има в
/// базата. Клиентската роля е във втория и НЕ е в първия (Р84) — иначе
/// панелът би могъл да направи клиент управител с един избор от списък.
/// </summary>
public class RolesTests
{
    [Fact]
    public void All_sadarzha_tochno_trite_roli()
    {
        Assert.Equal(3, Roles.All.Length);
        Assert.Contains(Roles.Administrator, Roles.All);
        Assert.Contains(Roles.Manager, Roles.All);
        Assert.Contains(Roles.Editor, Roles.All);
    }

    [Fact]
    public void All_nyama_povtoreniya()
    {
        Assert.Equal(Roles.All.Length, Roles.All.Distinct().Count());
    }

    [Fact]
    public void Imenata_na_rolite_ne_sa_prazni()
    {
        Assert.All(Roles.Vsichki, role => Assert.False(string.IsNullOrWhiteSpace(role)));
    }

    /// <summary>
    /// Клиентската роля е в базата, но НЕ е сред присвоимите (Р84). Този тест
    /// пада в деня, в който някой я добави в `All` „за пълнота“ — и точно
    /// тогава панелът би могъл да направи клиент управител.
    /// </summary>
    [Fact]
    public void Klientskata_rolya_e_v_bazata_no_ne_e_sluzhebna()
    {
        Assert.Contains(Roles.Customer, Roles.Vsichki);
        Assert.DoesNotContain(Roles.Customer, Roles.All);
    }

    [Fact]
    public void Vsichki_e_All_plyus_klienta()
    {
        Assert.Equal(Roles.All.Length + 1, Roles.Vsichki.Length);
        Assert.All(Roles.All, rolya => Assert.Contains(rolya, Roles.Vsichki));
        Assert.Equal(Roles.Vsichki.Length, Roles.Vsichki.Distinct().Count());
    }
}