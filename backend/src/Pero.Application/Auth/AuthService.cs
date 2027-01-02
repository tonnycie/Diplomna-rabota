using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Carts;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Application.Auth;

public class AuthService : IAuthService
{
    /// <summary>
    /// Хеш на парола, която никой не знае. Проверката срещу него върви
    /// толкова, колкото истинска проверка — иначе непознатият имейл се
    /// отличава по време: отговорът идва за три милисекунди вместо за
    /// седемдесет, и формата за вход пак става справочник, този път с
    /// хронометър вместо със съобщение.
    /// </summary>
    private static readonly Lazy<string> FalshivHash = new(
        () => new PasswordHasher<AppUser>().HashPassword(new AppUser(), "nyama-takava-parola"),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly IPeroDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly IJwtTokenService _tokens;
    private readonly IDateTime _clock;
    private readonly IAuditLog _audit;
    private readonly IEmailQueue _emails;
    private readonly IAppUrls _urls;
    private readonly ICartService _kolichki;

    public AuthService(
        IPeroDbContext context,
        UserManager<AppUser> userManager,
        IJwtTokenService tokens,
        IDateTime clock,
        IAuditLog audit,
        IEmailQueue emails,
        IAppUrls urls,
        ICartService kolichki)
    {
        _context = context;
        _userManager = userManager;
        _tokens = tokens;
        _clock = clock;
        _audit = audit;
        _emails = emails;
        _urls = urls;
        _kolichki = kolichki;
    }

    public async Task<Result<AuthResult>> LoginAsync(
        LoginRequest request,
        string? ip,
        Guid? guestCartId = null,
        CancellationToken cancellationToken = default)
    {
        var user = await NameriPoImeIliImeylAsync(request.Email);

        // Едно и също съобщение за непознат имейл и за грешна парола. Иначе
        // формата за вход се превръща в справочник кои имейли съществуват.
        // Дневникът обаче пази разликата — там тя е нужна.
        if (user is null)
        {
            // Времето на отговора също е съобщение — изравнява се нарочно.
            IzravniVremeto(request.Password);

            await ZapishiOtkazAsync(
                AuditActions.LoginFailed,
                request.Email,
                "nepoznat_imeyl",
                cancellationToken);

            return Result<AuthResult>.Failure("auth.invalid_credentials", "Грешен имейл или парола.");
        }

        if (!user.IsActive)
        {
            // Пак същото: отговорът е еднакъв с този за грешна парола, значи
            // и времето му трябва да е еднакво.
            IzravniVremeto(request.Password);

            await ZapishiOtkazAsync(
                AuditActions.LoginInactive,
                request.Email,
                "izklyuchen_profil",
                cancellationToken,
                user);

            return Result<AuthResult>.Failure("auth.invalid_credentials", "Грешен имейл или парола.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            await ZapishiOtkazAsync(
                AuditActions.LoginBlocked,
                request.Email,
                "zaklyuchen_profil",
                cancellationToken,
                user);

            return Result<AuthResult>.Failure(
                "auth.locked_out",
                "Профилът е временно блокиран след няколко неуспешни опита. Опитай пак по-късно.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            _audit.Add(
                AuditActions.LoginFailed,
                entityType: AppUser.AuditType,
                entityId: user.Id.ToString(),
                changes: new { imeyl = request.Email, prichina = "greshna_parola" },
                userId: user.Id,
                userEmail: user.Email);

            // AccessFailedAsync сам записва в базата — редът в дневника
            // пътува с него, в същата транзакция.
            await _userManager.AccessFailedAsync(user);

            return Result<AuthResult>.Failure("auth.invalid_credentials", "Грешен имейл или парола.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        _audit.Add(
            AuditActions.LoginSucceeded,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        // IssueAsync прави SaveChangesAsync — записът влиза с него.
        var izdaden = await IssueAsync(user, ip, cancellationToken, persistent: request.RememberMe);

        await SliyKolichkataAsync(guestCartId, user.Id, cancellationToken);

        return Result<AuthResult>.Success(izdaden);
    }

    /// <summary>
    /// Стойност с @ се търси по имейл, останалото — по потребителско име
    /// (решение 5). Потребителско име не може да съдържа @, значи двете
    /// множества не се застъпват и редът на проверките няма значение.
    /// </summary>
    private async Task<AppUser?> NameriPoImeIliImeylAsync(string identifikator) =>
        identifikator.Contains('@')
            ? await _userManager.FindByEmailAsync(identifikator)
            : await _userManager.FindByNameAsync(identifikator);

    public async Task<Result<AuthResult>> RefreshAsync(
        string? refreshToken,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Result<AuthResult>.Failure("auth.no_refresh_token", "Липсва refresh токен.");
        }

        var hash = _tokens.HashRefreshToken(refreshToken);

        var stored = await _context.RefreshTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            return Result<AuthResult>.Failure("auth.invalid_refresh_token", "Невалиден refresh токен.");
        }

        var now = _clock.Now;

        // Повторна поява на вече отменен токен значи, че някой има копие.
        // Цялата верига пада — и крадецът, и истинският собственик влизат наново.
        if (stored.IsRevoked)
        {
            // Ротиран и подаден втори път: някой има копие. Законният
            // собственик държи наследника и няма защо да подава стария.
            // Пада цялата верига — по-добре двамата да влязат наново,
            // отколкото крадецът да остане вътре.
            if (stored.WasRotated)
            {
                _audit.Add(
                    AuditActions.TokenReused,
                    entityType: AppUser.AuditType,
                    entityId: stored.UserId.ToString(),
                    changes: new { otmeneni = "vsichki_sesii_na_potrebitelya" },
                    userId: stored.UserId,
                    userEmail: stored.User?.Email);

                // RevokeAllForUserAsync прави SaveChangesAsync — записът влиза с него.
                await RevokeAllForUserAsync(stored.UserId, now, cancellationToken);

                return Result<AuthResult>.Failure(
                    "auth.token_reuse",
                    "Токенът вече е бил използван. Влез наново.");
            }

            // Отменен нарочно — изход, смяна на парола, деактивиране от
            // администратор. Другото устройство още не знае и опитва да
            // поднови; това не е кражба.
            // Каскада тук би събаряла и сесиите, които нарочно са оставени
            // живи: смяната на паролата би изхвърляла човека от таба, в който
            // стои, щом телефонът му опита да поднови — което става до
            // петнайсет минути само.
            return Result<AuthResult>.Failure(
                "auth.revoked_refresh_token",
                "Сесията е прекратена. Влез наново.");
        }

        if (stored.IsExpired(now))
        {
            return Result<AuthResult>.Failure("auth.expired_refresh_token", "Refresh токенът е изтекъл.");
        }

        if (stored.User is null || !stored.User.IsActive)
        {
            return Result<AuthResult>.Failure("auth.invalid_refresh_token", "Невалиден refresh токен.");
        }

        return Result<AuthResult>.Success(
            await IssueAsync(stored.User, ip, cancellationToken, replacing: stored));
    }

    public async Task<Result<bool>> LogoutAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Result<bool>.Success(true);
        }

        var hash = _tokens.HashRefreshToken(refreshToken);

        var stored = await _context.RefreshTokens
            .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);

        if (stored is not null && !stored.IsRevoked)
        {
            stored.RevokedAt = _clock.Now;

            _audit.Add(
                AuditActions.Logout,
                entityType: AppUser.AuditType,
                entityId: stored.UserId.ToString(),
                userId: stored.UserId);

            await _context.SaveChangesAsync(cancellationToken);
        }

        return Result<bool>.Success(true);
    }

    public async Task<Result<UserDto>> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return Result<UserDto>.Failure("auth.user_not_found", "Потребителят не е намерен.");
        }

        var roles = await _userManager.GetRolesAsync(user);

        return Result<UserDto>.Success(Map(user, roles));
    }

    public async Task<Result<bool>> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        string? currentRefreshToken,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null || !user.IsActive)
        {
            return Result<bool>.Failure("auth.user_not_found", "Потребителят не е намерен.");
        }

        var smyana = await _userManager.ChangePasswordAsync(
            user,
            request.CurrentPassword,
            request.NewPassword);

        if (!smyana.Succeeded)
        {
            _audit.Add(
                AuditActions.PasswordChangeFailed,
                entityType: AppUser.AuditType,
                entityId: user.Id.ToString(),
                changes: new { prichina = Kodove(smyana) },
                userId: user.Id,
                userEmail: user.Email);

            await _context.SaveChangesAsync(cancellationToken);

            return Result<bool>.Failure("auth.password_change_failed", Opisaniya(smyana));
        }

        var sega = _clock.Now;

        // Другите сесии падат: ако паролата се сменя, защото някой друг я е
        // знаел, той трябва да излезе. Текущата остава — човекът току-що
        // въведе старата парола и няма за какво да го изхвърляме от таба.
        var tekushtHash = string.IsNullOrWhiteSpace(currentRefreshToken)
            ? null
            : _tokens.HashRefreshToken(currentRefreshToken);

        await RevokeAllForUserAsync(user.Id, sega, cancellationToken, tekushtHash);

        var pismo = EmailTemplates.PasswordChanged(sega, null);
        await _emails.EnqueueAsync(user.Email!, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

        _audit.Add(
            AuditActions.PasswordChanged,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        // Приема и потребителско име (решение 14); писмото винаги отива на
        // имейла на профила.
        var user = await NameriPoImeIliImeylAsync(request.Email);

        // Непознат или изключен профил: записва се в дневника, но отговорът е
        // същият. Иначе формата става справочник кои имейли съществуват.
        if (user is null || !user.IsActive || user.Email is null)
        {
            _audit.Add(
                AuditActions.PasswordResetRequested,
                entityType: AppUser.AuditType,
                changes: new { imeyl = request.Email, prichina = "nepoznat_ili_izklyuchen" },
                userEmail: request.Email);

            await _context.SaveChangesAsync(cancellationToken);

            return Result<bool>.Success(true);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);

        // Зоната зависи от потребителя (Етап 9): клиент, забравил паролата си,
        // получаваше писмо към АДМИНИСТРАТИВНИЯ панел — вход, който не го пуска
        // никъде. Служебните роли водят в панела, клиентът — във витрината.
        var vrazka = _urls.ResetPassword(user.Email, token, await ZonataAsync(user));

        var pismo = EmailTemplates.PasswordReset(
            vrazka,
            SecurityDefaults.PasswordResetTokenLifespan);

        await _emails.EnqueueAsync(user.Email, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

        _audit.Add(
            AuditActions.PasswordResetRequested,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> AcceptInviteAsync(
        AcceptInviteRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // Едно и също съобщение за непознат имейл, изключен профил, изтекъл
        // токен и вече приета покана. Всяка разлика помежду им казва на
        // онзи, който опитва, нещо за чужд профил.
        if (user is null || !user.IsActive)
        {
            return Result<bool>.Failure("auth.invalid_invite", NevalidnaPokana);
        }

        // Поканата важи само докато няма парола. След това единственият път
        // към нова е „Забравена парола“ — иначе една стара покана, останала
        // в пощенска кутия, е вечен заден вход.
        if (await _userManager.HasPasswordAsync(user))
        {
            return Result<bool>.Failure("auth.invalid_invite", NevalidnaPokana);
        }

        var validen = await _userManager.VerifyUserTokenAsync(
            user,
            SecurityDefaults.InviteTokenProvider,
            SecurityDefaults.InvitePurpose,
            request.Token);

        if (!validen)
        {
            _audit.Add(
                AuditActions.InviteFailed,
                entityType: AppUser.AuditType,
                entityId: user.Id.ToString(),
                changes: new { prichina = "nevaliden_ili_iztekal_token" },
                userId: user.Id,
                userEmail: user.Email);

            await _context.SaveChangesAsync(cancellationToken);

            return Result<bool>.Failure("auth.invalid_invite", NevalidnaPokana);
        }

        var zadadena = await _userManager.AddPasswordAsync(user, request.Password);

        if (!zadadena.Succeeded)
        {
            // Слабата парола си заслужава истинското съобщение — тя не казва
            // нищо за чужд профил.
            return Result<bool>.Failure("auth.weak_password", Opisaniya(zadadena));
        }

        // Връзката е пристигнала на този имейл и човекът я е отворил, значи
        // имейлът е негов. Задава се СЛЕД паролата: ако тя се провали,
        // потвърждението не бива да остане.
        user.EmailConfirmed = true;

        _audit.Add(
            AuditActions.InviteAccepted,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // Едно и също съобщение за непознат имейл, изтекъл токен, вече
        // използван токен и подправен токен. Всяка разлика помежду им е
        // подсказка за онзи, който опитва.
        if (user is null || !user.IsActive)
        {
            return Result<bool>.Failure("auth.invalid_reset_token", NevalidnaVrazka);
        }

        var nulirne = await _userManager.ResetPasswordAsync(
            user,
            request.Token,
            request.NewPassword);

        if (!nulirne.Succeeded)
        {
            _audit.Add(
                AuditActions.PasswordResetFailed,
                entityType: AppUser.AuditType,
                entityId: user.Id.ToString(),
                changes: new { prichina = Kodove(nulirne) },
                userId: user.Id,
                userEmail: user.Email);

            await _context.SaveChangesAsync(cancellationToken);

            // Слабата парола си заслужава истинското съобщение — тя не казва
            // нищо за чуждия профил. Всичко останало остава безлично.
            var samoZaParolata = nulirne.Errors.All(
                greshka => greshka.Code != nameof(IdentityErrorDescriber.InvalidToken));

            return Result<bool>.Failure(
                samoZaParolata ? "auth.weak_password" : "auth.invalid_reset_token",
                samoZaParolata ? Opisaniya(nulirne) : NevalidnaVrazka);
        }

        var sega = _clock.Now;

        // Всичко отворено пада. Нулирането значи, че паролата е била извън
        // контрола на собственика — не знаем кой още седи вътре.
        await RevokeAllForUserAsync(user.Id, sega, cancellationToken);

        var pismo = EmailTemplates.PasswordChanged(sega, null);
        await _emails.EnqueueAsync(user.Email!, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

        _audit.Add(
            AuditActions.PasswordReset,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Пренася количката на госта в профилната след вход или регистрация
    /// (Етап 10, Р95).
    ///
    /// Отделен `SaveChangesAsync` е, не една транзакция с издаването на
    /// токена — и това е нарочно. Сливане, което падне, не бива да вземе
    /// входа със себе си: човек, който не може да влезе, защото количката му е
    /// повредена, няма как и да я поправи.
    ///
    /// Затова отказът на БАЗАТА се преглъща — но не мълчаливо: влиза в
    /// дневника. Два таба, които влизат едновременно, се бият за уникалния
    /// индекс на профилната количка, и това е единственият очакван начин тук
    /// да се стигне до отказ. Мълчаливо преглъщане би направило изгубена
    /// количка неразличима от количка, която никога не е имало.
    /// </summary>
    private async Task SliyKolichkataAsync(
        Guid? guestCartId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (guestCartId is not { } klyuch || klyuch == Guid.Empty)
        {
            return;
        }

        try
        {
            await _kolichki.SliyAsync(klyuch, userId, cancellationToken);
        }
        catch (DbUpdateException)
        {
            _audit.Add(
                AuditActions.CartMergeFailed,
                entityType: AppUser.AuditType,
                entityId: userId.ToString(),
                changes: new { kolichka = klyuch.ToString() },
                userId: userId);

            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    // --- Клиентският профил (Етап 9) ---------------------------------------

    public async Task<Result<AuthResult>> RegisterAsync(
        RegisterRequest request,
        string? ip,
        Guid? guestCartId = null,
        CancellationToken cancellationToken = default)
    {
        var imeyl = request.Email.Trim();

        // Заетото потребителско име е ПОЛЕВА грешка, нарочно различна от
        // неутралния отказ за зает имейл: без нея формата е неизползваема
        // (човекът няма как да познае кое име е свободно), а имената, за
        // разлика от имейлите, и без това са публични — списъкът ги показва.
        if (await _userManager.FindByNameAsync(request.Username) is not null)
        {
            return Result<AuthResult>.Failure(
                "auth.username_taken",
                "Потребителското име е заето. Избери друго.");
        }

        var zaet = await _userManager.FindByEmailAsync(imeyl);

        // Зает имейл НЕ се казва на непознат (критерий 2): формата за
        // регистрация иначе става справочник кои имейли имат профил, точно
        // както формата за вход. Затова отговорът е същият отказ, какъвто
        // получава и невалиден имейл, а истината влиза в дневника.
        //
        // Писмо „някой опита да се регистрира с твоя имейл“ НЕ се праща:
        // то е покана да се проверява кой има профил, с чужда поща за мишена.
        if (zaet is not null)
        {
            _audit.Add(
                AuditActions.CustomerRegisterRejected,
                entityType: AppUser.AuditType,
                entityId: zaet.Id.ToString(),
                changes: new { imeyl, prichina = "zaet_imeyl" },
                userEmail: imeyl);

            await _context.SaveChangesAsync(cancellationToken);

            return Result<AuthResult>.Failure("auth.register_failed", RegistraciyaOtkazana);
        }

        var sega = _clock.Now;

        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = request.Username.Trim(),
            Email = imeyl,
            FirstName = Podrjazan(request.FirstName),
            LastName = Podrjazan(request.LastName),
            CreatedAt = sega,
            IsActive = true,

            // Съгласията се записват с часа на регистрацията (решение 10).
            TermsAcceptedAt = sega,
            PrivacyAcceptedAt = sega,
            NewsletterSubscribed = request.Newsletter,
        };

        var sazdaden = await _userManager.CreateAsync(user, request.Password);

        if (!sazdaden.Succeeded)
        {
            // Слабата парола си заслужава истинското съобщение — тя не казва
            // нищо за чужд профил. Всичко останало остава безлично.
            var samoZaParolata = sazdaden.Errors.All(greshka =>
                greshka.Code != nameof(IdentityErrorDescriber.DuplicateEmail)
                && greshka.Code != nameof(IdentityErrorDescriber.DuplicateUserName));

            return Result<AuthResult>.Failure(
                samoZaParolata ? "auth.weak_password" : "auth.register_failed",
                samoZaParolata ? Opisaniya(sazdaden) : RegistraciyaOtkazana);
        }

        var vRolya = await _userManager.AddToRoleAsync(user, Roles.Customer);

        if (!vRolya.Succeeded)
        {
            // Профил без роля е профил, който не може нищо: по-добре да го
            // няма, отколкото да виси и да обърква следващия опит с „зает
            // имейл“.
            await _userManager.DeleteAsync(user);

            return Result<AuthResult>.Failure("auth.register_failed", RegistraciyaOtkazana);
        }

        await PrateniPotvarzhdenieAsync(user, sega, cancellationToken);

        _audit.Add(
            AuditActions.CustomerRegistered,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await _context.SaveChangesAsync(cancellationToken);

        // Влиза веднага (Р85): потвърждението е отделно състояние, не врата.
        // Иначе регистрацията завършва с екран „провери си пощата“ и клиентът
        // си отива — а магазинът го е загубил между две форми.
        var izdaden = await IssueAsync(user, ip, cancellationToken);

        // Количката се пренася и при регистрация, не само при вход: човекът
        // често добавя първо и се регистрира после — точно пътеката от макета
        // за потвърждението на поръчката.
        await SliyKolichkataAsync(guestCartId, user.Id, cancellationToken);

        return Result<AuthResult>.Success(izdaden);
    }

    public async Task<Result<bool>> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null || !user.IsActive)
        {
            await ZapishiNeuspeshnoPotvarzhdenieAsync(
                request.Email, "nepoznat_ili_izklyuchen", cancellationToken);

            return Result<bool>.Failure("auth.invalid_confirmation", NevalidnoPotvarzhdenie);
        }

        // Вече потвърден имейл не е грешка на човека: той е натиснал връзката
        // втори път, или я е отворил и от телефона си. Отговорът е успех —
        // състоянието, което иска, вече е налице.
        if (user.EmailConfirmed)
        {
            return Result<bool>.Success(true);
        }

        var potvardeno = await _userManager.ConfirmEmailAsync(user, request.Token);

        if (!potvardeno.Succeeded)
        {
            await ZapishiNeuspeshnoPotvarzhdenieAsync(
                request.Email, "nevaliden_token", cancellationToken, user);

            return Result<bool>.Failure("auth.invalid_confirmation", NevalidnoPotvarzhdenie);
        }

        _audit.Add(
            AuditActions.EmailConfirmed,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        var svarzani = await SvarzhiPorachkiteAsync(user, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        if (svarzani > 0)
        {
            _audit.Add(
                AuditActions.OrdersLinked,
                entityType: AppUser.AuditType,
                entityId: user.Id.ToString(),
                changes: new { Broy = svarzani },
                userId: user.Id,
                userEmail: user.Email);

            await _context.SaveChangesAsync(cancellationToken);
        }

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Поръчките на гост се връзват за профила при ПОТВЪРЖДАВАНЕ на имейла
    /// (Р127, Р155) — не при регистрация.
    ///
    /// Разликата не е формална. Регистрация с чужд имейл е безплатна: всеки
    /// може да напише чужд адрес и да натисне бутона. Потвърждението е онова,
    /// което доказва, че адресът е негов — а поръчките носят имена, адреси и
    /// телефони.
    ///
    /// Връзват се САМО поръчките без профил. Поръчка, която вече сочи към
    /// някого, си остава негова, дори имейлът да съвпада: същият адрес може да
    /// е бил ползван от двама души в едно домакинство.
    ///
    /// Връща броя на вързаните — той влиза в дневника, за да се обясни как
    /// чужди на пръв поглед поръчки са се появили в „Моите поръчки“.
    /// </summary>
    private async Task<int> SvarzhiPorachkiteAsync(
        AppUser user,
        CancellationToken cancellationToken)
    {
        if (user.Email is null)
        {
            return 0;
        }

        var porachki = await _context.Orders
            .Where(red => red.UserId == null && red.Email == user.Email)
            .ToListAsync(cancellationToken);

        foreach (var porachka in porachki)
        {
            porachka.UserId = user.Id;
        }

        return porachki.Count;
    }

    public async Task<Result<bool>> ResendConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null || !user.IsActive || user.Email is null)
        {
            return Result<bool>.Failure("auth.no_user", "Няма влязъл потребител.");
        }

        if (user.EmailConfirmed)
        {
            // Не е отказ: клиентът иска потвърден имейл и той вече е такъв.
            return Result<bool>.Success(true);
        }

        var sega = _clock.Now;

        // Прагът пази чужди пощенски кутии: бутонът не иска нищо освен влязъл
        // профил, а имейлът може да е на друг човек.
        if (user.EmailConfirmationSentAt is { } pratenoNa
            && sega - pratenoNa < SecurityDefaults.EmailConfirmationResendDelay)
        {
            return Result<bool>.Failure(
                "auth.confirmation_too_soon",
                "Писмото е изпратено преди малко. Изчакай няколко минути и опитай пак.");
        }

        await PrateniPotvarzhdenieAsync(user, sega, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Слага писмото в опашката и отбелязва кога — в ЕДНА транзакция с
    /// действието, което го е предизвикало (правило от Етап 1). Записът на
    /// часа е в същия `SaveChanges`: иначе праг, който пази чужда поща, може
    /// да не се запише, а писмото вече е тръгнало.
    /// </summary>
    private async Task PrateniPotvarzhdenieAsync(
        AppUser user,
        DateTimeOffset sega,
        CancellationToken cancellationToken)
    {
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var vrazka = _urls.ConfirmEmail(user.Email!, token);

        var pismo = EmailTemplates.ConfirmEmail(
            vrazka,
            SecurityDefaults.EmailConfirmationTokenLifespan);

        await _emails.EnqueueAsync(user.Email!, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

        user.EmailConfirmationSentAt = sega;

        // `UpdateAsync` минава през `UserManager`, защото той пипа и
        // `SecurityStamp`; тук стойността е обикновено поле и върви със
        // `SaveChanges` на контекста, в чиято транзакция е и писмото.
        _context.Users.Update(user);

        _audit.Add(
            AuditActions.EmailConfirmationSent,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await Task.CompletedTask;
    }

    private async Task ZapishiNeuspeshnoPotvarzhdenieAsync(
        string imeyl,
        string prichina,
        CancellationToken cancellationToken,
        AppUser? user = null)
    {
        _audit.Add(
            AuditActions.EmailConfirmationFailed,
            entityType: AppUser.AuditType,
            entityId: user?.Id.ToString(),
            userId: user?.Id,
            changes: new { imeyl, prichina },
            userEmail: imeyl);

        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// В коя част на магазина води връзката от писмото. Служебните роли —
    /// панел, всичко друго — витрина. Потребител без нито една роля също е
    /// „витрина“: това е клиент, чиято роля по някаква причина липсва, и
    /// панелът пак не би го пуснал никъде.
    /// </summary>
    private async Task<AppZone> ZonataAsync(AppUser user)
    {
        var roli = await _userManager.GetRolesAsync(user);

        return roli.Any(rolya => Roles.All.Contains(rolya, StringComparer.Ordinal))
            ? AppZone.Panel
            : AppZone.Vitrina;
    }

    private static string? Podrjazan(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private const string RegistraciyaOtkazana =
        "Регистрацията не стана. Провери имейла и паролата и опитай пак.";

    private const string NevalidnoPotvarzhdenie =
        "Връзката за потвърждение е невалидна или изтекла. Поискай нова от профила си.";

    private const string NevalidnaVrazka = "Връзката е невалидна или изтекла. Поискай нова.";

    private const string NevalidnaPokana =
        "Поканата е невалидна, изтекла или вече използвана. Поискай нова от администратор.";

    private static string Opisaniya(IdentityResult rezultat) =>
        string.Join(" ", rezultat.Errors.Select(greshka => greshka.Description));

    /// <summary>Кодовете, не описанията — дневникът иска стабилни стойности.</summary>
    private static string Kodove(IdentityResult rezultat) =>
        string.Join(",", rezultat.Errors.Select(greshka => greshka.Code));

    /// <summary>
    /// Отказан вход, при който нищо друго не се записва в базата — затова
    /// редът в дневника си иска свой `SaveChanges`.
    /// </summary>
    /// <summary>
    /// Изразходва толкова време, колкото би отнела истинска проверка на
    /// парола. Резултатът не се ползва — целта е цената, не отговорът.
    /// </summary>
    private void IzravniVremeto(string parola)
    {
        _ = _userManager.PasswordHasher.VerifyHashedPassword(
            new AppUser(), FalshivHash.Value, parola);
    }

    private async Task ZapishiOtkazAsync(
        string action,
        string imeyl,
        string prichina,
        CancellationToken cancellationToken,
        AppUser? user = null)
    {
        _audit.Add(
            action,
            entityType: AppUser.AuditType,
            entityId: user?.Id.ToString(),
            changes: new { imeyl, prichina },
            userId: user?.Id,
            userEmail: user?.Email ?? imeyl);

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<AuthResult> IssueAsync(
        AppUser user,
        string? ip,
        CancellationToken cancellationToken,
        RefreshToken? replacing = null,
        bool persistent = true)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var access = _tokens.CreateAccessToken(user.Id, user.Email ?? string.Empty, roles);
        var refresh = _tokens.CreateRefreshToken();
        var now = _clock.Now;

        // Изборът „Запомни ме“ пътува по веригата от токени (решение 13):
        // ротацията при /api/auth/refresh наследява стойността от стария,
        // иначе първото подновяване би направило сесийната бисквитка постоянна.
        var zapomni = replacing?.Persistent ?? persistent;

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refresh.TokenHash,
            ExpiresAt = refresh.ExpiresAt,
            CreatedAt = now,
            CreatedByIp = ip,
            Persistent = zapomni,
        });

        if (replacing is not null)
        {
            replacing.RevokedAt = now;
            replacing.ReplacedByTokenHash = refresh.TokenHash;
        }

        user.LastLoginAt = now;

        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResult(
            access.Token,
            access.ExpiresAt,
            refresh.Token,
            refresh.ExpiresAt,
            zapomni,
            Map(user, roles));
    }

    /// <param name="exceptTokenHash">
    /// Сесия, която да остане жива. Ползва се при смяна на парола: човекът е
    /// в този таб и го е доказал с текущата си парола.
    /// </param>
    private async Task RevokeAllForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        string? exceptTokenHash = null)
    {
        var active = await _context.RefreshTokens
            .Where(token => token.UserId == userId
                && token.RevokedAt == null
                && (exceptTokenHash == null || token.TokenHash != exceptTokenHash))
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.RevokedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static UserDto Map(AppUser user, IList<string> roles) =>
        new(
            user.Id,
            user.Email ?? string.Empty,
            user.UserName ?? string.Empty,
            user.FirstName,
            user.LastName,
            [.. roles]);
}
