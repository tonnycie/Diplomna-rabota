using Pero.Domain.Common;

namespace Pero.UnitTests.Identity;

/// <summary>
/// Политиките се регистрират от `Policies.RolesByPolicy`. Грешка в тази
/// таблица не се вижда нито при компилация, нито при стартиране: политика
/// без роли просто не пуска никого, а подсказано име на роля не пуска онзи,
/// който трябва. Затова проверките са тук.
/// </summary>
public class PoliciesTests
{
    [Fact]
    public void All_sadarzha_tochno_chetirite_politiki()
    {
        Assert.Equal(4, Policies.All.Length);
        Assert.Contains(Policies.Admin, Policies.All);
        Assert.Contains(Policies.Catalog, Policies.All);
        Assert.Contains(Policies.Orders, Policies.All);
        Assert.Contains(Policies.Content, Policies.All);
    }

    [Fact]
    public void Vsyaka_politika_ot_All_ima_zapis_s_poneje_edna_rolya()
    {
        Assert.All(Policies.All, politika =>
        {
            Assert.True(
                Policies.RolesByPolicy.ContainsKey(politika),
                $"Политиката {politika} няма запис в RolesByPolicy.");

            Assert.NotEmpty(Policies.RolesByPolicy[politika]);
        });
    }

    [Fact]
    public void Tablicata_ne_sadarzha_politika_izvan_All()
    {
        // Политика в таблицата, но не в All, се регистрира и пази — обаче
        // /api/auth/permissions никога не я споменава, значи панелът не знае
        // за нея и потребителят вижда 403 без обяснение.
        Assert.All(Policies.RolesByPolicy.Keys, politika =>
            Assert.Contains(politika, Policies.All));
    }

    [Fact]
    public void Vsyaka_posochena_rolya_sashtestvuva()
    {
        // Печатна грешка в име на роля дава политика, която никой не
        // удовлетворява: Identity не се оплаква за непозната роля, просто
        // не я намира у никого.
        Assert.All(Policies.RolesByPolicy.Values, roli =>
            Assert.All(roli, rolya => Assert.Contains(rolya, Roles.All)));
    }

    [Fact]
    public void Administratorat_udovletvoryava_vsichki_politiki()
    {
        // „Администратор (пълен достъп)“ по т. 1.1 от документа с
        // функционалности. Нова политика, която го изпусне, му отнема тъкмо
        // това, което го прави администратор.
        Assert.All(Policies.All, politika =>
            Assert.Contains(Roles.Administrator, Policies.RolesByPolicy[politika]));
    }

    [Fact]
    public void Admin_e_samo_za_administratora()
    {
        var roli = Policies.RolesByPolicy[Policies.Admin];

        Assert.Single(roli);
        Assert.Equal(Roles.Administrator, roli[0]);
    }

    [Fact]
    public void Redaktorat_nyama_dostap_do_katalog_i_porachki()
    {
        // „Редактор (само съдържание)“ по т. 1.1.
        Assert.DoesNotContain(Roles.Editor, Policies.RolesByPolicy[Policies.Catalog]);
        Assert.DoesNotContain(Roles.Editor, Policies.RolesByPolicy[Policies.Orders]);
        Assert.DoesNotContain(Roles.Editor, Policies.RolesByPolicy[Policies.Admin]);
    }

    [Fact]
    public void Upravitelyat_nyama_dostap_do_sadarzhanie_i_admin()
    {
        // „Управител на магазина (продукти и поръчки)“ по т. 1.1.
        Assert.DoesNotContain(Roles.Manager, Policies.RolesByPolicy[Policies.Content]);
        Assert.DoesNotContain(Roles.Manager, Policies.RolesByPolicy[Policies.Admin]);
    }
}
