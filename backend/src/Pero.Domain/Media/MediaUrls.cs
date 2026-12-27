namespace Pero.Domain.Media;

/// <summary>
/// Адресите, на които се четат снимките.
///
/// Стоят тук, а не в услугата за медията, защото галерията на продукта,
/// списъкът на библиотеката и панелът ги искат еднакви. Докато бяха частен
/// помощник в една услуга, второто място трябваше да ги препише — а преписан
/// адрес се разминава при първата промяна.
/// </summary>
public static class MediaUrls
{
    /// <summary>Оригиналът, както е качен.</summary>
    public static string Za(Guid id) => $"/media/{id}";

    /// <summary>Версия по име от <see cref="MediaVariants"/>; празно значи оригиналът.</summary>
    public static string Za(Guid id, string? variant) =>
        string.IsNullOrEmpty(variant) ? Za(id) : $"/media/{id}/{variant}";

    /// <summary>Оригиналът като прикачен файл: браузърът го сваля, вместо да го отвори.</summary>
    public static string ZaSvalyane(Guid id) => $"/media/{id}/download";
}
