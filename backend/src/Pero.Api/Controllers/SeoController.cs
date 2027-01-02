using Microsoft.AspNetCore.Mvc;
using Pero.Api.Catalog;
using Pero.Api.Seo;
using Pero.Application.Blog;
using Pero.Application.Common.Models;
using Pero.Application.Catalog;
using Pero.Application.Seo;
using Pero.Domain.Blog;
using Pero.Domain.Seo;

namespace Pero.Api.Controllers;

/// <summary>
/// Рендира семантичен HTML за страниците на витрината (решение Р1).
///
/// От Етап 6.4 съдържанието идва от базата: заглавието и описанието от
/// шаблоните или от своето мета поле, каноничният адрес от маршрута,
/// `meta robots` от състоянието на записа. Самите страници — списъци, филтри,
/// галерия, цена — се рисуват от Етап 7 нататък; тук се нарежда главата им.
///
/// Чернова и скрит запис НЕ дават 404: адресът им връща страница с `noindex`,
/// за да може човекът да я види, преди да публикува. Адресът на свален от
/// продажба продукт връща 410 заедно с продуктовата страница в Етап 8 (Р41).
/// </summary>
public class SeoController : Controller
{
    private readonly SeoPageFactory _pages;
    private readonly ICatalogService _katalog;
    private readonly IProductPageService _stranica;
    private readonly IBlogArticleService _blog;
    private readonly IBlogCommentService _komentari;
    private readonly ISeoSettingsService _seo;

    public SeoController(
        SeoPageFactory pages,
        ICatalogService katalog,
        IProductPageService stranica,
        IBlogArticleService blog,
        IBlogCommentService komentari,
        ISeoSettingsService seo)
    {
        _pages = pages;
        _katalog = katalog;
        _stranica = stranica;
        _blog = blog;
        _komentari = komentari;
        _seo = seo;
    }

    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var page = await _pages.BuildAsync(
            Request,
            SeoPageKind.Home,
            PageSelector.PoId(null),
            intro: "Магазин за хора, които още пишат на ръка.",
            cancellationToken: cancellationToken);

        return Stranica(page);
    }

    /// <summary>
    /// Продуктовата страница, рендирана от сървъра (Р1, Р67). Данните идват
    /// от същата услуга, която отговаря и на React.
    ///
    /// **410 за свален от продажба продукт** (Р41, Р79) — и то СЪС страница,
    /// не с празно тяло. Посетителят идва от търсачка или от стара връзка и
    /// му трябва път напред: алтернативи от същата категория. Празен 410 е
    /// верен към робота и безполезен за човека.
    /// </summary>
    [HttpGet("/produkt/{slug}")]
    public async Task<IActionResult> Product(
        string slug,
        [FromQuery] string? variant,
        CancellationToken cancellationToken)
    {
        var rezultat = await _stranica.PageAsync(slug, variant, cancellationToken);

        if (rezultat.Code == "catalog.product_withdrawn")
        {
            var alternativi = await _stranica.WithdrawnAlternativesAsync(slug, cancellationToken);
            var svalen = await _pages.SvalenAsync(Request, alternativi, cancellationToken);

            Response.StatusCode = StatusCodes.Status410Gone;

            return View("Shell", svalen);
        }

        if (!rezultat.Succeeded)
        {
            return NotFound();
        }

        return Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Product, PageSelector.PoAdres(slug),
            produkt: rezultat.Value,
            cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Категорийната страница, рендирана от сървъра (решения Р1 и Р67).
    ///
    /// Данните идват от СЪЩАТА услуга, която отговаря и на React
    /// (`ICatalogService`) — две рендирания, един източник. Инак прегледът
    /// без JavaScript би показвал едно, а страницата с JavaScript друго, и
    /// никой не би разбрал кое от двете е вярното.
    ///
    /// Отказът на каталога НЕ прекъсва страницата: непозната подредба или
    /// непознат филтър в адреса дават страница с главата си и без списък, а
    /// не бяла страница. Същият адрес през API-то дава 400 с код — там
    /// отговорът е за програма, тук за човек.
    /// </summary>
    [HttpGet("/kategoriya/{slug}")]
    public async Task<IActionResult> Category(string slug, CancellationToken cancellationToken)
    {
        var spisak = await _katalog.CategoryAsync(slug, Zayavka(), cancellationToken);

        return Stranica(await _pages.BuildAsync(
            Request,
            SeoPageKind.Category,
            PageSelector.PoAdres(slug),
            katalog: spisak.Value,
            cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Страницата с резултати от търсене. Няма запис в базата, значи няма и
    /// мета полета — заглавието се сглобява от заявката, а `noindex` е
    /// нарочен: резултатна страница в индекса на Google е дублирано
    /// съдържание на каталога.
    /// </summary>
    [HttpGet("/tarsene")]
    public async Task<IActionResult> Search(
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        var zayavka = (q ?? string.Empty).Trim();
        var spisak = await _katalog.SearchAsync(Zayavka(zayavka), cancellationToken);

        var page = await _pages.TarseneAsync(
            Request,
            zayavka,
            spisak.Value,
            cancellationToken);

        return View("Shell", page);
    }

    /// <summary>
    /// Страницата на марка — същият списък като категорията, друга основа
    /// (Р83). Дългът, който Етап 7 остави: дотук адресът връщаше заглавие и
    /// канонически адрес, но нямаше съдържание.
    /// </summary>
    [HttpGet("/marka/{slug}")]
    public async Task<IActionResult> Brand(string slug, CancellationToken cancellationToken)
    {
        var spisak = await _katalog.BrandAsync(slug, Zayavka(), cancellationToken);

        return Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Brand, PageSelector.PoAdres(slug),
            katalog: spisak.Value,
            cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Серията стои под марката си в адреса: „Sonnet“ сам не значи нищо, а
    /// slug-ът ѝ е уникален само в рамките на марката.
    /// </summary>
    [HttpGet("/marka/{brandSlug}/{slug}")]
    public async Task<IActionResult> Series(
        string brandSlug,
        string slug,
        CancellationToken cancellationToken)
    {
        var spisak = await _katalog.SeriesAsync(brandSlug, slug, Zayavka(), cancellationToken);

        return Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Series, PageSelector.PoAdres(slug, brandSlug),
            katalog: spisak.Value,
            cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Отрезъкът носи вида на тага (`povod`, `poluchatel`, `profesiya`):
    /// един и същ slug може да значи повод и получател.
    /// </summary>
    [HttpGet("/podaraci/{vid}/{slug}")]
    public async Task<IActionResult> Tag(
        string vid,
        string slug,
        CancellationToken cancellationToken)
    {
        var spisak = await _katalog.TagAsync(vid, slug, Zayavka(), cancellationToken);

        return Stranica(await _pages.BuildAsync(
            Request, SeoPageKind.Tag, PageSelector.PoAdres(slug, vid),
            katalog: spisak.Value,
            cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Списъкът на блога (задача „Блог“, 5.2), от същата услуга като
    /// `/api/blog/articles` (Р67). Непознат брой на страница не прекъсва
    /// страницата: излиза главата с обяснението, както при каталога.
    /// </summary>
    [HttpGet("/blog")]
    public async Task<IActionResult> Blog(
        [FromQuery] BlogArticleQuery zayavka,
        CancellationToken cancellationToken)
    {
        var spisak = await _blog.ListAsync(zayavka, cancellationToken);
        var lenta = await _blog.SidebarAsync(cancellationToken);

        var page = await _pages.BlogAsync(
            Request,
            new BlogListView(
                spisak.Value,
                lenta,
                zayavka,
                BlogText.Intro,
                spisak.Succeeded ? null : spisak.Error),
            cancellationToken);

        return View("Shell", page);
    }

    /// <summary>
    /// Статията (5.2). Като продукта: публикувана и чернова се отварят
    /// (черновата с `noindex` от SEO настройките), свалената е 410 със страница
    /// с връзка към блога, останалото е 404.
    /// </summary>
    [HttpGet("/blog/{slug}")]
    public async Task<IActionResult> Article(string slug, CancellationToken cancellationToken)
    {
        var rezultat = await _blog.PageAsync(slug, cancellationToken);

        if (rezultat.Code == "blog.article_withdrawn")
        {
            Response.StatusCode = StatusCodes.Status410Gone;

            return View("Shell", await _pages.SvalenaStatiyaAsync(Request, cancellationToken));
        }

        if (!rezultat.Succeeded || rezultat.Value is not { } statiya)
        {
            return NotFound();
        }

        // „Широк“ шаблон (довършване, Етап 3): без лента — и без заявката за нея.
        var lenta = BlogTemplates.Razberi(statiya.Template) is { } shablon && !BlogTemplates.SLenta(shablon)
            ? null
            : await _blog.SidebarAsync(cancellationToken);
        var nastroyki = await _seo.GetAsync(cancellationToken);

        // Адресът за споделяне — от каноничния произход, не от заглавката `Host`:
        // подменен хост не бива да влиза в страницата (и в кеша пред нея).
        var proizhod = string.IsNullOrWhiteSpace(nastroyki.Site.CanonicalOrigin)
            ? $"{Request.Scheme}://{Request.Host}"
            : nastroyki.Site.CanonicalOrigin.TrimEnd('/');
        var spodelyane = proizhod + statiya.Url;

        // Първите 20 коментара (6.2): и без JavaScript статията се чете с тях.
        var komentari = await _komentari.ListAsync(slug, 1, cancellationToken);
        var magazin = nastroyki.Site.Name;

        return Stranica(await _pages.BuildAsync(
            Request,
            SeoPageKind.Article,
            PageSelector.PoAdres(slug),
            statiya: new BlogArticleView(
                statiya,
                lenta,
                spodelyane,
                komentari.Value ?? new PagedResult<BlogCommentView>([], 1, BlogLimits.CommentsPageSize, 0),
                magazin),
            cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Профилната зона и формите около нея (Етап 9).
    ///
    /// Сървърът рендира РАМКАТА и заглавието, не съдържанието: профилът иска
    /// влязъл потребител, а токенът живее в браузъра. Това е единствената
    /// част на витрината, в която сървърното рендиране не може да покаже
    /// същото като React — и причината е, че съдържанието е лично.
    ///
    /// Всички носят `noindex, nofollow`: форма за вход няма какво да
    /// индексира, а профилна страница — още по-малко.
    ///
    /// Маршрутът хваща и поддървото (`/profil/adresi`), за да не стане
    /// вторият екран 404 в деня, в който го добавим. Витрината решава кой
    /// екран рисува; сървърът само казва „този адрес съществува и не е за
    /// индексиране“.
    /// </summary>
    [HttpGet("/profil")]
    [HttpGet("/profil/{*ostatak}")]
    public Task<IActionResult> Profil(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Моят профил",
            "Профил, поръчки и адреси.",
            "Моят профил",
            "Зареждане…",
            cancellationToken);

    [HttpGet("/vhod")]
    public Task<IActionResult> Vhod(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Вход",
            "Вход в профила.",
            "Вход",
            "Влез с имейла и паролата си.",
            cancellationToken);

    [HttpGet("/registraciya")]
    public Task<IActionResult> Registraciya(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Създаване на профил",
            "Създаване на профил.",
            "Създай профил",
            "Нужни са само имейл и парола.",
            cancellationToken);

    [HttpGet("/zabravena-parola")]
    public Task<IActionResult> ZabravenaParola(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Забравена парола",
            "Възстановяване на паролата.",
            "Забравена парола",
            "Ще изпратим връзка за нова парола.",
            cancellationToken);

    [HttpGet("/nova-parola")]
    public Task<IActionResult> NovaParola(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Нова парола",
            "Задаване на нова парола.",
            "Нова парола",
            "Избери си нова парола.",
            cancellationToken);

    [HttpGet("/potvardi-imeyl")]
    public Task<IActionResult> PotvardiImeyl(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Потвърждение на имейла",
            "Потвърждение на имейла.",
            "Потвърждение на имейла",
            "Проверяваме връзката…",
            cancellationToken);

    /// <summary>
    /// Количката и стъпката след нея (Етап 10, Р103).
    ///
    /// Същата рамка като профила и по същата причина: съдържанието е лично —
    /// редовете идват с токена или с бисквитката. Това е второто и последно
    /// място, където Р67 („всяка страница работи без JavaScript“) отстъпва, и
    /// отстъпва заради личните данни, не заради удобство.
    /// </summary>
    [HttpGet("/kolichka")]
    public Task<IActionResult> Kolichka(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Количка",
            "Избраните продукти.",
            "Количка",
            "Зареждане…",
            cancellationToken);

    /// <summary>
    /// Доставката и плащането. Адресът съществува от Етап 10, защото бутонът в
    /// количката води някъде, а „някъде“ не бива да е 404; Етап 12 му сложи
    /// съдържание откъм React.
    ///
    /// Сървърната рамка обаче остава празна, по причината на количката:
    /// формата съществува само за този човек, а числата ѝ идват от неговата
    /// количка. `noindex, nofollow` е задължителен — екран, който се
    /// индексира, се отваря от търсачка с чужда количка.
    /// </summary>
    [HttpGet("/poracha")]
    public Task<IActionResult> Poracha(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Доставка и плащане",
            "Завършване на поръчката.",
            "Доставка и плащане",
            "Зареждане…",
            cancellationToken);

    /// <summary>
    /// Страницата „Готово“ — трето и последно място, където Р67 отстъпва.
    ///
    /// Рамката е празна нарочно. Поръчката се чете с токен или с влязъл профил
    /// (Р141), а сървърното рендиране не знае нито едното: то би изписало чужд
    /// номер, чужд адрес и чужда сума в HTML, който всеки посредник вижда.
    ///
    /// `noindex, nofollow` тук значи повече от обичайното: индексирана
    /// страница на поръчка би извадила номера ѝ в резултатите от търсене — а
    /// номерът е половината от двойката, с която се чете поръчка (Р123).
    ///
    /// Номерът НЕ влиза в заглавието: заглавието отива и в историята на
    /// браузъра, и в заглавката на таба, който се вижда при споделен екран.
    /// </summary>
    [HttpGet("/porachka/{nomer}")]
    public Task<IActionResult> Porachka(CancellationToken cancellationToken) =>
        ZaglushkaAsync(
            "Поръчката",
            "Потвърждение на поръчката.",
            "Поръчката",
            "Зареждане…",
            cancellationToken);

    private async Task<IActionResult> ZaglushkaAsync(
        string title,
        string description,
        string heading,
        string intro,
        CancellationToken cancellationToken)
    {
        var page = await _pages.ZaglushkaAsync(
            Request, title, description, heading, intro, cancellationToken);

        return View("Shell", page);
    }

    private IActionResult Stranica(SeoPage? page) =>
        page is null ? NotFound() : View("Shell", page);

    private CatalogQuery Zayavka(string? q = null) =>
        CatalogQueryFactory.Ot(Request, q);
}
