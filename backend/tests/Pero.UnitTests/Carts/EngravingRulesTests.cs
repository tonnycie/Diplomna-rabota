using Pero.Domain.Carts;

namespace Pero.UnitTests.Carts;

public class EngravingRulesTests
{
    [Fact]
    public void Prazen_tekst_e_lipsa_na_gravirane_a_ne_greshka()
    {
        // Човекът е отворил панела и е размислил. Отказ тук би го принудил да
        // презареди страницата, за да купи писалката без гравиране.
        var fakti = EngravingRules.Proveri(
            tekst: "   ",
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: 15m,
            dopalnitelniDni: 3);

        Assert.True(fakti.Prieto);
        Assert.Equal(EngravingRejection.Nyama, fakti.Otkaz);
        Assert.Null(fakti.Tekst);
        Assert.Null(fakti.Cena);
        Assert.Equal(0, fakti.DopalnitelniDni);
    }

    [Fact]
    public void Prazen_tekst_pri_produkt_bez_gravirane_e_priet()
    {
        // Иначе всяко добавяне на консуматив би трябвало да внимава да не
        // прати празен низ.
        var fakti = EngravingRules.Proveri(
            tekst: null,
            pozvolenoLi: false,
            limitZnaci: null,
            cena: null,
            dopalnitelniDni: null);

        Assert.True(fakti.Prieto);
        Assert.Null(fakti.Tekst);
    }

    [Fact]
    public void Tekst_pri_produkt_bez_gravirane_se_otkazva()
    {
        var fakti = EngravingRules.Proveri(
            tekst: "За Мария",
            pozvolenoLi: false,
            limitZnaci: null,
            cena: null,
            dopalnitelniDni: null);

        Assert.False(fakti.Prieto);
        Assert.Equal(EngravingRejection.NePozvolyava, fakti.Otkaz);
    }

    [Fact]
    public void Tekst_nad_limita_se_otkazva()
    {
        var fakti = EngravingRules.Proveri(
            tekst: new string('а', 21),
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: 15m,
            dopalnitelniDni: 3);

        Assert.False(fakti.Prieto);
        Assert.Equal(EngravingRejection.TvardeDalag, fakti.Otkaz);
    }

    [Fact]
    public void Tekst_tochno_na_limita_se_priema()
    {
        var fakti = EngravingRules.Proveri(
            tekst: new string('а', 20),
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: 15m,
            dopalnitelniDni: 3);

        Assert.True(fakti.Prieto);
        Assert.Equal(20, fakti.Tekst!.Length);
    }

    [Fact]
    public void Tekstat_se_pochistva_predi_sravnenieto()
    {
        // Решение Р98: текстът е част от самоличността на реда. Без почистване
        // „За Мария“ и „За Мария “ стават два реда заради един интервал — и
        // човекът получава два подаръка с един и същ надпис.
        var fakti = EngravingRules.Proveri(
            tekst: "  За Мария  ",
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: 15m,
            dopalnitelniDni: 3);

        Assert.Equal("За Мария", fakti.Tekst);
    }

    [Fact]
    public void Intervalite_ne_se_broyat_kam_limita_sled_pochistvaneto()
    {
        var fakti = EngravingRules.Proveri(
            tekst: "   " + new string('а', 20) + "   ",
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: null,
            dopalnitelniDni: null);

        Assert.True(fakti.Prieto);
    }

    [Fact]
    public void Bez_zadaden_limit_vazhi_tavanat_po_podrazbirane()
    {
        var predi = EngravingRules.Proveri(
            tekst: new string('а', EngravingRules.MaksimumZnaciPoPodrazbirane),
            pozvolenoLi: true,
            limitZnaci: null,
            cena: null,
            dopalnitelniDni: null);

        var sled = EngravingRules.Proveri(
            tekst: new string('а', EngravingRules.MaksimumZnaciPoPodrazbirane + 1),
            pozvolenoLi: true,
            limitZnaci: null,
            cena: null,
            dopalnitelniDni: null);

        Assert.True(predi.Prieto);
        Assert.False(sled.Prieto);
    }

    [Fact]
    public void Limit_nula_se_chete_kato_nezadaden()
    {
        // Нула в полето значи „не съм го пипал“, а не „нула знака“: продукт,
        // който позволява гравиране с нула знака, е противоречие в себе си.
        var fakti = EngravingRules.Proveri(
            tekst: "За Мария",
            pozvolenoLi: true,
            limitZnaci: 0,
            cena: null,
            dopalnitelniDni: null);

        Assert.True(fakti.Prieto);
    }

    [Fact]
    public void Cena_nula_se_chete_kato_bezplatno_gravirane()
    {
        var fakti = EngravingRules.Proveri(
            tekst: "За Мария",
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: 0m,
            dopalnitelniDni: 0);

        Assert.True(fakti.Prieto);
        Assert.Null(fakti.Cena);
    }

    [Fact]
    public void Prietoto_gravirane_nosi_cenata_i_dnite()
    {
        var fakti = EngravingRules.Proveri(
            tekst: "За Мария",
            pozvolenoLi: true,
            limitZnaci: 20,
            cena: 15m,
            dopalnitelniDni: 3);

        Assert.Equal(15m, fakti.Cena);
        Assert.Equal(3, fakti.DopalnitelniDni);
    }
}
