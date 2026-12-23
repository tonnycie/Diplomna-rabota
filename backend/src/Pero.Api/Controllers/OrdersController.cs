using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Carts;
using Pero.Application.Common.Interfaces;
using Pero.Application.Orders;
using Pero.Domain.Carts;

namespace Pero.Api.Controllers;

/// <summary>
/// Поръчките откъм клиента (Етап 12).
///
/// **Анонимна**, както количката: поръчка като гост е ПОДРАЗБИРАНЕТО, не
/// отстъпка (решение 3 на макета). Около един на четири изоставя заради
/// искане да си направи профил.
///
/// Админското управление на поръчките е Етап 13 и ще живее на свой контролер
/// под политика `Orders`: тук се СЪЗДАВА, там се обработва.
/// </summary>
[Route("api/orders")]
[AllowAnonymous]
public class OrdersController : ApiControllerBase
{
    private readonly IOrderService _porachki;
    private readonly ICurrentUser _currentUser;

    public OrdersController(IOrderService porachki, ICurrentUser currentUser)
    {
        _porachki = porachki;
        _currentUser = currentUser;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _porachki.CreateAsync(Sobstvenik(), request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Otkaz(rezultat.Code, rezultat.Error);
        }

        // Количката е изпразнена: бисквитката вече сочи към празен ред и
        // по-добре да си отиде, отколкото да води посетителя към нищо.
        Response.Cookies.Delete(CartLimits.ImeNaBiskvitka);

        return StatusCode(StatusCodes.Status201Created, rezultat.Value);
    }

    /// <summary>
    /// Поръчка по номер.
    ///
    /// Гостът подава токен (Р141); влезлият клиент — не. Чужда поръчка връща
    /// **404**, не 403: „нямаш право“ потвърждава на налучкващия, че е познал
    /// номера, а номерът е предсказуем по рождение.
    /// </summary>
    [HttpGet("{nomer}")]
    public async Task<IActionResult> Get(
        string nomer,
        [FromQuery] string? token,
        CancellationToken cancellationToken)
    {
        var rezultat = await _porachki.GetAsync(
            nomer,
            token,
            _currentUser.UserId,
            cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Фактурата като печатаема страница (Етап 13).
    ///
    /// Същият достъп като на поръчката: токен за гост, профил за влезлия
    /// (Р141). Чужда поръчка връща 404 по същата причина.
    ///
    /// Връща **HTML, не JSON**: това е документ, който се отваря в раздел и се
    /// печата. Затова и адресът е под `/api/orders`, а не на витрината —
    /// страницата се сглобява цялата на сървъра и няма какво да прави в React.
    ///
    /// Отказана и върната поръчка нямат фактура (Р149): документ за сделка,
    /// която не се е състояла, е по-лош от липсващ документ.
    /// </summary>
    [HttpGet("{nomer}/faktura")]
    public async Task<IActionResult> Faktura(
        string nomer,
        [FromQuery] string? token,
        CancellationToken cancellationToken)
    {
        var rezultat = await _porachki.InvoiceAsync(
            nomer,
            token,
            _currentUser.UserId,
            cancellationToken);

        if (!rezultat.Succeeded)
        {
            return rezultat.Code == "order.invoice_not_due"
                ? Fail(StatusCodes.Status409Conflict, rezultat.Code, rezultat.Error)
                : Fail(StatusCodes.Status404NotFound, rezultat.Code, rezultat.Error);
        }

        // `noindex` е и в самата страница, но заглавката важи и за посредник,
        // който не чете HTML: номерът на поръчката е половината от двойката,
        // с която се чете поръчка (Р123).
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

        return Content(rezultat.Value!, "text/html; charset=utf-8");
    }

    /// <summary>
    /// Какво прави купонът с текущата количка — **нищо не се записва**.
    ///
    /// Употребата се пише чак при създаването на поръчката, в същата
    /// транзакция. Код, „приложен“ при въвеждането, би бил изразходван от
    /// всеки, който го пробва.
    /// </summary>
    [HttpPost("coupon")]
    public async Task<IActionResult> Coupon(
        ApplyCouponRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _porachki.PreviewCouponAsync(
            Sobstvenik(),
            request,
            _currentUser.Email,
            cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    // --- Помощници ------------------------------------------------------------

    private CartOwner Sobstvenik()
    {
        if (_currentUser.UserId is { } potrebitel)
        {
            return CartOwner.Klient(potrebitel);
        }

        var surov = Request.Cookies[CartLimits.ImeNaBiskvitka];

        return CartOwner.Gost(Guid.TryParse(surov, out var klyuch) ? klyuch : null);
    }

    /// <summary>
    /// Кодът решава статуса.
    ///
    /// Разделението е по ПРИЧИНАТА, не по удобство: 409 значи „заявката е
    /// валидна, но състоянието ѝ пречи“ — изчерпана наличност и променена
    /// цена са точно това, и екранът ги показва като нещо, което клиентът
    /// може да поправи, като погледне пак.
    /// </summary>
    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "order.out_of_stock" or "order.price_changed" =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        // Отказано плащане е 402: банката е казала „не“, заявката е наред.
        "order.payment_declined" =>
            Fail(StatusCodes.Status402PaymentRequired, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}

/// <summary>
/// „Моите поръчки“ — зоната на влезлия клиент.
///
/// Свой контролер, не метод на горния, защото политиката е различна: онзи е
/// анонимен, този иска вход. Един контролер с `[AllowAnonymous]` отгоре и
/// `[Authorize]` на един метод е точно подредбата, в която някой утре добавя
/// метод и забравя атрибута.
/// </summary>
[Route("api/account/orders")]
[Authorize]
public class MyOrdersController : ApiControllerBase
{
    private readonly IOrderService _porachki;
    private readonly IOrderAdminService _obrabotka;
    private readonly ICurrentUser _currentUser;

    public MyOrdersController(
        IOrderService porachki,
        IOrderAdminService obrabotka,
        ICurrentUser currentUser)
    {
        _porachki = porachki;
        _obrabotka = obrabotka;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } potrebitel)
        {
            return Fail(StatusCodes.Status401Unauthorized, "auth.required", "Влез в профила си.");
        }

        var rezultat = await _porachki.MineAsync(potrebitel, cancellationToken);

        return Ok(rezultat.Value);
    }

    /// <summary>
    /// Отмяна от клиента (Етап 13, Р147).
    ///
    /// Страницата „Готово“ обещава: „можем, докато поръчката не е предадена на
    /// куриера“. Обещание без бутон зад себе си е по-лошо от липсващо обещание.
    ///
    /// Прозорецът се мери по СЪСТОЯНИЕТО, не по часовник: поръчка, приета за
    /// обработка след десет минути, вече е в нечии ръце. Правилото живее в
    /// `OrderWorkflow`, не тук.
    ///
    /// Само за влязъл клиент: гостът няма как да бъде разпознат отвъд токена,
    /// а токен в адресна лента е твърде слабо за необратимо действие — той се
    /// е озовавал и в чужда история на браузъра.
    /// </summary>
    [HttpPost("{nomer}/cancel")]
    public async Task<IActionResult> Cancel(string nomer, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } potrebitel)
        {
            return Fail(StatusCodes.Status401Unauthorized, "auth.required", "Влез в профила си.");
        }

        var rezultat = await _obrabotka.CancelByCustomerAsync(nomer, potrebitel, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    private IActionResult Otkaz(string? kod, string? greshka) => kod switch
    {
        "order.not_found" => Fail(StatusCodes.Status404NotFound, kod, greshka),

        "order.invalid_transition" or "order.cancel_too_late" =>
            Fail(StatusCodes.Status409Conflict, kod, greshka),

        _ => Fail(StatusCodes.Status400BadRequest, kod, greshka),
    };
}
