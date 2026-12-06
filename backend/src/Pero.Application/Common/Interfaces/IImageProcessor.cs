namespace Pero.Application.Common.Interfaces;

/// <summary>Какво се знае за изображение, прочетено само от заглавието му.</summary>
public record ImageInfo(int Width, int Height, string ContentType);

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
    /// Прекодира изображението, като изхвърля всичко вградено в него.
    /// Форматът се пази — така прозрачността на PNG и анимацията на GIF
    /// оцеляват.
    /// </summary>
    ProcessedImage Strip(Stream content);

    /// <summary>
    /// Версия в WebP, свита до най-много <paramref name="maxWidth"/> пиксела
    /// по широчина. Никога не увеличава.
    /// </summary>
    ProcessedImage CreateWebp(Stream content, int maxWidth);
}
