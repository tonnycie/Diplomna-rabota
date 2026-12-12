using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class VariantAxisKeyTests
{
    private static readonly Guid Pero = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Cvyat = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid F = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid M = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid Cheren = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [Fact]
    public void Edno_i_sashto_sachetanie_v_razlichen_red_dava_edin_podpis()
    {
        var parvi = VariantAxisKey.Build([(Pero, F), (Cvyat, Cheren)]);
        var vtori = VariantAxisKey.Build([(Cvyat, Cheren), (Pero, F)]);

        // Точно това пази уникалният индекс: панелът праща осите в реда, в
        // който редакторът ги е натиснал, а подписът не бива да зависи от него.
        Assert.Equal(parvi, vtori);
    }

    [Fact]
    public void Razlichna_stoynost_dava_drug_podpis()
    {
        var sF = VariantAxisKey.Build([(Pero, F), (Cvyat, Cheren)]);
        var sM = VariantAxisKey.Build([(Pero, M), (Cvyat, Cheren)]);

        Assert.NotEqual(sF, sM);
    }

    [Fact]
    public void Bez_osi_podpisat_e_prazen()
    {
        // Продукт без оси — бутилка мастило. Празният подпис е законна
        // стойност и уникалният индекс пази точно него: втори такъв вариант
        // би се ударил в същия ред.
        Assert.Equal(string.Empty, VariantAxisKey.Build([]));
        Assert.Equal(0, VariantAxisKey.CountAxes(string.Empty));
    }

    [Fact]
    public void Edna_os_se_chete_kato_edna()
    {
        var podpis = VariantAxisKey.Build([(Pero, F)]);

        Assert.Equal(1, VariantAxisKey.CountAxes(podpis));
    }

    [Fact]
    public void Chetirite_osi_se_pobirat_pod_tavana_za_indeks()
    {
        var osi = Enumerable.Range(0, VariantAxisKey.MaxAxes)
            .Select(nomer => (Guid.NewGuid(), Guid.NewGuid()))
            .ToList();

        var podpis = VariantAxisKey.Build(osi);

        // 450 знака е таванът за индексирана колона в SQL Server. Таванът на
        // осите съществува и за да държи подписа под него — твърдението тук е
        // за това, не за дължината на един guid.
        Assert.Equal(VariantAxisKey.MaxAxes, VariantAxisKey.CountAxes(podpis));
        Assert.True(podpis.Length <= 450, "podpisat e " + podpis.Length + " znaka");
    }

    [Fact]
    public void Podpisat_ne_zavisi_ot_golemite_bukvi_v_ida()
    {
        // `ToString("N")` връща малки букви, а guid-ът може да дойде изписан
        // с главни. Подписът трябва да е един и същ, инак две записвания на
        // едно съчетание минават покрай индекса.
        var podpis = VariantAxisKey.Build([(Pero, F)]);

        Assert.Equal(podpis.ToLowerInvariant(), podpis);
    }
}
