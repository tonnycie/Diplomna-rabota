namespace Pero.Domain.Common;

/// <summary>
/// Дали две папки се застъпват: едната е същата като другата или е вътре в нея.
///
/// Файловете в папката със снимките излизат през публичен адрес, а документите
/// към поръчките носят име, телефон и адрес (решение Р182). Ако някой ден
/// настройката сложи едната папка в другата, разделянето остава само на думи,
/// а нищо не гърми. Затова API-то пита тук, преди да тръгне.
/// </summary>
public static class FolderOverlap
{
    /// <summary>
    /// Чака ПЪЛНИ пътища. Относителните зависят от работната папка на процеса,
    /// а тя не е работа на чиста функция: превръща ги този, който пита.
    /// </summary>
    public static bool Exists(string first, string second)
    {
        var parva = Normaliziran(first);
        var vtora = Normaliziran(second);

        return parva.StartsWith(vtora, StringComparison.OrdinalIgnoreCase)
            || vtora.StartsWith(parva, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Точно една черта накрая. Без нея `storage/media-2` би изглеждала като
    /// част от `storage/media`, защото низът наистина започва с него.
    /// </summary>
    private static string Normaliziran(string pat)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pat);

        return pat.Replace('\\', '/').TrimEnd('/') + '/';
    }
}
