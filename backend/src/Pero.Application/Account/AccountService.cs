using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Customers;
using Pero.Domain.Identity;

namespace Pero.Application.Account;

public class AccountService : IAccountService
{
    private const string NyamaAdres = "account.address_not_found";
    private const string NyamaProfil = "account.not_found";

    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;
    private readonly UserManager<AppUser> _userManager;
    private readonly IAuditLog _audit;

    public AccountService(
        IPeroDbContext context,
        IDateTime clock,
        UserManager<AppUser> userManager,
        IAuditLog audit)
    {
        _context = context;
        _clock = clock;
        _userManager = userManager;
        _audit = audit;
    }

    public async Task<Result<AccountProfile>> ProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == userId, cancellationToken);

        return user is null
            ? Result<AccountProfile>.Failure(NyamaProfil, "Няма такъв профил.")
            : Result<AccountProfile>.Success(Kakto(user));
    }

    public async Task<Result<AccountProfile>> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(red => red.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result<AccountProfile>.Failure(NyamaProfil, "Няма такъв профил.");
        }

        user.FirstName = Podrjazan(request.FirstName);
        user.LastName = Podrjazan(request.LastName);
        user.PhoneNumber = Podrjazan(request.Phone);

        // Null значи „без промяна“ — клиент пуска и спира бюлетина си сам
        // (решение 10), но стара форма без полето не бива да го отписва.
        if (request.NewsletterSubscribed is { } byuletin)
        {
            user.NewsletterSubscribed = byuletin;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<AccountProfile>.Success(Kakto(user));
    }

    public async Task<Result<AccountProfile>> ChangeUsernameAsync(
        Guid userId,
        ChangeUsernameRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
        {
            return Result<AccountProfile>.Failure(NyamaProfil, "Няма такъв профил.");
        }

        var staroto = user.UserName;
        var novoto = request.Username.Trim();

        if (string.Equals(staroto, novoto, StringComparison.Ordinal))
        {
            // Идемпотентно: същото име не е грешка и не пълни дневника.
            return Result<AccountProfile>.Success(Kakto(user));
        }

        // SetUserNameAsync минава през валидатора на Identity: знаците
        // (AllowedUserNameCharacters) и уникалността се проверяват там и
        // отказът идва с българско съобщение от PeroIdentityErrorDescriber.
        var smyana = await _userManager.SetUserNameAsync(user, novoto);

        if (!smyana.Succeeded)
        {
            var zaeto = smyana.Errors.Any(greshka =>
                greshka.Code == nameof(IdentityErrorDescriber.DuplicateUserName));

            return Result<AccountProfile>.Failure(
                zaeto ? "account.username_taken" : "account.username_invalid",
                Opisaniya(smyana));
        }

        // Изричен ред: автоматичният `user.updated` на SetUserNameAsync е от
        // SaveChanges на Identity, преди нашият контекст да знае за какво е.
        // Този тук казва и ЗАЩО — смяна от самия собственик.
        _audit.Add(
            AuditActions.UserUsernameChanged,
            entityType: AppUser.AuditType,
            entityId: userId.ToString(),
            changes: new { predi = staroto, sled = novoto });

        await _context.SaveChangesAsync(cancellationToken);

        return Result<AccountProfile>.Success(Kakto(user));
    }

    public async Task<Result<AccountProfile>> SetAvatarAsync(
        Guid userId,
        ChangeAvatarRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(red => red.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result<AccountProfile>.Failure(NyamaProfil, "Няма такъв профил.");
        }

        if (request.AvatarMediaFileId is { } snimka
            && !await _context.MediaAssets.AnyAsync(fayl => fayl.Id == snimka, cancellationToken))
        {
            return Result<AccountProfile>.Failure(
                "account.avatar_not_found",
                "Избраният файл не съществува в библиотеката.");
        }

        user.AvatarMediaFileId = request.AvatarMediaFileId;

        // Записът в дневника идва сам — `AvatarMediaFileId` не е скрита колона.
        await _context.SaveChangesAsync(cancellationToken);

        return Result<AccountProfile>.Success(Kakto(user));
    }

    public async Task<Result<IReadOnlyList<CustomerAddressItem>>> AddressesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var adresi = await ChetiAsync(userId, cancellationToken);

        return Result<IReadOnlyList<CustomerAddressItem>>.Success(adresi);
    }

    public async Task<Result<CustomerAddressItem>> AddAddressAsync(
        Guid userId,
        AddressInput request,
        CancellationToken cancellationToken = default)
    {
        var svoi = await _context.CustomerAddresses
            .Where(adres => adres.UserId == userId)
            .ToListAsync(cancellationToken);

        if (svoi.Count >= CustomerLimits.MaksimumAdresi)
        {
            return Result<CustomerAddressItem>.Failure(
                "account.too_many_addresses",
                $"Адресната книга побира до {CustomerLimits.MaksimumAdresi} адреса."
                + " Изтрий някой, за да добавиш нов.");
        }

        var parviyat = svoi.Count == 0;

        var adresat = new CustomerAddress
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            CreatedAt = _clock.Now,

            // Първият адрес става по подразбиране и за двете: клиент с един
            // адрес, който не е по подразбиране, кара плащането да пита
            // „кой от един?“.
            IsDefaultShipping = parviyat,
            IsDefaultBilling = parviyat,

            SortOrder = svoi.Count == 0 ? 0 : svoi.Max(adres => adres.SortOrder) + 1,
        };

        Popalni(adresat, request);

        _context.CustomerAddresses.Add(adresat);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<CustomerAddressItem>.Success(Kakto(adresat));
    }

    public async Task<Result<CustomerAddressItem>> UpdateAddressAsync(
        Guid userId,
        Guid addressId,
        AddressInput request,
        CancellationToken cancellationToken = default)
    {
        var adresat = await NameriAsync(userId, addressId, cancellationToken);

        if (adresat is null)
        {
            return Result<CustomerAddressItem>.Failure(NyamaAdres, NyamaTakavAdres);
        }

        Popalni(adresat, request);

        adresat.UpdatedAt = _clock.Now;

        await _context.SaveChangesAsync(cancellationToken);

        return Result<CustomerAddressItem>.Success(Kakto(adresat));
    }

    public async Task<Result<bool>> DeleteAddressAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken = default)
    {
        var svoi = await _context.CustomerAddresses
            .Where(adres => adres.UserId == userId)
            .OrderBy(adres => adres.SortOrder)
            .ThenBy(adres => adres.Id)
            .ToListAsync(cancellationToken);

        var adresat = svoi.FirstOrDefault(adres => adres.Id == addressId);

        if (adresat is null)
        {
            return Result<bool>.Failure(NyamaAdres, NyamaTakavAdres);
        }

        var beshePodrazbiraneDostavka = adresat.IsDefaultShipping;
        var beshePodrazbiraneFakturirane = adresat.IsDefaultBilling;

        _context.CustomerAddresses.Remove(adresat);

        // Подразбирането се наследява от следващия по ред. Иначе книгата
        // остава с адреси и без избран, а плащането пита наново при всяка
        // поръчка — точно работата, която адресната книга спестява.
        var ostavashti = svoi.Where(adres => adres.Id != addressId).ToList();

        if (ostavashti.Count > 0)
        {
            if (beshePodrazbiraneDostavka)
            {
                ostavashti[0].IsDefaultShipping = true;
            }

            if (beshePodrazbiraneFakturirane)
            {
                ostavashti[0].IsDefaultBilling = true;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<IReadOnlyList<CustomerAddressItem>>> SetDefaultAddressAsync(
        Guid userId,
        Guid addressId,
        SetDefaultAddressRequest request,
        CancellationToken cancellationToken = default)
    {
        var svoi = await _context.CustomerAddresses
            .Where(adres => adres.UserId == userId)
            .ToListAsync(cancellationToken);

        var adresat = svoi.FirstOrDefault(adres => adres.Id == addressId);

        if (adresat is null)
        {
            return Result<IReadOnlyList<CustomerAddressItem>>.Failure(NyamaAdres, NyamaTakavAdres);
        }

        if (!request.Shipping && !request.Billing)
        {
            return Result<IReadOnlyList<CustomerAddressItem>>.Failure(
                "account.nothing_to_set",
                "Трябва да е посочено поне едно: доставка или фактуриране.");
        }

        // Задаването СВАЛЯ стария по същата отметка — точно един за доставка и
        // точно един за фактуриране. Свалянето минава през всички, не само
        // през стария: ако данните някак са се разминали, това ги оправя.
        if (request.Shipping)
        {
            foreach (var adres in svoi)
            {
                adres.IsDefaultShipping = adres.Id == addressId;
            }
        }

        if (request.Billing)
        {
            foreach (var adres in svoi)
            {
                adres.IsDefaultBilling = adres.Id == addressId;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<IReadOnlyList<CustomerAddressItem>>.Success(
            await ChetiAsync(userId, cancellationToken));
    }

    // --- Помощници ---------------------------------------------------------

    private const string NyamaTakavAdres = "Няма такъв адрес.";

    /// <summary>
    /// Чужд адрес НЕ се отличава от несъществуващ: и двата дават `null`,
    /// значи и двата дават 404. Отделен 403 за чужд запис потвърждава, че
    /// такъв запис съществува — а това е точно информацията, която чужд
    /// човек няма право да получи.
    /// </summary>
    private Task<CustomerAddress?> NameriAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken) =>
        _context.CustomerAddresses
            .FirstOrDefaultAsync(
                adres => adres.Id == addressId && adres.UserId == userId,
                cancellationToken);

    private async Task<IReadOnlyList<CustomerAddressItem>> ChetiAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var redove = await _context.CustomerAddresses
            .AsNoTracking()
            .Where(adres => adres.UserId == userId)
            .OrderBy(adres => adres.SortOrder)
            .ThenBy(adres => adres.Id)
            .ToListAsync(cancellationToken);

        return redove.Select(Kakto).ToList();
    }

    private static void Popalni(CustomerAddress adresat, AddressInput request)
    {
        adresat.Label = request.Label.Trim();
        adresat.RecipientName = request.RecipientName.Trim();
        adresat.Phone = request.Phone.Trim();
        adresat.Country = request.Country.Trim();
        adresat.City = request.City.Trim();
        adresat.PostalCode = request.PostalCode.Trim();
        adresat.Line1 = request.Line1.Trim();
        adresat.Line2 = Podrjazan(request.Line2);

        adresat.IsCompany = request.IsCompany;

        // Фирмените полета се записват и когато отметката е свалена: клиент,
        // който е сгрешил отметката, не бива да губи ЕИК-а си. Правилото за
        // пълнота ги пита само когато отметката е вдигната.
        adresat.CompanyName = Podrjazan(request.CompanyName);
        adresat.CompanyRegistrationNumber = Podrjazan(request.CompanyRegistrationNumber);
        adresat.CompanyVatNumber = Podrjazan(request.CompanyVatNumber);
        adresat.CompanyResponsiblePerson = Podrjazan(request.CompanyResponsiblePerson);
    }

    private static CustomerAddressItem Kakto(CustomerAddress adres)
    {
        var fakti = Fakti(adres);

        return new CustomerAddressItem(
            adres.Id,
            adres.Label,
            adres.RecipientName,
            adres.Phone,
            adres.Country,
            adres.City,
            adres.PostalCode,
            adres.Line1,
            adres.Line2,
            adres.IsDefaultShipping,
            adres.IsDefaultBilling,
            adres.IsCompany,
            adres.CompanyName,
            adres.CompanyRegistrationNumber,
            adres.CompanyVatNumber,
            adres.CompanyResponsiblePerson,
            adres.SortOrder,
            AddressRules.ZaDostavka(fakti),
            AddressRules.ZaFakturirane(fakti),
            AddressRules.LipsvashtiZaFakturirane(fakti));
    }

    private static AddressFacts Fakti(CustomerAddress adres) =>
        new(
            HasRecipient: !string.IsNullOrWhiteSpace(adres.RecipientName),
            HasPhone: !string.IsNullOrWhiteSpace(adres.Phone),
            HasCountry: !string.IsNullOrWhiteSpace(adres.Country),
            HasCity: !string.IsNullOrWhiteSpace(adres.City),
            HasPostalCode: !string.IsNullOrWhiteSpace(adres.PostalCode),
            HasLine1: !string.IsNullOrWhiteSpace(adres.Line1),
            IsCompany: adres.IsCompany,
            HasCompanyName: !string.IsNullOrWhiteSpace(adres.CompanyName),
            HasRegistrationNumber: !string.IsNullOrWhiteSpace(adres.CompanyRegistrationNumber),
            HasResponsiblePerson: !string.IsNullOrWhiteSpace(adres.CompanyResponsiblePerson));

    private AccountProfile Kakto(Domain.Identity.AppUser user) =>
        new(
            user.Email ?? string.Empty,
            user.UserName ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.PhoneNumber,
            user.EmailConfirmed,
            MozheDaIskaPismo(user),
            user.TermsAcceptedAt,
            user.PrivacyAcceptedAt,
            user.NewsletterSubscribed,
            user.AvatarMediaFileId,
            user.CreatedAt);

    private bool MozheDaIskaPismo(Domain.Identity.AppUser user) =>
        !user.EmailConfirmed
        && (user.EmailConfirmationSentAt is not { } pratenoNa
            || _clock.Now - pratenoNa >= SecurityDefaults.EmailConfirmationResendDelay);

    private static string? Podrjazan(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private static string Opisaniya(IdentityResult rezultat) =>
        string.Join(" ", rezultat.Errors.Select(greshka => greshka.Description));
}
