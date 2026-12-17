namespace Pero.Domain.Catalog;

/// <summary>Една снимка от галерията, сведена до това, което подредбата иска.</summary>
public readonly record struct GalleryShot(Guid ImageId, ProductImageRole? Role, int SortOrder);

/// <summary>
/// Правилата на галерията, като чисти функции.
///
/// Проучването дава две числа за тази секция: **42% от участниците преценяват
/// размера от снимките** (затова мащабната референция е отделна роля, а не
/// „някоя снимка“), и **при точки вместо миниатюри 50% не намират
/// допълнителните изображения** — тоест миниатюрите не са украса, а единствен
/// път до половината съдържание.
///
/// Тук живеят три решения:
///
/// 1. **Подредбата.** Главният кадър е първи, останалите — по своя ред.
///    Ролята бие ръчната подредба: редактор, който е сложил главната снимка
///    трета, е сгрешил, а страницата не бива да го повтаря пред клиента.
/// 2. **Снимката на варианта** (Р77). Вариант със своя снимка я показва при
///    избор; вариант без своя снимка НЕ пипа галерията. Галерия, която се
///    нулира при всеки избор, губи мястото на посетителя — а той тъкмо е
///    разглеждал детайла на перото.
/// 3. **Броят.** Проучването иска шест и изброява седем типа кадър.
///    <see cref="Malko"/> казва кога страницата е под минимума — числото
///    отива в панела като препоръка, не като забрана (Етап 5, Р42).
/// </summary>
public static class GalleryRules
{
    /// <summary>Колко снимки иска проучването. Препоръка, не условие.</summary>
    public const int PreporachanBroy = 6;

    /// <summary>
    /// Галерията в реда, в който се показва. Главният кадър е първи; при
    /// няколко главни печели по-малкият `SortOrder`, за да е еднозначно.
    /// </summary>
    public static IReadOnlyList<GalleryShot> Podredi(IEnumerable<GalleryShot> snimki) =>
        snimki
            .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
            .ThenBy(snimka => snimka.SortOrder)
            .ThenBy(snimka => snimka.ImageId)
            .ToList();

    /// <summary>
    /// Кой кадър е активен: снимката на варианта, ако има такава И тя е в
    /// галерията; инак първият кадър. Връща `null` само за продукт без нито
    /// една снимка — а такъв не може да бъде публикуван (Р42).
    /// </summary>
    public static Guid? Aktiven(IEnumerable<GalleryShot> podredeni, Guid? naVarianta)
    {
        var spisak = podredeni.ToList();

        if (naVarianta is { } negova && spisak.Any(snimka => snimka.ImageId == negova))
        {
            return negova;
        }

        return spisak.Count == 0 ? null : spisak[0].ImageId;
    }

    /// <summary>
    /// Под препоръчания брой ли е галерията. Панелът го казва на редактора;
    /// витрината не го показва на клиента.
    /// </summary>
    public static bool Malko(int broy) => broy < PreporachanBroy;

    /// <summary>
    /// Липсващите роли, в реда на проучването. Редактор, който вижда
    /// „липсва мащабна референция“, разбира какво да снима; редактор, който
    /// вижда само „4 от 6“, не разбира.
    /// </summary>
    public static IReadOnlyList<ProductImageRole> LipsvashtiRoli(
        IEnumerable<GalleryShot> snimki)
    {
        var imashti = snimki
            .Where(snimka => snimka.Role is not null)
            .Select(snimka => snimka.Role!.Value)
            .ToHashSet();

        return Enum.GetValues<ProductImageRole>()
            .Where(rolya => !imashti.Contains(rolya))
            .ToList();
    }
}
