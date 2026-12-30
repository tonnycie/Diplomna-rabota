using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Audit;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Application.Users;

public class UserService : IUserService
{
    /// <summary>Колко реда от дневника влизат в детайлния изглед.</summary>
    private const int IstoriyaRedove = 20;

    private const string NyamaGo = "Потребителят не е намерен.";

    private readonly IPeroDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTime _clock;
    private readonly IAuditLog _audit;
    private readonly IEmailQueue _emails;
    private readonly IAppUrls _urls;

    public UserService(
        IPeroDbContext context,
        UserManager<AppUser> userManager,
        ICurrentUser currentUser,
        IDateTime clock,
        IAuditLog audit,
        IEmailQueue emails,
        IAppUrls urls)
    {
        _context = context;
        _userManager = userManager;
        _currentUser = currentUser;
        _clock = clock;
        _audit = audit;
        _emails = emails;
        _urls = urls;
    }

    public async Task<PagedResult<UserListItemDto>> SearchAsync(
        UserQuery query,
        CancellationToken cancellationToken = default)
    {
        // САМО служителите (Етап 9). Клиентите са в същата таблица — един вход,
        // една ротация на токена (Р88) — но нямат работа в екрана, от който
        // администраторът кани хора и сменя роли: първите сто регистрации го
        // заливат, а филтърът по роля не помага, защото подразбирането му е
        // „всички“.
        //
        // Проверката е „има служебна роля“, НЕ „няма клиентска“: второто
        // пропуска всеки бъдещ профил без роля, а първото го изключва по
        // подразбиране. Клиентите получават свой екран в Етап 14 (Ф2.4).
        var potrebiteli = _context.Users
            .AsNoTracking()
            .Where(user => _context.UserRoles.Any(vrazka =>
                vrazka.UserId == user.Id
                && _context.Roles.Any(red =>
                    red.Id == vrazka.RoleId && Roles.All.Contains(red.Name!))));

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            // Like, а не Contains: сравнението минава по колацията на базата,
            // която за кирилица е нечувствителна към регистъра. Contains се
            // превежда в CHARINDEX и се държи различно.
            potrebiteli = potrebiteli.Where(user =>
                EF.Functions.Like(user.Email!, tarsene)
                || EF.Functions.Like(user.FirstName!, tarsene)
                || EF.Functions.Like(user.LastName!, tarsene));
        }

        if (query.IsActive is not null)
        {
            potrebiteli = potrebiteli.Where(user => user.IsActive == query.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var rolya = query.Role;

            potrebiteli = potrebiteli.Where(user => _context.UserRoles.Any(vrazka =>
                vrazka.UserId == user.Id
                && _context.Roles.Any(red => red.Id == vrazka.RoleId && red.Name == rolya)));
        }

        var obshto = await potrebiteli.CountAsync(cancellationToken);

        // Ролята се чете с подзаявка в същия SQL. Алтернативата —
        // UserManager.GetRolesAsync за всеки ред — е двайсет и пет заявки на
        // страница.
        var redove = await potrebiteli
            .OrderBy(user => user.Email)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(user => new
            {
                user.Id,
                user.Email,
                user.FirstName,
                user.LastName,
                user.IsActive,
                user.CreatedAt,
                user.LastLoginAt,
                HasPassword = user.PasswordHash != null,
                Role = _context.UserRoles
                    .Where(vrazka => vrazka.UserId == user.Id)
                    .Join(
                        _context.Roles,
                        vrazka => vrazka.RoleId,
                        red => red.Id,
                        (vrazka, red) => red.Name)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var stranica = redove
            .Select(user => new UserListItemDto(
                user.Id,
                user.Email ?? string.Empty,
                user.FirstName,
                user.LastName,
                AppUser.BuildFullName(user.FirstName, user.LastName),
                user.Role,
                user.IsActive,
                user.HasPassword,
                user.CreatedAt,
                user.LastLoginAt))
            .ToList();

        return new PagedResult<UserListItemDto>(stranica, query.Page, query.PageSize, obshto);
    }

    public async Task<Result<UserDetailDto>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(kandidat => kandidat.Id == id, cancellationToken);

        // Клиентът не е „потребител“ за този екран (Етап 9): той няма служебна
        // роля, а екранът показва роля, кани и отменя сесии. Отговорът е
        // същият отказ като за несъществуващ профил — администраторът няма
        // какво да прави тук, а клиентите получават свой екран в Етап 14.
        //
        // Проверката е СЛЕД четенето нарочно: тя иска ролите, а те идват от
        // друга таблица. Един отказ за двата случая значи и че администратор,
        // който налучква ид-та, не разбира кое съществува.
        if (user is null || !await EsluzhitelAsync(id, cancellationToken))
        {
            return Result<UserDetailDto>.Failure("users.not_found", NyamaGo);
        }

        var sega = _clock.Now;

        var aktivniSesii = await _context.RefreshTokens
            .CountAsync(
                token => token.UserId == id && token.RevokedAt == null && token.ExpiresAt > sega,
                cancellationToken);

        var kluch = id.ToString();

        var istoriya = await _context.AuditLogs
            .AsNoTracking()
            .Where(red => red.EntityType == AppUser.AuditType && red.EntityId == kluch)
            .OrderByDescending(red => red.OccurredAt)
            .ThenByDescending(red => red.Id)
            .Take(IstoriyaRedove)
            .Select(red => new AuditEntryDto(
                red.Id,
                red.OccurredAt,
                red.UserId,
                red.UserEmail,
                red.Action,
                red.EntityType,
                red.EntityId,
                red.Changes,
                red.Ip))
            .ToListAsync(cancellationToken);

        return Result<UserDetailDto>.Success(new UserDetailDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.FullName,
            await RolyaAsync(id, cancellationToken),
            user.IsActive,
            user.PasswordHash is not null,
            user.CreatedAt,
            user.LastLoginAt,
            aktivniSesii,
            istoriya));
    }

    public async Task<Result<UserDetailDto>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Roles.All.Contains(request.Role, StringComparer.Ordinal))
        {
            return Result<UserDetailDto>.Failure(
                "users.unknown_role",
                $"Няма роля „{request.Role}“.");
        }

        var imeyl = request.Email.Trim();

        var user = new AppUser
        {
            UserName = imeyl,
            Email = imeyl,
            FirstName = Podrezhi(request.FirstName),
            LastName = Podrezhi(request.LastName),

            // Потвърждава се от самата покана: човекът доказва, че е получил
            // писмото, когато задава парола по връзката от него.
            EmailConfirmed = false,
            CreatedAt = _clock.Now,
            IsActive = true,
        };

        // Нарочно БЕЗ парола — решение Р9. Администраторът не бива да я знае,
        // а профил без хеш не може да влезе: между създаването и приемането
        // на поканата няма прозорец, в който някой друг да го ползва.
        var sazdaden = await _userManager.CreateAsync(user);

        if (!sazdaden.Succeeded)
        {
            return Result<UserDetailDto>.Failure("users.create_failed", Opisaniya(sazdaden));
        }

        var prisvoena = await _userManager.AddToRoleAsync(user, request.Role);

        if (!prisvoena.Succeeded)
        {
            // Ролята е валидирана преди това, значи дотук се стига само при
            // липсваща роля в базата. Потребител без роля обърква списъка и
            // не може нищо — по-добре да го няма, отколкото да виси като
            // половин запис. Изтриването оставя своя следа в дневника.
            await _userManager.DeleteAsync(user);

            return Result<UserDetailDto>.Failure("users.role_failed", Opisaniya(prisvoena));
        }

        await IzpratiPokanaAsync(user, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(user.Id, cancellationToken);
    }

    public async Task<Result<bool>> ResendInviteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(Kluch(id));

        if (user is null || !await EsluzhitelAsync(id, cancellationToken))
        {
            return Result<bool>.Failure("users.not_found", NyamaGo);
        }

        if (await _userManager.HasPasswordAsync(user))
        {
            return Result<bool>.Failure(
                "users.already_active",
                "Потребителят вече е задал парола. Ако я е забравил, нека ползва „Забравена парола“.");
        }

        await IzpratiPokanaAsync(user, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<UserDetailDto>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Roles.All.Contains(request.Role, StringComparer.Ordinal))
        {
            return Result<UserDetailDto>.Failure(
                "users.unknown_role",
                $"Няма роля „{request.Role}“.");
        }

        var user = await _userManager.FindByIdAsync(id.ToString());

        // Клиентът не се „редактира“ оттук — иначе администратор, който знае
        // ид на клиент, го прави управител с една заявка. Отказът е същият
        // като за несъществуващ профил.
        if (user is null || !await EsluzhitelAsync(id, cancellationToken))
        {
            return Result<UserDetailDto>.Failure("users.not_found", NyamaGo);
        }

        var starataRolya = await RolyaAsync(id, cancellationToken);
        var rolyataSeSmenya = !string.Equals(starataRolya, request.Role, StringComparison.Ordinal);

        if (rolyataSeSmenya)
        {
            var zabrana = await ZabranaAsync(user, request.Role, null, cancellationToken);

            if (zabrana is not null)
            {
                return Result<UserDetailDto>.Failure(zabrana.Value.Code, zabrana.Value.Error);
            }
        }

        user.FirstName = Podrezhi(request.FirstName);
        user.LastName = Podrezhi(request.LastName);

        // Промяната по имената се записва в дневника сама — `AppUser` е
        // `IAuditable`. Ролята не: тя живее в друга таблица.
        var zapazen = await _userManager.UpdateAsync(user);

        if (!zapazen.Succeeded)
        {
            return Result<UserDetailDto>.Failure("users.update_failed", Opisaniya(zapazen));
        }

        if (rolyataSeSmenya)
        {
            var smyana = await SmeniRolyataAsync(user, starataRolya, request.Role);

            if (!smyana.Succeeded)
            {
                return Result<UserDetailDto>.Failure("users.role_failed", Opisaniya(smyana));
            }

            // Ролите пътуват в самия access токен. Без отмяна човекът носи
            // старите си права още петнайсет минути, а refresh токенът му
            // издава нов с тях — четиринайсет дни.
            var otmeneni = await OtmeniVsichkiSesiiAsync(id, cancellationToken);

            _audit.Add(
                AuditActions.UserRoleChanged,
                entityType: AppUser.AuditType,
                entityId: Kluch(id),
                changes: new { predi = starataRolya, sled = request.Role, otmeneni_sesii = otmeneni });

            await _context.SaveChangesAsync(cancellationToken);
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<bool>> SetActiveAsync(
        Guid id,
        bool active,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(kandidat => kandidat.Id == id, cancellationToken);

        if (user is null || !await EsluzhitelAsync(id, cancellationToken))
        {
            return Result<bool>.Failure("users.not_found", NyamaGo);
        }

        // Идемпотентно: панелът може да изпрати същото действие два пъти, а
        // дневникът не бива да се пълни със записи „нищо не се промени“.
        if (user.IsActive == active)
        {
            return Result<bool>.Success(true);
        }

        var zabrana = await ZabranaAsync(user, null, active, cancellationToken);

        if (zabrana is not null)
        {
            return Result<bool>.Failure(zabrana.Value.Code, zabrana.Value.Error);
        }

        user.IsActive = active;

        if (!active)
        {
            // Иначе достъпът живее до изтичането на access токена, а refresh
            // токенът му издава нов — деактивирането би важало след дни.
            await OtmeniVsichkiSesiiAsync(id, cancellationToken);
        }

        // Записът в дневника идва сам: `IsActive` не е в черния списък, значи
        // автоматичният запис го хваща като `user.updated` с преди и след.
        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> RevokeSessionsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var sashtestvuva = await _context.Users
            .AnyAsync(kandidat => kandidat.Id == id, cancellationToken);

        if (!sashtestvuva || !await EsluzhitelAsync(id, cancellationToken))
        {
            return Result<bool>.Failure("users.not_found", NyamaGo);
        }

        var otmeneni = await OtmeniVsichkiSesiiAsync(id, cancellationToken);

        _audit.Add(
            AuditActions.UserSessionsRevoked,
            entityType: AppUser.AuditType,
            entityId: Kluch(id),
            changes: new { otmeneni_sesii = otmeneni });

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    private static string Kluch(Guid id) => id.ToString();

    /// <summary>
    /// Има ли профилът СЛУЖЕБНА роля (Етап 9). Пази целия този екран от
    /// клиентите: списъкът, детайлът, поканата, смяната на роля, включването и
    /// отмяната на сесии.
    ///
    /// Пита за „има служебна роля“, не за „няма клиентска“: второто пропуска
    /// всеки профил без роля, а първото го изключва по подразбиране. Разликата
    /// е важна точно защото следващият етап ще добави нещо — профил на гост,
    /// служебен акаунт за интеграция — и то не бива да стане редактируемо само
    /// защото никой не се е сетил да го изключи.
    /// </summary>
    private Task<bool> EsluzhitelAsync(Guid id, CancellationToken cancellationToken) =>
        _context.UserRoles
            .AnyAsync(
                vrazka => vrazka.UserId == id
                    && _context.Roles.Any(red =>
                        red.Id == vrazka.RoleId && Roles.All.Contains(red.Name!)),
                cancellationToken);

    /// <summary>
    /// Слага поканата в опашката и отбелязва в дневника. Писмото и записът
    /// влизат в ChangeTracker-а — изпращат се при SaveChangesAsync на
    /// извикващия, значи в същата транзакция като създаването.
    /// </summary>
    private async Task IzpratiPokanaAsync(AppUser user, CancellationToken cancellationToken)
    {
        // GenerateUserTokenAsync не приема CancellationToken — токенът се
        // подписва в паметта, без обръщане към базата.
        var token = await _userManager.GenerateUserTokenAsync(
            user,
            SecurityDefaults.InviteTokenProvider,
            SecurityDefaults.InvitePurpose);

        var pismo = EmailTemplates.Invite(
            _urls.AcceptInvite(user.Email!, token),
            _currentUser.Email ?? "Администратор",
            SecurityDefaults.InviteTokenLifespan);

        await _emails.EnqueueAsync(user.Email!, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

        _audit.Add(
            AuditActions.UserInvited,
            entityType: AppUser.AuditType,
            entityId: Kluch(user.Id),
            changes: new { imeyl = user.Email });
    }

    /// <summary>
    /// Проверките, които пазят системата от това да остане без достъп до себе
    /// си. Връща причината, ако действието е забранено.
    /// </summary>
    private async Task<(string Code, string Error)?> ZabranaAsync(
        AppUser cel,
        string? novaRolya,
        bool? novaAktivnost,
        CancellationToken cancellationToken)
    {
        var tovaSamAz = _currentUser.UserId == cel.Id;

        if (tovaSamAz && novaAktivnost == false)
        {
            return ("users.self_deactivate",
                "Не можеш да деактивираш собствения си профил. Поискай друг администратор.");
        }

        var tekushtaRolya = await RolyaAsync(cel.Id, cancellationToken);

        if (tovaSamAz
            && novaRolya is not null
            && !string.Equals(novaRolya, tekushtaRolya, StringComparison.Ordinal))
        {
            return ("users.self_role_change",
                "Не можеш да смениш собствената си роля. Поискай друг администратор.");
        }

        // Защита в дълбочина. При горните две правила тя е недостижима: който
        // изпълнява действието, сам е администратор и се брои, а за себе си
        // вече е спрян. Остава, защото е евтина — една заявка — и пази
        // бъдещите пътища: изтриване на потребител, групова операция,
        // или разхлабване на правилата по-горе.
        var celtaEAdmin = string.Equals(tekushtaRolya, Roles.Administrator, StringComparison.Ordinal);

        var otnemaDostap = novaAktivnost == false
            || (novaRolya is not null
                && !string.Equals(novaRolya, Roles.Administrator, StringComparison.Ordinal));

        if (!celtaEAdmin || !otnemaDostap)
        {
            return null;
        }

        var drugiAdmini = await _context.Users
            .CountAsync(
                kandidat => kandidat.Id != cel.Id
                    && kandidat.IsActive
                    && _context.UserRoles.Any(vrazka =>
                        vrazka.UserId == kandidat.Id
                        && _context.Roles.Any(red =>
                            red.Id == vrazka.RoleId && red.Name == Roles.Administrator)),
                cancellationToken);

        return drugiAdmini > 0
            ? null
            : ("users.last_admin",
                "Това е последният активен администратор. Първо направи друг потребител администратор.");
    }

    private async Task<IdentityResult> SmeniRolyataAsync(
        AppUser user,
        string? staraRolya,
        string novaRolya)
    {
        if (staraRolya is not null)
        {
            var svalena = await _userManager.RemoveFromRoleAsync(user, staraRolya);

            if (!svalena.Succeeded)
            {
                return svalena;
            }
        }

        return await _userManager.AddToRoleAsync(user, novaRolya);
    }

    private Task<string?> RolyaAsync(Guid userId, CancellationToken cancellationToken) =>
        _context.UserRoles
            .Where(vrazka => vrazka.UserId == userId)
            .Join(
                _context.Roles,
                vrazka => vrazka.RoleId,
                red => red.Id,
                (vrazka, red) => red.Name)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Отменя активните сесии и връща колко са били.</summary>
    private async Task<int> OtmeniVsichkiSesiiAsync(Guid userId, CancellationToken cancellationToken)
    {
        var aktivni = await _context.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        var sega = _clock.Now;

        foreach (var token in aktivni)
        {
            // Нарочно без `ReplacedByTokenHash`: това е отмяна, не ротация, и
            // следващият опит за подновяване трябва да даде обикновен 401, а
            // не да се третира като кражба.
            token.RevokedAt = sega;
        }

        return aktivni.Count;
    }

    private static string? Podrezhi(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private static string Opisaniya(IdentityResult rezultat) =>
        string.Join(" ", rezultat.Errors.Select(greshka => greshka.Description));
}
