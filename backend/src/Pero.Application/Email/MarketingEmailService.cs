using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Orders;
using Pero.Application.Stock;
using Pero.Domain.Common;
using Pero.Domain.Email;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;

namespace Pero.Application.Email;

/// <summary>
/// Екранът „Маркетинг → Имейли“ (решение 11).
///
/// Списъкът на видовете е ТУК, в кода, не в базата: видът писмо се ражда с
/// код, който го праща, и списък в таблица би изоставал от истината при
/// всяко ново писмо. В базата (`EmailSettings`) живее само изборът
/// включено/изключено — и то само за редовете, които някой е пипал.
/// </summary>
public class MarketingEmailService : IMarketingEmailService
{
    private readonly IPeroDbContext _context;

    public MarketingEmailService(IPeroDbContext context)
    {
        _context = context;
    }

    // --- Каталогът на писмата ---------------------------------------------------

    private sealed record Opisanie(
        string Kind,
        string Name,
        string Description,
        string To,
        string Trigger,
        bool Locked,
        Func<string> Preview);

    private static readonly IReadOnlyList<Opisanie> Vsichki =
    [
        new(
            OrderEmail.OrderPlacedKind,
            "Потвърждение на поръчка",
            "Редовете, сумите, срокът на доставка и данните за плащане — разписката на клиента.",
            "Клиента",
            "При направена поръчка",
            Locked: false,
            PrimerPotvardena),
        new(
            OrderStatusEmail.AcceptedKind,
            "Поръчката е приета",
            "Търговецът е поел поръчката и пратката се подготвя.",
            "Клиента",
            "При преход към „Приета“",
            Locked: false,
            () => PrimerSastoyanie(OrderStatus.Prieta)),
        new(
            OrderStatusEmail.ShippedKind,
            "Поръчката е изпратена",
            "Пратката е при куриера — с номера на товарителницата и връзка за проследяване.",
            "Клиента",
            "При преход към „Изпратена“",
            Locked: false,
            () => PrimerSastoyanie(OrderStatus.Izpratena)),
        new(
            OrderStatusEmail.DeliveredKind,
            "Поръчката е доставена",
            "Кратко благодарствено писмо с напомняне за 14-те дни право на връщане (Р233).",
            "Клиента",
            "При преход към „Доставена“",
            Locked: false,
            () => PrimerSastoyanie(OrderStatus.Dostavena)),
        new(
            OrderStatusEmail.CancelledKind,
            "Поръчката е отказана",
            "Нищо няма да бъде изпратено — с причината, когато е написана.",
            "Клиента",
            "При преход към „Отказана“",
            Locked: false,
            () => PrimerSastoyanie(OrderStatus.Otkazana)),
        new(
            OrderStatusEmail.ReturnedKind,
            "Отбелязано връщане",
            "Разписката, че магазинът е отбелязал връщането по поръчката (Р233).",
            "Клиента",
            "При преход към „Върната“",
            Locked: false,
            () => PrimerSastoyanie(OrderStatus.Vrasteno)),
        new(
            LowStockEmail.Kind,
            "Ниска наличност",
            "Списъкът на вариантите, паднали до прага си — изчерпаните най-отгоре.",
            "Търговеца",
            "Дневно, когато има варианти под прага",
            Locked: false,
            PrimerNiskaNalichnost),
        new(
            EmailTemplates.PasswordResetKind,
            "Нова парола",
            "Връзката за задаване на нова парола. Писмо за сигурност — не се изключва.",
            "Служител или клиент",
            "При заявка „Забравена парола“",
            Locked: true,
            () => EmailTemplates.PasswordReset(
                PrimernaVrazka,
                SecurityDefaults.PasswordResetTokenLifespan).HtmlBody),
        new(
            EmailTemplates.PasswordChangedKind,
            "Сменена парола",
            "Известие, че паролата е сменена — ако не е бил собственикът, да реагира.",
            "Служител или клиент",
            "След смяна или нулиране на паролата",
            Locked: true,
            () => EmailTemplates.PasswordChanged(
                new DateTimeOffset(2026, 12, 3, 10, 14, 0, TimeSpan.FromHours(2)),
                "192.0.2.1").HtmlBody),
        new(
            EmailTemplates.InviteKind,
            "Покана за панела",
            "Нов служител задава първата си парола. Писмо за сигурност — не се изключва.",
            "Поканен служител",
            "При покана от администратор",
            Locked: true,
            () => EmailTemplates.Invite(
                PrimernaVrazka,
                "Мария Георгиева",
                SecurityDefaults.InviteTokenLifespan).HtmlBody),
        new(
            EmailTemplates.ConfirmEmailKind,
            "Потвърждение на имейла",
            "Доказва, че имейлът е на клиента — и връзва гостовите му поръчки (Р155).",
            "Нов клиент",
            "При регистрация от витрината",
            Locked: true,
            () => EmailTemplates.ConfirmEmail(
                PrimernaVrazka,
                SecurityDefaults.EmailConfirmationTokenLifespan).HtmlBody),
    ];

    // --- Списък и настройка ------------------------------------------------------

    public async Task<IReadOnlyList<MarketingEmailRow>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var zapisani = await _context.EmailSettings
            .AsNoTracking()
            .ToDictionaryAsync(red => red.Kind, red => red.Enabled, cancellationToken);

        // Липсващ ред значи „включено“ — същото правило като в опашката.
        return Vsichki
            .Select(vid => new MarketingEmailRow(
                vid.Kind,
                vid.Name,
                vid.Description,
                vid.To,
                vid.Trigger,
                Enabled: vid.Locked || zapisani.GetValueOrDefault(vid.Kind, true),
                vid.Locked))
            .ToList();
    }

    public async Task<Result<MarketingEmailRow>> SetAsync(
        string kind,
        SetMarketingEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        var vid = Vsichki.FirstOrDefault(red => red.Kind == kind);

        if (vid is null)
        {
            return Result<MarketingEmailRow>.Failure(
                "marketing.not_found",
                "Няма такова писмо.");
        }

        if (vid.Locked && !request.Enabled)
        {
            return Result<MarketingEmailRow>.Failure(
                "marketing.locked",
                "Писмата за сигурност не се изключват: без тях човек не може да си върне достъпа.");
        }

        var red = await _context.EmailSettings
            .FirstOrDefaultAsync(nastroyka => nastroyka.Kind == kind, cancellationToken);

        if (red is null)
        {
            _context.EmailSettings.Add(new EmailSetting
            {
                Kind = kind,
                Enabled = request.Enabled,
            });
        }
        else
        {
            red.Enabled = request.Enabled;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<MarketingEmailRow>.Success(new MarketingEmailRow(
            vid.Kind,
            vid.Name,
            vid.Description,
            vid.To,
            vid.Trigger,
            request.Enabled,
            vid.Locked));
    }

    public Result<string> Preview(string kind)
    {
        var vid = Vsichki.FirstOrDefault(red => red.Kind == kind);

        return vid is null
            ? Result<string>.Failure("marketing.not_found", "Няма такова писмо.")
            : Result<string>.Success(vid.Preview());
    }

    // --- Примерните данни ---------------------------------------------------------

    // TEST-NET адрес и измислен домейн: прегледът не бива да сочи към нищо
    // истинско, а токенът в адреса е очевидно примерен.
    private const string PrimernaVrazka =
        "https://pero.example/porachka/PERO-2026-000123?token=primeren-token";

    private const string PrimerenNomer = "PERO-2026-000123";

    private const string PrimernoIme = "Иван Иванов";

    private static string PrimerSastoyanie(string sastoyanie) =>
        OrderStatusEmail.Za(sastoyanie, new SastoyanieFakti(
            PrimerenNomer,
            PrimernoIme,
            PrimernaVrazka,
            "AB123456789",
            "https://kurier.example/track/AB123456789",
            sastoyanie == OrderStatus.Otkazana
                ? "Продуктът се оказа изчерпан."
                : sastoyanie == OrderStatus.Vrasteno
                    ? "Клиентът върна пратката от офиса на куриера."
                    : null))!.HtmlBody;

    /// <summary>
    /// Потвърждението — с два реда, отстъпка и наложен платеж, за да се видят
    /// всичките му части наведнъж.
    /// </summary>
    private static string PrimerPotvardena()
    {
        var redove = new List<OrderItemView>
        {
            new(
                Guid.Empty,
                null,
                null,
                "Писалка Pelikan Souverän M400",
                null,
                "Черно и зелено · F",
                "PEL-M400-F",
                null,
                1,
                349.00m,
                682.59m,
                349.00m,
                682.59m,
                "За Иван, с обич"),
            new(
                Guid.Empty,
                null,
                null,
                "Мастило Edelstein Aventurine",
                null,
                null,
                "PEL-EDL-AV",
                null,
                2,
                18.50m,
                36.18m,
                37.00m,
                72.37m,
                null),
        };

        var porachka = new OrderView(
            Guid.Empty,
            PrimerenNomer,
            OrderStatus.Nova,
            PaymentStatus.PriPoluchavane,
            new DateTime(2026, 12, 3, 10, 14, 0, DateTimeKind.Utc),
            "ivan.ivanov@primer.bg",
            "0888 123 456",
            PrimernoIme,
            ShippingCodes.DoAdres,
            "Доставка до адрес",
            "Еконт",
            null,
            "София",
            "ул. Шипка 6",
            "1000",
            null,
            new DateOnly(2026, 12, 4),
            new DateOnly(2026, 12, 5),
            PaymentCodes.NalozhenPlatezh,
            "Наложен платеж",
            Subtotal: 386.00m,
            SubtotalLeva: 754.95m,
            Discount: 19.30m,
            ShippingCost: 0m,
            Total: 366.70m,
            TotalLeva: 717.20m,
            NetAmount: 305.58m,
            TaxAmount: 61.12m,
            VatRate: 0.20m,
            CouponCode: "PERO5",
            WantsInvoice: false,
            CompanyName: null,
            VatNumber: null,
            CompanyDetails: null,
            Items: redove);

        return OrderEmail.Potvardena(porachka, PrimernaVrazka, default).HtmlBody;
    }

    private static string PrimerNiskaNalichnost()
    {
        var redove = new List<LowStockRow>
        {
            new("Писалка Lamy Safari", "Червено · M", "LAMY-SAF-M", 0, 3),
            new("Мастило Edelstein Aventurine", null, "PEL-EDL-AV", 2, 5),
        };

        return LowStockEmail.Sglobi(redove, "https://pero.example/sklad").HtmlBody;
    }
}
