using System.Globalization;
using System.Text;

namespace Pero.Domain.Common;

/// <summary>
/// Адресна част от име на кирилица.
///
/// Транслитерацията следва **Закона за транслитерацията** (ДВ 19/2009), а не
/// ISO 9. Причината е проста: ISO 9 дава „ŝ“ за щ и „ǎ“ за ъ — знаци, които в
/// адрес се кодират като %C5%9D и правят връзката нечетима. Законът дава
/// „sht“ и „a“, минава само с латиница без диакритики, и е същата система, с
/// която МВнР изписва имената в документите за самоличност.
/// </summary>
public static class Slug
{
    /// <summary>
    /// Чл. 4 от закона. Буквосъчетанията излизат сами: „дж“ става „dzh“,
    /// защото д е „d“, а ж е „zh“ — отделно правило не е нужно.
    /// </summary>
    private static readonly Dictionary<char, string> PoZakona = new()
    {
        ['а'] = "a",
        ['б'] = "b",
        ['в'] = "v",
        ['г'] = "g",
        ['д'] = "d",
        ['е'] = "e",
        ['ж'] = "zh",
        ['з'] = "z",
        ['и'] = "i",
        ['й'] = "y",
        ['к'] = "k",
        ['л'] = "l",
        ['м'] = "m",
        ['н'] = "n",
        ['о'] = "o",
        ['п'] = "p",
        ['р'] = "r",
        ['с'] = "s",
        ['т'] = "t",
        ['у'] = "u",
        ['ф'] = "f",
        ['х'] = "h",
        ['ц'] = "ts",
        ['ч'] = "ch",
        ['ш'] = "sh",
        ['щ'] = "sht",
        ['ъ'] = "a",
        ['ь'] = "y",
        ['ю'] = "yu",
        ['я'] = "ya",
    };

    /// <summary>
    /// Таванът по подразбиране съвпада с дължината на колоната `Slug`.
    /// </summary>
    public const int DefaultMaxLength = 200;

    /// <summary>
    /// Прави адресна част: транслитерира, снишава, оставя само букви, цифри и
    /// тирета. Връща празен низ, когато от входа не остава нищо годно — тогава
    /// извикващият решава какво да сложи, защото само той знае какво е имал.
    /// </summary>
    public static string Create(string? text, int maxLength = DefaultMaxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var latinica = Transliterate(text).ToLowerInvariant();
        var sglobena = new StringBuilder(latinica.Length);
        var predishnoTire = false;

        foreach (var znak in latinica)
        {
            if (znak is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                sglobena.Append(znak);
                predishnoTire = false;

                continue;
            }

            // Всичко останало — пунктуация, емоджи, арабски букви — става
            // едно тире. Поредните се свиват: „Перо — писалки“ не бива да
            // даде „pero---pisalki“.
            if (!predishnoTire && sglobena.Length > 0)
            {
                sglobena.Append('-');
                predishnoTire = true;
            }
        }

        return Otrezhi(sglobena.ToString().Trim('-'), maxLength);
    }

    /// <summary>
    /// Транслитерация по закона, със запазен регистър. Знаци, които не са
    /// българска буква, минават без промяна — латиницата и цифрите в
    /// „Parker Sonnet 2024“ остават както са.
    /// </summary>
    public static string Transliterate(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var rezultat = new StringBuilder(text.Length * 2);
        var duma = new StringBuilder();

        foreach (var znak in text)
        {
            // Думата се събира, защото правилото за „ия“ важи за КРАЯ НА
            // ДУМА, не за края на целия низ: „серия от писалки“ трябва да
            // даде „seria ot pisalki“.
            if (char.IsLetter(znak))
            {
                duma.Append(znak);

                continue;
            }

            Izsipi(rezultat, duma);
            rezultat.Append(znak);
        }

        Izsipi(rezultat, duma);

        return rezultat.ToString();
    }

    private static void Izsipi(StringBuilder rezultat, StringBuilder duma)
    {
        if (duma.Length == 0)
        {
            return;
        }

        rezultat.Append(Duma(duma.ToString()));
        duma.Clear();
    }

    private static string Duma(string duma)
    {
        var sglobena = new StringBuilder(duma.Length * 2);

        foreach (var znak in duma)
        {
            sglobena.Append(Znak(znak));
        }

        var rezultat = sglobena.ToString();

        // Изменението от 2006: буквосъчетанието „ия“ в края на думата се
        // предава с „ia“, не с „iya“. Затова „серия“ е „seria“, а
        // „България“ — „Bulgaria“. Правилото е единственото изключение в
        // закона и е причината транслитерацията да се прави по думи.
        if (duma.EndsWith("ия", StringComparison.OrdinalIgnoreCase) && rezultat.Length >= 3)
        {
            rezultat = string.Concat(rezultat.AsSpan(0, rezultat.Length - 3), "ia");
        }

        return rezultat;
    }

    private static string Znak(char znak)
    {
        var malka = char.ToLowerInvariant(znak);

        if (!PoZakona.TryGetValue(malka, out var latinski))
        {
            return znak.ToString();
        }

        if (!char.IsUpper(znak))
        {
            return latinski;
        }

        // „Ж“ става „Zh“, не „ZH“: в оригинала това е ЕДНА буква, затова и
        // главна е само първата. Иначе „Жълт“ би дало „ZHalt“.
        return string.Concat(
            char.ToUpperInvariant(latinski[0]).ToString(CultureInfo.InvariantCulture),
            latinski.AsSpan(1));
    }

    private static string Otrezhi(string slug, int maxLength)
    {
        if (maxLength <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxLength), maxLength, "Таванът трябва да е положителен.");
        }

        if (slug.Length <= maxLength)
        {
            return slug;
        }

        var otryazan = slug[..maxLength];
        var posledno = otryazan.LastIndexOf('-');

        // Реже се на граница на дума, когато тя е наблизо: „pisalki-s“ се
        // чете, „pisalki-s-per“ изглежда като грешка. Ако последното тире е
        // далеч назад, по-добре рязана дума, отколкото почти празен адрес.
        return posledno >= maxLength - 24 && posledno > 0
            ? otryazan[..posledno]
            : otryazan.TrimEnd('-');
    }
}
