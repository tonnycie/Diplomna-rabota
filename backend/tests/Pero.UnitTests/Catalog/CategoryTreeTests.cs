using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Пътищата в дървото. Грешка тук прави дърво, което обхождането не може да
/// напусне — а то се обхожда при всяка заявка към каталога, значи грешката
/// излиза като увиснала страница, не като изключение.
/// </summary>
public class CategoryTreeTests
{
    private static readonly Guid Koren = Guid.Parse("01932f4c-1234-7abc-8def-0123456789ab");
    private static readonly Guid Dete = Guid.Parse("01932f4c-5678-7abc-8def-0123456789ab");
    private static readonly Guid Vnuk = Guid.Parse("01932f4c-9abc-7abc-8def-0123456789ab");

    private const string PatKoren = "/01932f4c12347abc8def0123456789ab/";
    private const string PatDete = "/01932f4c12347abc8def0123456789ab/01932f4c56787abc8def0123456789ab/";

    [Fact]
    public void Korenat_poluchava_pat_s_edno_id()
    {
        Assert.Equal(PatKoren, CategoryTree.BuildPath(null, Koren));
        Assert.Equal(PatKoren, CategoryTree.BuildPath(string.Empty, Koren));
    }

    [Fact]
    public void Deteto_dobavya_svoeto_id_kam_patya_na_roditelya()
    {
        Assert.Equal(PatDete, CategoryTree.BuildPath(PatKoren, Dete));
    }

    [Fact]
    public void Prazno_id_e_greshka()
    {
        Assert.Throws<ArgumentException>(() => CategoryTree.BuildPath(PatKoren, Guid.Empty));
    }

    [Theory]
    [InlineData("01932f4c12347abc8def0123456789ab/")]
    [InlineData("/01932f4c12347abc8def0123456789ab")]
    [InlineData("bez-cherti")]
    public void Pat_bez_cherti_v_dvata_kraya_e_greshka(string loshPat)
    {
        Assert.Throws<ArgumentException>(() => CategoryTree.BuildPath(loshPat, Dete));
    }

    [Fact]
    public void Dalbochinata_se_chete_ot_patya()
    {
        Assert.Equal(0, CategoryTree.DepthOf(PatKoren));
        Assert.Equal(1, CategoryTree.DepthOf(PatDete));
        Assert.Equal(2, CategoryTree.DepthOf(CategoryTree.BuildPath(PatDete, Vnuk)));
    }

    [Fact]
    public void Idtata_po_patya_sa_ot_korena_nadolu()
    {
        var idta = CategoryTree.IdsInPath(PatDete);

        // Редът е важен: оттук се строят трохите, а те вървят от корена към
        // текущата страница.
        Assert.Equal([Koren, Dete], idta);
    }

    [Fact]
    public void Pat_s_neshto_koeto_ne_e_id_e_greshka()
    {
        Assert.Throws<ArgumentException>(() => CategoryTree.IdsInPath("/ne-sam-id/"));
    }

    [Fact]
    public void Vazel_e_v_svoeto_poddarvo()
    {
        // Включително самият той: при преместване това значи „не можеш да
        // станеш свое собствено дете“.
        Assert.True(CategoryTree.IsInSubtree(PatKoren, PatKoren));
        Assert.True(CategoryTree.IsInSubtree(PatDete, PatKoren));
        Assert.False(CategoryTree.IsInSubtree(PatKoren, PatDete));
    }

    [Fact]
    public void Sasedniyat_vazel_ne_e_naslednik()
    {
        // Това е капанът, заради който пътят свършва с черта. Без нея
        // `/ab/` би изглеждал като предшественик на `/abc/` — съвсем друг
        // възел, чието ид просто започва със същите знаци.
        const string kratak = "/ab/";
        const string dalag = "/abc/";

        Assert.False(CategoryTree.IsInSubtree(dalag, kratak));
    }

    [Fact]
    public void Premestvaneto_presmyata_patya_na_celiya_poddarv()
    {
        var patVnuk = CategoryTree.BuildPath(PatDete, Vnuk);
        var novRoditel = "/01932f4cffff7abc8def0123456789ab/";
        var novPatDete = CategoryTree.BuildPath(novRoditel, Dete);

        var rezultat = CategoryTree.Rebase(patVnuk, PatDete, novPatDete);

        // Внукът запазва мястото си под детето, но цялата клонка вече виси
        // от новия родител.
        Assert.StartsWith(novPatDete, rezultat, StringComparison.Ordinal);
        Assert.EndsWith($"{Vnuk:N}/", rezultat, StringComparison.Ordinal);
        Assert.Equal(2, CategoryTree.DepthOf(rezultat));
    }

    [Fact]
    public void Rebase_na_chuzhd_pat_e_greshka()
    {
        Assert.Throws<ArgumentException>(
            () => CategoryTree.Rebase(PatKoren, PatDete, "/01932f4cffff7abc8def0123456789ab/"));
    }

    [Fact]
    public void Tavanat_na_dalbochinata_e_shest()
    {
        // Не технически лимит, а предпазител: дърво от повече нива значи, че
        // някой прави атрибути като категории.
        Assert.Equal(6, CategoryTree.MaxDepth);
    }
}
