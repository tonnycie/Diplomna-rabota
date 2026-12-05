using Pero.Application.Audit;

namespace Pero.UnitTests.Audit;

public class AuditQueryValidatorTests
{
    private readonly AuditQueryValidator _validator = new();

    [Fact]
    public void Podrazbiranata_zayavka_minava()
    {
        // Празен адрес /api/audit трябва да работи — без филтри, първа
        // страница. Ако подразбирането не минава валидацията, крайната
        // точка е неизползваема без параметри.
        var rezultat = _validator.Validate(new AuditQuery());

        Assert.True(rezultat.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Stranica_pod_edno_ne_minava(int stranica)
    {
        var rezultat = _validator.Validate(new AuditQuery { Page = stranica });

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(AuditQuery.Page));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    [InlineData(1_000_000)]
    public void Razmer_izvan_granicite_ne_minava(int razmer)
    {
        var rezultat = _validator.Validate(new AuditQuery { PageSize = razmer });

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(AuditQuery.PageSize));
    }

    [Fact]
    public void Nachalna_data_sled_kraynata_ne_minava()
    {
        var rezultat = _validator.Validate(new AuditQuery
        {
            From = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            To = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
        });

        Assert.False(rezultat.IsValid);
    }

    [Fact]
    public void Edna_data_bez_drugata_minava()
    {
        // „От първи декември насетне“ е пълноправен филтър.
        var samoOt = _validator.Validate(new AuditQuery
        {
            From = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        });

        var samoDo = _validator.Validate(new AuditQuery
        {
            To = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        });

        Assert.True(samoOt.IsValid);
        Assert.True(samoDo.IsValid);
    }

    [Fact]
    public void Ednakvi_dati_minavat()
    {
        // Границата е включваща: „точно този миг“ не е грешка.
        var mig = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        var rezultat = _validator.Validate(new AuditQuery { From = mig, To = mig });

        Assert.True(rezultat.IsValid);
    }

    [Fact]
    public void Prekaleno_dalgo_deystvie_ne_minava()
    {
        var rezultat = _validator.Validate(new AuditQuery
        {
            Action = new string('a', 65),
        });

        Assert.Contains(rezultat.Errors, g => g.PropertyName == nameof(AuditQuery.Action));
    }
}
