using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

/// <summary>
/// Транслитерацията следва Закона за транслитерацията (ДВ 19/2009). Тези
/// тестове са таблицата от закона, превърната в проверка: ако някой утре
/// „поправи“ едно съответствие, адресите на всички категории се сменят
/// наведнъж и старите влизат в `UrlRedirect` без причина.
/// </summary>
public class SlugTests
{
    [Theory]
    // Чл. 4: буквите, при които съответствието не е едно към едно.
    [InlineData("ж", "zh")]
    [InlineData("ц", "ts")]
    [InlineData("ч", "ch")]
    [InlineData("ш", "sh")]
    [InlineData("щ", "sht")]
    [InlineData("ъ", "a")]
    [InlineData("ь", "y")]
    [InlineData("ю", "yu")]
    [InlineData("я", "ya")]
    [InlineData("й", "y")]
    [InlineData("х", "h")]
    public void Zakonat_dava_tochno_tezi_saotvetstviya(string kirilica, string latinica)
    {
        Assert.Equal(latinica, Slug.Transliterate(kirilica));
    }

    [Theory]
    // Буквосъчетанието „дж“ се изписва „dzh“. Излиза само, защото д е „d“, а
    // ж е „zh“ — отделно правило няма и не бива да се добавя.
    [InlineData("джоб", "dzhob")]
    [InlineData("Щъркел", "Shtarkel")]
    [InlineData("Ъгълът", "Agalat")]
    [InlineData("Жълт", "Zhalt")]
    public void Dumite_se_translitererat_po_bukva(string kirilica, string latinica)
    {
        Assert.Equal(latinica, Slug.Transliterate(kirilica));
    }

    [Theory]
    // Изменението от 2006: „ия“ в края на ДУМАТА става „ia“, не „iya“.
    [InlineData("серия", "seria")]
    [InlineData("България", "Balgaria")]
    [InlineData("серия от писалки", "seria ot pisalki")]
    public void Iya_v_kraya_na_dumata_stava_ia(string kirilica, string latinica)
    {
        Assert.Equal(latinica, Slug.Transliterate(kirilica));
    }

    [Fact]
    public void Iya_v_sredata_na_dumata_ostava_iya()
    {
        // Правилото е за КРАЯ на думата. „Сиянието“ не свършва на „ия“ и
        // затова вътрешното „ия“ си остава „iya“ — иначе правилото би се
        // прилагало навсякъде и щеше да яде букви в средата.
        Assert.Equal("siyanieto", Slug.Transliterate("сиянието"));
    }

    [Fact]
    public void Glavnata_bukva_ostava_samo_parva()
    {
        // „Ж“ е ЕДНА буква в оригинала, значи „Zh“, не „ZH“.
        Assert.Equal("Zhaba", Slug.Transliterate("Жаба"));
        Assert.Equal("Shtastie", Slug.Transliterate("Щастие"));
    }

    [Fact]
    public void Latinicata_i_cifrite_minavat_bez_promyana()
    {
        Assert.Equal("Parker Sonnet 2024", Slug.Transliterate("Parker Sonnet 2024"));
    }

    [Theory]
    // Критерий 5 от плана на етапа.
    [InlineData("Писалки с перо", "pisalki-s-pero")]
    [InlineData("Ъгълът на щъркела", "agalat-na-shtarkela")]
    [InlineData("Parker Sonnet 2024", "parker-sonnet-2024")]
    [InlineData("Серия", "seria")]
    public void Slugat_e_malki_bukvi_i_tireta(string ime, string ochakvan)
    {
        Assert.Equal(ochakvan, Slug.Create(ime));
    }

    [Theory]
    // Поредните разделители се свиват до едно тире, а краищата се изчистват.
    [InlineData("Перо — писалки", "pero-pisalki")]
    [InlineData("  Писалки  ", "pisalki")]
    [InlineData("Перо!!! (нови)", "pero-novi")]
    [InlineData("--Перо--", "pero")]
    [InlineData("Цена: 100 €", "tsena-100")]
    public void Razdelitelite_se_svivat(string ime, string ochakvan)
    {
        Assert.Equal(ochakvan, Slug.Create(ime));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    [InlineData("€€€")]
    public void Vhod_bez_nishto_godno_dava_prazen_niz(string ime)
    {
        // Празен низ, не изключение и не измислена стойност: само
        // извикващият знае какво е имал и какво да сложи вместо това.
        Assert.Equal(string.Empty, Slug.Create(ime));
    }

    [Fact]
    public void Dalgiyat_slug_se_rezhe_na_granica_na_duma()
    {
        var rezultat = Slug.Create("Писалки с перо и мастило", maxLength: 16);

        // Целият slug е „pisalki-s-pero-i-mastilo“ — 24 знака. Отрязан на 16
        // дава „pisalki-s-pero-i“, а последното тире в него е преди „i“:
        // реже се там, за да не остане самотна буква.
        Assert.Equal("pisalki-s-pero", rezultat);
        Assert.DoesNotContain("--", rezultat, StringComparison.Ordinal);
        Assert.False(rezultat.EndsWith('-'));
    }

    [Fact]
    public void Tavan_nula_ili_po_malko_e_greshka()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Slug.Create("Писалки", maxLength: 0));
    }
}
