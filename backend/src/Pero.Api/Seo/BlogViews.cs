using System.Globalization;
using Pero.Application.Blog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Seo;

/// <summary>
/// `/blog`, рендиран от сървъра (5.2): същите данни, които React получава от
/// `/api/blog/articles` и `/api/blog/sidebar`. `Articles` е `null`, когато
/// адресът носи непознат брой на страница: страницата излиза с главата си и
/// обяснението, а не бяла.
/// </summary>
public sealed record BlogListView(
    PagedResult<BlogArticleCard>? Articles,
    BlogSidebar Sidebar,
    BlogArticleQuery Query,
    string Intro,
    string? Problem);

/// <summary>
/// `/blog/{slug}`, рендиран от сървъра: статията, лентата, адресът за споделяне и
/// първите 20 коментара (6.2). `ShopName` е знакът на коментара от магазина.
/// `Sidebar` е `null` при „Широк“ шаблон: лентата не се чете и не се рисува.
/// </summary>
public sealed record BlogArticleView(
    BlogArticlePage Article,
    BlogSidebar? Sidebar,
    string ShareUrl,
    PagedResult<BlogCommentView> Comments,
    string ShopName);

/// <summary>Текстовете на блога в сървърния HTML — същите като в React.</summary>
public static class BlogText
{
    private static readonly CultureInfo Bg = CultureInfo.GetCultureInfo("bg-BG");

    /// <summary>Уводът под „Блог“ (5.3).</summary>
    public const string Intro =
        "Ръководства за избор, грижа за перото и сравнения между моделите. Кратки статии, които помагат да избереш веднъж и правилно.";

    /// <summary>„02.11.2026“ — денят по София (Р202).</summary>
    public static string Kratka(DateTimeOffset moment) => ShopTime.LocalOf(moment).ToString("dd.MM.yyyy", Bg);

    /// <summary>„28 октомври 2026“.</summary>
    public static string Dalga(DateTimeOffset moment) => ShopTime.LocalOf(moment).ToString("d MMMM yyyy", Bg);

    public static string Minuti(int broy) => $"{broy} мин. четене";

    public static string Komentari(int broy) => broy == 1 ? "1 коментар" : $"{broy} коментара";

    public static string Statii(int broy) => broy == 1 ? "1 статия" : $"{broy} статии";

    /// <summary>Двете букви в кръгчето до автора: „Мария Делчева“ → „МД“.</summary>
    public static string Initsiali(string ime)
    {
        var dumi = ime.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return string.Concat(dumi.Take(2).Select(duma => char.ToUpper(duma[0], Bg)));
    }
}
