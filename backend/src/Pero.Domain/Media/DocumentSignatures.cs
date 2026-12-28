using System.IO.Compression;

namespace Pero.Domain.Media;

/// <summary>
/// Разпознава документ по съдържанието му (решения Р183 и Р226): PDF по
/// първите байтове, DOCX по ZIP подпис и `word/document.xml` в архива.
///
/// Отделен клас от <see cref="ImageSignatures"/>, защото двата отговора водят
/// на различни места: снимката минава през прекодиране, а документът се пази,
/// какъвто е. В един списък PDF би стигнал до библиотеката за снимки, която за
/// него вика външна програма.
/// </summary>
public static class DocumentSignatures
{
    public const string Pdf = "application/pdf";

    /// <summary>Типът на `.docx` (Р226). Старият двоичен `.doc` (OLE) не се приема.</summary>
    public const string Docx =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    /// <summary>
    /// Типът или null, само по началото на файла. Подписът на PDF трябва да е в
    /// самото НАЧАЛО. Част от четците го търсят и до 1024-ия байт, но файл,
    /// който започва с нещо друго, може да е едновременно PDF и HTML.
    ///
    /// DOCX оттук не се познава: ZIP подпис имат всички архиви, а дали вътре
    /// има документ, казва само целият файл — <see cref="DetectContentType(byte[])"/>.
    /// </summary>
    public static string? DetectContentType(ReadOnlySpan<byte> start) =>
        start.StartsWith("%PDF-"u8) ? Pdf : null;

    /// <summary>
    /// Типът или null, по целия файл: PDF по началото, после DOCX по архива.
    /// Качването минава оттук — то и без това държи целия файл в паметта.
    /// </summary>
    public static string? DetectContentType(byte[] bytes) =>
        DetectContentType(bytes.AsSpan()) ?? (EDocx(bytes) ? Docx : null);

    /// <summary>Разширението за приет тип, или null, ако типът не е документ.</summary>
    public static string? ExtensionFor(string contentType)
    {
        if (string.Equals(contentType, Pdf, StringComparison.OrdinalIgnoreCase))
        {
            return ".pdf";
        }

        return string.Equals(contentType, Docx, StringComparison.OrdinalIgnoreCase)
            ? ".docx"
            : null;
    }

    /// <summary>
    /// ZIP не значи DOCX: всеки архив започва с „PK“. Документът се познава по
    /// `word/document.xml` вътре — счупен или отрязан архив не е документ.
    /// </summary>
    private static bool EDocx(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("PK\u0003\u0004"u8))
        {
            return false;
        }

        try
        {
            using var arhiv = new ZipArchive(
                new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);

            return arhiv.GetEntry("word/document.xml") is not null;
        }
        catch (InvalidDataException)
        {
            // Отрязан или нарочно развален архив: четецът на централната
            // директория не го разбира, значи и Word не би го отворил.
            return false;
        }
    }
}
