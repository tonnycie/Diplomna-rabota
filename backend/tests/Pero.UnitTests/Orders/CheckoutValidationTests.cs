using Pero.Domain.Orders;
using Pero.Domain.Shipping;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Какво е задължително и кога.
///
/// Предметът е ИЗБРОЯВАНЕТО (както при публикуването на продукт, Р42): отказ
/// „има грешки“ праща човека да ги търси сам. Всяка липса носи поле, код и
/// причина — полето, за да оцвети екранът точния ред.
///
/// Тук живее и дългът от Етап 11: `checkout.office_required`.
/// </summary>
public class CheckoutValidationTests
{
    private static CheckoutFacts Palni(
        string email = "ivan@primer.bg",
        string telefon = "0888123456",
        string ime = "Иван Иванов",
        string dostavka = ShippingCodes.DoOfis,
        string plashtane = PaymentCodes.NalozhenPlatezh,
        Guid? ofis = null,
        string grad = "",
        string ulica = "",
        bool faktura = false,
        string firma = "",
        string eik = "",
        bool usloviya = true) =>
        new(email, telefon, ime, dostavka, plashtane, ofis, grad, ulica, faktura, firma, eik, usloviya);

    private static readonly Guid NyakakavOfis = Guid.CreateVersion7();

    // --- Пълният случай -------------------------------------------------------

    [Fact]
    public void Palna_forma_do_ofis_nyama_lipsi()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.Empty(lipsi);
    }

    [Fact]
    public void Palna_forma_do_adres_nyama_lipsi()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(dostavka: ShippingCodes.DoAdres, grad: "Пловдив", ulica: "ул. Руски 15"),
            metodatIskaOfis: false);

        Assert.Empty(lipsi);
    }

    // --- Контакт --------------------------------------------------------------

    [Fact]
    public void Lipsvasht_imeyl_se_izbroyava_s_pole_kod_i_prichina()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(email: "", ofis: NyakakavOfis),
            metodatIskaOfis: true);

        var lipsa = Assert.Single(lipsi);

        Assert.Equal("email", lipsa.Pole);
        Assert.Equal("checkout.email_required", lipsa.Kod);
        Assert.False(string.IsNullOrWhiteSpace(lipsa.Prichina));
    }

    [Theory]
    [InlineData("ivan.primer.bg")]
    [InlineData("@primer.bg")]
    [InlineData("ivan@")]
    [InlineData("ivan@primer")]
    [InlineData("ivan@@primer.bg")]
    [InlineData("ivan@.bg")]
    [InlineData("ivan@primer.")]
    public void Nevaliden_imeyl_se_hvashta(string imeyl)
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(email: imeyl, ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.Contains(lipsi, lipsa => lipsa.Kod == "checkout.email_invalid");
    }

    /// <summary>
    /// Проверката е нарочно ГРУБА. Истинският тест за имейл е писмото, което
    /// стига; строг регулярен израз отхвърля валидни адреси и печели нищо.
    /// </summary>
    [Theory]
    [InlineData("ivan@primer.bg")]
    [InlineData("ivan.ivanov+poruchki@primer.co.uk")]
    [InlineData("i@a.bg")]
    [InlineData("ИВАН@primer.bg")]
    public void Validen_imeyl_minava(string imeyl)
    {
        Assert.True(CheckoutValidation.LichiNaImeyl(imeyl));
    }

    [Theory]
    [InlineData("")]
    [InlineData("088812")]
    [InlineData("12345")]
    public void Nepalen_telefon_se_hvashta(string telefon)
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(telefon: telefon, ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.Contains(lipsi, lipsa => lipsa.Pole == "phone");
    }

    /// <summary>
    /// Броят ЦИФРИ решава, не дължината на низа: „0888 123 456“ и
    /// „+359 888 123 456“ са един и същ телефон, написан по два начина.
    /// </summary>
    [Theory]
    [InlineData("0888 123 456")]
    [InlineData("0888-123-456")]
    [InlineData("+359888123456")]
    public void Razdelitelite_v_telefona_ne_pravyat_greshka(string telefon)
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(telefon: telefon, ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.DoesNotContain(lipsi, lipsa => lipsa.Pole == "phone");
    }

    [Fact]
    public void Lipsvashto_ime_se_hvashta()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ime: "   ", ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.Contains(lipsi, lipsa => lipsa.Kod == "checkout.name_required");
    }

    // --- Дългът от Етап 11 ----------------------------------------------------

    /// <summary>
    /// Критерий 7 на Етап 11, пренесен тук. Тогава нямаше заявка, която да
    /// ПРИЕМА избор на метод — `/api/checkout/options` само четеше.
    /// </summary>
    [Fact]
    public void Metod_koyto_iska_ofis_otkazva_bez_ofis()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ofis: null),
            metodatIskaOfis: true);

        var lipsa = Assert.Single(lipsi);

        Assert.Equal("office", lipsa.Pole);
        Assert.Equal("checkout.office_required", lipsa.Kod);
    }

    [Fact]
    public void Metod_koyto_NE_iska_ofis_ne_pita_za_ofis()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(dostavka: ShippingCodes.DoAdres, grad: "Пловдив", ulica: "ул. Руски 15"),
            metodatIskaOfis: false);

        Assert.DoesNotContain(lipsi, lipsa => lipsa.Kod == "checkout.office_required");
    }

    /// <summary>
    /// Градът без улица е безполезен за куриера, а улицата без град — още
    /// повече. Затова двете се искат заедно и всяка се изброява поотделно.
    /// </summary>
    [Fact]
    public void Dostavka_do_adres_bez_adres_izbroyava_dvete_lipsi()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(dostavka: ShippingCodes.DoAdres),
            metodatIskaOfis: false);

        Assert.Equal(2, lipsi.Count);
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "city");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "street");
    }

    [Fact]
    public void Bez_izbran_metod_na_dostavka_ne_se_pita_za_adres()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(dostavka: ""),
            metodatIskaOfis: false);

        Assert.Contains(lipsi, lipsa => lipsa.Kod == "checkout.shipping_required");
        Assert.DoesNotContain(lipsi, lipsa => lipsa.Pole == "city");
    }

    // --- Плащане ---------------------------------------------------------------

    [Fact]
    public void Bez_izbrano_plashtane_se_otkazva()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(plashtane: "", ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.Contains(lipsi, lipsa => lipsa.Kod == "checkout.payment_required");
    }

    /// <summary>
    /// Р117 от Етап 11: наложен платеж не върви с автомат — автоматът не
    /// приема пари. Отказът носи ПРИЧИНА, не само код.
    /// </summary>
    [Fact]
    public void Nesavmestimo_plashtane_se_otkazva_s_prichina()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(dostavka: ShippingCodes.DoAvtomat, plashtane: PaymentCodes.NalozhenPlatezh, ofis: NyakakavOfis),
            metodatIskaOfis: true);

        var lipsa = Assert.Single(lipsi, l => l.Kod == "checkout.incompatible_payment");

        Assert.False(string.IsNullOrWhiteSpace(lipsa.Prichina));
    }

    [Fact]
    public void Savmestimo_plashtane_minava()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(dostavka: ShippingCodes.DoAvtomat, plashtane: PaymentCodes.Karta, ofis: NyakakavOfis),
            metodatIskaOfis: true);

        Assert.Empty(lipsi);
    }

    // --- Фактура ----------------------------------------------------------------

    /// <summary>
    /// Отметката е отворена само ако човекът я е отворил, значи празните полета
    /// под нея са пропуск, не подразбиране.
    /// </summary>
    [Fact]
    public void Poiskana_faktura_bez_danni_izbroyava_dvete_poleta()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ofis: NyakakavOfis, faktura: true),
            metodatIskaOfis: true);

        Assert.Equal(2, lipsi.Count);
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "company");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "vatNumber");
    }

    [Fact]
    public void Bez_poiskana_faktura_praznite_poleta_ne_sa_lipsa()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ofis: NyakakavOfis, faktura: false, firma: "", eik: ""),
            metodatIskaOfis: true);

        Assert.Empty(lipsi);
    }

    [Fact]
    public void Popalnena_faktura_minava()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ofis: NyakakavOfis, faktura: true, firma: "Примерна ООД", eik: "123456789"),
            metodatIskaOfis: true);

        Assert.Empty(lipsi);
    }

    // --- Съгласие ----------------------------------------------------------------

    /// <summary>
    /// Отметката НЕ е маркирана предварително (решение 17 на макета), затова
    /// липсата ѝ е нормален случай, не изключение.
    /// </summary>
    [Fact]
    public void Bez_prieti_usloviya_se_otkazva()
    {
        var lipsi = CheckoutValidation.Proveri(
            Palni(ofis: NyakakavOfis, usloviya: false),
            metodatIskaOfis: true);

        Assert.Contains(lipsi, lipsa => lipsa.Kod == "checkout.terms_required");
    }

    // --- Изброяването --------------------------------------------------------------

    /// <summary>
    /// Празна форма изброява ВСИЧКИ липси наведнъж, не първата. Форма, която
    /// казва по една грешка на натискане, се попълва за пет опита.
    /// </summary>
    [Fact]
    public void Prazna_forma_izbroyava_vsichki_lipsi_navednaga()
    {
        var lipsi = CheckoutValidation.Proveri(
            new CheckoutFacts("", "", "", "", "", null, "", "", false, "", "", false),
            metodatIskaOfis: false);

        Assert.Contains(lipsi, lipsa => lipsa.Pole == "email");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "phone");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "name");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "shipping");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "payment");
        Assert.Contains(lipsi, lipsa => lipsa.Pole == "terms");
    }

    [Fact]
    public void Vsyaka_lipsa_nosi_i_trite_si_chasti()
    {
        var lipsi = CheckoutValidation.Proveri(
            new CheckoutFacts("", "", "", "", "", null, "", "", true, "", "", false),
            metodatIskaOfis: true);

        Assert.NotEmpty(lipsi);

        Assert.All(lipsi, lipsa =>
        {
            Assert.False(string.IsNullOrWhiteSpace(lipsa.Pole));
            Assert.False(string.IsNullOrWhiteSpace(lipsa.Kod));
            Assert.False(string.IsNullOrWhiteSpace(lipsa.Prichina));
        });
    }

    /// <summary>
    /// Едно поле дава най-много една липса. Две съобщения под един вход са
    /// две причини за една грешка — и човекът поправя само горната.
    /// </summary>
    [Fact]
    public void Edno_pole_ne_dava_dve_lipsi()
    {
        var lipsi = CheckoutValidation.Proveri(
            new CheckoutFacts("ne-e-imeyl", "12", "", "", "", null, "", "", true, "", "", false),
            metodatIskaOfis: true);

        var poPoleta = lipsi.GroupBy(lipsa => lipsa.Pole);

        Assert.All(poPoleta, grupa => Assert.Single(grupa));
    }
}
