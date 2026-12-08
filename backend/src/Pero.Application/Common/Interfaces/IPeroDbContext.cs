using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Audit;
using Pero.Domain.Email;
using Pero.Domain.Identity;
using Pero.Domain.Catalog;
using Pero.Domain.Media;
using Pero.Domain.Seo;
using Pero.Domain.Settings;

namespace Pero.Application.Common.Interfaces;

public interface IPeroDbContext
{
    DbSet<AppUser> Users { get; }

    DbSet<AppRole> Roles { get; }

    /// <summary>
    /// Връзката потребител–роля. Нужна е, защото ролята се чете и филтрира в
    /// списъка на потребителите, а `UserManager.GetRolesAsync` работи по един
    /// потребител — на страница от двайсет и пет това са двайсет и пет заявки.
    /// </summary>
    DbSet<IdentityUserRole<Guid>> UserRoles { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<SiteSetting> SiteSettings { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<OutboxEmail> EmailOutbox { get; }

    DbSet<MediaAsset> MediaAssets { get; }

    /// <summary>
    /// Версиите се четат и отделно от оригинала: отдаването на файл по
    /// път не знае на кой запис принадлежи, докато не го намери.
    /// </summary>
    DbSet<MediaRendition> MediaRenditions { get; }

    /// <summary>
    /// Цялото дърво. Чете се наведнъж, а не възел по възел: категориите са
    /// десетки, а обхождането надолу по заявка на ниво прави N+1 точно там,
    /// където всяка страница на витрината минава.
    /// </summary>
    DbSet<Category> Categories { get; }

    DbSet<Brand> Brands { get; }

    DbSet<ProductSeries> ProductSeries { get; }

    DbSet<Tag> Tags { get; }

    /// <summary>Групите за спецификациите: „Писане“, „Размери“.</summary>
    DbSet<AttributeGroup> AttributeGroups { get; }

    /// <summary>Атрибутите — четвъртата ос: свойството.</summary>
    DbSet<ProductAttribute> Attributes { get; }

    /// <summary>Речникът на стойностите за списък, множество и мостра.</summary>
    DbSet<AttributeValue> AttributeValues { get; }

    /// <summary>Кои атрибути са филтри в коя категория и в какъв ред.</summary>
    DbSet<CategoryAttribute> CategoryAttributes { get; }

    /// <summary>
    /// Пренасочванията. Пълни се от Етап 3, чете се от Етап 7 — всяка
    /// заявка, която иначе би станала 404, първо пита тук.
    /// </summary>
    DbSet<UrlRedirect> UrlRedirects { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
