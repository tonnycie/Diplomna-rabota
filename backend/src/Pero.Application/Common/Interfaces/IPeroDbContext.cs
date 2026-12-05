using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Audit;
using Pero.Domain.Email;
using Pero.Domain.Identity;
using Pero.Domain.Media;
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

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
