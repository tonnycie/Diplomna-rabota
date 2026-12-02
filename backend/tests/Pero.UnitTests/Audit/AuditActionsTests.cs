using Pero.Domain.Audit;

namespace Pero.UnitTests.Audit;

public class AuditActionsTests
{
    [Fact]
    public void Izrichnite_deystviya_nyamat_povtoreniya()
    {
        // Две действия с едно име правят филтъра безполезен: „покажи ми
        // неуспешните входове“ започва да връща и нещо друго.
        Assert.Equal(
            AuditActions.Explicit.Length,
            AuditActions.Explicit.Distinct().Count());
    }

    [Fact]
    public void Vsyako_izrichno_deystvie_e_s_prostranstvo_i_tochka()
    {
        // Схемата е „пространство.действие“. Без пространството „login“ и
        // „created“ се смесват с автоматичните записи на ентити.
        Assert.All(AuditActions.Explicit, deystvie =>
        {
            Assert.StartsWith("auth.", deystvie, StringComparison.Ordinal);
            Assert.Equal(1, deystvie.Count(znak => znak == '.'));
        });
    }

    [Fact]
    public void Imenata_vlizat_v_kolonata()
    {
        // AuditLogs.Action е nvarchar(64). По-дълго име хвърля при запис —
        // и то точно в момента, в който трябва да се запише нещо важно.
        Assert.All(AuditActions.Explicit, deystvie =>
            Assert.InRange(deystvie.Length, 1, 64));
    }

    [Theory]
    [InlineData("user", AuditActions.Created, "user.created")]
    [InlineData("user", AuditActions.Updated, "user.updated")]
    [InlineData("product", AuditActions.Deleted, "product.deleted")]
    public void For_slepva_vida_i_promyanata(string vid, string promyana, string ochakvano)
    {
        Assert.Equal(ochakvano, AuditActions.For(vid, promyana));
    }

    [Fact]
    public void Nastavkite_ne_sa_s_tochka()
    {
        // For слепва с точка. Наставка, която вече носи точка, би дала
        // „user..created“.
        Assert.DoesNotContain('.', AuditActions.Created);
        Assert.DoesNotContain('.', AuditActions.Updated);
        Assert.DoesNotContain('.', AuditActions.Deleted);
    }
}
