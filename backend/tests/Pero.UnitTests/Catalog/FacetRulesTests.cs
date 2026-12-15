using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class FacetRulesTests
{
    private static Dictionary<string, IReadOnlyList<string>> Nabor(
        params (string Klyuch, string[] Stoynosti)[] redove) =>
        redove.ToDictionary(
            red => red.Klyuch,
            red => (IReadOnlyList<string>)red.Stoynosti.ToList());

    [Theory]
    [InlineData(AttributeInputKind.Select, true, true, true)]
    [InlineData(AttributeInputKind.MultiSelect, true, true, true)]
    [InlineData(AttributeInputKind.Swatch, true, true, true)]
    [InlineData(AttributeInputKind.Text, true, true, false)]
    [InlineData(AttributeInputKind.Number, true, true, false)]
    [InlineData(AttributeInputKind.Boolean, true, true, false)]
    [InlineData(AttributeInputKind.Select, false, true, false)]
    [InlineData(AttributeInputKind.Select, true, false, false)]
    public void Faset_iska_rechnik_vklyuchen_filtar_i_aktiven_atribut(
        AttributeInputKind vid,
        bool filtruem,
        bool aktiven,
        bool ochakvano)
    {
        Assert.Equal(ochakvano, FacetRules.MozheDaBadeFasets(vid, filtruem, aktiven));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(37, true)]
    public void Opciya_s_nula_savpadeniya_e_neaktivna(int broy, bool ochakvano)
    {
        Assert.Equal(ochakvano, FacetRules.Aktivna(broy));
    }

    /// <summary>
    /// О33: броенето за един тип прилага всички други филтри, но не и своя.
    /// Инак изборът на „черен“ занулява останалите цветове и вторият цвят
    /// става недостижим — деветте стъпки на Baymard.
    /// </summary>
    [Fact]
    public void Broeneto_za_tip_izklyuchva_samo_svoya_klyuch()
    {
        var drugi = FacetRules.DrugiKlyuchove("cvyat", ["cvyat", "material", "debelina"]);

        Assert.Equal(["material", "debelina"], drugi);
    }

    [Fact]
    public void Izklyuchvaneto_na_svoya_klyuch_ne_zavisi_ot_regista()
    {
        var drugi = FacetRules.DrugiKlyuchove("CVYAT", ["cvyat", "material"]);

        Assert.Equal(["material"], drugi);
    }

    [Fact]
    public void Stoynostite_se_razdelyat_sas_zapetaya()
    {
        Assert.Equal(["cheren", "sin"], FacetRules.RazdeliStoynosti("cheren,sin"));
    }

    [Fact]
    public void Prazna_stoynost_dava_prazen_spisak()
    {
        Assert.Empty(FacetRules.RazdeliStoynosti("   "));
        Assert.Empty(FacetRules.RazdeliStoynosti(null));
    }

    [Fact]
    public void Prazni_chasti_i_beli_znaci_padat()
    {
        Assert.Equal(["cheren", "sin"], FacetRules.RazdeliStoynosti(" cheren , , sin ,"));
    }

    [Fact]
    public void Povtorena_stoynost_vliza_vednazh()
    {
        Assert.Equal(["cheren"], FacetRules.RazdeliStoynosti("cheren,CHEREN,cheren"));
    }

    /// <summary>
    /// Адрес с двеста стойности не е посетител. Таванът пази `IN` списъка в
    /// SQL от нарастване по чужда воля.
    /// </summary>
    [Fact]
    public void Stoynostite_imat_tavan()
    {
        var mnogo = string.Join(',', Enumerable.Range(1, 60).Select(nomer => $"s{nomer}"));

        Assert.Equal(FacetRules.MaksimumStoynosti, FacetRules.RazdeliStoynosti(mnogo).Count);
    }

    [Fact]
    public void Rezerviranite_klyuchove_ne_sa_atributi()
    {
        Assert.Contains("page", FacetRules.Rezervirani);
        Assert.Contains("sort", FacetRules.Rezervirani);
        Assert.Contains("q", FacetRules.Rezervirani);
        Assert.Contains("cena", FacetRules.Rezervirani);
    }

    /// <summary>
    /// Критерий 2 на етапа, първата половина: две стойности от един тип
    /// връщат ОБЕДИНЕНИЕТО.
    /// </summary>
    [Fact]
    public void V_ramkite_na_tip_e_ILI()
    {
        var izbrani = Nabor(("cvyat", ["cheren", "sin"]));

        Assert.True(FacetRules.Saotvetstva(izbrani, Nabor(("cvyat", ["cheren"]))));
        Assert.True(FacetRules.Saotvetstva(izbrani, Nabor(("cvyat", ["sin"]))));
        Assert.False(FacetRules.Saotvetstva(izbrani, Nabor(("cvyat", ["zelen"]))));
    }

    /// <summary>Втората половина: цвят И материал връщат СЕЧЕНИЕТО.</summary>
    [Fact]
    public void Mezhdu_tipovete_e_I()
    {
        var izbrani = Nabor(("cvyat", ["cheren"]), ("material", ["mesing"]));

        Assert.True(FacetRules.Saotvetstva(
            izbrani,
            Nabor(("cvyat", ["cheren"]), ("material", ["mesing"]))));

        Assert.False(FacetRules.Saotvetstva(
            izbrani,
            Nabor(("cvyat", ["cheren"]), ("material", ["smola"]))));
    }

    [Fact]
    public void Lipsvasht_tip_pri_produkta_ne_savpada()
    {
        var izbrani = Nabor(("cvyat", ["cheren"]));

        Assert.False(FacetRules.Saotvetstva(izbrani, Nabor(("material", ["mesing"]))));
    }

    [Fact]
    public void Bez_izbrani_filtri_savpada_vsichko()
    {
        Assert.True(FacetRules.Saotvetstva(
            new Dictionary<string, IReadOnlyList<string>>(),
            Nabor(("cvyat", ["cheren"]))));
    }

    /// <summary>
    /// Ключ без стойности се прескача. Такъв влиза от адрес като `?cvyat=` —
    /// а той не е филтър, тоест не бива да изпразва резултата.
    /// </summary>
    [Fact]
    public void Klyuch_bez_stoynosti_se_preskacha()
    {
        var izbrani = Nabor(("cvyat", []));

        Assert.True(FacetRules.Saotvetstva(izbrani, Nabor(("material", ["mesing"]))));
    }

    [Fact]
    public void Produkt_s_dve_stoynosti_ot_edin_tip_savpada_po_vsyaka()
    {
        var naProdukta = Nabor(("sposob", ["pero", "roler"]));

        Assert.True(FacetRules.Saotvetstva(Nabor(("sposob", ["roler"])), naProdukta));
        Assert.True(FacetRules.Saotvetstva(Nabor(("sposob", ["pero"])), naProdukta));
    }
}
