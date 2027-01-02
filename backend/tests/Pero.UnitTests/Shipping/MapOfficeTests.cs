using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

/// <summary>Офисът, избран от картата на куриера (задача „Доставка с карта“, 2.2).</summary>
public class MapOfficeTests
{
    private static MapOffice Spidi(
        string kod = "867",
        string ime = "ПЛОВДИВ - МАРИЯ ЛУИЗА",
        bool avtomat = false,
        string grad = "Пловдив",
        string adres = "ул. Гео Милев No 10") =>
        new("Спиди", kod, ime, avtomat, grad, adres);

    [Fact]
    public void Tekstat_za_porachkata()
    {
        Assert.Equal(
            "Спиди ПЛОВДИВ - МАРИЯ ЛУИЗА (867) — ул. Гео Милев No 10",
            MapOfficeRules.Tekst(Spidi()));
    }

    [Fact]
    public void Dvata_kuriera_se_priemat_tochno_taka()
    {
        Assert.True(MapOfficeRules.Validen(Spidi()));
        Assert.True(MapOfficeRules.Validen(Spidi() with { Carrier = "Еконт", Code = "4089" }));

        Assert.False(MapOfficeRules.Validen(Spidi() with { Carrier = "спиди" }));
        Assert.False(MapOfficeRules.Validen(Spidi() with { Carrier = "Speedy" }));
        Assert.False(MapOfficeRules.Validen(Spidi() with { Carrier = "ДХЛ" }));
        Assert.False(MapOfficeRules.Validen(Spidi() with { Carrier = "" }));
    }

    [Theory]
    [InlineData("9018", true)]
    [InlineData("A-12", true)]
    [InlineData("abcdefghij0123456789", true)]
    [InlineData("abcdefghij01234567890", false)]
    [InlineData("", false)]
    [InlineData("12 3", false)]
    [InlineData("12_3", false)]
    [InlineData("867<", false)]
    [InlineData("867а", false)]
    [InlineData("867\n", false)]
    public void Nomerat_e_latinski_bukvi_cifri_i_tire(string kod, bool validen)
    {
        Assert.Equal(validen, MapOfficeRules.Validen(Spidi(kod: kod)));
    }

    [Theory]
    [InlineData(160, true)]
    [InlineData(161, false)]
    [InlineData(0, false)]
    public void Imeto_e_do_160(int dalzhina, bool validen)
    {
        Assert.Equal(validen, MapOfficeRules.Validen(Spidi(ime: new string('Я', dalzhina))));
    }

    [Theory]
    [InlineData(120, true)]
    [InlineData(121, false)]
    [InlineData(0, false)]
    public void Gradat_e_do_120(int dalzhina, bool validen)
    {
        Assert.Equal(validen, MapOfficeRules.Validen(Spidi(grad: new string('Я', dalzhina))));
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    [InlineData(0, false)]
    public void Adresat_e_do_300(int dalzhina, bool validen)
    {
        Assert.Equal(validen, MapOfficeRules.Validen(Spidi(adres: new string('Я', dalzhina))));
    }

    [Theory]
    [InlineData("ПЛОВДИВ\nМАРИЯ")]
    [InlineData("ПЛОВДИВ\tМАРИЯ")]
    [InlineData("ПЛОВДИВ\u0000")]
    [InlineData("ПЛОВДИВ\u007F")]
    public void Upravlyavashti_znaci_ne_se_priemat(string ime)
    {
        Assert.False(MapOfficeRules.Validen(Spidi(ime: ime)));
        Assert.False(MapOfficeRules.Validen(Spidi(grad: ime)));
        Assert.False(MapOfficeRules.Validen(Spidi(adres: ime)));
    }

    [Fact]
    public void Samo_intervali_e_prazno()
    {
        Assert.False(MapOfficeRules.Validen(Spidi(ime: "   ")));
    }

    [Fact]
    public void Nay_dalgiyat_tekst_se_pobira_v_kolonata()
    {
        var nay = Spidi(
            kod: new string('9', MapOfficeRules.NomerMaks),
            ime: new string('Я', MapOfficeRules.ImeMaks),
            adres: new string('Я', MapOfficeRules.AdresMaks));

        Assert.True(MapOfficeRules.Validen(nay));
        Assert.True(MapOfficeRules.Tekst(nay).Length <= MapOfficeRules.TekstMaks);
    }

    [Fact]
    public void Podhozhda_e_sashtoto_pravilo_kato_za_lokalniya_ofis()
    {
        // `office` не приема автомат, `locker` — гише, методът с превозвач — чужд куриер.
        Assert.True(MapOfficeRules.Podhozhda(ShippingCodes.DoOfis, null, Spidi()));
        Assert.False(MapOfficeRules.Podhozhda(ShippingCodes.DoOfis, null, Spidi(avtomat: true)));
        Assert.True(MapOfficeRules.Podhozhda(ShippingCodes.DoAvtomat, null, Spidi(avtomat: true)));
        Assert.False(MapOfficeRules.Podhozhda(ShippingCodes.DoAvtomat, null, Spidi()));
        Assert.False(MapOfficeRules.Podhozhda(ShippingCodes.DoOfis, "Еконт", Spidi()));
        Assert.True(MapOfficeRules.Podhozhda(ShippingCodes.DoOfis, "Спиди", Spidi()));
        Assert.True(MapOfficeRules.Podhozhda("evening", null, Spidi(avtomat: true)));
    }

    [Fact]
    public void Normalizirane_reze_samo_kraishtata()
    {
        var ofis = MapOfficeRules.Normalizirai(new MapOffice("Еконт", " 4089 ", "  Пловдив Еконтомат ", true, " Пловдив", "ул. Димитър Талев №132А  "));

        Assert.Equal(new MapOffice("Еконт", "4089", "Пловдив Еконтомат", true, "Пловдив", "ул. Димитър Талев №132А"), ofis);
        Assert.True(MapOfficeRules.Validen(ofis));
    }
}
