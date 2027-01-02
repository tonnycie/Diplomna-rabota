using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Account;
using Pero.Application.Audit;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Media;
using Pero.Domain.Orders;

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
    private readonly IAccountService _accounts;

    public UserService(
        IPeroDbContext context,
        UserManager<AppUser> userManager,
        ICurrentUser currentUser,
        IDateTime clock,
        IAuditLog audit,
        IEmailQueue emails,
        IAppUrls urls,
        IAccountService accounts)
    {
        _context = context;
        _userManager = userManager;
        _currentUser = currentUser;
        _clock = clock;
        _audit = audit;
        _emails = emails;
        _urls = urls;
        _accounts = accounts;
    }

    public async Task<PagedResult<UserListItemDto>> SearchAsync(
        UserQuery query,
        CancellationToken cancellationToken = default)
    {
        // ВСИЧКИ профили — служители, клиенти и всяка нова роля (Р236, отменя
        // „само служители“ от Етап 9): една таблица като WordPress, с броячи
        // по роля. Търговският изглед на клиентите остава в „Клиенти“ (14.2).
        var potrebiteli = _context.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            // Like, а не Contains: сравнението минава по колацията на базата,
            // която за кирилица е нечувствителна към регистъра. Contains се
            // превежда в CHARINDEX и се държи различно.
            potrebiteli = potrebiteli.Where(user =>
                EF.Functions.Like(user.Email!, tarsene)
                || EF.Functions.Like(user.UserName!, tarsene)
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

        // Ролята, броят поръчки и миниатюрата се четат с подзаявки в СЪЩИЯ
        // SQL — списъкът прави постоянен брой заявки, не по една на ред.
        var redove = await potrebiteli
            .OrderBy(user => user.UserName)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(user => new
            {
                user.Id,
                user.Email,
                user.UserName,
                user.FirstName,
                user.LastName,
                user.IsActive,
                user.CreatedAt,
                user.LastLoginAt,
                HasPassword = user.PasswordHash != null,
                user.AvatarMediaFileId,
                ImaMiniatyura = user.AvatarMediaFileId != null
                    && _context.MediaRenditions.Any(versiya =>
                        versiya.MediaAssetId == user.AvatarMediaFileId
                        && versiya.Variant == MediaVariants.Thumb),
                // Правилото на Р160 (като бъдещото „Клиенти“): без „Отказана“
                // и „Върната“ и без кошчето (Р232). Изписано на място, защото
                // извикване на метод не се превежда в SQL.
                Orders = _context.Orders.Count(porachka =>
                    porachka.Email == user.Email
                    && porachka.TrashedAt == null
                    && porachka.Status != OrderStatus.Otkazana
                    && porachka.Status != OrderStatus.Vrasteno),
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
                user.UserName ?? string.Empty,
                user.FirstName,
                user.LastName,
                AppUser.BuildFullName(user.FirstName, user.LastName),
                user.Role,
                user.IsActive,
                user.HasPassword,
                AdresNaSnimkata(user.AvatarMediaFileId, user.ImaMiniatyura),
                user.Orders,
                user.CreatedAt,
                user.LastLoginAt))
            .ToList();

        return new PagedResult<UserListItemDto>(stranica, query.Page, query.PageSize, obshto);
    }

    public async Task<UserCountsDto> CountsAsync(CancellationToken cancellationToken = default)
    {
        var obshto = await _context.Users.CountAsync(cancellationToken);

        // Един GROUP BY по името на ролята — не по заявка на роля.
        var broyove = await _context.UserRoles
            .Join(
                _context.Roles,
                vrazka => vrazka.RoleId,
                red => red.Id,
                (vrazka, red) => red.Name!)
            .GroupBy(ime => ime)
            .Select(grupa => new UserRoleCountDto(grupa.Key, grupa.Count()))
            .ToListAsync(cancellationToken);

        // Редът на WordPress лентата: служебните по тежест, после новите по
        // азбучен ред, „Клиент“ последен — той е най-многобройният и най-малко
        // интересният за администратора.
        var podredeni = broyove
            .OrderBy(red => Tezhest(red.Role))
            .ThenBy(red => red.Role, StringComparer.Ordinal)
            .ToList();

        return new UserCountsDto(obshto, podredeni);
    }

    private static int Tezhest(string rolya)
    {
        var myasto = Array.IndexOf(Roles.All, rolya);

        if (myasto >= 0)
        {
            return myasto;
        }

        return string.Equals(rolya, Roles.Customer, StringComparison.Ordinal)
            ? int.MaxValue
            : Roles.All.Length;
    }

    public async Task<Result<UserDetailDto>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(kandidat => kandidat.Id == id, cancellationToken);

        if (user is null)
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

        var imeyl = user.Email ?? string.Empty;

        // Правилото на Р160 — същото като в списъка.
        var porachki = await _context.Orders
            .CountAsync(
                porachka => porachka.Email == imeyl
                    && porachka.TrashedAt == null
                    && porachka.Status != OrderStatus.Otkazana
                    && porachka.Status != OrderStatus.Vrasteno,
                cancellationToken);

        var imaMiniatyura = user.AvatarMediaFileId is not null
            && await _context.MediaRenditions.AnyAsync(
                versiya => versiya.MediaAssetId == user.AvatarMediaFileId
                    && versiya.Variant == MediaVariants.Thumb,
                cancellationToken);

        return Result<UserDetailDto>.Success(new UserDetailDto(
            user.Id,
            imeyl,
            user.UserName ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.FullName,
            await RolyaAsync(id, cancellationToken),
            user.IsActive,
            user.PasswordHash is not null,
            user.AvatarMediaFileId,
            AdresNaSnimkata(user.AvatarMediaFileId, imaMiniatyura),
            porachki,
            user.TermsAcceptedAt,
            user.PrivacyAcceptedAt,
            user.NewsletterSubscribed,
            user.CreatedAt,
            user.LastLoginAt,
            aktivniSesii,
            istoriya));
    }

    public async Task<Result<UserDetailDto>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        // Всяка роля от базата (решение 2) — не само трите служебни. Какво
        // може ролята, решават правата ѝ; поканата сама по себе си не дава
        // достъп.
        if (!await ImaRolyaAsync(request.Role, cancellationToken))
        {
            return Result<UserDetailDto>.Failure(
                "users.unknown_role",
                $"Няма роля „{request.Role}“.");
        }

        var imeyl = request.Email.Trim();

        var zhelano = Podrezhi(request.Username);

        if (zhelano is not null && await _userManager.FindByNameAsync(zhelano) is not null)
        {
            return Result<UserDetailDto>.Failure(
                "users.username_taken",
                "Потребителското име е заето. Избери друго.");
        }

        // Празното поле значи „изведи от имейла“ — същото правило като
        // миграцията (решение 5), с наставка при сблъсък.
        var username = zhelano ?? await SvobodnoImeAsync(Usernames.OtImeyl(imeyl));

        var user = new AppUser
        {
            UserName = username,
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

        if (user is null)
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
        if (!await ImaRolyaAsync(request.Role, cancellationToken))
        {
            return Result<UserDetailDto>.Failure(
                "users.unknown_role",
                $"Няма роля „{request.Role}“.");
        }

        var user = await _userManager.FindByIdAsync(id.ToString());

        if (user is null)
        {
            return Result<UserDetailDto>.Failure("users.not_found", NyamaGo);
        }

        if (request.AvatarMediaFileId is { } snimka
            && !await _context.MediaAssets.AnyAsync(fayl => fayl.Id == snimka, cancellationToken))
        {
            return Result<UserDetailDto>.Failure(
                "users.avatar_not_found",
                "Избраният файл не съществува в библиотеката.");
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
        user.AvatarMediaFileId = request.AvatarMediaFileId;

        // Промяната по имената и снимката се записва в дневника сама —
        // `AppUser` е `IAuditable`. Ролята не: тя живее в друга таблица.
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

        if (user is null)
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

        if (!sashtestvuva)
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

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(kandidat => kandidat.Id == id, cancellationToken);

        if (user is null)
        {
            return Result<bool>.Failure("users.not_found", NyamaGo);
        }

        // Трите забрани на решение 6 — и трите 409.
        if (_currentUser.UserId == id)
        {
            return Result<bool>.Failure(
                "users.self_delete",
                "Не можеш да изтриеш собствения си профил. Поискай друг администратор.");
        }

        var rolya = await RolyaAsync(id, cancellationToken);

        if (string.Equals(rolya, Roles.Administrator, StringComparison.Ordinal)
            && user.IsActive
            && !await ImaDrugAktivenAdminAsync(id, cancellationToken))
        {
            return Result<bool>.Failure(
                "users.last_admin",
                "Това е последният активен администратор. Първо направи друг потребител администратор.");
        }

        // Същото броене като колоната „Поръчки“ (Р160) — отказ с невидима
        // причина би изглеждал като каприз.
        var imeyl = user.Email ?? string.Empty;

        var porachki = await _context.Orders
            .CountAsync(
                porachka => porachka.Email == imeyl
                    && porachka.TrashedAt == null
                    && porachka.Status != OrderStatus.Otkazana
                    && porachka.Status != OrderStatus.Vrasteno,
                cancellationToken);

        if (porachki > 0)
        {
            return Result<bool>.Failure(
                "users.has_orders",
                "Профилът има поръчки и не може да се изтрие. Изключи профила вместо това.");
        }

        // Авторът на публикации не се трие (задача „Блог“, решение 10): и тези в
        // кошчето се броят, защото се връщат с автора си.
        if (await _context.BlogPosts.AnyAsync(publikaciya => publikaciya.AuthorId == id, cancellationToken))
        {
            return Result<bool>.Failure(
                "users.has_posts",
                "Потребителят е автор на публикации. Първо ги прехвърли на друг автор или ги изтрий.");
        }

        // Коментарите остават, подписани „Изтрит потребител“: името в тях е
        // лично, а профилът вече го няма. Ключът пада и по `SetNull`, но името
        // — само тук.
        var komentari = await _context.BlogComments
            .Where(komentar => komentar.UserId == id)
            .ToListAsync(cancellationToken);

        foreach (var komentar in komentari)
        {
            komentar.AuthorName = "Изтрит потребител";
            komentar.UserId = null;
        }

        // Отказани или върнати поръчки може да останат: те са документи и не
        // спират изтриването, но не бива да сочат към несъществуващ профил.
        // FK няма (поръчката е снимка) — зануляването е изрично.
        var ostanali = await _context.Orders
            .Where(porachka => porachka.UserId == id)
            .ToListAsync(cancellationToken);

        foreach (var porachka in ostanali)
        {
            porachka.UserId = null;
        }

        // Адресите, количката и сесиите падат по каскадите в базата;
        // дневникът нарочно няма чужд ключ и остава. Автоматичният запис
        // добавя реда `user.deleted` в същата транзакция.
        IdentityResult iztrit;

        try
        {
            iztrit = await _userManager.DeleteAsync(user);
        }
        catch (DbUpdateException)
        {
            // Публикация, записана между проверката и изтриването: ключът е
            // `Restrict` и базата отказва. Отговорът е същият като по-горе, не 500.
            if (await _context.BlogPosts.AnyAsync(publikaciya => publikaciya.AuthorId == id, cancellationToken))
            {
                return Result<bool>.Failure(
                    "users.has_posts",
                    "Потребителят е автор на публикации. Първо ги прехвърли на друг автор или ги изтрий.");
            }

            throw;
        }

        return iztrit.Succeeded
            ? Result<bool>.Success(true)
            : Result<bool>.Failure("users.delete_failed", Opisaniya(iztrit));
    }

    public async Task<Result<bool>> SendPasswordResetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(Kluch(id));

        if (user is null || user.Email is null)
        {
            return Result<bool>.Failure("users.not_found", NyamaGo);
        }

        if (!await _userManager.HasPasswordAsync(user))
        {
            return Result<bool>.Failure(
                "users.no_password",
                "Профилът още няма парола. Изпрати поканата отново — тя задава първата.");
        }

        // Същият поток като „Забравена парола“: същият доставчик на токени,
        // същото писмо, същият живот на връзката. Разликата е само кой натиска
        // бутона — и тя влиза в дневника.
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var vrazka = _urls.ResetPassword(user.Email, token, await ZonataAsync(user));

        var pismo = EmailTemplates.PasswordReset(
            vrazka,
            SecurityDefaults.PasswordResetTokenLifespan);

        await _emails.EnqueueAsync(
            user.Email, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

        _audit.Add(
            AuditActions.UserPasswordResetSent,
            entityType: AppUser.AuditType,
            entityId: Kluch(id),
            changes: new { imeyl = user.Email });

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<IReadOnlyList<CustomerAddressItem>>> AddressesAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var sashtestvuva = await _context.Users
            .AnyAsync(kandidat => kandidat.Id == id, cancellationToken);

        if (!sashtestvuva)
        {
            return Result<IReadOnlyList<CustomerAddressItem>>.Failure("users.not_found", NyamaGo);
        }

        // Преизползва четенето на профилната зона: един формат на адреса за
        // клиента и за панела, с фирмените полета и изчислените готовности.
        return await _accounts.AddressesAsync(id, cancellationToken);
    }

    private static string Kluch(Guid id) => id.ToString();

    /// <summary>
    /// Адресът на снимката за кръгчето в списъка: миниатюрата, щом е родена,
    /// иначе оригиналът. Null значи вграденото SVG.
    /// </summary>
    private static string? AdresNaSnimkata(Guid? mediaFileId, bool imaMiniatyura) =>
        mediaFileId is { } id
            ? MediaUrls.Za(id, imaMiniatyura ? MediaVariants.Thumb : null)
            : null;

    private Task<bool> ImaRolyaAsync(string rolya, CancellationToken cancellationToken) =>
        _context.Roles.AnyAsync(red => red.Name == rolya, cancellationToken);

    /// <summary>Свободно име от основата, с наставка 2, 3… при сблъсък.</summary>
    private async Task<string> SvobodnoImeAsync(string osnova)
    {
        var kandidat = osnova;
        var nomer = 2;

        while (await _userManager.FindByNameAsync(kandidat) is not null)
        {
            kandidat = Usernames.SNastavka(osnova, nomer);
            nomer++;
        }

        return kandidat;
    }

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
    /// В коя част на магазина води връзката от писмото — както при
    /// забравената парола: служебните роли в панела, всичко друго във
    /// витрината.
    /// </summary>
    private async Task<AppZone> ZonataAsync(AppUser user)
    {
        var roli = await _userManager.GetRolesAsync(user);

        return roli.Any(rolya => Roles.All.Contains(rolya, StringComparer.Ordinal))
            ? AppZone.Panel
            : AppZone.Vitrina;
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

        return await ImaDrugAktivenAdminAsync(cel.Id, cancellationToken)
            ? null
            : ("users.last_admin",
                "Това е последният активен администратор. Първо направи друг потребител администратор.");
    }

    private async Task<bool> ImaDrugAktivenAdminAsync(
        Guid osvenKogo,
        CancellationToken cancellationToken)
    {
        var drugiAdmini = await _context.Users
            .CountAsync(
                kandidat => kandidat.Id != osvenKogo
                    && kandidat.IsActive
                    && _context.UserRoles.Any(vrazka =>
                        vrazka.UserId == kandidat.Id
                        && _context.Roles.Any(red =>
                            red.Id == vrazka.RoleId && red.Name == Roles.Administrator)),
                cancellationToken);

        return drugiAdmini > 0;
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
