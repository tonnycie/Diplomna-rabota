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
            Assert.Equal(1, deystvie.Count(znak => znak == '.'));

            var prostranstvo = deystvie[..deystvie.IndexOf('.', StringComparison.Ordinal)];

            // Пространствата: „auth“ за влизане и пароли, „user“ за
            // действия, които администратор прави по чужд профил, и
            // „customer“ за онова, което клиентът прави сам на себе си
            // (Етап 9). Последното е отделно, защото в дневника е важно
            // точно КОЙ е създал профила: администратор с покана или
            // човекът сам, от витрината.
            // Етап 12 добави „order“ — и този тест падна, което е работата му:
            // новото пространство минава през преценка, вместо да се появи
            // мълчешком. „order“ стои отделно от „customer“, защото поръчката
            // преживява профила: тя се прави и без влизане, и остава в
            // дневника дори ако профилът бъде изтрит.
            // Задачата „Експорт/импорт“ добави „product“: експортът е изрично
            // действие върху продуктите (нищо не променя, значи автоматичен
            // запис няма) и стои в пространството на ентитито, както
            // „user.role_changed“ стои при автоматичните „user.*“. „feed“ е
            // пространството на фидовете — ръчното „Генерирай сега“, до
            // автоматичните „feed.created/updated/deleted“.
            // Задачата „Анализи → Приходи“ добави „report“: изтеглената справка
            // не е действие върху ентити, а изнасяне на търговски числа.
            // Задачата „Доставка с карта … данъци“ добави „tax“: настройките
            // „Данъци“ не са ентити с автоматичен запис.
            Assert.True(
                prostranstvo is "auth" or "user" or "customer" or "order" or "product" or "feed" or "report" or "tax",
                $"Непознато пространство „{prostranstvo}“ в „{deystvie}“.");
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
