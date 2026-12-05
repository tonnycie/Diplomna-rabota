using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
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

    public AuthService(
        IPeroDbContext context,
        UserManager<AppUser> userManager,
        IJwtTokenService tokens,
        IDateTime clock,
        IAuditLog audit,
        IEmailQueue emails,
        IAppUrls urls)
    {
        _context = context;
        _userManager = userManager;
        _tokens = tokens;
        _clock = clock;
        _audit = audit;
        _emails = emails;
        _urls = urls;
    }

    public async Task<Result<AuthResult>> LoginAsync(
        LoginRequest request,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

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
        return Result<AuthResult>.Success(await IssueAsync(user, ip, cancellationToken));
    }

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
        _emails.Enqueue(user.Email!, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody);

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
        var user = await _userManager.FindByEmailAsync(request.Email);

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
        var vrazka = _urls.ResetPassword(user.Email, token);

        var pismo = EmailTemplates.PasswordReset(
            vrazka,
            SecurityDefaults.PasswordResetTokenLifespan);

        _emails.Enqueue(user.Email, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody);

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
        _emails.Enqueue(user.Email!, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody);

        _audit.Add(
            AuditActions.PasswordReset,
            entityType: AppUser.AuditType,
            entityId: user.Id.ToString(),
            userId: user.Id,
            userEmail: user.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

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
        RefreshToken? replacing = null)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var access = _tokens.CreateAccessToken(user.Id, user.Email ?? string.Empty, roles);
        var refresh = _tokens.CreateRefreshToken();
        var now = _clock.Now;

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refresh.TokenHash,
            ExpiresAt = refresh.ExpiresAt,
            CreatedAt = now,
            CreatedByIp = ip,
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
        new(user.Id, user.Email ?? string.Empty, user.FirstName, user.LastName, [.. roles]);
}
