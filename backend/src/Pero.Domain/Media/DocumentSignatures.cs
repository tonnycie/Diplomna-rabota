namespace Pero.Domain.Media;

/// <summary>
/// Разпознава документ по първите му байтове (решение Р183). Засега само PDF:
/// гаранции и инструкции.
///
/// Отделен клас от <see cref="ImageSignatures"/>, защото двата отговора водят
/// на различни места: снимката минава през прекодиране, а документът се пази,
/// какъвто е. В един списък PDF би стигнал до библиотеката за снимки, която за
/// него вика външна програма.
/// </summary>
public static class DocumentSignatures
{
    public const string Pdf = "application/pdf";

    /// <summary>
    /// Типът или null. Подписът трябва да е в самото НАЧАЛО. Част от четците го
    /// търсят и до 1024-ия байт, но файл, който започва с нещо друго, може да е
    /// едновременно PDF и HTML.
    /// </summary>
    public static string? DetectContentType(ReadOnlySpan<byte> start) =>
        start.StartsWith("%PDF-"u8) ? Pdf : null;

    /// <summary>Разширението за приет тип, или null, ако типът не е документ.</summary>
    public static string? ExtensionFor(string contentType) =>
        string.Equals(contentType, Pdf, StringComparison.OrdinalIgnoreCase) ? ".pdf" : null;
}
