using Pero.Application.Common.Models;

namespace Pero.Application.Blog;

/// <summary>
/// Блогът в магазина (5.1): едни данни за React и за сървърната страница (Р67).
/// </summary>
public interface IBlogArticleService
{
    /// <summary>
    /// Само публикуваните, най-новите отгоре. Непознат филтър дава празен
    /// списък; непознат брой на страница — `blog.page_size_invalid`.
    /// </summary>
    Task<Result<PagedResult<BlogArticleCard>>> ListAsync(
        BlogArticleQuery query,
        CancellationToken cancellationToken = default);

    Task<BlogSidebar> SidebarAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Публикувана и чернова се отварят; свалената е `blog.article_withdrawn`
    /// (410), останалото — `blog.article_not_found` (404). Като продукта.
    /// </summary>
    Task<Result<BlogArticlePage>> PageAsync(string slug, CancellationToken cancellationToken = default);
}
