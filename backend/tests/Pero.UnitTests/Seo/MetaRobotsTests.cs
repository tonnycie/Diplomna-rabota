using Pero.Domain.Seo;

namespace Pero.UnitTests.Seo;

public class MetaRobotsTests
{
    [Fact]
    public void Publikuvana_nefiltrirana_stranica_se_indeksira()
    {
        var stoynost = MetaRobots.Reshi(new SeoRobotsFacts(
            Published: true, Filtered: false, IndexDrafts: false, IndexFiltered: false));

        Assert.Equal(MetaRobots.IndexFollow, stoynost);
    }

    [Fact]
    public void Filtriranata_stranica_e_noindex_no_vrazkite_se_sledvat()
    {
        // Google, насока за фасетна навигация: вариантите на един списък не се
        // индексират, но страницата пак е път към продуктите.
        var stoynost = MetaRobots.Reshi(new SeoRobotsFacts(
            Published: true, Filtered: true, IndexDrafts: false, IndexFiltered: false));

        Assert.Equal(MetaRobots.NoIndexFollow, stoynost);
    }

    [Fact]
    public void Chernovata_e_noindex_i_nofollow()
    {
        // В черновата няма какво да се обхожда.
        var stoynost = MetaRobots.Reshi(new SeoRobotsFacts(
            Published: false, Filtered: false, IndexDrafts: false, IndexFiltered: false));

        Assert.Equal(MetaRobots.NoIndexNoFollow, stoynost);
    }

    [Fact]
    public void Predpazitelite_se_izklyuchvat_izrichno()
    {
        var chernova = MetaRobots.Reshi(new SeoRobotsFacts(
            Published: false, Filtered: false, IndexDrafts: true, IndexFiltered: false));

        var filtrirana = MetaRobots.Reshi(new SeoRobotsFacts(
            Published: true, Filtered: true, IndexDrafts: false, IndexFiltered: true));

        Assert.Equal(MetaRobots.IndexFollow, chernova);
        Assert.Equal(MetaRobots.IndexFollow, filtrirana);
    }

    [Fact]
    public void Chernovata_tezhi_poveche_ot_filtara()
    {
        var stoynost = MetaRobots.Reshi(new SeoRobotsFacts(
            Published: false, Filtered: true, IndexDrafts: false, IndexFiltered: true));

        Assert.Equal(MetaRobots.NoIndexNoFollow, stoynost);
    }
}
