using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Историята → цената в магазина: таблица Б от договора (Р203), ред по ред.
///
/// Всеки сценарий върви по пътя на услугите: датите стават моменти, вариантът се
/// сменя и редът се прави от него. Така тестът пази и четирите правила заедно.
/// </summary>
public class PriceTimelineTests
{
    /// <summary>Един вариант с историята си. Дните и часовете са български.</summary>
    private sealed class Stsenariy
    {
        private readonly ProductVariant _variant = new() { Id = Guid.CreateVersion7() };
        private readonly List<ProductPriceHistory> _istoriya = [];

        public Stsenariy Zapis(
            string koga, decimal cena, decimal? promo = null, string? ot = null, string? do_ = null)
        {
            var moment = Chas(koga);
            var zapisan = new SalePeriod(_variant.SaleStartsAt, _variant.SaleEndsAt);

            var period = promo is null
                ? default
                : SalePeriod.FromDates(Data(ot), Data(do_), zapisan, moment);

            if (_variant.SetPricing(cena, promo, period))
            {
                _istoriya.Add(ProductPriceHistory.Of(_variant, moment, null));
            }

            return this;
        }

        public IReadOnlyList<PricePoint> Tochki(string koga) =>
            PriceTimeline.Build(
                _istoriya.Select(red => new PriceRecord(
                    red.ChangedAt, red.Price, red.SalePrice, red.SaleStartsAt, red.SaleEndsAt)),
                Chas(koga));

        public (decimal Cena, decimal? Zachertana) Gledano(string koga)
        {
            var sega = Chas(koga);

            var cena = VariantPrice.Tekushta(
                _variant.Price, _variant.SalePrice, _variant.SaleStartsAt, _variant.SaleEndsAt, sega);

            return (cena, ReferencePrice.Zachertana(Tochki(koga), sega, cena));
        }
    }

    /// <summary>„2026-12-27 13:55“ българско време → UTC.</summary>
    private static DateTimeOffset Chas(string tekst)
    {
        var chasti = tekst.Split(' ');

        return ShopTime.StartOfDay(DateOnly.Parse(chasti[0]))
            + TimeSpan.Parse(chasti.Length > 1 ? chasti[1] : "12:00");
    }

    private static DateOnly? Data(string? tekst) => tekst is null ? null : DateOnly.Parse(tekst);

    private static Stsenariy Redovna() => new Stsenariy().Zapis("2026-11-01", 65.45m);

    private static Stsenariy Nasrochena() =>
        Redovna().Zapis("2026-12-27", 65.45m, 58.90m, "2027-01-10", "2027-01-20");

    [Fact]
    public void Red_1_nasrochenata_namalyava_samo_v_perioda()
    {
        var stsenariy = Nasrochena();

        Assert.Equal((65.45m, null), stsenariy.Gledano("2026-12-28"));
        Assert.Equal((58.90m, 65.45m), stsenariy.Gledano("2027-01-12"));
        Assert.Equal((65.45m, null), stsenariy.Gledano("2027-01-25"));
    }

    [Fact]
    public void Red_2_krayniyat_den_e_do_poslednata_sekunda()
    {
        var stsenariy = Nasrochena();

        Assert.Equal((58.90m, 65.45m), stsenariy.Gledano("2027-01-20 23:59:59"));
        Assert.Equal((65.45m, null), stsenariy.Gledano("2027-01-21 00:00"));
    }

    [Fact]
    public void Red_3_vtori_period_na_sashtata_cena_ne_e_namalenie()
    {
        var stsenariy = Redovna()
            .Zapis("2026-12-27", 65.45m, 58.90m, "2027-01-01", "2027-01-10")
            .Zapis("2027-01-12", 65.45m, 58.90m, "2027-01-15", "2027-01-25");

        Assert.Equal((58.90m, null), stsenariy.Gledano("2027-01-16"));
    }

    [Fact]
    public void Red_4_nova_promociya_sled_iztekla_se_sravnyava_s_redovnata()
    {
        var stsenariy = Nasrochena().Zapis("2027-03-01", 65.45m, 60m);

        Assert.Equal((60m, 65.45m), stsenariy.Gledano("2027-03-02"));
    }

    [Fact]
    public void Red_5_udalzhenata_pazi_zachertanoto()
    {
        var stsenariy = Redovna()
            .Zapis("2026-12-27", 65.45m, 58.90m, null, "2026-12-31")
            .Zapis("2026-12-30", 65.45m, 58.90m, "2026-12-27", "2027-01-05");

        Assert.Equal((58.90m, 65.45m), stsenariy.Gledano("2027-01-03"));
    }

    [Fact]
    public void Red_6_vdignatata_predi_promociyata_ne_se_zachertava()
    {
        var stsenariy = Redovna()
            .Zapis("2027-01-05", 80m)
            .Zapis("2027-01-08", 80m, 70m, "2027-01-10", "2027-01-20");

        Assert.Equal((70m, null), stsenariy.Gledano("2027-01-12"));
    }

    [Fact]
    public void Red_7_otmenenata_predi_nachaloto_ne_ostavya_sleda()
    {
        var stsenariy = Nasrochena().Zapis("2027-01-05", 65.45m);

        Assert.Equal((65.45m, null), stsenariy.Gledano("2027-01-12"));
        Assert.Equal(
            [new PricePoint(Chas("2026-11-01"), 65.45m)], stsenariy.Tochki("2027-01-12"));
    }

    [Fact]
    public void Red_8_nachaloto_v_minaloto_ne_prenapisva_istoriyata()
    {
        var stsenariy = Redovna().Zapis("2026-12-27", 65.45m, 58.90m, "2026-12-20");

        Assert.Equal((58.90m, 65.45m), stsenariy.Gledano("2026-12-28"));
        Assert.Equal(
            [
                new PricePoint(Chas("2026-11-01"), 65.45m),
                new PricePoint(Chas("2026-12-27"), 58.90m),
            ],
            stsenariy.Tochki("2026-12-28"));
    }

    [Fact]
    public void Red_9_nov_produkt_nyama_spryamo_kakvo_da_e_namalen()
    {
        var stsenariy = new Stsenariy().Zapis("2026-12-27", 65.45m, 58.90m);

        Assert.Equal((58.90m, null), stsenariy.Gledano("2026-12-28"));
    }

    [Fact]
    public void Tochkite_sa_smenite_a_ne_redovete()
    {
        // Двата края на периода са точки, без нито един нов ред в базата.
        Assert.Equal(
            [
                new PricePoint(Chas("2026-11-01"), 65.45m),
                new PricePoint(Chas("2027-01-10 00:00"), 58.90m),
                new PricePoint(Chas("2027-01-20 23:59:59").AddTicks(1), 65.45m),
            ],
            Nasrochena().Tochki("2027-02-01"));
    }

    [Fact]
    public void Bez_redove_nyama_tochki() =>
        Assert.Empty(PriceTimeline.Build([], Chas("2026-12-27")));
}
