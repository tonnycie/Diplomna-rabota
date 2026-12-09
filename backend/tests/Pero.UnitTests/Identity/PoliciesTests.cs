using System.Reflection;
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
    public void Vsyaka_konstanta_na_politika_e_v_All()
    {
        // Четеното по отражение, а не ръчен списък. Предишната версия на
        // този тест закова „точно четири политики“ и падна при добавянето
        // на петата — тоест падна, без да е открила грешка. А грешката,
        // която ръчният списък НЕ хваща, е тъкмо обратната: нова константа,
        // забравена и в списъка на теста, и в `All`.
        var konstanti = typeof(Policies)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(pole => pole.IsLiteral && pole.FieldType == typeof(string))
            .Select(pole => (string)pole.GetRawConstantValue()!)
            .ToArray();

        Assert.NotEmpty(konstanti);
        Assert.All(konstanti, politika => Assert.Contains(politika, Policies.All));
    }

    [Fact]
    public void All_i_RolesByPolicy_ne_se_razminavat()
    {
        // `All` захранва /api/auth/permissions, `RolesByPolicy` захранва
        // регистрацията в Program.cs. Разминаване значи политика, която
        // пази, но панелът не знае за нея — или обратното.
        Assert.Equal(
            Policies.All.OrderBy(politika => politika, StringComparer.Ordinal),
            Policies.RolesByPolicy.Keys.OrderBy(politika => politika, StringComparer.Ordinal));
    }

    [Fact]
    public void Staff_e_obedinenieto_na_katalog_i_sadarzhanie()
    {
        // Решението от Етап 2, преименувано в Етап 5 (Р38): едни и същи
        // неща искат и двете страни. Проверява се обединението, не
        // изброяване на трите роли — ако утре „каталог“ или „съдържание“
        // смени ролите си, „служител“ трябва да го последва, иначе някой
        // губи достъп тихо.
        var ochakvani = Policies.RolesByPolicy[Policies.Catalog]
            .Union(Policies.RolesByPolicy[Policies.Content], StringComparer.Ordinal)
            .OrderBy(rolya => rolya, StringComparer.Ordinal);

        var deystvitelni = Policies.RolesByPolicy[Policies.Staff]
            .OrderBy(rolya => rolya, StringComparer.Ordinal);

        Assert.Equal(ochakvani, deystvitelni);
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
        // „Редактор (само съдържание)“ по т. 1.1. „Служител“ е изключението
        // и то е нарочно: блог статията иска снимки и сочи към категория.
        // Затова `Staff` не е в този списък, а всяка промяна — изтриването
        // на файл включително — остава под „каталог“.
        Assert.DoesNotContain(Roles.Editor, Policies.RolesByPolicy[Policies.Catalog]);
        Assert.DoesNotContain(Roles.Editor, Policies.RolesByPolicy[Policies.Orders]);
        Assert.DoesNotContain(Roles.Editor, Policies.RolesByPolicy[Policies.Admin]);
        Assert.Contains(Roles.Editor, Policies.RolesByPolicy[Policies.Staff]);
    }

    [Fact]
    public void Upravitelyat_nyama_dostap_do_sadarzhanie_i_admin()
    {
        // „Управител на магазина (продукти и поръчки)“ по т. 1.1.
        Assert.DoesNotContain(Roles.Manager, Policies.RolesByPolicy[Policies.Content]);
        Assert.DoesNotContain(Roles.Manager, Policies.RolesByPolicy[Policies.Admin]);
        Assert.Contains(Roles.Manager, Policies.RolesByPolicy[Policies.Staff]);
    }
}
