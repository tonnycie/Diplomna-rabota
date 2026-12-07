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
