using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class GalleryRulesTests
{
    private static Guid Id(int nomer) =>
        Guid.Parse($"00000000-0000-0000-0000-00000000000{nomer}");

    private static GalleryShot Snimka(int nomer, ProductImageRole? rolya, int red) =>
        new(Id(nomer), rolya, red);

    /// <summary>
    /// Ролята бие ръчната подредба: редактор, сложил главната снимка трета, е
    /// сгрешил, а страницата не бива да го повтаря пред клиента.
    /// </summary>
    [Fact]
    public void Glavniyat_kadar_e_parvi_dori_pri_po_golyam_red()
    {
        GalleryShot[] snimki =
        [
            Snimka(1, ProductImageRole.Scale, 0),
            Snimka(2, ProductImageRole.Texture, 1),
            Snimka(3, ProductImageRole.Main, 2),
        ];

        var podredeni = GalleryRules.Podredi(snimki);

        Assert.Equal(Id(3), podredeni[0].ImageId);
    }

    [Fact]
    public void Ostanalite_se_podrezhdat_po_svoya_red()
    {
        GalleryShot[] snimki =
        [
            Snimka(1, ProductImageRole.Texture, 2),
            Snimka(2, ProductImageRole.Main, 0),
            Snimka(3, ProductImageRole.Scale, 1),
        ];

        var podredeni = GalleryRules.Podredi(snimki);

        Assert.Equal([Id(2), Id(3), Id(1)], podredeni.Select(snimka => snimka.ImageId));
    }

    [Fact]
    public void Aktivniyat_kadar_e_parviyat_kogato_variantat_nyama_svoy()
    {
        var podredeni = GalleryRules.Podredi([Snimka(1, ProductImageRole.Main, 0), Snimka(2, null, 1)]);

        Assert.Equal(Id(1), GalleryRules.Aktiven(podredeni, naVarianta: null));
    }

    /// <summary>Р77: вариант със своя снимка я показва при избор.</summary>
    [Fact]
    public void Snimkata_na_varianta_bie_parviya_kadar()
    {
        var podredeni = GalleryRules.Podredi([Snimka(1, ProductImageRole.Main, 0), Snimka(2, null, 1)]);

        Assert.Equal(Id(2), GalleryRules.Aktiven(podredeni, naVarianta: Id(2)));
    }

    /// <summary>
    /// Снимка на вариант, която не е в галерията, НЕ пипа галерията: инак
    /// изборът би показал празно място.
    /// </summary>
    [Fact]
    public void Chuzhda_snimka_na_varianta_ne_pipa_galeriyata()
    {
        var podredeni = GalleryRules.Podredi([Snimka(1, ProductImageRole.Main, 0)]);

        Assert.Equal(Id(1), GalleryRules.Aktiven(podredeni, naVarianta: Id(9)));
    }

    [Fact]
    public void Prazna_galeriya_nyama_aktiven_kadar()
    {
        Assert.Null(GalleryRules.Aktiven([], naVarianta: null));
    }

    [Fact]
    public void Pod_shest_snimki_galeriyata_e_malka()
    {
        Assert.True(GalleryRules.Malko(5));
        Assert.False(GalleryRules.Malko(6));
        Assert.False(GalleryRules.Malko(9));
    }

    /// <summary>
    /// „Липсва мащабна референция“ казва на редактора какво да снима;
    /// „4 от 6“ не му казва нищо.
    /// </summary>
    [Fact]
    public void Lipsvashtite_roli_se_izbroyavat_po_ime()
    {
        GalleryShot[] snimki =
        [
            Snimka(1, ProductImageRole.Main, 0),
            Snimka(2, ProductImageRole.Texture, 1),
        ];

        var lipsvat = GalleryRules.LipsvashtiRoli(snimki);

        Assert.Contains(ProductImageRole.Scale, lipsvat);
        Assert.Contains(ProductImageRole.InHand, lipsvat);
        Assert.DoesNotContain(ProductImageRole.Main, lipsvat);
        Assert.DoesNotContain(ProductImageRole.Texture, lipsvat);
    }

    [Fact]
    public void Snimka_bez_rolya_ne_zakriva_rolya()
    {
        var lipsvat = GalleryRules.LipsvashtiRoli([Snimka(1, null, 0)]);

        Assert.Equal(Enum.GetValues<ProductImageRole>().Length, lipsvat.Count);
    }
}
