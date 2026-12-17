using Pero.Domain.Customers;

namespace Pero.UnitTests.Customers;

/// <summary>
/// Двете пълноти на адреса (Етап 9). Разделянето им е самото правило: клиент с
/// непълни фирмени данни пак трябва да може да получи пратката.
/// </summary>
public class AddressRulesTests
{
    private static AddressFacts Palen(
        bool firma = false,
        bool imeNaFirma = true,
        bool eik = true,
        bool mol = true) =>
        new(
            HasRecipient: true,
            HasPhone: true,
            HasCountry: true,
            HasCity: true,
            HasPostalCode: true,
            HasLine1: true,
            IsCompany: firma,
            HasCompanyName: imeNaFirma,
            HasRegistrationNumber: eik,
            HasResponsiblePerson: mol);

    [Fact]
    public void Palniyat_adres_stava_i_za_dvete()
    {
        var fakti = Palen();

        Assert.True(AddressRules.ZaDostavka(fakti));
        Assert.True(AddressRules.ZaFakturirane(fakti));
        Assert.Empty(AddressRules.LipsvashtiZaFakturirane(fakti));
    }

    [Fact]
    public void Bez_poluchatel_ne_stava_za_nishto()
    {
        var fakti = Palen() with { HasRecipient = false };

        Assert.False(AddressRules.ZaDostavka(fakti));
        Assert.False(AddressRules.ZaFakturirane(fakti));
    }

    /// <summary>
    /// Пощенският код е задължителен: куриерът сортира по него, а адрес без
    /// код се връчва с ден закъснение.
    /// </summary>
    [Fact]
    public void Bez_poshtenski_kod_ne_stava_za_dostavka()
    {
        var fakti = Palen() with { HasPostalCode = false };

        Assert.False(AddressRules.ZaDostavka(fakti));
    }

    [Fact]
    public void Bez_telefon_ne_stava_za_dostavka()
    {
        Assert.False(AddressRules.ZaDostavka(Palen() with { HasPhone = false }));
    }

    /// <summary>
    /// Критерий 11 на етапа: адрес на юридическо лице без ЕИК НЕ става за
    /// фактуриране, но става за доставка. Единна проверка „адресът е валиден“
    /// би отказала и двете.
    /// </summary>
    [Fact]
    public void Firma_bez_eik_stava_za_dostavka_no_ne_za_fakturirane()
    {
        var fakti = Palen(firma: true, eik: false);

        Assert.True(AddressRules.ZaDostavka(fakti));
        Assert.False(AddressRules.ZaFakturirane(fakti));
    }

    [Fact]
    public void Firma_bez_ime_ili_bez_mol_ne_stava_za_fakturirane()
    {
        Assert.False(AddressRules.ZaFakturirane(Palen(firma: true, imeNaFirma: false)));
        Assert.False(AddressRules.ZaFakturirane(Palen(firma: true, mol: false)));
    }

    /// <summary>
    /// Физическото лице НЕ се пита за фирмени данни — иначе всеки клиент би
    /// попълвал ЕИК, за да му излезе фактура.
    /// </summary>
    [Fact]
    public void Fizichesko_lice_ne_se_pita_za_firmeni_danni()
    {
        var fakti = Palen(firma: false, imeNaFirma: false, eik: false, mol: false);

        Assert.True(AddressRules.ZaFakturirane(fakti));
        Assert.Empty(AddressRules.LipsvashtiZaFakturirane(fakti));
    }

    /// <summary>
    /// ДДС номерът не е сред задължителните — не всяка фирма е регистрирана по
    /// ДДС. Фактите дори нямат поле за него: правило, което не съществува, не
    /// бива да има вход.
    /// </summary>
    [Fact]
    public void Dds_nomerat_ne_uchastva_v_praviloto()
    {
        Assert.True(AddressRules.ZaFakturirane(Palen(firma: true)));
    }

    /// <summary>
    /// Липсите се ИЗБРОЯВАТ, в реда на полетата във формата — същото правило
    /// като при публикуването на продукт (Р42).
    /// </summary>
    [Fact]
    public void Lipsite_se_izbroyavat_v_reda_na_formata()
    {
        var fakti = Palen(firma: true, eik: false) with
        {
            HasCity = false,
            HasRecipient = false,
        };

        var lipsi = AddressRules.LipsvashtiZaFakturirane(fakti);

        Assert.Equal(
            [
                nameof(AddressFacts.HasRecipient),
                nameof(AddressFacts.HasCity),
                nameof(AddressFacts.HasRegistrationNumber),
            ],
            lipsi);
    }

    [Fact]
    public void Prazniyat_adres_izbroyava_shestte_zadalzhitelni()
    {
        var fakti = new AddressFacts(
            HasRecipient: false,
            HasPhone: false,
            HasCountry: false,
            HasCity: false,
            HasPostalCode: false,
            HasLine1: false,
            IsCompany: false,
            HasCompanyName: false,
            HasRegistrationNumber: false,
            HasResponsiblePerson: false);

        Assert.Equal(6, AddressRules.LipsvashtiZaFakturirane(fakti).Count);
    }
}
