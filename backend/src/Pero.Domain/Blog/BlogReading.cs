using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>„6 мин четене“ (1.1): думите в чистия текст, по 200 на минута.</summary>
public static class BlogReading
{
    public const int DumiNaMinuta = 200;

    /// <summary>Нагоре до цяла минута, най-малко една: „0 мин“ не е време.</summary>
    public static int Minuti(string? html) =>
        Math.Max(1, (Dumi(html) + DumiNaMinuta - 1) / DumiNaMinuta);

    /// <summary>Дума е всичко между интервали, в което има буква или цифра — като в редактора.</summary>
    public static int Dumi(string? html) =>
        HtmlText.Plain(html)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Count(duma => duma.Any(char.IsLetterOrDigit));
}
