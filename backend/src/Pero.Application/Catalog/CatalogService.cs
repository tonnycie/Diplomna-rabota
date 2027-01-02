using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Seo;
using Pero.Domain.Stock;

namespace Pero.Application.Catalog;

/// <summary>
/// Четенето на каталога за витрината (решение Р60).
///
/// Една услуга за категорийната страница, търсенето, подсказките и
/// началната. Причината да са заедно: решетката, картата, филтрите и
/// подредбата са едни и същи, а разделени на четири услуги биха станали
/// четири различни карти в четири различни екрана.
///
/// **Къде живее кой филтър.** Най-важното нещо в този файл, и то не беше в
/// плана: един и същ атрибут може да стои на ДВЕ места. „Материал: месинг“ е
/// свойство на продукта и живее в `ProductAttributeValues`; „Цвят: черен“ е
/// ос на вариация и живее в `ProductVariantValues`, при варианта. Филтър,
/// който пита само първата таблица, не намира нито един цвят — а точно
/// цветът е филтърът от макета. Затова и филтрирането, и броенето питат
/// двете таблици с ИЛИ.
/// </summary>
public class CatalogService : ICatalogService
{
    private readonly IPeroDbContext _context;
    private readonly ICategoryService _kategorii;
    private readonly CatalogCards _karti;
    private readonly ILogger<CatalogService> _logger;

    public CatalogService(
        IPeroDbContext context,
        ICategoryService kategorii,
        CatalogCards karti,
        ILogger<CatalogService> logger)
    {
        _context = context;
        _kategorii = kategorii;
        _karti = karti;
        _logger = logger;
    }

    public async Task<Result<CatalogListPage>> CategoryAsync(
        string slug,
        CatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Slug == slug, cancellationToken);

        if (kategoriya is null || !await VidimaAsync(kategoriya, cancellationToken))
        {
            return Result<CatalogListPage>.Failure(
                "catalog.category_not_found", "Няма такава категория.");
        }

        // По връзките, не по основната (Р229): продуктът излиза на страниците
        // на ВСИЧКИТЕ си категории, и в родителските по поддървото. Образецът
        // е готовият таг филтър: EXISTS през таблицата на връзките.
        var osnova = Publikuvani()
            .Where(produkt => _context.ProductCategories.Any(vrazka =>
                vrazka.ProductId == produkt.Id
                && vrazka.Category != null
                && vrazka.Category.Path.StartsWith(kategoriya.Path)));

        var glava = new Glava(
            kategoriya.Name,
            CategoryIntro.Intro(kategoriya.Description),
            CategoryIntro.Below(kategoriya.Description),
            PublicPaths.Category(kategoriya.Slug),
            kategoriya.Id);

        return await StranicaAsync(
            glava,
            osnova,
            query,
            await TrohiAsync(kategoriya, cancellationToken),
            await PlochkiAsync(kategoriya.Id, null, cancellationToken),
            kategoriya.ParentId is { } roditel
                ? await PlochkiAsync(roditel, kategoriya.Id, cancellationToken)
                : [],
            cancellationToken);
    }

    public async Task<Result<CatalogListPage>> SearchAsync(
        CatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        var zayavka = (query.Search ?? string.Empty).Trim();

        var osnova = Publikuvani();

        if (zayavka.Length > 0)
        {
            // Име, артикулен номер и кратко описание (критерий 10). Пълното
            // описание НЕ влиза: то е HTML и съвпада с всяка дума от всеки
            // абзац — търсене на „перо“ би върнало целия каталог.
            //
            // От краткото се чете текстът, не HTML-ът (Р198): иначе „strong“
            // намира половината каталог, а дума с удебелена сричка не се намира.
            osnova = osnova.Where(produkt =>
                produkt.Name.Contains(zayavka)
                || produkt.ShortDescriptionText.Contains(zayavka)
                || produkt.Variants.Any(variant =>
                    variant.Sku != null && variant.Sku.Contains(zayavka)));
        }

        var glava = new Glava(zayavka, null, null, "/tarsene", null);

        return await StranicaAsync(glava, osnova, query, [], [], [], cancellationToken);
    }

    /// <summary>
    /// Марка, серия и таг минават по СЪЩИЯ път като категорията (Р83): сменя
    /// се само основата на заявката и главата на страницата. Фасетите там са
    /// „всички филтруеми“, както при търсенето — набор на категорията няма,
    /// защото списъкът идва от различни категории.
    /// </summary>
    public async Task<Result<CatalogListPage>> BrandAsync(
        string slug,
        CatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Slug == slug && red.IsActive, cancellationToken);

        if (marka is null)
        {
            return Result<CatalogListPage>.Failure("catalog.scope_not_found", "Няма такава марка.");
        }

        var glava = new Glava(
            marka.Name,
            CategoryIntro.Intro(marka.Description),
            CategoryIntro.Below(marka.Description),
            PublicPaths.Brand(marka.Slug),
            null,

            // Логото влиза в главата: скелетната маркова страница го показва
            // до името (Етап 4 на задачата „Марки“).
            marka.LogoMediaAssetId);

        return await StranicaAsync(
            glava,

            // По връзките (Р229): продуктът излиза на страниците на всичките
            // си марки, не само на основната.
            Publikuvani().Where(produkt => _context.ProductBrands.Any(vrazka =>
                vrazka.ProductId == produkt.Id && vrazka.BrandId == marka.Id)),
            query,
            [new CatalogCrumb(marka.Name, PublicPaths.Brand(marka.Slug))],
            [],
            [],
            cancellationToken);
    }

    public async Task<Result<CatalogListPage>> SeriesAsync(
        string brandSlug,
        string seriesSlug,
        CatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        // Slug-ът на серията е уникален само в рамките на марката (Р20),
        // затова условието е по двете наведнъж — търсене само по серията би
        // намерило чужда „Sonnet“.
        var seriya = await _context.ProductSeries
            .AsNoTracking()
            .Include(red => red.Brand)
            .FirstOrDefaultAsync(
                red => red.Slug == seriesSlug
                    && red.IsActive
                    && red.Brand != null
                    && red.Brand.Slug == brandSlug
                    && red.Brand.IsActive,
                cancellationToken);

        if (seriya?.Brand is not { } marka)
        {
            return Result<CatalogListPage>.Failure("catalog.scope_not_found", "Няма такава серия.");
        }

        var glava = new Glava(
            $"{marka.Name} {seriya.Name}",
            CategoryIntro.Intro(seriya.Description),
            CategoryIntro.Below(seriya.Description),
            PublicPaths.Series(marka.Slug, seriya.Slug),
            null);

        return await StranicaAsync(
            glava,
            Publikuvani().Where(produkt => produkt.ProductSeriesId == seriya.Id),
            query,
            [
                new CatalogCrumb(marka.Name, PublicPaths.Brand(marka.Slug)),
                new CatalogCrumb(seriya.Name, PublicPaths.Series(marka.Slug, seriya.Slug)),
            ],
            [],
            [],
            cancellationToken);
    }

    public async Task<Result<CatalogListPage>> TagAsync(
        string vid,
        string slug,
        CatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        // Видът идва от адреса като отрязък (`povod`, `poluchatel`,
        // `profesiya`): един и същ slug може да значи повод и получател, и
        // двата адреса са различни страници.
        var kind = Enum.GetValues<TagKind>()
            .Cast<TagKind?>()
            .FirstOrDefault(red => PublicPaths.OtrezakNaVida(red!.Value) == vid);

        if (kind is not { } vidNaTaga)
        {
            return Result<CatalogListPage>.Failure("catalog.scope_not_found", "Няма такъв вид таг.");
        }

        var tag = await _context.Tags
            .AsNoTracking()
            .FirstOrDefaultAsync(
                red => red.Slug == slug && red.Kind == vidNaTaga && red.IsActive,
                cancellationToken);

        if (tag is null)
        {
            return Result<CatalogListPage>.Failure("catalog.scope_not_found", "Няма такъв таг.");
        }

        var glava = new Glava(
            tag.Name,
            CategoryIntro.Intro(tag.Description),
            CategoryIntro.Below(tag.Description),
            PublicPaths.Tag(tag.Kind, tag.Slug) ?? "/",
            null);

        return await StranicaAsync(
            glava,
            Publikuvani().Where(produkt =>
                _context.ProductTags.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.TagId == tag.Id)),
            query,
            [new CatalogCrumb(tag.Name, PublicPaths.Tag(tag.Kind, tag.Slug) ?? "/")],
            [],
            [],
            cancellationToken);
    }

    public async Task<CatalogSuggestions> SuggestAsync(
        string? q,
        CancellationToken cancellationToken = default)
    {
        var zayavka = (q ?? string.Empty).Trim();

        // Под три знака — празно, не всичко. Същият праг е и в макета на
        // хедъра: две букви съвпадат с половин каталог и подсказката става
        // шум, който скрива истинското търсене.
        if (zayavka.Length < CatalogLimits.MinimumZnaciZaTarsene)
        {
            return new CatalogSuggestions([], [], []);
        }

        var produkti = await Publikuvani()
            .Where(produkt =>
                produkt.Name.Contains(zayavka)
                || produkt.Variants.Any(variant =>
                    variant.Sku != null && variant.Sku.Contains(zayavka)))
            .OrderByDescending(produkt => produkt.Name.StartsWith(zayavka))
            .ThenBy(produkt => produkt.Name)
            .Take(CatalogLimits.PodskazkiProdukti)
            .Select(produkt => new
            {
                produkt.Name,
                produkt.Slug,
                produkt.Kind,
                Snimka = produkt.Images
                    .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
                    .ThenBy(snimka => snimka.SortOrder)
                    .Select(snimka => (Guid?)snimka.MediaAssetId)
                    .FirstOrDefault(),
                Cena = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
            })
            .ToListAsync(cancellationToken);

        var kategorii = await _context.Categories
            .AsNoTracking()
            .Where(red => red.IsActive && red.Name.Contains(zayavka))
            .OrderBy(red => red.Depth)
            .ThenBy(red => red.Name)
            .Take(CatalogLimits.PodskazkiTaksonomiya)
            .Select(red => new { red.Name, red.Slug })
            .ToListAsync(cancellationToken);

        var marki = await _context.Brands
            .AsNoTracking()
            .Where(red => red.IsActive && red.Name.Contains(zayavka))
            .OrderBy(red => red.Name)
            .Take(CatalogLimits.PodskazkiTaksonomiya)
            .Select(red => new { red.Name, red.Slug, red.LogoMediaAssetId })
            .ToListAsync(cancellationToken);

        return new CatalogSuggestions(
            produkti
                .Select(red => new CatalogSuggestion(
                    "product",
                    EtiketNaTipa(red.Kind),
                    red.Name,
                    PublicPaths.Product(red.Slug),
                    red.Snimka,
                    red.Cena,
                    Money.Leva(red.Cena)))
                .ToList(),
            kategorii
                .Select(red => new CatalogSuggestion(
                    "category",
                    "Категория",
                    red.Name,
                    PublicPaths.Category(red.Slug),
                    null,
                    null,
                    null))
                .ToList(),
            marki
                .Select(red => new CatalogSuggestion(
                    "brand",
                    "Марка",
                    red.Name,
                    PublicPaths.Brand(red.Slug),
                    red.LogoMediaAssetId,
                    null,
                    null))
                .ToList());
    }

    /// <summary>
    /// Етикетът на типа продукт, за реда под името в подсказката. Живее в
    /// домейна (<see cref="ProductKindLabel"/>), защото от Етап 8 същият
    /// етикет трябва и на продуктовата страница — а два преписа на пет думи
    /// се разминават при първия нов тип.
    /// </summary>
    private static string EtiketNaTipa(ProductKind tip) => ProductKindLabel.Na(tip);

    public async Task<CatalogHome> HomeAsync(CancellationToken cancellationToken = default)
    {
        var novi = await Publikuvani()
            .OrderByDescending(produkt => produkt.PublishedAt)
            .ThenByDescending(produkt => produkt.CreatedAt)
            .Take(CatalogLimits.NoviProduktiNaNachalnata)
            .Select(produkt => produkt.Id)
            .ToListAsync(cancellationToken);

        var karti = await _karti.KartiAsync(novi, null, cancellationToken);

        // Плочките на началната са главните категории: онова, което и менюто
        // показва на първо ниво. Дълбочина 0, видими, с брой продукти.
        var koreni = await _context.Categories
            .AsNoTracking()
            .Where(red => red.Depth == 0 && red.IsActive && red.ShowInMenu)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
            .Select(red => new { red.Name, red.Slug, red.Path, red.ImageMediaAssetId })
            .ToListAsync(cancellationToken);

        var plochki = new List<CatalogTile>(koreni.Count);

        foreach (var koren in koreni)
        {
            plochki.Add(new CatalogTile(
                koren.Name,
                koren.Slug,
                PublicPaths.Category(koren.Slug),
                koren.ImageMediaAssetId,
                await BroyVPoddarvoAsync(koren.Path, cancellationToken)));
        }

        var marki = await _context.Brands
            .AsNoTracking()
            .Where(red => red.IsActive)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
            .Take(CatalogLimits.MarkiNaNachalnata)
            .Select(red => new
            {
                red.Name,
                red.Slug,
                red.LogoMediaAssetId,

                // По връзките (Р229), както марковата страница.
                Broy = _context.Products.Count(produkt =>
                    produkt.Status == ProductStatus.Published
                    && _context.ProductBrands.Any(vrazka =>
                        vrazka.ProductId == produkt.Id && vrazka.BrandId == red.Id)),
            })
            .ToListAsync(cancellationToken);

        return new CatalogHome(
            karti,
            plochki,
            marki
                .Select(red => new CatalogTile(
                    red.Name,
                    red.Slug,
                    PublicPaths.Brand(red.Slug),
                    red.LogoMediaAssetId,
                    red.Broy))
                .ToList());
    }

    /// <summary>
    /// Видима ли е категорията: тя и всичките ѝ предшественици да са активни.
    /// Същото правило като в менюто — изключен родител изключва поддървото си.
    /// Без него дете на изключена категория би имало работеща страница, до
    /// която не води никакъв път, и тя би влязла в картата на сайта.
    /// </summary>
    private async Task<bool> VidimaAsync(Category kategoriya, CancellationToken cancellationToken)
    {
        if (!kategoriya.IsActive)
        {
            return false;
        }

        var patNaIdta = CategoryTree.IdsInPath(kategoriya.Path);

        var aktivni = await _context.Categories
            .AsNoTracking()
            .CountAsync(
                red => patNaIdta.Contains(red.Id) && red.IsActive,
                cancellationToken);

        return aktivni == patNaIdta.Count;
    }

    private IQueryable<Product> Publikuvani() =>
        _context.Products
            .AsNoTracking()
            .Where(produkt => produkt.Status == ProductStatus.Published);

    private Task<int> BroyVPoddarvoAsync(string pat, CancellationToken cancellationToken) =>
        // По връзките (Р229), както страницата: инак плочката брои едни
        // продукти, а страницата показва други. EXISTS-ът брои всеки продукт
        // веднъж, колкото и връзки в поддървото да има.
        Publikuvani()
            .CountAsync(
                produkt => _context.ProductCategories.Any(vrazka =>
                    vrazka.ProductId == produkt.Id
                    && vrazka.Category != null
                    && vrazka.Category.Path.StartsWith(pat)),
                cancellationToken);

    /// <summary>
    /// Трохите: от корена до самата категория, по материализирания път. Една
    /// заявка за целия път — обхождане нагоре възел по възел би правило шест
    /// заявки на страница.
    /// </summary>
    private async Task<IReadOnlyList<CatalogCrumb>> TrohiAsync(
        Category kategoriya,
        CancellationToken cancellationToken)
    {
        var patNaIdta = CategoryTree.IdsInPath(kategoriya.Path);

        var redove = await _context.Categories
            .AsNoTracking()
            .Where(red => patNaIdta.Contains(red.Id))
            .Select(red => new { red.Id, red.Name, red.Slug })
            .ToListAsync(cancellationToken);

        var poId = redove.ToDictionary(red => red.Id);

        return patNaIdta
            .Where(poId.ContainsKey)
            .Select(id => new CatalogCrumb(
                poId[id].Name,
                PublicPaths.Category(poId[id].Slug)))
            .ToList();
    }

    /// <summary>
    /// Плочките на децата на един възел — блокът с подкатегории (секция 4)
    /// или съседните категории (секция 5), които са децата на родителя без
    /// самата страница.
    ///
    /// Правилото за видимост е правилото на МЕНЮТО (`IsActive` и
    /// `ShowInMenu`), защото блокът е навигация: категория, скрита от менюто,
    /// не бива да се появява като плочка насред страницата. Оттук и критерий
    /// 8: скритата подкатегория скрива и поддървото си, защото децата ѝ не се
    /// издигат — показват се само ПРЕКИТЕ деца.
    /// </summary>
    private async Task<IReadOnlyList<CatalogTile>> PlochkiAsync(
        Guid roditel,
        Guid? bez,
        CancellationToken cancellationToken)
    {
        var deca = await _context.Categories
            .AsNoTracking()
            .Where(red => red.ParentId == roditel && red.IsActive && red.ShowInMenu)
            .Where(red => bez == null || red.Id != bez)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
            .Select(red => new { red.Name, red.Slug, red.Path, red.ImageMediaAssetId })
            .ToListAsync(cancellationToken);

        var plochki = new List<CatalogTile>(deca.Count);

        foreach (var dete in deca)
        {
            plochki.Add(new CatalogTile(
                dete.Name,
                dete.Slug,
                PublicPaths.Category(dete.Slug),
                dete.ImageMediaAssetId,
                await BroyVPoddarvoAsync(dete.Path, cancellationToken)));
        }

        return plochki;
    }

    /// <summary>Главата на страницата: онова, което категорията и търсенето казват различно.</summary>
    private sealed record Glava(
        string Title,
        string? Intro,
        string? Below,
        string Path,
        Guid? CategoryId,
        Guid? Logo = null);

    /// <summary>
    /// Общият път на категорийната страница и на резултатите от търсене.
    /// Един метод, защото решетката, филтрите, подредбата и страницирането са
    /// едни и същи — различна е само основата, от която тръгва заявката.
    /// </summary>
    private async Task<Result<CatalogListPage>> StranicaAsync(
        Glava glava,
        IQueryable<Product> osnova,
        CatalogQuery query,
        IReadOnlyList<CatalogCrumb> trohi,
        IReadOnlyList<CatalogTile> podkategorii,
        IReadOnlyList<CatalogTile> sasedni,
        CancellationToken cancellationToken)
    {
        if (!CatalogSort.Poznato(query.Sort))
        {
            return Result<CatalogListPage>.Failure(
                "catalog.unknown_sort",
                $"Непозната подредба: „{query.Sort}“.");
        }

        var podredba = CatalogSort.Normalizirai(query.Sort);
        var opredeleniya = await FasetiAsync(glava.CategoryId, cancellationToken);
        var izbor = PrevediFiltri(query.Filters, opredeleniya);

        if (!izbor.Succeeded)
        {
            return Result<CatalogListPage>.Failure(izbor.Code!, izbor.Error!);
        }

        var filtrirani = Prilozhi(osnova, izbor.Value!);
        var obshto = await filtrirani.CountAsync(cancellationToken);

        var golemina = CatalogLimits.ProduktiNaStranica;
        var stranici = obshto == 0 ? 1 : (int)Math.Ceiling((double)obshto / golemina);
        var stranica = Math.Clamp(query.Page, 1, Math.Min(stranici, CatalogLimits.MaksimalnaStranica));

        var idta = await IdtaNaStranicaAsync(
            filtrirani, podredba, stranica, golemina, cancellationToken);

        var karti = await _karti.KartiAsync(idta, glava.CategoryId, cancellationToken);
        var faseti = await FasetiSBroyAsync(osnova, opredeleniya, izbor.Value!, cancellationToken);

        // Празният резултат предлага продукти от категорията — но само когато
        // празнотата идва от ФИЛТРИТЕ. Категория, в която няма нищо, няма
        // какво да предложи и предложение от другаде би било подмяна.
        var predlozheniya = obshto == 0 && izbor.Value!.Ima
            ? await _karti.KartiAsync(
                await osnova
                    .OrderByDescending(produkt => produkt.PublishedAt)
                    .Take(CatalogLimits.PredlozheniyaPriPrazenRezultat)
                    .Select(produkt => produkt.Id)
                    .ToListAsync(cancellationToken),
                glava.CategoryId,
                cancellationToken)
            : [];

        return Result<CatalogListPage>.Success(new CatalogListPage(
            glava.Title,
            string.IsNullOrWhiteSpace(glava.Intro) ? null : glava.Intro,
            string.IsNullOrWhiteSpace(glava.Below) ? null : glava.Below,
            glava.Path,
            glava.CategoryId,
            glava.Logo,
            trohi,
            podkategorii,
            sasedni,
            faseti,
            Prilozheni(izbor.Value!),
            Podredbi(podredba),
            podredba,
            karti,
            obshto,
            stranica,
            golemina,
            stranici,
            predlozheniya));
    }

    /// <summary>
    /// Ид-тата на страницата, в реда на подредбата.
    ///
    /// Три от четирите подредби ги прави базата. „Препоръчани“ се смята в
    /// паметта, защото правилото е чиста функция (Р64): четат се четири тънки
    /// колони за съвпадналите продукти, подреждат се и се реже страницата.
    /// Цената е една заявка върху индексирани колони; печалбата е правило,
    /// покрито с единични тестове.
    /// </summary>
    private async Task<List<Guid>> IdtaNaStranicaAsync(
        IQueryable<Product> filtrirani,
        string podredba,
        int stranica,
        int golemina,
        CancellationToken cancellationToken)
    {
        var preskoch = (stranica - 1) * golemina;

        if (podredba == CatalogSort.Recommended)
        {
            var fakti = await filtrirani
                .Select(produkt => new RecommendedFact(
                    produkt.Id,
                    produkt.Variants.AsQueryable()
                        .Where(variant => variant.IsActive)
                        .Any(StockAvailability.ZaProdazhba),
                    produkt.Kind,
                    produkt.PublishedAt))
                .ToListAsync(cancellationToken);

            return CatalogSort.Preporachani(fakti)
                .Skip(preskoch)
                .Take(golemina)
                .ToList();
        }

        var podredeni = podredba switch
        {
            // Цената на продукта е НАЙ-МАЛКАТА от активните му варианти:
            // картата показва „от 249,00 €“, значи и подредбата трябва да е
            // по същото число. Подредба по средна или по максимална цена би
            // сложила продукта на място, което картата му не обяснява.
            CatalogSort.PriceAsc => filtrirani
                .OrderBy(produkt => produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price))
                .ThenBy(produkt => produkt.Id),

            CatalogSort.PriceDesc => filtrirani
                .OrderByDescending(produkt => produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price))
                .ThenBy(produkt => produkt.Id),

            _ => filtrirani
                .OrderByDescending(produkt => produkt.PublishedAt)
                .ThenByDescending(produkt => produkt.CreatedAt)
                .ThenBy(produkt => produkt.Id),
        };

        return await podredeni
            .Skip(preskoch)
            .Take(golemina)
            .Select(produkt => produkt.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Падащото меню: четирите подредби с етикетите им (Р65).</summary>
    private static IReadOnlyList<CatalogSortOption> Podredbi(string tekushta) =>
        CatalogSort.Vsichki
            .Select(klyuch => new CatalogSortOption(
                klyuch,
                klyuch switch
                {
                    CatalogSort.PriceAsc => "Цена: от ниска към висока",
                    CatalogSort.PriceDesc => "Цена: от висока към ниска",
                    CatalogSort.Newest => "Най-нови",
                    _ => "Препоръчани",
                },
                klyuch == tekushta))
            .ToList();

    // --- Фасетите: определение, превод от адреса, прилагане ----------------

    private sealed record StoynostNaFaset(
        Guid Id,
        string Slug,
        string Name,
        string? ShortLabel,
        string? SwatchHex,
        string? SwatchHex2,
        Guid? SwatchMediaAssetId,
        int SortOrder,
        bool IsActive);

    private sealed record FasetOpredelenie(
        Guid AttributeId,
        string Key,
        string Label,
        string? HelpText,
        AttributeInputKind Kind,
        bool IsPromoted,
        bool IsCollapsed,
        IReadOnlyList<StoynostNaFaset> Values);

    private sealed record IzbranFiltar(
        FasetOpredelenie Faset,
        IReadOnlyList<Guid> ValueIds,
        IReadOnlyList<StoynostNaFaset> Stoynosti);

    private sealed class Izbor
    {
        public List<IzbranFiltar> Atributi { get; } = [];

        /// <summary>
        /// Избраните ценови интервали. СПИСЪК, не един: макетът рисува цената
        /// с отметки, не с радио бутони, а правилото „ИЛИ в рамките на тип“
        /// важи и за нея. Освен това двете полета „от €“ и „до €“ от макета
        /// влизат по същия път — произволен интервал е интервал като всеки
        /// друг.
        /// </summary>
        public List<PriceBucket> Ceni { get; } = [];

        /// <summary>Има ли въобще приложен филтър — решава дали празният резултат предлага.</summary>
        public bool Ima => Atributi.Count > 0 || Ceni.Count > 0;
    }

    /// <summary>
    /// Кои филтри важат за тази страница.
    ///
    /// За категория: наборът ѝ по Р37, тоест СВОИТЕ ѝ филтри или тези на
    /// най-близкия предшественик. Правилото живее в `CategoryService` и се
    /// вика оттук — втора реализация на наследяването би се разминала с
    /// панела, който показва „наследени от X“.
    ///
    /// За търсене: всички филтруеми атрибути. Няма категория, значи няма чий
    /// набор да се вземе; празните фасети после падат сами, защото фасет без
    /// нито една стойност с попадение не се рисува.
    /// </summary>
    private async Task<List<FasetOpredelenie>> FasetiAsync(
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        var redove = new List<(Guid Id, string Name, string Slug, string? HelpText,
            AttributeInputKind Kind, bool IsPromoted, bool IsCollapsed)>();

        if (categoryId is { } kategoriya)
        {
            var nabor = await _kategorii.GetAttributesAsync(kategoriya, cancellationToken);

            foreach (var red in nabor.Value?.Attributes ?? [])
            {
                // `TryParse`, не `FirstOrDefault` върху enum: второто връща
                // първата стойност при несъвпадение и филтърът тихо става
                // „Select“. Същата засада вече удари таговете в Етап 6.4.
                if (!Enum.TryParse<AttributeInputKind>(red.InputKind, out var vid))
                {
                    _logger.LogWarning(
                        "Непознат вид атрибут {Vid} при атрибут {Atribut}.",
                        red.InputKind,
                        red.AttributeId);

                    continue;
                }

                if (!FacetRules.MozheDaBadeFasets(vid, red.IsFilterable, red.IsActive))
                {
                    continue;
                }

                redove.Add((red.AttributeId, red.Name, red.Slug, red.HelpText, vid,
                    red.IsPromoted, red.IsCollapsed));
            }
        }
        else
        {
            var vsichki = await _context.Attributes
                .AsNoTracking()
                .Where(atribut => atribut.IsActive && atribut.IsFilterable)
                .OrderBy(atribut => atribut.SortOrder)
                .ThenBy(atribut => atribut.Name)
                .Select(atribut => new
                {
                    atribut.Id,
                    atribut.Name,
                    atribut.Slug,
                    atribut.HelpText,
                    atribut.InputKind,
                })
                .ToListAsync(cancellationToken);

            var nomer = 0;

            foreach (var atribut in vsichki)
            {
                if (!FacetRules.MozheDaBadeFasets(atribut.InputKind, true, true))
                {
                    continue;
                }

                // Първите два стоят отворени, останалите свити — както в
                // макета, където страничната лента инак става по-висока от
                // решетката.
                redove.Add((atribut.Id, atribut.Name, atribut.Slug, atribut.HelpText,
                    atribut.InputKind, false, nomer++ >= 2));
            }
        }

        return await SasStoynostiAsync(redove, cancellationToken);
    }

    /// <summary>
    /// Зарежда стойностите на изброените атрибути с ЕДНА заявка. По една
    /// заявка на атрибут биха били осем заявки за една страница — точно
    /// N+1-ът, който проектът избягва в менюто.
    /// </summary>
    private async Task<List<FasetOpredelenie>> SasStoynostiAsync(
        List<(Guid Id, string Name, string Slug, string? HelpText,
            AttributeInputKind Kind, bool IsPromoted, bool IsCollapsed)> redove,
        CancellationToken cancellationToken)
    {
        if (redove.Count == 0)
        {
            return [];
        }

        var idta = redove.Select(red => red.Id).ToList();

        var stoynosti = await _context.AttributeValues
            .AsNoTracking()
            .Where(stoynost => idta.Contains(stoynost.AttributeId))
            .OrderBy(stoynost => stoynost.SortOrder)
            .ThenBy(stoynost => stoynost.Name)
            .Select(stoynost => new
            {
                stoynost.AttributeId,
                Stoynost = new StoynostNaFaset(
                    stoynost.Id,
                    stoynost.Slug,
                    stoynost.Name,
                    stoynost.ShortLabel,
                    stoynost.SwatchHex,
                    stoynost.SwatchHex2,
                    stoynost.SwatchMediaAssetId,
                    stoynost.SortOrder,
                    stoynost.IsActive),
            })
            .ToListAsync(cancellationToken);

        var poAtribut = stoynosti
            .GroupBy(red => red.AttributeId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => (IReadOnlyList<StoynostNaFaset>)grupa
                    .Select(red => red.Stoynost)
                    .ToList());

        return redove
            .Select(red => new FasetOpredelenie(
                red.Id,
                red.Slug,
                red.Name,
                red.HelpText,
                red.Kind,
                red.IsPromoted,
                red.IsCollapsed,
                poAtribut.GetValueOrDefault(red.Id) ?? []))
            .Where(faset => faset.Values.Count > 0)
            .ToList();
    }

    /// <summary>
    /// Превежда ключовете от адреса в избор (Р63). Непознат ключ и
    /// несъществуваща стойност получават 400, не тихо пренебрегване: адрес,
    /// който показва нефилтриран резултат, докато посетителят вижда филтър в
    /// лентата си, лъже — а точно такъв адрес се споделя и остава.
    ///
    /// ИЗКЛЮЧЕНА стойност обаче не е грешка: тя съществува, просто вече не се
    /// показва като опция. Стар адрес с изключен цвят връща честен резултат
    /// (най-често празен), вместо страница с грешка.
    /// </summary>
    private static Result<Izbor> PrevediFiltri(
        IReadOnlyDictionary<string, string?> otAdresa,
        List<FasetOpredelenie> opredeleniya)
    {
        var izbor = new Izbor();

        foreach (var (surovKlyuch, surovaStoynost) in otAdresa)
        {
            var klyuch = surovKlyuch.Trim().ToLowerInvariant();

            if (klyuch is "page" or "sort" or "q")
            {
                continue;
            }

            var stoynosti = FacetRules.RazdeliStoynosti(surovaStoynost);

            if (stoynosti.Count == 0)
            {
                continue;
            }

            if (klyuch == "cena")
            {
                foreach (var edna in stoynosti)
                {
                    if (PriceBuckets.Parse(edna) is not { } interval)
                    {
                        return Result<Izbor>.Failure(
                            "catalog.unknown_filter",
                            $"Непонятен ценови филтър: „{edna}“.");
                    }

                    izbor.Ceni.Add(interval);
                }

                continue;
            }

            var faset = opredeleniya.Find(red =>
                string.Equals(red.Key, klyuch, StringComparison.Ordinal));

            if (faset is null)
            {
                return Result<Izbor>.Failure(
                    "catalog.unknown_filter",
                    $"Няма филтър „{klyuch}“ на тази страница.");
            }

            var izbrani = new List<StoynostNaFaset>(stoynosti.Count);

            foreach (var slug in stoynosti)
            {
                var namerena = faset.Values.FirstOrDefault(stoynost =>
                    string.Equals(stoynost.Slug, slug, StringComparison.Ordinal));

                if (namerena is null)
                {
                    return Result<Izbor>.Failure(
                        "catalog.unknown_filter",
                        $"Няма стойност „{slug}“ на филтъра „{faset.Label}“.");
                }

                izbrani.Add(namerena);
            }

            izbor.Atributi.Add(new IzbranFiltar(
                faset,
                izbrani.Select(stoynost => stoynost.Id).ToList(),
                izbrani));
        }

        return Result<Izbor>.Success(izbor);
    }

    /// <summary>
    /// Прилага избора: **И между типовете, ИЛИ в рамките на тип** (критерий
    /// 2). Всеки тип е отделно `Where` — това е И-то; `Contains` вътре е
    /// ИЛИ-то.
    ///
    /// <paramref name="bezKlyuch"/> изключва един тип — това е цялото правило
    /// О33 за броенето на фасети (Р61): типът се брои с всички ДРУГИ филтри,
    /// но не и със своя.
    ///
    /// Двете таблици с ИЛИ: стойността може да е свойство на продукта или ос
    /// на вариант. Вижте бележката в главата на класа.
    /// </summary>
    private IQueryable<Product> Prilozhi(
        IQueryable<Product> osnova,
        Izbor izbor,
        string? bezKlyuch = null)
    {
        foreach (var filtar in izbor.Atributi)
        {
            if (string.Equals(filtar.Faset.Key, bezKlyuch, StringComparison.Ordinal))
            {
                continue;
            }

            var idta = filtar.ValueIds;

            osnova = osnova.Where(produkt =>
                _context.ProductAttributeValues.Any(svoystvo =>
                    svoystvo.ProductId == produkt.Id
                    && svoystvo.AttributeValueId != null
                    && idta.Contains(svoystvo.AttributeValueId.Value))
                || _context.ProductVariantValues.Any(os =>
                    os.ProductVariant != null
                    && os.ProductVariant.ProductId == produkt.Id
                    && os.ProductVariant.IsActive
                    && idta.Contains(os.AttributeValueId)));
        }

        if (izbor.Ceni.Count > 0 && !string.Equals("cena", bezKlyuch, StringComparison.Ordinal))
        {
            // ИЛИ между интервалите, но без построено на ръка дърво от
            // изрази: всеки интервал дава своя заявка за ид-та на продукти, а
            // `Union` ги слепва в едно SQL UNION. После `Contains` става
            // подзаявка. Така и десет интервала остават един SQL въпрос, с
            // конструкции, които EF превежда без изненади.
            IQueryable<Guid>? saotvetstvashti = null;

            foreach (var cena in izbor.Ceni)
            {
                var ot = cena.From;

                var edna = cena.To is { } doCena
                    ? _context.ProductVariants
                        .Where(variant =>
                            variant.IsActive && variant.Price >= ot && variant.Price < doCena)
                        .Select(variant => variant.ProductId)
                    : _context.ProductVariants
                        .Where(variant => variant.IsActive && variant.Price >= ot)
                        .Select(variant => variant.ProductId);

                saotvetstvashti = saotvetstvashti is null ? edna : saotvetstvashti.Union(edna);
            }

            osnova = osnova.Where(produkt => saotvetstvashti!.Contains(produkt.Id));
        }

        return osnova;
    }

    /// <summary>
    /// Чиповете с приложените филтри (критерий 5). Всеки носи ключа и
    /// стойността си, за да може ✕ да махне точно него.
    /// </summary>
    private static IReadOnlyList<CatalogAppliedFilter> Prilozheni(Izbor izbor)
    {
        var chipove = new List<CatalogAppliedFilter>();

        foreach (var filtar in izbor.Atributi)
        {
            chipove.AddRange(filtar.Stoynosti.Select(stoynost => new CatalogAppliedFilter(
                filtar.Faset.Key,
                stoynost.Slug,
                filtar.Faset.Label,
                stoynost.Name)));
        }

        chipove.AddRange(izbor.Ceni.Select(cena =>
            new CatalogAppliedFilter("cena", cena.Key, "Цена", EtiketNaCena(cena))));

        return chipove;
    }

    /// <summary>
    /// Етикетът на ценови интервал. Прави се на СЪРВЪРА, защото страницата се
    /// рендира и без JavaScript (Р67) — етикет, сглобен в React, би липсвал
    /// точно в изхода, който т. 1.5 проверява.
    /// </summary>
    private static string EtiketNaCena(PriceBucket interval) => interval switch
    {
        { From: 0m, To: { } gorna } => $"до {gorna:0} €",
        { To: null } => $"над {interval.From:0} €",
        _ => $"{interval.From:0} – {interval.To:0} €",
    };

    // --- Броят съвпадения --------------------------------------------------

    /// <summary>
    /// Фасетите с брой съвпадения (Р61). По едно групирано запитване на
    /// филтърен тип, с приложени всички ДРУГИ филтри.
    ///
    /// Yee и колектив (CHI 2003) мерят разликата: 82 празни резултата без
    /// фасети срещу 26 с фасети. Числото до опцията е причината — то казва
    /// предварително кой избор води до празна страница.
    /// </summary>
    private async Task<IReadOnlyList<CatalogFacet>> FasetiSBroyAsync(
        IQueryable<Product> osnova,
        List<FasetOpredelenie> opredeleniya,
        Izbor izbor,
        CancellationToken cancellationToken)
    {
        var faseti = new List<CatalogFacet>(opredeleniya.Count + 1);

        if (await CenovFasetAsync(osnova, izbor, cancellationToken) is { } cenovi)
        {
            // Цената е първа и винаги отворена. Baymard: цената е филтърът,
            // който се ползва най-много, а при луксозен предмет той е и
            // първият въпрос на посетителя. Своя колона `IsPromoted` няма —
            // цената не е атрибут, значи няма ред, който да се отметне.
            faseti.Add(cenovi);
        }

        foreach (var opredelenie in opredeleniya)
        {
            var bezSvoya = Prilozhi(osnova, izbor, opredelenie.Key);
            var idta = opredelenie.Values.Select(stoynost => stoynost.Id).ToList();

            var otSvoystva = _context.ProductAttributeValues
                .Where(svoystvo =>
                    svoystvo.AttributeValueId != null
                    && idta.Contains(svoystvo.AttributeValueId.Value)
                    && bezSvoya.Any(produkt => produkt.Id == svoystvo.ProductId))
                .Select(svoystvo => new
                {
                    Stoynost = svoystvo.AttributeValueId!.Value,
                    svoystvo.ProductId,
                });

            var otVarianti = _context.ProductVariantValues
                .Where(os =>
                    idta.Contains(os.AttributeValueId)
                    && os.ProductVariant != null
                    && os.ProductVariant.IsActive
                    && bezSvoya.Any(produkt => produkt.Id == os.ProductVariant.ProductId))
                .Select(os => new
                {
                    Stoynost = os.AttributeValueId,
                    ProductId = os.ProductVariant!.ProductId,
                });

            // `Union`, не сумиране на двата броя: един продукт може да носи
            // стойността и като свойство, и като ос на вариант, и тогава
            // сборът би го преброил два пъти. UNION маха повторенията в SQL,
            // значи броячът е брой ПРОДУКТИ, както го чете посетителят.
            var broeve = await otSvoystva
                .Union(otVarianti)
                .GroupBy(dvoyka => dvoyka.Stoynost)
                .Select(grupa => new { Stoynost = grupa.Key, Broy = grupa.Count() })
                .ToListAsync(cancellationToken);

            var poStoynost = broeve.ToDictionary(red => red.Stoynost, red => red.Broy);

            var izbraniSlugove = izbor.Atributi
                .Find(filtar => string.Equals(
                    filtar.Faset.Key, opredelenie.Key, StringComparison.Ordinal))
                ?.Stoynosti
                .Select(stoynost => stoynost.Slug)
                .ToHashSet(StringComparer.Ordinal) ?? [];

            var opcii = opredelenie.Values
                .Where(stoynost => stoynost.IsActive)
                .Select(stoynost =>
                {
                    var broy = poStoynost.GetValueOrDefault(stoynost.Id);

                    return new CatalogFacetOption(
                        stoynost.Slug,
                        stoynost.Name,
                        stoynost.ShortLabel,
                        stoynost.SwatchHex,
                        stoynost.SwatchHex2,
                        stoynost.SwatchMediaAssetId,
                        broy,
                        FacetRules.Aktivna(broy),
                        izbraniSlugove.Contains(stoynost.Slug));
                })
                .ToList();

            // Критерий 4: избраната стойност НЕ скрива останалите от своя тип
            // — затова опциите с нула остават, само че неактивни. Но фасет,
            // в който нищо не се среща, не се рисува: той не предлага избор,
            // а заема първия екран.
            if (opcii.Exists(opciya => opciya.Count > 0) || izbraniSlugove.Count > 0)
            {
                faseti.Add(new CatalogFacet(
                    opredelenie.Key,
                    opredelenie.Label,
                    opredelenie.HelpText,
                    opredelenie.Kind.ToString(),
                    opredelenie.IsPromoted,
                    opredelenie.IsCollapsed,
                    opcii));
            }
        }

        return faseti;
    }

    /// <summary>
    /// Ценовият фасет. Праговете са чиста функция
    /// (<see cref="PriceBuckets"/>); тук е само онова, което иска база:
    /// цените на съвпадналите продукти.
    ///
    /// Една заявка за двойки (продукт, цена), а не по една на интервал:
    /// интервалите са до шест, но шест заявки за един филтър са шест пъти
    /// същата работа. От същите двойки излизат и най-ниската и най-високата
    /// цена, от които се строят праговете.
    /// </summary>
    private async Task<CatalogFacet?> CenovFasetAsync(
        IQueryable<Product> osnova,
        Izbor izbor,
        CancellationToken cancellationToken)
    {
        var bezCena = Prilozhi(osnova, izbor, "cena");

        var ceni = await bezCena
            .SelectMany(produkt => produkt.Variants)
            .Where(variant => variant.IsActive)
            .Select(variant => new { variant.ProductId, variant.Price })
            .Distinct()
            .ToListAsync(cancellationToken);

        if (ceni.Count == 0)
        {
            return null;
        }

        var intervali = PriceBuckets.Buckets(
            ceni.Min(red => red.Price),
            ceni.Max(red => red.Price));

        if (intervali.Count == 0)
        {
            return null;
        }

        var opcii = intervali
            .Select(interval =>
            {
                var broy = ceni
                    .Where(red => interval.Contains(red.Price))
                    .Select(red => red.ProductId)
                    .Distinct()
                    .Count();

                return new CatalogFacetOption(
                    interval.Key,
                    EtiketNaCena(interval),
                    null,
                    null,
                    null,
                    null,
                    broy,
                    FacetRules.Aktivna(broy),
                    izbor.Ceni.Exists(izbrana => izbrana.Key == interval.Key));
            })
            .ToList();

        return new CatalogFacet(
            "cena",
            "Цена",
            // „Крайни“, не „с включен ДДС“: без регистрация по ДДС (Р321) второто
            // не е вярно, а първото е и в двата случая.
            "Цените са крайни. До всяка стойност стои колко продукта влизат в нея.",
            "Price",
            false,
            false,
            opcii);
    }
}
