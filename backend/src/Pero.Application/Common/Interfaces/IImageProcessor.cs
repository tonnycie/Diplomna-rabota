namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Какво се знае за изображение, прочетено само от заглавието му.
///
/// При анимация размерите са на ПЛАТНОТО, не на кадрите: кадърът често е само
/// променената част, а в паметта всеки заема цялото платно.
/// </summary>
public record ImageInfo(int Width, int Height, string ContentType, int Frames = 1);

/// <summary>Готово изображение, заедно с размерите, които наистина е получило.</summary>
public record ProcessedImage(byte[] Bytes, int Width, int Height, string ContentType, string Extension);

/// <summary>
/// Обработката на изображения. Отделена зад интерфейс, защото е единственото
/// място, където влиза външна библиотека с нативен код — ако някога се смени,
/// се сменя един клас, а не всяко място, където се прави версия.
/// </summary>
public interface IImageProcessor
{
    /// <summary>
    /// Размерите и форматът, прочетени от заглавието, без пикселите да се
    /// декодират. Точно това трябва преди проверката на тавана: иначе за да
    /// се разбере, че снимката е прекалено голяма, тя вече е в паметта.
    /// </summary>
    ImageInfo ReadInfo(Stream content);

    /// <summary>
    /// Прекодира изображението, като изхвърля всичко вградено в него, а
    /// цветовете превръща в sRGB. Форматът се пази — така прозрачността на PNG
    /// и анимацията на GIF и WebP оцеляват.
    ///
    /// Изключение е HEIC, който излиза като JPEG (Р183): повечето браузъри не
    /// го показват.
    /// </summary>
    ProcessedImage Strip(Stream content);

    /// <summary>
    /// Версия в WebP, свита до най-много <paramref name="maxWidth"/> пиксела
    /// по широчина. Никога не увеличава.
    /// </summary>
    /// <param name="animated">
    /// Дали версията пази движението, ако файлът е анимация (Р184). Без него
    /// излиза първият кадър. За неподвижна снимка е без значение.
    /// </param>
    ProcessedImage CreateWebp(Stream content, int maxWidth, bool animated = false);
}
