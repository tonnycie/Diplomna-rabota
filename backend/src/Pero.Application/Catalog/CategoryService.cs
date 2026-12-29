using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Media;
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
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(
        IPeroDbContext context,
        IRedirectWriter prenasochvaniya,
        ILogger<CategoryService> logger)
    {
        _context = context;
        _prenasochvaniya = prenasochvaniya;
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

    public async Task<IReadOnlyList<CategoryNode>> GetMenuTreeAsync(
        CancellationToken cancellationToken = default)
    {
        var vidimi = await _context.Categories
            .AsNoTracking()
            .Where(kategoriya => kategoriya.IsActive && kategoriya.ShowInMenu)
            .OrderBy(kategoriya => kategoriya.Depth)
            .ThenBy(kategoriya => kategoriya.SortOrder)
            .ThenBy(kategoriya => kategoriya.Name)
            .ToListAsync(cancellationToken);

        var razresheni = vidimi.Select(kategoriya => kategoriya.Id).ToHashSet();

        // Скрит родител скрива и поддървото си. Проверката е по пътя: всички
        // ид-та по него трябва да са видими. Без нея дете на скрита категория
        // би изскочило в менюто като главна — тоест скриването на родителя би
        // ИЗВАДИЛО децата му на по-видно място.
        var dostapni = vidimi
            .Where(kategoriya => CategoryTree.IdsInPath(kategoriya.Path).All(razresheni.Contains))
            .ToList();

        return Gora(dostapni);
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

        var chzv = await _context.CategoryFaqs
            .AsNoTracking()
            .Where(red => red.CategoryId == id)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Id)
            .Select(red => new CategoryFaqRow(red.Question, red.Answer))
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
            deca.Select(dete => Vazel(dete, [])).ToList(),
            kategoriya.BottomDescription,
            kategoriya.FaqTitle,
            kategoriya.BannerMediaAssetId,
            kategoriya.DefaultSort,
            chzv));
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

        // Банерът минава същата проверка като плочката: връзка без чужд ключ
        // иска услугата да пази витрината от висящо ид.
        var baner = await ProveriSnimkaAsync(request.BannerMediaAssetId, cancellationToken);

        if (baner is not null)
        {
            return Result<CategoryDetail>.Failure(baner.Value.Kod, baner.Value.Greshka);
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
            BottomDescription = Prazno(request.BottomDescription),
            FaqTitle = Prazno(request.FaqTitle),
            BannerMediaAssetId = request.BannerMediaAssetId,
            DefaultSort = PodredbaPoPodrazbirane(request.DefaultSort),
        };

        _context.Categories.Add(kategoriya);

        // ЧЗВ влизат в същия запис: EF подрежда вмъкванията по чуждия ключ,
        // значи категорията ляга преди редовете си.
        DobaviChzv(id, request.Faqs);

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

        var baner = await ProveriSnimkaAsync(request.BannerMediaAssetId, cancellationToken);

        if (baner is not null)
        {
            return Result<CategoryDetail>.Failure(baner.Value.Kod, baner.Value.Greshka);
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

            await _prenasochvaniya.WriteAsync(
                PublicPaths.Category(starSlug),
                PublicPaths.Category(novSlug),
                UrlRedirect.ReasonCategorySlug,
                cancellationToken: cancellationToken);
        }

        kategoriya.Name = request.Name.Trim();
        kategoriya.Slug = novSlug;
        kategoriya.Description = Prazno(request.Description);
        kategoriya.MetaTitle = Prazno(request.MetaTitle);
        kategoriya.MetaDescription = Prazno(request.MetaDescription);
        kategoriya.ImageMediaAssetId = request.ImageMediaAssetId;
        kategoriya.IsActive = request.IsActive;
        kategoriya.ShowInMenu = request.ShowInMenu;
        kategoriya.BottomDescription = Prazno(request.BottomDescription);
        kategoriya.FaqTitle = Prazno(request.FaqTitle);
        kategoriya.BannerMediaAssetId = request.BannerMediaAssetId;
        kategoriya.DefaultSort = PodredbaPoPodrazbirane(request.DefaultSort);

        await ZameniChzvAsync(id, request.Faqs, cancellationToken);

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
        if (await _context.Categories.AnyAsync(red => red.ParentId == id, cancellationToken))
        {
            return Result<bool>.Failure(
                "category.has_children",
                $"„{kategoriya.Name}“ има подкатегории. Премести ги или изтрий първо тях.");
        }

        // Етап 5: вече има какво да се брои. Без тази проверка чуждият ключ
        // отказва изтриването с изключение от базата, тоест 500 — а причината
        // е разбираема и трябва да стигне до човека като такава. Броят се и
        // връзките (Р229): продукт може да е тук и без това да е основната му
        // категория, а изтриването би го свалило от страницата ѝ.
        var brayProdukti = await _context.Products
            .CountAsync(produkt => produkt.CategoryId == id
                || _context.ProductCategories.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.CategoryId == id),
                cancellationToken);

        if (brayProdukti > 0)
        {
            return Result<bool>.Failure(
                "category.has_products",
                $"„{kategoriya.Name}“ съдържа {brayProdukti} продукта."
                + " Премести ги в друга категория или скрий тази.");
        }

        _context.Categories.Remove(kategoriya);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<PagedResult<CategoryTableRow>> GetTableAsync(
        CategoryTableQuery query,
        CancellationToken cancellationToken = default)
    {
        // Всички категории наведнъж: и редът на дървото, и броят по поддърво
        // искат целия списък, а той е десетки редове — колкото едно четене на
        // дървото, което панелът и без това прави.
        var redove = await _context.Categories
            .AsNoTracking()
            .OrderBy(red => red.Depth)
            .ThenBy(red => red.SortOrder)
            .ThenBy(red => red.Name)
            .ToListAsync(cancellationToken);

        var broyove = await BroyovePoPoddarvoAsync(redove, cancellationToken);

        var podredeni = PoDarvoto(redove);

        var tarsene = query.Search?.Trim();

        if (!string.IsNullOrEmpty(tarsene))
        {
            // В паметта, не в SQL: редовете са вече тук. ToLowerInvariant
            // слага и кирилицата под един регистър; резултатът е плосък —
            // дете съвпада и без родителя си.
            var iglichka = tarsene.ToLowerInvariant();

            podredeni = podredeni
                .Where(red => red.Name.ToLowerInvariant().Contains(iglichka, StringComparison.Ordinal)
                    || red.Slug.Contains(iglichka, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        podredeni = PodrediTablica(podredeni, broyove, query);

        var stranica = podredeni
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(red => new CategoryTableRow(
                red.Id,
                red.ParentId,
                red.Name,
                red.Slug,
                red.Depth,
                Otkas(red.Description),
                red.ImageMediaAssetId,
                red.IsActive,
                red.ShowInMenu,
                broyove.GetValueOrDefault(red.Id)))
            .ToList();

        return new PagedResult<CategoryTableRow>(
            stranica, query.Page, query.PageSize, podredeni.Count);
    }

    public async Task<CategoryBulkResult> BulkAsync(
        CategoryBulkRequest request,
        CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToList();

        var namereni = await _context.Categories
            .Where(red => iskani.Contains(red.Id))
            .ToListAsync(cancellationToken);

        var naRazpolozhenie = namereni.Select(red => red.Id).ToHashSet();

        // Липсващо ид значи „някой я изтри, докато таблицата стоеше отворена“
        // — ред в отчета, не грешка за целия избор.
        var propusnati = iskani
            .Where(id => !naRazpolozhenie.Contains(id))
            .Select(id => new CategoryBulkSkipped(id, string.Empty, "Няма такава категория."))
            .ToList();

        var uspeli = request.Action == CategoryBulkActions.Delete
            ? await IztriyMasovoAsync(namereni, propusnati, cancellationToken)
            : SlozhiFlagove(namereni, request.Action);

        // Един запис за всичко: следени ентита, значи одитният дневник
        // получава по ред за всяка засегната категория, както досега.
        await _context.SaveChangesAsync(cancellationToken);

        return new CategoryBulkResult(uspeli, propusnati);
    }

    public async Task<Result<CategoryAttributesResult>> GetAttributesAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kategoriya is null)
        {
            return Result<CategoryAttributesResult>.Failure(
                "category.not_found", "Няма такава категория.");
        }

        var svoi = await FiltriAsync([id], cancellationToken);

        if (svoi.TryGetValue(id, out var moi))
        {
            return Result<CategoryAttributesResult>.Success(
                new CategoryAttributesResult(id, null, null, moi));
        }

        // Няма свои: търси се най-близкият предшественик с връзка. Пътят е от
        // корена надолу, затова се обхожда отзад напред — а всички
        // предшественици се питат с една заявка, не с по една на ниво.
        var predshestvenici = CategoryTree.IdsInPath(kategoriya.Path)
            .Where(predshestvenik => predshestvenik != id)
            .ToList();

        if (predshestvenici.Count > 0)
        {
            var nagore = await FiltriAsync(predshestvenici, cancellationToken);

            for (var nomer = predshestvenici.Count - 1; nomer >= 0; nomer--)
            {
                if (!nagore.TryGetValue(predshestvenici[nomer], out var nasledeni))
                {
                    continue;
                }

                var ime = await _context.Categories
                    .AsNoTracking()
                    .Where(red => red.Id == predshestvenici[nomer])
                    .Select(red => red.Name)
                    .FirstOrDefaultAsync(cancellationToken);

                return Result<CategoryAttributesResult>.Success(
                    new CategoryAttributesResult(
                        id, predshestvenici[nomer], ime, nasledeni));
            }
        }

        return Result<CategoryAttributesResult>.Success(
            new CategoryAttributesResult(id, null, null, []));
    }

    public async Task<Result<CategoryAttributesResult>> SetAttributesAsync(
        Guid id,
        CategoryAttributesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Categories.AnyAsync(red => red.Id == id, cancellationToken))
        {
            return Result<CategoryAttributesResult>.Failure(
                "category.not_found", "Няма такава категория.");
        }

        var poiskani = request.Attributes;
        var idta = poiskani.Select(vrazka => vrazka.AttributeId).ToList();

        // Проверката за повторения е и във валидатора, за да стане грешка по
        // поле. Тук е втори път, защото услугата се вика и от сеитбата: при
        // повторение съставният ключ би гръмнал с изключение от базата.
        if (idta.Distinct().Count() != idta.Count)
        {
            return Result<CategoryAttributesResult>.Failure(
                "category.attributes_mismatch",
                "Един атрибут е посочен два пъти в списъка с филтрите.");
        }

        var namereni = await _context.Attributes
            .AsNoTracking()
            .Where(atribut => idta.Contains(atribut.Id))
            .Select(atribut => new { atribut.Id, atribut.Name, atribut.IsFilterable })
            .ToListAsync(cancellationToken);

        if (namereni.Count != idta.Count)
        {
            return Result<CategoryAttributesResult>.Failure(
                "attribute.not_found",
                "Един от посочените атрибути го няма. Отвори списъка пак и опитай.");
        }

        // Атрибут, който не е отметнат като филтър, не става филтър тук:
        // „IsFilterable“ казва дали свойството въобще се филтрира — има ли
        // помощен текст, става ли за лента отстрани. Връзката казва само къде
        // и в какъв ред. Инак категория би имала филтър, който самият атрибут
        // отрича, и витрината в Етап 7 не би знала на кое да вярва.
        var nefiltar = namereni.Find(atribut => !atribut.IsFilterable);

        if (nefiltar is not null)
        {
            return Result<CategoryAttributesResult>.Failure(
                "attribute.not_filterable",
                $"„{nefiltar.Name}“ не е отметнат като филтър. Отметни го в атрибута.");
        }

        var sega = await _context.CategoryAttributes
            .Where(vrazka => vrazka.CategoryId == id)
            .ToListAsync(cancellationToken);

        var poId = sega.ToDictionary(vrazka => vrazka.AttributeId);
        var zapazeni = new HashSet<Guid>();

        // Съществуващите редове се ПРОМЕНЯТ, а не се трият и създават наново:
        // ключът е съставен (категория, атрибут), а изтриване и вкарване на
        // същия ключ в едно записване зависи от реда, в който EF ги нарежда.
        for (var nomer = 0; nomer < poiskani.Count; nomer++)
        {
            var iskan = poiskani[nomer];

            zapazeni.Add(iskan.AttributeId);

            if (poId.TryGetValue(iskan.AttributeId, out var vrazka))
            {
                vrazka.SortOrder = nomer;
                vrazka.IsCollapsed = iskan.IsCollapsed;
                vrazka.IsPromoted = iskan.IsPromoted;

                continue;
            }

            _context.CategoryAttributes.Add(new CategoryAttribute
            {
                CategoryId = id,
                AttributeId = iskan.AttributeId,
                SortOrder = nomer,
                IsCollapsed = iskan.IsCollapsed,
                IsPromoted = iskan.IsPromoted,
            });
        }

        foreach (var vrazka in sega.Where(red => !zapazeni.Contains(red.AttributeId)))
        {
            _context.CategoryAttributes.Remove(vrazka);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAttributesAsync(id, cancellationToken);
    }

    /// <summary>
    /// Филтрите на изброените категории, с данните на атрибута. Една заявка за
    /// целия списък: наследяването пита цял път наведнъж, а по една заявка на
    /// ниво прави шест заявки за една страница на витрината.
    /// </summary>
    private async Task<Dictionary<Guid, List<CategoryAttributeItem>>> FiltriAsync(
        IReadOnlyList<Guid> kategorii,
        CancellationToken cancellationToken)
    {
        // Анонимен тип, после `ToString()` в паметта — видът е enum с
        // преобразуване към низ, а превода му в SQL не бива да се разчита.
        var redove = await _context.CategoryAttributes
            .AsNoTracking()
            .Where(vrazka => kategorii.Contains(vrazka.CategoryId))
            .OrderBy(vrazka => vrazka.SortOrder)
            .Select(vrazka => new
            {
                vrazka.CategoryId,
                vrazka.AttributeId,
                vrazka.Attribute!.Name,
                Slug = vrazka.Attribute!.Slug,
                Kind = vrazka.Attribute!.InputKind,
                HelpText = vrazka.Attribute!.HelpText,
                Unit = vrazka.Attribute!.Unit,
                IsVariantAxis = vrazka.Attribute!.IsVariantAxis,
                ValueCount = vrazka.Attribute!.Values.Count,
                vrazka.SortOrder,
                vrazka.IsCollapsed,
                vrazka.IsPromoted,
                IsActive = vrazka.Attribute!.IsActive,
                IsFilterable = vrazka.Attribute!.IsFilterable,
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => red.CategoryId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .Select(red => new CategoryAttributeItem(
                        red.AttributeId,
                        red.Name,
                        red.Slug,
                        red.Kind.ToString(),
                        red.HelpText,
                        red.Unit,
                        red.IsVariantAxis,
                        red.ValueCount,
                        red.SortOrder,
                        red.IsCollapsed,
                        red.IsActive,
                        red.IsFilterable,
                        red.IsPromoted))
                    .ToList());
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

        // И видът, не само съществуването: в библиотеката има и PDF (Р183).
        var ima = await _context.MediaAssets.AnyAsync(
            red => red.Id == id && red.Kind == MediaKind.Image, cancellationToken);

        return ima ? null : ("media.not_found", "Избраната снимка я няма в библиотеката.");
    }

    /// <summary>
    /// Броят продукти на всяка категория ВКЛЮЧИТЕЛНО поддървото ѝ: уникални
    /// продукти, стигнати през която и да е връзка — основната колона
    /// `Product.CategoryId` И `ProductCategories` — без дублиране. Кошчето не
    /// се брои (изтритите физически ги няма); чернови и скрити СЕ броят —
    /// колоната казва какво е закачено, не какво се вижда на витрината.
    ///
    /// ЕДНА заявка за всички редове: двойките (категория, продукт). Сборът по
    /// поддърво е в паметта, защото `COUNT(DISTINCT)` по префикс на пътя не се
    /// изразява в EF — а редовете са стотици, не милиони.
    /// </summary>
    private async Task<Dictionary<Guid, int>> BroyovePoPoddarvoAsync(
        List<Category> redove,
        CancellationToken cancellationToken)
    {
        var osnovni = _context.Products
            .AsNoTracking()
            .Where(produkt => produkt.Status != ProductStatus.Trashed)
            .Select(produkt => new { produkt.CategoryId, ProductId = produkt.Id });

        var vrazki = _context.ProductCategories
            .AsNoTracking()
            .Where(vrazka => vrazka.Product!.Status != ProductStatus.Trashed)
            .Select(vrazka => new { vrazka.CategoryId, vrazka.ProductId });

        var dvoyki = await osnovni.Concat(vrazki).Distinct().ToListAsync(cancellationToken);

        var poKategoriya = dvoyki
            .GroupBy(dvoyka => dvoyka.CategoryId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa.Select(dvoyka => dvoyka.ProductId).ToList());

        var broyove = new Dictionary<Guid, int>(redove.Count);

        foreach (var kategoriya in redove)
        {
            var unikalni = new HashSet<Guid>();

            foreach (var vazel in redove)
            {
                if (CategoryTree.IsInSubtree(vazel.Path, kategoriya.Path)
                    && poKategoriya.TryGetValue(vazel.Id, out var produkti))
                {
                    unikalni.UnionWith(produkti);
                }
            }

            broyove[kategoriya.Id] = unikalni.Count;
        }

        return broyove;
    }

    /// <summary>
    /// Редът на дървото като плосък списък: всяко дете под родителя си.
    /// Входът е подреден по дълбочина/ред/име, значи списъците деца също.
    /// Без рекурсия, по същата причина като <see cref="Gora"/>; ред, до който
    /// дървото не стига (повреден родител), излиза най-отзад, не изчезва.
    /// </summary>
    private static List<Category> PoDarvoto(List<Category> redove)
    {
        var poRoditel = new Dictionary<Guid, List<Category>>();

        foreach (var red in redove)
        {
            var klyuch = red.ParentId ?? Guid.Empty;

            if (!poRoditel.TryGetValue(klyuch, out var spisak))
            {
                spisak = [];
                poRoditel[klyuch] = spisak;
            }

            spisak.Add(red);
        }

        var podredeni = new List<Category>(redove.Count);
        var stek = new Stack<Category>();

        if (poRoditel.TryGetValue(Guid.Empty, out var koreni))
        {
            for (var nomer = koreni.Count - 1; nomer >= 0; nomer--)
            {
                stek.Push(koreni[nomer]);
            }
        }

        while (stek.Count > 0)
        {
            var red = stek.Pop();

            podredeni.Add(red);

            if (poRoditel.TryGetValue(red.Id, out var deca))
            {
                for (var nomer = deca.Count - 1; nomer >= 0; nomer--)
                {
                    stek.Push(deca[nomer]);
                }
            }
        }

        if (podredeni.Count < redove.Count)
        {
            var videni = podredeni.Select(red => red.Id).ToHashSet();

            podredeni.AddRange(redove.Where(red => !videni.Contains(red.Id)));
        }

        return podredeni;
    }

    /// <summary>
    /// Подредбата по колона е в паметта (списъкът е вече зареден) и е плоска.
    /// Ordinal за низовете: малките букви на кирилицата стоят в азбучен ред в
    /// Unicode, а подредбата не бива да зависи от културата на процеса.
    /// </summary>
    private static List<Category> PodrediTablica(
        List<Category> redove,
        Dictionary<Guid, int> broyove,
        CategoryTableQuery query) =>
        query.Sort switch
        {
            CategoryTableSortFields.Name => PoNiz(redove, red => red.Name, query.Desc),
            CategoryTableSortFields.Slug => PoNiz(redove, red => red.Slug, query.Desc),
            CategoryTableSortFields.Count => (query.Desc
                    ? redove.OrderByDescending(red => broyove.GetValueOrDefault(red.Id))
                    : redove.OrderBy(red => broyove.GetValueOrDefault(red.Id)))
                .ThenBy(red => red.Id)
                .ToList(),

            // Празно: редът на дървото, с отстъпите. Непознато поле не стига
            // дотук — валидаторът го отказва.
            _ => redove,
        };

    private static List<Category> PoNiz(
        List<Category> redove,
        Func<Category, string> klyuch,
        bool obratno) =>
        (obratno
            ? redove.OrderByDescending(klyuch, StringComparer.OrdinalIgnoreCase)
            : redove.OrderBy(klyuch, StringComparer.OrdinalIgnoreCase))
        .ThenBy(red => red.Id)
        .ToList();

    /// <summary>Краткото описание за реда: до 160 знака, с многоточие.</summary>
    private static string? Otkas(string? opisanie)
    {
        if (string.IsNullOrWhiteSpace(opisanie))
        {
            return null;
        }

        var tekst = opisanie.Trim();

        return tekst.Length <= 160 ? tekst : tekst[..160].TrimEnd() + "…";
    }

    /// <summary>
    /// Масовото изтриване, от листата нагоре: „дете и родител в един избор“
    /// трябва да изтрие и двете, значи родителят се гледа СЛЕД детето си.
    /// Правилата са тези на единичното изтриване (Р24): категория с
    /// подкатегории или с продукти — по КОЯТО И ДА Е връзка и с всеки статус,
    /// и кошчето — се пропуска, с причина в отчета.
    /// </summary>
    private async Task<int> IztriyMasovoAsync(
        List<Category> izbrani,
        List<CategoryBulkSkipped> propusnati,
        CancellationToken cancellationToken)
    {
        var idta = izbrani.Select(red => red.Id).ToList();

        // Децата на всяка избрана — една заявка, и тези извън избора.
        var deca = await _context.Categories
            .AsNoTracking()
            .Where(red => red.ParentId != null && idta.Contains(red.ParentId.Value))
            .Select(red => new { red.Id, ParentId = red.ParentId!.Value })
            .ToListAsync(cancellationToken);

        var decaPoRoditel = deca
            .GroupBy(red => red.ParentId)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Select(red => red.Id).ToList());

        var osnovni = _context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.CategoryId))
            .Select(produkt => new { produkt.CategoryId, ProductId = produkt.Id });

        var vrazki = _context.ProductCategories
            .AsNoTracking()
            .Where(vrazka => idta.Contains(vrazka.CategoryId))
            .Select(vrazka => new { vrazka.CategoryId, vrazka.ProductId });

        var dvoyki = await osnovni.Concat(vrazki).Distinct().ToListAsync(cancellationToken);

        var produktiPoKategoriya = dvoyki
            .GroupBy(dvoyka => dvoyka.CategoryId)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Count());

        var iztriti = new HashSet<Guid>();
        var uspeli = 0;

        foreach (var kategoriya in izbrani.OrderByDescending(red => red.Depth).ThenBy(red => red.Id))
        {
            var ostanaliDeca = decaPoRoditel.TryGetValue(kategoriya.Id, out var moiDeca)
                ? moiDeca.Count(dete => !iztriti.Contains(dete))
                : 0;

            if (ostanaliDeca > 0)
            {
                propusnati.Add(new CategoryBulkSkipped(
                    kategoriya.Id,
                    kategoriya.Name,
                    "Има подкатегории. Премести ги или изтрий първо тях."));

                continue;
            }

            if (produktiPoKategoriya.TryGetValue(kategoriya.Id, out var broyProdukti))
            {
                propusnati.Add(new CategoryBulkSkipped(
                    kategoriya.Id,
                    kategoriya.Name,
                    (broyProdukti == 1 ? "Съдържа 1 продукт." : $"Съдържа {broyProdukti} продукта.")
                    + " Премести ги в друга категория или скрий тази."));

                continue;
            }

            _context.Categories.Remove(kategoriya);
            iztriti.Add(kategoriya.Id);
            uspeli++;
        }

        return uspeli;
    }

    private static int SlozhiFlagove(List<Category> izbrani, string deystvie)
    {
        Action<Category> slozhi = deystvie switch
        {
            CategoryBulkActions.Hide => kategoriya => kategoriya.IsActive = false,
            CategoryBulkActions.Show => kategoriya => kategoriya.IsActive = true,
            CategoryBulkActions.AddToMenu => kategoriya => kategoriya.ShowInMenu = true,
            CategoryBulkActions.RemoveFromMenu => kategoriya => kategoriya.ShowInMenu = false,

            // Валидаторът пуска само петте действия; изтриването е другаде.
            _ => throw new InvalidOperationException($"Непознато масово действие „{deystvie}“."),
        };

        foreach (var kategoriya in izbrani)
        {
            slozhi(kategoriya);
        }

        return izbrani.Count;
    }

    /// <summary>Нови ЧЗВ редове при създаване — в същия запис като категорията.</summary>
    private void DobaviChzv(Guid kategoriyaId, IReadOnlyList<CategoryFaqRow>? redove)
    {
        if (redove is null)
        {
            return;
        }

        for (var nomer = 0; nomer < redove.Count; nomer++)
        {
            _context.CategoryFaqs.Add(new CategoryFaq
            {
                Id = Guid.CreateVersion7(),
                CategoryId = kategoriyaId,
                Question = redove[nomer].Question.Trim(),
                Answer = redove[nomer].Answer.Trim(),
                SortOrder = nomer,
            });
        }
    }

    /// <summary>
    /// Целият списък ЧЗВ наведнъж, по образеца на галерията: съществуващите
    /// редове се променят по позиция, излишните падат, новите се добавят —
    /// повторният еднакъв PUT не пише нищо. Null и празен списък значат едно:
    /// „няма ЧЗВ“ (PUT заменя всичко).
    /// </summary>
    private async Task ZameniChzvAsync(
        Guid kategoriyaId,
        IReadOnlyList<CategoryFaqRow>? redove,
        CancellationToken cancellationToken)
    {
        var iskani = redove ?? [];

        var sega = await _context.CategoryFaqs
            .Where(red => red.CategoryId == kategoriyaId)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Id)
            .ToListAsync(cancellationToken);

        for (var nomer = 0; nomer < iskani.Count; nomer++)
        {
            if (nomer < sega.Count)
            {
                sega[nomer].Question = iskani[nomer].Question.Trim();
                sega[nomer].Answer = iskani[nomer].Answer.Trim();
                sega[nomer].SortOrder = nomer;

                continue;
            }

            _context.CategoryFaqs.Add(new CategoryFaq
            {
                Id = Guid.CreateVersion7(),
                CategoryId = kategoriyaId,
                Question = iskani[nomer].Question.Trim(),
                Answer = iskani[nomer].Answer.Trim(),
                SortOrder = nomer,
            });
        }

        if (sega.Count > iskani.Count)
        {
            _context.CategoryFaqs.RemoveRange(sega.Skip(iskani.Count));
        }
    }

    /// <summary>Празно значи „стандартната на магазина“ и се пази като null.</summary>
    private static string? PodredbaPoPodrazbirane(string? klyuch) =>
        string.IsNullOrWhiteSpace(klyuch) ? null : klyuch.Trim().ToLowerInvariant();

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
