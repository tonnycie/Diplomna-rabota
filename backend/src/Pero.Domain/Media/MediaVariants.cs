namespace Pero.Domain.Media;

/// <summary>
/// Версиите, които се правят от всяка снимка, и широчините им. Имената стоят
/// тук, а не в услугата, защото се пишат в базата и се четат от панела — три
/// места, които не бива да се разминат.
/// </summary>
public static class MediaVariants
{
    /// <summary>Миниатюра в лентата под главното изображение.</summary>
    public const string Thumb = "thumb";

    /// <summary>Карта в списък и в категорийната страница.</summary>
    public const string Card = "card";

    /// <summary>Главното изображение на продуктовата страница.</summary>
    public const string Gallery = "gallery";

    /// <summary>Увеличен изглед при щракване.</summary>
    public const string Zoom = "zoom";

    /// <summary>
    /// Широчините в пиксели. Височината се изчислява по съотношението —
    /// изрязване няма: продуктова снимка, изрязана в квадрат, губи точно
    /// върха на перото, тоест това, за което човек я отваря.
    ///
    /// Числата са двойни спрямо местата в макета, защото екраните с двойна
    /// плътност искат двойно: миниатюрата се показва на 80 пиксела, картата
    /// на 200.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> ShirochinaPoVariant =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [Thumb] = 160,
            [Card] = 400,
            [Gallery] = 800,
            [Zoom] = 1600,
        };

    public static readonly string[] All = [Thumb, Card, Gallery, Zoom];

    /// <summary>
    /// Пази ли версията движението на анимиран файл (решение Р184). Малките са
    /// само първият кадър: списък, в който плочките мърдат, пречи на четенето.
    /// </summary>
    public static bool IsAnimated(string variant) => variant is Gallery or Zoom;

    /// <summary>
    /// Кои версии се правят за снимка с тази ширина. Подредени са по големина и
    /// се спира на първата, която покрива целия оригинал: по-големите от нея
    /// биха дали същия файл под друго име, защото обработката не увеличава.
    ///
    /// Анимираният файл стига винаги поне до <see cref="Gallery"/>. Иначе малък
    /// GIF няма нито една анимирана версия.
    /// </summary>
    public static IReadOnlyList<string> For(int width, bool animated)
    {
        var nuzhni = new List<string>();

        foreach (var variant in All)
        {
            nuzhni.Add(variant);

            var pokriva = ShirochinaPoVariant[variant] >= width;

            if (pokriva && (!animated || IsAnimated(variant)))
            {
                break;
            }
        }

        return nuzhni;
    }

    /// <summary>
    /// Коя версия да се върне на мястото на такава, която не е правена, защото
    /// снимката е малка (Р184): последната направена. Null значи, че няма
    /// никаква и остава оригиналът.
    ///
    /// По реда на <see cref="All"/>, а не по ширина. При GIF от 300 пиксела
    /// `card` и `gallery` са еднакво широки, а движи се само втората.
    /// </summary>
    public static string? Fallback(IEnumerable<string> made)
    {
        var napraveni = made.ToHashSet(StringComparer.Ordinal);

        return All.LastOrDefault(napraveni.Contains);
    }

    /// <summary>
    /// Размерът, до който се свива снимка с дадени размери. Никога не
    /// увеличава: снимка 300 пиксела широка, разтеглена до 1600, изглежда
    /// по-зле от липсваща и заема повече място от оригинала.
    /// </summary>
    public static (int Width, int Height) Smali(int shirochina, int visochina, int tavan)
    {
        if (shirochina <= 0 || visochina <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(shirochina),
                "Размерите на снимката трябва да са положителни числа.");
        }

        if (tavan <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tavan), "Таванът трябва да е положително число.");
        }

        if (shirochina <= tavan)
        {
            return (shirochina, visochina);
        }

        var novaVisochina = (int)Math.Round(visochina * (double)tavan / shirochina);

        // Много широка и ниска снимка (панорама 10000x3) би дала височина 0
        // след закръгляване, а изображение с нулева височина не е изображение.
        return (tavan, Math.Max(1, novaVisochina));
    }
}
