namespace Pero.Domain.Catalog;

/// <summary>
/// Текстът на категорията, разделен на ВЪВЕДЕНИЕ (горе) и СЪДЪРЖАНИЕ (под
/// списъка) — секции 3 и 15 от проучването, решение Р71.
///
/// Най-тежката находка за категорийната страница е измерима: основният местен
/// конкурент започва филтърния си панел на 698 px от 900-пикселов екран,
/// защото над него стоят 336 px SEO текст. Contentsquare мери, че средният
/// посетител вижда около половината страница (50,5% на десктоп) — тоест този
/// магазин показва на половината си посетители текст и нищо друго.
///
/// Две полета в базата биха поискали от редактора да реши кое къде, при всяка
/// категория, завинаги. Едно поле, разделено по изречения, не му дава избор
/// да сгреши: горе влизат най-много две изречения, останалото пада под
/// списъка, където мястото е безплатно.
/// </summary>
public static class CategoryIntro
{
    /// <summary>Колко изречения стоят над решетката.</summary>
    public const int IzrecheniyaGore = 2;

    /// <summary>
    /// Въведението: първите най-много две изречения. Празен текст дава празно
    /// въведение, а не празен абзац — H1 и броят резултати не бива да се
    /// разделят от нищо.
    /// </summary>
    public static string Intro(string? opisanie) =>
        string.Join(' ', Izrecheniya(opisanie).Take(IzrecheniyaGore)).Trim();

    /// <summary>Останалото, за под списъка.</summary>
    public static string Below(string? opisanie) =>
        string.Join(' ', Izrecheniya(opisanie).Skip(IzrecheniyaGore)).Trim();

    /// <summary>
    /// Изреченията. Краят на изречение е точка, въпросителен или удивителен
    /// знак, следван от бял знак или от края на текста. Две изключения, и
    /// двете премерени върху текста, който редакторът пише:
    ///
    /// „1.5“ не разделя, защото след точката няма бял знак — това излиза от
    /// самото правило. „гр. София“ обаче БИ разделило, затова има втора
    /// проверка: кратка дума преди точката (до три знака, без цифри) е
    /// съкращение, не край на изречение — „гр.“, „ул.“, „т.“, „стр.“.
    ///
    /// Остава случаят „работи с перо М.“ — изречение, което свършва с
    /// едносрична дума и точка. Приема се, че такова няма: текстът на
    /// категория е проза, а цената на грешката е едно изречение, което слиза
    /// под списъка, вместо да стои горе.
    /// </summary>
    private static List<string> Izrecheniya(string? opisanie)
    {
        if (string.IsNullOrWhiteSpace(opisanie))
        {
            return [];
        }

        var tekst = opisanie.Trim();
        var izrecheniya = new List<string>();
        var nachalo = 0;

        for (var i = 0; i < tekst.Length; i++)
        {
            if (tekst[i] is not ('.' or '!' or '?'))
            {
                continue;
            }

            var sledvashtiyat = i + 1 < tekst.Length ? tekst[i + 1] : ' ';

            if (!char.IsWhiteSpace(sledvashtiyat) && i + 1 != tekst.Length)
            {
                continue;
            }

            if (tekst[i] == '.' && SakrashtenieLiE(tekst, i))
            {
                continue;
            }

            izrecheniya.Add(tekst[nachalo..(i + 1)].Trim());
            nachalo = i + 1;
        }

        if (nachalo < tekst.Length)
        {
            var ostatak = tekst[nachalo..].Trim();

            if (ostatak.Length > 0)
            {
                izrecheniya.Add(ostatak);
            }
        }

        return izrecheniya;
    }

    /// <summary>
    /// Съкращение ли е думата точно преди точката: до три знака и без цифри.
    /// Проверява се НАЗАД от точката, до първия бял знак — така „гр.“ в
    /// „гр. София“ и „т.“ в „т. 1.5“ не разделят изречение.
    /// </summary>
    private static bool SakrashtenieLiE(string tekst, int poziciyaNaTochkata)
    {
        var nachaloNaDumata = poziciyaNaTochkata;

        while (nachaloNaDumata > 0 && !char.IsWhiteSpace(tekst[nachaloNaDumata - 1]))
        {
            nachaloNaDumata--;
        }

        var duma = tekst[nachaloNaDumata..poziciyaNaTochkata];

        return duma.Length is > 0 and <= 3 && !duma.Any(char.IsDigit);
    }
}
