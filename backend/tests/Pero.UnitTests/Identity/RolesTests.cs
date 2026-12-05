using Pero.Domain.Common;

namespace Pero.UnitTests.Identity;

/// <summary>
/// `Roles.All` се подава на сеедъра, а константите — на `[Authorize]`.
/// Разминаване между двете значи роля, която съществува в кода, но не и в
/// базата: `[Authorize(Roles = ...)]` с нея не пуска никого и не дава грешка
/// при компилация. Оттук нататък разминаването пада на теста.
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
        Assert.All(Roles.All, role => Assert.False(string.IsNullOrWhiteSpace(role)));
    }
}