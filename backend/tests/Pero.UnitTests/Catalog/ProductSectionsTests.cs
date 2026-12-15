using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class ProductSectionsTests
{
    private static ProductFacts Fakti(
        ProductKind kind,
        bool osi = true,
        bool gravirane = true,
        int akcenti = 3,
        bool pomosht = true,
        int savmestimi = 2,
        int podhodyashto = 2,
        int alternativi = 4) =>
        new(kind, osi, gravirane, akcenti, pomosht, savmestimi, podhodyashto, alternativi);

    /// <summary>
    /// Патронче не се гравира, каквото и да е отметнато в панела. Това е
    /// първото ниво на правилото — типът — и то бие съдържанието.
    /// </summary>
    [Fact]
    public void Konsumativat_nyama_gravirane_dori_otmetnato()
    {
        var fakti = Fakti(ProductKind.Consumable, gravirane: true);

        Assert.False(ProductSections.Pokazva(ProductSection.Engraving, fakti));
    }

    [Fact]
    public void Luksozniyat_instrument_ima_gravirane()
    {
        Assert.True(ProductSections.Pokazva(ProductSection.Engraving, Fakti(ProductKind.Instrument)));
    }

    /// <summary>
    /// Второто ниво: секция, позволена за типа, но без съдържание, пак
    /// отпада. Празен блок със заглавие е дефектът, заради който матрицата
    /// изобщо съществува.
    /// </summary>
    [Fact]
    public void Pozvolena_sekciya_bez_sadarzhanie_otpada()
    {
        var fakti = Fakti(ProductKind.Instrument, gravirane: false);

        Assert.True(ProductSections.TipatDopuska(ProductSection.Engraving, ProductKind.Instrument));
        Assert.False(ProductSections.Pokazva(ProductSection.Engraving, fakti));
    }

    [Fact]
    public void Komplektat_i_dostapniyat_nyamat_variacii()
    {
        Assert.False(ProductSections.TipatDopuska(ProductSection.Variants, ProductKind.GiftSet));
        Assert.False(ProductSections.TipatDopuska(ProductSection.Variants, ProductKind.InstrumentSimple));
    }

    [Fact]
    public void Produkt_s_edin_variant_nyama_sekciya_variacii()
    {
        var fakti = Fakti(ProductKind.Instrument, osi: false);

        Assert.False(ProductSections.Pokazva(ProductSection.Variants, fakti));
    }

    /// <summary>
    /// Цялата причина Р44 да пази ЕДНА таблица с ДВЕ четения: инструментът
    /// показва „работи с“, консумативът — „подходящо за“, и двете са едни и
    /// същи редове.
    /// </summary>
    [Fact]
    public void Savmestimostta_se_chete_v_dvete_posoki_spored_tipa()
    {
        var instrument = Fakti(ProductKind.Instrument);
        var konsumativ = Fakti(ProductKind.Consumable);

        Assert.True(ProductSections.Pokazva(ProductSection.Compatible, instrument));
        Assert.False(ProductSections.Pokazva(ProductSection.FitsWith, instrument));

        Assert.False(ProductSections.Pokazva(ProductSection.Compatible, konsumativ));
        Assert.True(ProductSections.Pokazva(ProductSection.FitsWith, konsumativ));
    }

    [Fact]
    public void Aksesoarat_nyama_savmestimi_konsumativi()
    {
        var fakti = Fakti(ProductKind.Accessory);

        // Матрицата 11.3: при аксесоар „съвместими консумативи“ отпада.
        Assert.False(ProductSections.Pokazva(ProductSection.FitsWith, fakti));
    }

    [Fact]
    public void Pomoshtta_pri_izbora_e_za_instrumenta_i_konsumativa()
    {
        Assert.True(ProductSections.TipatDopuska(ProductSection.ChoiceHelp, ProductKind.Instrument));
        Assert.True(ProductSections.TipatDopuska(ProductSection.ChoiceHelp, ProductKind.Consumable));
        Assert.False(ProductSections.TipatDopuska(ProductSection.ChoiceHelp, ProductKind.GiftSet));
    }

    [Fact]
    public void Akcentite_sa_po_tip_i_s_tavan()
    {
        Assert.Equal(6, ProductSections.PreporachaniAkcenti(ProductKind.Instrument));
        Assert.Equal(2, ProductSections.PreporachaniAkcenti(ProductKind.Consumable));
        Assert.Equal(4, ProductSections.PreporachaniAkcenti(ProductKind.GiftSet));
        Assert.Equal(3, ProductSections.PreporachaniAkcenti(ProductKind.Accessory));

        Assert.Equal(6, ProductSections.MaksimumAkcenti);
    }

    [Fact]
    public void Bez_akcenti_sekciyata_otpada_pri_vseki_tip()
    {
        foreach (var kind in Enum.GetValues<ProductKind>())
        {
            var fakti = Fakti(kind, akcenti: 0);

            Assert.False(ProductSections.Pokazva(ProductSection.Highlights, fakti));
        }
    }

    /// <summary>
    /// Най-слабият случай от проучването: пълнител за 13 лв. без отзиви, без
    /// вариации и без гравиране. Ако шаблонът се чупи там, правилото е
    /// сгрешено — затова най-слабият случай си има свой тест.
    /// </summary>
    [Fact]
    public void Nay_slabiyat_sluchay_ne_pokazva_prazni_sekcii()
    {
        var palnitel = new ProductFacts(
            ProductKind.Consumable,
            HasVariantAxes: false,
            EngravingAllowed: false,
            HighlightCount: 0,
            HasAxisHelp: false,
            CompatibleCount: 0,
            FitsWithCount: 0,
            AlternativeCount: 0);

        foreach (var sekciya in Enum.GetValues<ProductSection>())
        {
            Assert.False(ProductSections.Pokazva(sekciya, palnitel));
        }
    }
}
