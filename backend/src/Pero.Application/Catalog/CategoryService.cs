using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Seo;

namespace Pero.Application.Catalog;

/// <summary>
/// Категорийното дърво. Пресмятанията върху пътя стоят в
/// <see cref="CategoryTree"/> — тук е онова, което иска база: уникалност на
/// адреса, пренасочванията при смяна и преместването на поддърво.
/// </summary>
public class CategoryService : ICategoryService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(
        IPeroDbContext context,
        IDateTime clock,
        ILogger<CategoryService> logger)
    {
        _context = context;
        _clock = clock;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CategoryNode>> GetTreeAsync(
        CancellationToken cancellationToken = default)
    {
        var redove = await _context.Categories
            .AsNoTracking()
            .OrderBy(kategoriya => kategoriya.Depth)
            .ThenBy(kategoriya => kategoriya.SortOrder)
            .ThenBy(kategoriya => kategoriya.Name)
            .ToListAsync(cancellationToken);

        return Gora(redove);
    }

    public async Task<Result<CategoryDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kategoriya is null)
        {
            return Result<CategoryDetail>.Failure("category.not_found", "Няма такава категория.");
        }

        var patNaIdta = CategoryTree.IdsInPath(kategoriya.Path);

        var predshestvenici = await _context.Categories
            .AsNoTracking()
            .Where(red => patNaIdta.Contains(red.Id))
            .Select(red => new CategoryBreadcrumb(red.Id, red.Name, red.Slug))
            .ToListAsync(cancellationToken);

        // Подредбата идва от пътя, не от базата: `IN (...)` не обещава ред, а
        // трохите без ред са безполезни.
        var poId = predshestvenici.ToDictionary(troha => troha.Id);

        var trohi = patNaIdta
            .Where(poId.ContainsKey)
            .Select(idNaVazel => poId[idNaVazel])
            .ToList();

        var deca = await _context.Categories
            .AsNoTracking()
            .Where(red => red.ParentId == id)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
            .ToListAsync(cancellationToken);

        return Result<CategoryDetail>.Success(new CategoryDetail(
            kategoriya.Id,
            kategoriya.ParentId,
            kategoriya.Name,
            kategoriya.Slug,
            kategoriya.Path,
            kategoriya.Depth,
            kategoriya.Description,
            kategoriya.MetaTitle,
            kategoriya.MetaDescription,
            kategoriya.ImageMediaAssetId,
            kategoriya.SortOrder,
            kategoriya.IsActive,
            kategoriya.ShowInMenu,
            kategoriya.CreatedAt,
            kategoriya.UpdatedAt,
            trohi,
            deca.Select(dete => Vazel(dete, [])).ToList()));
    }

    public async Task<Result<CategoryDetail>> CreateAsync(
        CategoryCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        Category? roditel = null;

        if (request.ParentId is { } idNaRoditelya)
        {
            roditel = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(red => red.Id == idNaRoditelya, cancellationToken);

            if (roditel is null)
            {
                return Result<CategoryDetail>.Failure(
                    "category.not_found", "Категорията родител не съществува.");
            }
        }

        var dalbochina = roditel is null ? 0 : roditel.Depth + 1;

        if (dalbochina >= CategoryTree.MaxDepth)
        {
            return Result<CategoryDetail>.Failure("category.depth_limit", TavanSaobshtenie());
        }

        var snimka = await ProveriSnimkaAsync(request.ImageMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<CategoryDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await SlugEZaetAsync(slug, null, cancellationToken))
        {
            return Result<CategoryDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
        }

        var id = Guid.CreateVersion7();

        var kategoriya = new Category
        {
            Id = id,
            ParentId = roditel?.Id,

            // Пътят се строи от ид-то, значи трябва да е готово преди записа.
            // `BaseEntity` не генерира ид — `CreatedAt` и `UpdatedAt` ги слага
            // `PeroDbContext.SaveChangesAsync`, ид-то не.
            Path = CategoryTree.BuildPath(roditel?.Path, id),
            Depth = dalbochina,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = Prazno(request.Description),
            MetaTitle = Prazno(request.MetaTitle),
            MetaDescription = Prazno(request.MetaDescription),
            ImageMediaAssetId = request.ImageMediaAssetId,
            SortOrder = await SledvashtaPoziciyaAsync(roditel?.Id, cancellationToken),
            IsActive = request.IsActive,
            ShowInMenu = request.ShowInMenu,
        };

        _context.Categories.Add(kategoriya);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            // Проверката преди записа не стига: две едновременни заявки с един
            // адрес минават и двете, а уникалният индекс пуска само първата
            // (решение Р26). Диагнозата е положителна — пита се пак дали
            // адресът е зает — вместо по номер на грешка от доставчика, който
            // приложният слой не бива да познава.
            if (await SlugEZaetAsync(slug, id, cancellationToken))
            {
                _logger.LogWarning(
                    greshka, "Два едновременни записа с адрес {Slug}", slug);

                return Result<CategoryDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<CategoryDetail>> UpdateAsync(
        Guid id,
        CategoryUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.Categories
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kategoriya is null)
        {
            return Result<CategoryDetail>.Failure("category.not_found", "Няма такава категория.");
        }

        var snimka = await ProveriSnimkaAsync(request.ImageMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<CategoryDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var starSlug = kategoriya.Slug;

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, starSlug, StringComparison.Ordinal))
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                return Result<CategoryDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            await ZapishiPrenasochvaneAsync(
                starSlug, novSlug, UrlRedirect.ReasonCategorySlug, cancellationToken);
        }

        kategoriya.Name = request.Name.Trim();
        kategoriya.Slug = novSlug;
        kategoriya.Description = Prazno(request.Description);
        kategoriya.MetaTitle = Prazno(request.MetaTitle);
        kategoriya.MetaDescription = Prazno(request.MetaDescription);
        kategoriya.ImageMediaAssetId = request.ImageMediaAssetId;
        kategoriya.IsActive = request.IsActive;
        kategoriya.ShowInMenu = request.ShowInMenu;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Два едновременни записа с адрес {Slug}", novSlug);

                return Result<CategoryDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<CategoryDetail>> MoveAsync(
        Guid id,
        CategoryMoveRequest request,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.Categories
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kategoriya is null)
        {
            return Result<CategoryDetail>.Failure("category.not_found", "Няма такава категория.");
        }

        Category? novRoditel = null;

        if (request.ParentId is { } idNaRoditelya)
        {
            if (idNaRoditelya == id)
            {
                return Result<CategoryDetail>.Failure(
                    "category.cycle", "Категория не може да е родител на себе си.");
            }

            novRoditel = await _context.Categories
                .FirstOrDefaultAsync(red => red.Id == idNaRoditelya, cancellationToken);

            if (novRoditel is null)
            {
                return Result<CategoryDetail>.Failure(
                    "category.not_found", "Категорията родител не съществува.");
            }

            // Истинската опасност: родител, преместен под собственото си
            // дете, прави пръстен. После обхождането на дървото влиза в него
            // и не излиза, а и двата възела си сочат един на друг като
            // предшественик.
            if (CategoryTree.IsInSubtree(novRoditel.Path, kategoriya.Path))
            {
                return Result<CategoryDetail>.Failure(
                    "category.cycle",
                    $"„{novRoditel.Name}“ е в поддървото на „{kategoriya.Name}“ " +
                    "и не може да ѝ стане родител.");
            }
        }

        var starPat = kategoriya.Path;

        // Цялото поддърво, включително самия възел: пътят му започва със
        // своя собствен път. `StartsWith` става `LIKE '<път>%'`, което ползва
        // индекса отпред назад.
        var poddarvo = await _context.Categories
            .Where(red => red.Path.StartsWith(starPat))
            .ToListAsync(cancellationToken);

        var novaDalbochina = novRoditel is null ? 0 : novRoditel.Depth + 1;
        var razlika = novaDalbochina - kategoriya.Depth;
        var nayDalbokiyat = poddarvo.Max(red => red.Depth);

        if (nayDalbokiyat + razlika >= CategoryTree.MaxDepth)
        {
            return Result<CategoryDetail>.Failure("category.depth_limit", TavanSaobshtenie());
        }

        var novPat = CategoryTree.BuildPath(novRoditel?.Path, kategoriya.Id);

        foreach (var red in poddarvo)
        {
            red.Path = CategoryTree.Rebase(red.Path, starPat, novPat);
            red.Depth = CategoryTree.DepthOf(red.Path);
        }

        kategoriya.ParentId = novRoditel?.Id;

        await PodrediMezhduBratyaAsync(kategoriya, request.Position, cancellationToken);

        // Дневникът получава по един ред за всеки засегнат възел, не един за
        // преместването. Нарочно: „кой премести това“ е въпрос, който се
        // задава за конкретна категория, а пътят ѝ наистина се е променил.
        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<bool>> ReorderAsync(
        CategoryReorderRequest request,
        CancellationToken cancellationToken = default)
    {
        var bratya = await Bratya(request.ParentId).ToListAsync(cancellationToken);

        var poiskani = request.Ids;

        // Подредбата трябва да изброи точно децата на този родител. Частична
        // подредба оставя дупки и два възела с един номер — тоест ред, който
        // после зависи от подредбата в базата.
        if (poiskani.Count != bratya.Count
            || poiskani.Distinct().Count() != poiskani.Count
            || bratya.Exists(red => !poiskani.Contains(red.Id)))
        {
            return Result<bool>.Failure(
                "category.reorder_mismatch",
                "Подредбата трябва да изброи всички деца на този родител, всяко по веднъж.");
        }

        var poId = bratya.ToDictionary(red => red.Id);

        for (var nomer = 0; nomer < poiskani.Count; nomer++)
        {
            poId[poiskani[nomer]].SortOrder = nomer;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.Categories
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kategoriya is null)
        {
            return Result<bool>.Failure("category.not_found", "Няма такава категория.");
        }

        // Решение Р24: отказ, не каскада. Каскадата би изтрила цяло поддърво с
        // един DELETE, а в Етап 5 — и продуктите в него. Заместителят на
        // изтриването е скриване (`IsActive`) или преместване на децата.
        //
        // Проверката за продукти („category.has_products“) влиза тук в Етап 5,
        // когато има какво да се брои.
        if (await _context.Categories.AnyAsync(red => red.ParentId == id, cancellationToken))
        {
            return Result<bool>.Failure(
                "category.has_children",
                $"„{kategoriya.Name}“ има подкатегории. Премести ги или изтрий първо тях.");
        }

        _context.Categories.Remove(kategoriya);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Пренасочване от стария към новия адрес, със свиване на веригата.
    /// Редът на трите стъпки има значение — виж коментарите.
    /// </summary>
    private async Task ZapishiPrenasochvaneAsync(
        string starSlug,
        string novSlug,
        string prichina,
        CancellationToken cancellationToken)
    {
        var otkade = PublicPaths.Category(starSlug);
        var nakade = PublicPaths.Category(novSlug);

        // 1. Връщане към изоставен адрес. Ако има пренасочване ОТ новия
        //    адрес, то вече е не само излишно, а и опасно: адресът пак е жив,
        //    а редът би пратил посетителя другаде. Маха се преди стъпка 2,
        //    иначе тя първо би го насочила към самия него.
        var obratni = await _context.UrlRedirects
            .Where(red => red.FromPath == nakade)
            .ToListAsync(cancellationToken);

        foreach (var red in obratni)
        {
            _context.UrlRedirects.Remove(red);
        }

        // 2. Свиване на верига: всичко, което сочеше към стария адрес, сега
        //    сочи направо към новия. Две пренасочвания едно след друго Google
        //    третира като загуба на сигнал.
        var verigi = await _context.UrlRedirects
            .Where(red => red.ToPath == otkade)
            .ToListAsync(cancellationToken);

        foreach (var red in verigi)
        {
            red.ToPath = nakade;
        }

        // 3. Самият запис. Ако старият адрес вече е бил записван — адресът се
        //    връща напред-назад — редът се обновява, а не се дублира:
        //    `FromPath` е уникален.
        var sashtestvuvasht = await _context.UrlRedirects
            .FirstOrDefaultAsync(red => red.FromPath == otkade, cancellationToken);

        if (sashtestvuvasht is null)
        {
            _context.UrlRedirects.Add(new UrlRedirect
            {
                Id = Guid.CreateVersion7(),
                FromPath = otkade,
                ToPath = nakade,
                Reason = prichina,
                CreatedAt = _clock.Now,
            });
        }
        else
        {
            sashtestvuvasht.ToPath = nakade;
        }
    }

    /// <summary>
    /// Слага възела на поискания номер между новите му братя и пренумерира
    /// всички от нула. Пренумеруването е нарочно: иначе два възела остават с
    /// един номер и редът им зависи от подредбата в базата.
    /// </summary>
    private async Task PodrediMezhduBratyaAsync(
        Category kategoriya,
        int? poziciya,
        CancellationToken cancellationToken)
    {
        var bratya = await Bratya(kategoriya.ParentId)
            .Where(red => red.Id != kategoriya.Id)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
            .ToListAsync(cancellationToken);

        var kade = Math.Clamp(poziciya ?? bratya.Count, 0, bratya.Count);

        bratya.Insert(kade, kategoriya);

        for (var nomer = 0; nomer < bratya.Count; nomer++)
        {
            bratya[nomer].SortOrder = nomer;
        }
    }

    /// <summary>
    /// Децата на даден родител, подредени. Разклонението е нарочно: `== null`
    /// и `== променлива` се превеждат различно в SQL, а `WHERE ParentId = NULL`
    /// не връща нищо.
    /// </summary>
    private IQueryable<Category> Bratya(Guid? roditel) => roditel is null
        ? _context.Categories
            .Where(red => red.ParentId == null)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
        : _context.Categories
            .Where(red => red.ParentId == roditel)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Name);

    private async Task<int> SledvashtaPoziciyaAsync(
        Guid? roditel,
        CancellationToken cancellationToken)
    {
        // Привеждането към `int?` е заради празния родител: `Max` върху нула
        // реда хвърля, а върху нула реда от `int?` връща null.
        var posleden = await Bratya(roditel)
            .Select(red => (int?)red.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    private Task<bool> SlugEZaetAsync(
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.Categories.Where(red => red.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(red => red.Id != id);
        }

        return zapitvane.AnyAsync(cancellationToken);
    }

    /// <summary>
    /// Снимката трябва да е от библиотеката. Няма чужд ключ нарочно (виж
    /// `CategoryConfiguration`), затова проверката е тук — инак категорията
    /// би сочила към нищо и витрината би останала без плочка, без някъде да
    /// се е оплакало.
    /// </summary>
    private async Task<(string Kod, string Greshka)?> ProveriSnimkaAsync(
        Guid? idNaSnimka,
        CancellationToken cancellationToken)
    {
        if (idNaSnimka is not { } id)
        {
            return null;
        }

        var ima = await _context.MediaAssets.AnyAsync(red => red.Id == id, cancellationToken);

        return ima ? null : ("media.not_found", "Избраната снимка я няма в библиотеката.");
    }

    private static IReadOnlyList<CategoryNode> Gora(List<Category> redove)
    {
        var poRoditel = new Dictionary<Guid, List<CategoryNode>>();

        // Отзад напред: редовете идват подредени по дълбочина, значи обратно
        // се върви от най-дълбоките. Когато се стигне до възел, децата му са
        // вече готови.
        //
        // Без рекурсия нарочно: цикъл в `ParentId` — какъвто проверката при
        // преместване не допуска, но повреден ред в базата би внесъл — не
        // може да я спре и срива процеса, вместо да върне грешка.
        for (var nomer = redove.Count - 1; nomer >= 0; nomer--)
        {
            var red = redove[nomer];

            var moiteDeca = poRoditel.TryGetValue(red.Id, out var namereni)
                ? namereni
                : [];

            var klyuch = red.ParentId ?? Guid.Empty;

            if (!poRoditel.TryGetValue(klyuch, out var spisak))
            {
                spisak = [];
                poRoditel[klyuch] = spisak;
            }

            // Отпред, защото обхождането е обратно — така братята се връщат в
            // реда, в който базата ги е дала.
            spisak.Insert(0, Vazel(red, moiteDeca));
        }

        return poRoditel.TryGetValue(Guid.Empty, out var koreni) ? koreni : [];
    }

    private static CategoryNode Vazel(Category red, IReadOnlyList<CategoryNode> deca) => new(
        red.Id,
        red.ParentId,
        red.Name,
        red.Slug,
        red.Depth,
        red.SortOrder,
        red.IsActive,
        red.ShowInMenu,
        red.ImageMediaAssetId,
        deca);

    private static string TavanSaobshtenie() =>
        $"Дървото стига до {CategoryTree.MaxDepth} нива. " +
        "Повече нива обикновено значат, че свойство се прави на категория — " +
        "цвят и дебелина на перото са филтри, не подкатегории.";

    private static string ZaetSaobshtenie(string slug) =>
        $"Адресът „{slug}“ вече е зает от друга категория.";

    /// <summary>
    /// Празното поле значи „няма стойност“, не низ от нула знака: иначе в
    /// базата остава нещо, което изглежда попълнено.
    /// </summary>
    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
