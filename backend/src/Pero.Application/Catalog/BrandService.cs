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
/// Марките — втората ос на таксономията (решение Р20). Сериите са отделна
/// услуга, но смяната на адрес на марка минава оттук и за тях: адресът на
/// серията съдържа адреса на марката.
/// </summary>
public class BrandService : IBrandService
{
    private readonly IPeroDbContext _context;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly ILogger<BrandService> _logger;

    public BrandService(
        IPeroDbContext context,
        IRedirectWriter prenasochvaniya,
        ILogger<BrandService> logger)
    {
        _context = context;
        _prenasochvaniya = prenasochvaniya;
        _logger = logger;
    }

    public async Task<PagedResult<BrandListItem>> SearchAsync(
        BrandQuery query,
        CancellationToken cancellationToken = default)
    {
        // Всички марки наведнъж: и редът на дървото, и броят по поддърво
        // искат целия списък, а той е десетки редове — същото решение като
        // категорийния табличен изглед. Търсенето и подредбата после са в
        // паметта, върху вече заредените.
        var redove = await _context.Brands
            .AsNoTracking()
            .OrderBy(marka => marka.SortOrder)
            .ThenBy(marka => marka.Name)
            .ThenBy(marka => marka.Id)
            .ToListAsync(cancellationToken);

        var broyove = await BroyoveProduktiAsync(redove, cancellationToken);
        var serii = await BroyoveSeriiAsync(cancellationToken);

        var podredeni = PoDarvoto(redove);

        var tarsene = query.Search?.Trim();

        if (!string.IsNullOrEmpty(tarsene))
        {
            // В паметта, не в SQL: редовете са вече тук. ToLowerInvariant
            // слага и кирилицата под един регистър; резултатът е плосък —
            // подмарка съвпада и без родителя си.
            var iglichka = tarsene.ToLowerInvariant();

            podredeni = podredeni
                .Where(marka =>
                    marka.Name.ToLowerInvariant().Contains(iglichka, StringComparison.Ordinal)
                    || marka.Slug.Contains(iglichka, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (query.IsActive is { } aktivni)
        {
            // Филтърът също дава плосък резултат (панелът не рисува отстъпи):
            // скрит родител не бива да „носи“ видимо дете.
            podredeni = podredeni.Where(marka => marka.IsActive == aktivni).ToList();
        }

        podredeni = PodrediTablica(podredeni, broyove, serii, query);

        var stranica = podredeni
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(marka => new BrandListItem(
                marka.Id,
                marka.ParentId,
                marka.Name,
                marka.Slug,
                marka.ParentId is null ? 0 : 1,
                Otkas(marka.Description),
                marka.LogoMediaAssetId,
                marka.SortOrder,
                marka.IsActive,
                serii.GetValueOrDefault(marka.Id),
                broyove.GetValueOrDefault(marka.Id),
                marka.CreatedAt))
            .ToList();

        return new PagedResult<BrandListItem>(
            stranica, query.Page, query.PageSize, podredeni.Count);
    }

    public async Task<BrandBulkResult> BulkAsync(
        BrandBulkRequest request,
        CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToList();

        var namereni = await _context.Brands
            .Where(red => iskani.Contains(red.Id))
            .ToListAsync(cancellationToken);

        var naRazpolozhenie = namereni.Select(red => red.Id).ToHashSet();

        // Липсващо ид значи „някой я изтри, докато таблицата стоеше отворена“
        // — ред в отчета, не грешка за целия избор.
        var propusnati = iskani
            .Where(id => !naRazpolozhenie.Contains(id))
            .Select(id => new BrandBulkSkipped(id, string.Empty, "Няма такава марка."))
            .ToList();

        var uspeli = request.Action == BrandBulkActions.Delete
            ? await IztriyMasovoAsync(namereni, propusnati, cancellationToken)
            : SlozhiFlagove(namereni, request.Action);

        // Един запис за всичко: следени ентита, значи одитният дневник
        // получава по ред за всяка засегната марка, както досега.
        await _context.SaveChangesAsync(cancellationToken);

        return new BrandBulkResult(uspeli, propusnati);
    }

    public async Task<Result<BrandDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (marka is null)
        {
            return Result<BrandDetail>.Failure("brand.not_found", "Няма такава марка.");
        }

        var serii = await _context.ProductSeries
            .AsNoTracking()
            .Where(seriya => seriya.BrandId == id)
            .OrderBy(seriya => seriya.SortOrder)
            .ThenBy(seriya => seriya.Name)
            .Select(seriya => new SeriesListItem(
                seriya.Id,
                seriya.BrandId,
                seriya.Name,
                seriya.Slug,
                seriya.ImageMediaAssetId,
                seriya.SortOrder,
                seriya.IsActive,
                seriya.CreatedAt))
            .ToListAsync(cancellationToken);

        var chzv = await _context.BrandFaqs
            .AsNoTracking()
            .Where(red => red.BrandId == id)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Id)
            .Select(red => new BrandFaqRow(red.Question, red.Answer))
            .ToListAsync(cancellationToken);

        return Result<BrandDetail>.Success(Podroben(marka, serii, chzv));
    }

    public async Task<Result<BrandDetail>> CreateAsync(
        BrandCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var roditel = await ProveriRoditelyaAsync(request.ParentId, null, cancellationToken);

        if (roditel is not null)
        {
            return Result<BrandDetail>.Failure(roditel.Value.Kod, roditel.Value.Greshka);
        }

        var snimka = await ProveriSnimkaAsync(
            request.LogoMediaAssetId, LipsvashtoLogo, cancellationToken);

        if (snimka is not null)
        {
            return Result<BrandDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        // Банерът минава същата проверка като логото: връзка без чужд ключ
        // иска услугата да пази витрината от висящо ид.
        var baner = await ProveriSnimkaAsync(
            request.BannerMediaAssetId, LipsvashtaSnimka, cancellationToken);

        if (baner is not null)
        {
            return Result<BrandDetail>.Failure(baner.Value.Kod, baner.Value.Greshka);
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await SlugEZaetAsync(slug, null, cancellationToken))
        {
            return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
        }

        var id = Guid.CreateVersion7();

        var marka = new Brand
        {
            Id = id,
            ParentId = request.ParentId,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = Prazno(request.Description),
            BottomDescription = Prazno(request.BottomDescription),
            FaqTitle = Prazno(request.FaqTitle),
            MetaTitle = Prazno(request.MetaTitle),
            MetaDescription = Prazno(request.MetaDescription),
            LogoMediaAssetId = request.LogoMediaAssetId,
            BannerMediaAssetId = request.BannerMediaAssetId,
            SortOrder = await SledvashtaPoziciyaAsync(cancellationToken),
            IsActive = request.IsActive,
        };

        _context.Brands.Add(marka);

        // ЧЗВ влизат в същия запис: EF подрежда вмъкванията по чуждия ключ,
        // значи марката ляга преди редовете си.
        DobaviChzv(id, request.Faqs);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            // Проверката преди записа не стига: две едновременни заявки с
            // един адрес минават и двете, а уникалният индекс пуска само
            // първата (решение Р26).
            if (await SlugEZaetAsync(slug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Две марки с адрес {Slug}", slug);

                return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<BrandDetail>> UpdateAsync(
        Guid id,
        BrandUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (marka is null)
        {
            return Result<BrandDetail>.Failure("brand.not_found", "Няма такава марка.");
        }

        var roditel = await ProveriRoditelyaAsync(request.ParentId, id, cancellationToken);

        if (roditel is not null)
        {
            return Result<BrandDetail>.Failure(roditel.Value.Kod, roditel.Value.Greshka);
        }

        var snimka = await ProveriSnimkaAsync(
            request.LogoMediaAssetId, LipsvashtoLogo, cancellationToken);

        if (snimka is not null)
        {
            return Result<BrandDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var baner = await ProveriSnimkaAsync(
            request.BannerMediaAssetId, LipsvashtaSnimka, cancellationToken);

        if (baner is not null)
        {
            return Result<BrandDetail>.Failure(baner.Value.Kod, baner.Value.Greshka);
        }

        var starSlug = marka.Slug;

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, starSlug, StringComparison.Ordinal))
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            await _prenasochvaniya.WriteAsync(
                PublicPaths.Brand(starSlug),
                PublicPaths.Brand(novSlug),
                UrlRedirect.ReasonBrandSlug,
                cancellationToken: cancellationToken);

            // Адресът на серията съдържа адреса на марката, значи всяка серия
            // също сменя адрес. Без тези редове страниците на сериите стават
            // 404 — а те са точно страниците с натрупан сигнал: „Parker
            // Sonnet“ се търси повече от „Parker“.
            var seriyniSlugove = await _context.ProductSeries
                .Where(seriya => seriya.BrandId == id)
                .Select(seriya => seriya.Slug)
                .ToListAsync(cancellationToken);

            foreach (var slugNaSeriya in seriyniSlugove)
            {
                await _prenasochvaniya.WriteAsync(
                    PublicPaths.Series(starSlug, slugNaSeriya),
                    PublicPaths.Series(novSlug, slugNaSeriya),
                    UrlRedirect.ReasonBrandSlug,
                    cancellationToken: cancellationToken);
            }
        }

        marka.ParentId = request.ParentId;
        marka.Name = request.Name.Trim();
        marka.Slug = novSlug;
        marka.Description = Prazno(request.Description);
        marka.BottomDescription = Prazno(request.BottomDescription);
        marka.FaqTitle = Prazno(request.FaqTitle);
        marka.MetaTitle = Prazno(request.MetaTitle);
        marka.MetaDescription = Prazno(request.MetaDescription);
        marka.LogoMediaAssetId = request.LogoMediaAssetId;
        marka.BannerMediaAssetId = request.BannerMediaAssetId;
        marka.SortOrder = request.SortOrder ?? marka.SortOrder;
        marka.IsActive = request.IsActive;

        await ZameniChzvAsync(id, request.Faqs, cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Две марки с адрес {Slug}", novSlug);

                return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (marka is null)
        {
            return Result<bool>.Failure("brand.not_found", "Няма такава марка.");
        }

        // Подмарките блокират изтриването на родителя — същото правило като
        // при категориите (Р24): чуждият ключ е Restrict, но базата би
        // отказала с грешка, която панелът не може да обясни.
        if (await _context.Brands.AnyAsync(red => red.ParentId == id, cancellationToken))
        {
            return Result<bool>.Failure(
                "brand.has_children",
                $"„{marka.Name}“ има подмарки. Премести ги или изтрий първо тях.");
        }

        // Същото съображение като при категориите (решение Р24): чуждият ключ
        // е Restrict, значи базата би отказала изтриването с грешка, която
        // панелът не може да обясни. По-добре разбираем отказ.
        //
        var braySerii = await _context.ProductSeries
            .CountAsync(seriya => seriya.BrandId == id, cancellationToken);

        if (braySerii > 0)
        {
            return Result<bool>.Failure(
                "brand.has_series",
                $"„{marka.Name}“ има {braySerii} серии. Изтрий първо тях или скрий марката.");
        }

        // Етап 5: продукт без марка не съществува (чуждият ключ е
        // задължителен), затова марка с продукти не се трие. Броят се и
        // връзките (Р229): продукт може да носи марката и без тя да му е
        // основната, а изтриването би го свалило от страницата ѝ.
        var brayProdukti = await _context.Products
            .CountAsync(produkt => produkt.BrandId == id
                || _context.ProductBrands.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.BrandId == id),
                cancellationToken);

        if (brayProdukti > 0)
        {
            return Result<bool>.Failure(
                "brand.has_products",
                $"„{marka.Name}“ има {brayProdukti} продукта."
                + " Премести ги на друга марка или скрий тази.");
        }

        _context.Brands.Remove(marka);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Редът на двете нива като плосък списък: всяка подмарка под родителя
    /// си. Входът е подреден по ръчния ред/име/ид, значи и групите са. Ред,
    /// до който дървото не стига (повреден родител), излиза най-отзад, не
    /// изчезва.
    /// </summary>
    private static List<Brand> PoDarvoto(List<Brand> redove)
    {
        var decaPoRoditel = new Dictionary<Guid, List<Brand>>();

        foreach (var red in redove)
        {
            if (red.ParentId is not { } roditel)
            {
                continue;
            }

            if (!decaPoRoditel.TryGetValue(roditel, out var spisak))
            {
                spisak = [];
                decaPoRoditel[roditel] = spisak;
            }

            spisak.Add(red);
        }

        var podredeni = new List<Brand>(redove.Count);

        foreach (var koren in redove.Where(red => red.ParentId is null))
        {
            podredeni.Add(koren);

            if (decaPoRoditel.TryGetValue(koren.Id, out var deca))
            {
                podredeni.AddRange(deca);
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
    /// Ordinal за низовете, с ид като втори ключ: без еднозначен втори ключ
    /// две марки с едно име могат да се разменят между две страници и един
    /// ред да излезе два пъти. Непознато поле не стига дотук — валидаторът
    /// го отказва; празното поле оставя реда на дървото.
    /// </summary>
    private static List<Brand> PodrediTablica(
        List<Brand> redove,
        Dictionary<Guid, int> broyove,
        Dictionary<Guid, int> serii,
        BrandQuery query) =>
        query.Sort switch
        {
            BrandSortFields.Name => PoNiz(redove, marka => marka.Name, query.Desc),
            BrandSortFields.Slug => PoNiz(redove, marka => marka.Slug, query.Desc),
            BrandSortFields.SortOrder => PoKlyuch(redove, marka => marka.SortOrder, query.Desc),
            BrandSortFields.Series =>
                PoKlyuch(redove, marka => serii.GetValueOrDefault(marka.Id), query.Desc),
            BrandSortFields.Count =>
                PoKlyuch(redove, marka => broyove.GetValueOrDefault(marka.Id), query.Desc),
            BrandSortFields.CreatedAt => PoKlyuch(redove, marka => marka.CreatedAt, query.Desc),
            _ => redove,
        };

    private static List<Brand> PoNiz(
        List<Brand> redove,
        Func<Brand, string> klyuch,
        bool obratno) =>
        (obratno
            ? redove.OrderByDescending(klyuch, StringComparer.OrdinalIgnoreCase)
            : redove.OrderBy(klyuch, StringComparer.OrdinalIgnoreCase))
        .ThenBy(marka => marka.Id)
        .ToList();

    private static List<Brand> PoKlyuch<TKlyuch>(
        List<Brand> redove,
        Func<Brand, TKlyuch> klyuch,
        bool obratno) =>
        (obratno ? redove.OrderByDescending(klyuch) : redove.OrderBy(klyuch))
        .ThenBy(marka => marka.Id)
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
    /// Броят продукти на всяка марка ВКЛЮЧИТЕЛНО подмарките ѝ: уникални
    /// продукти, стигнати през която и да е връзка — основната колона
    /// `Product.BrandId` И `ProductBrands` — без дублиране. Кошчето не се
    /// брои (изтритите физически ги няма); чернови и скрити СЕ броят —
    /// колоната казва какво е закачено, не какво се вижда на витрината.
    ///
    /// ЕДНА заявка за всички редове: двойките (марка, продукт). Сборът по
    /// поддърво е в паметта — поддървото тук е марката плюс преките ѝ деца,
    /// защото нивата са две.
    /// </summary>
    private async Task<Dictionary<Guid, int>> BroyoveProduktiAsync(
        List<Brand> redove,
        CancellationToken cancellationToken)
    {
        var osnovni = _context.Products
            .AsNoTracking()
            .Where(produkt => produkt.Status != ProductStatus.Trashed)
            .Select(produkt => new { produkt.BrandId, ProductId = produkt.Id });

        var vrazki = _context.ProductBrands
            .AsNoTracking()
            .Where(vrazka => vrazka.Product!.Status != ProductStatus.Trashed)
            .Select(vrazka => new { vrazka.BrandId, vrazka.ProductId });

        var dvoyki = await osnovni.Concat(vrazki).Distinct().ToListAsync(cancellationToken);

        var poMarka = dvoyki
            .GroupBy(dvoyka => dvoyka.BrandId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa.Select(dvoyka => dvoyka.ProductId).ToList());

        var decaPoRoditel = redove
            .Where(marka => marka.ParentId is not null)
            .GroupBy(marka => marka.ParentId!.Value)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Select(marka => marka.Id).ToList());

        var broyove = new Dictionary<Guid, int>(redove.Count);

        foreach (var marka in redove)
        {
            var unikalni = new HashSet<Guid>();

            if (poMarka.TryGetValue(marka.Id, out var svoi))
            {
                unikalni.UnionWith(svoi);
            }

            if (decaPoRoditel.TryGetValue(marka.Id, out var deca))
            {
                foreach (var dete in deca)
                {
                    if (poMarka.TryGetValue(dete, out var naDete))
                    {
                        unikalni.UnionWith(naDete);
                    }
                }
            }

            broyove[marka.Id] = unikalni.Count;
        }

        return broyove;
    }

    /// <summary>Броят серии по марка — една заявка за всички редове.</summary>
    private async Task<Dictionary<Guid, int>> BroyoveSeriiAsync(
        CancellationToken cancellationToken)
    {
        var redove = await _context.ProductSeries
            .AsNoTracking()
            .GroupBy(seriya => seriya.BrandId)
            .Select(grupa => new { grupa.Key, Broy = grupa.Count() })
            .ToListAsync(cancellationToken);

        return redove.ToDictionary(red => red.Key, red => red.Broy);
    }

    /// <summary>
    /// Правилата на двете нива, при създаване и при промяна. Проверките искат
    /// база, затова са тук, а не във валидатора: родителят трябва да
    /// съществува, да не е подмарка (подмарка не може да има свои подмарки),
    /// а марка със свои подмарки не може сама да стане подмарка.
    /// </summary>
    private async Task<(string Kod, string Greshka)?> ProveriRoditelyaAsync(
        Guid? idNaRoditelya,
        Guid? markaId,
        CancellationToken cancellationToken)
    {
        if (idNaRoditelya is not { } roditelId)
        {
            return null;
        }

        if (markaId is { } id && roditelId == id)
        {
            return ("brand.cycle", "Марка не може да е родител на себе си.");
        }

        var roditel = await _context.Brands
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == roditelId, cancellationToken);

        if (roditel is null)
        {
            return ("brand.not_found", "Марката родител не съществува.");
        }

        if (roditel.ParentId is not null)
        {
            return ("brand.depth_limit",
                $"„{roditel.Name}“ е подмарка, а марките стигат до две нива — "
                + "подмарка не може да има свои подмарки.");
        }

        if (markaId is { } idNaMarka
            && await _context.Brands.AnyAsync(
                red => red.ParentId == idNaMarka, cancellationToken))
        {
            return ("brand.has_children",
                "Марка с подмарки не може сама да стане подмарка. Премести първо тях.");
        }

        return null;
    }

    /// <summary>
    /// Масовото изтриване, подмарките преди родителите си: „дете и родител в
    /// един избор“ трябва да изтрие и двете. Правилата са тези на единичното
    /// изтриване: марка с подмарки, серии или продукти — по КОЯТО И ДА Е
    /// връзка и с всеки статус, и кошчето — се пропуска, с причина в отчета.
    /// </summary>
    private async Task<int> IztriyMasovoAsync(
        List<Brand> izbrani,
        List<BrandBulkSkipped> propusnati,
        CancellationToken cancellationToken)
    {
        var idta = izbrani.Select(red => red.Id).ToList();

        // Подмарките на всяка избрана — една заявка, и тези извън избора.
        var deca = await _context.Brands
            .AsNoTracking()
            .Where(red => red.ParentId != null && idta.Contains(red.ParentId.Value))
            .Select(red => new { red.Id, ParentId = red.ParentId!.Value })
            .ToListAsync(cancellationToken);

        var decaPoRoditel = deca
            .GroupBy(red => red.ParentId)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Select(red => red.Id).ToList());

        var serii = await _context.ProductSeries
            .AsNoTracking()
            .Where(seriya => idta.Contains(seriya.BrandId))
            .GroupBy(seriya => seriya.BrandId)
            .Select(grupa => new { grupa.Key, Broy = grupa.Count() })
            .ToListAsync(cancellationToken);

        var seriiPoMarka = serii.ToDictionary(red => red.Key, red => red.Broy);

        var osnovni = _context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.BrandId))
            .Select(produkt => new { produkt.BrandId, ProductId = produkt.Id });

        var vrazki = _context.ProductBrands
            .AsNoTracking()
            .Where(vrazka => idta.Contains(vrazka.BrandId))
            .Select(vrazka => new { vrazka.BrandId, vrazka.ProductId });

        var dvoyki = await osnovni.Concat(vrazki).Distinct().ToListAsync(cancellationToken);

        var produktiPoMarka = dvoyki
            .GroupBy(dvoyka => dvoyka.BrandId)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Count());

        var iztriti = new HashSet<Guid>();
        var uspeli = 0;

        foreach (var marka in izbrani
            .OrderByDescending(red => red.ParentId is null ? 0 : 1)
            .ThenBy(red => red.Id))
        {
            var ostanaliDeca = decaPoRoditel.TryGetValue(marka.Id, out var moiDeca)
                ? moiDeca.Count(dete => !iztriti.Contains(dete))
                : 0;

            if (ostanaliDeca > 0)
            {
                propusnati.Add(new BrandBulkSkipped(
                    marka.Id,
                    marka.Name,
                    "Има подмарки. Премести ги или изтрий първо тях."));

                continue;
            }

            if (seriiPoMarka.TryGetValue(marka.Id, out var braySerii))
            {
                propusnati.Add(new BrandBulkSkipped(
                    marka.Id,
                    marka.Name,
                    (braySerii == 1 ? "Има 1 серия." : $"Има {braySerii} серии.")
                    + " Изтрий първо тях или скрий марката."));

                continue;
            }

            if (produktiPoMarka.TryGetValue(marka.Id, out var broyProdukti))
            {
                propusnati.Add(new BrandBulkSkipped(
                    marka.Id,
                    marka.Name,
                    (broyProdukti == 1 ? "Има 1 продукт." : $"Има {broyProdukti} продукта.")
                    + " Премести ги на друга марка или скрий тази."));

                continue;
            }

            _context.Brands.Remove(marka);
            iztriti.Add(marka.Id);
            uspeli++;
        }

        return uspeli;
    }

    private static int SlozhiFlagove(List<Brand> izbrani, string deystvie)
    {
        Action<Brand> slozhi = deystvie switch
        {
            BrandBulkActions.Hide => marka => marka.IsActive = false,
            BrandBulkActions.Show => marka => marka.IsActive = true,

            // Валидаторът пуска само трите действия; изтриването е другаде.
            _ => throw new InvalidOperationException($"Непознато масово действие „{deystvie}“."),
        };

        foreach (var marka in izbrani)
        {
            slozhi(marka);
        }

        return izbrani.Count;
    }

    /// <summary>Нови ЧЗВ редове при създаване — в същия запис като марката.</summary>
    private void DobaviChzv(Guid markaId, IReadOnlyList<BrandFaqRow>? redove)
    {
        if (redove is null)
        {
            return;
        }

        for (var nomer = 0; nomer < redove.Count; nomer++)
        {
            _context.BrandFaqs.Add(new BrandFaq
            {
                Id = Guid.CreateVersion7(),
                BrandId = markaId,
                Question = redove[nomer].Question.Trim(),
                Answer = redove[nomer].Answer.Trim(),
                SortOrder = nomer,
            });
        }
    }

    /// <summary>
    /// Целият списък ЧЗВ наведнъж, по образеца на категорийния: съществуващите
    /// редове се променят по позиция, излишните падат, новите се добавят —
    /// повторният еднакъв PUT не пише нищо. Null и празен списък значат едно:
    /// „няма ЧЗВ“ (PUT заменя всичко).
    /// </summary>
    private async Task ZameniChzvAsync(
        Guid markaId,
        IReadOnlyList<BrandFaqRow>? redove,
        CancellationToken cancellationToken)
    {
        var iskani = redove ?? [];

        var sega = await _context.BrandFaqs
            .Where(red => red.BrandId == markaId)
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

            _context.BrandFaqs.Add(new BrandFaq
            {
                Id = Guid.CreateVersion7(),
                BrandId = markaId,
                Question = iskani[nomer].Question.Trim(),
                Answer = iskani[nomer].Answer.Trim(),
                SortOrder = nomer,
            });
        }

        if (sega.Count > iskani.Count)
        {
            _context.BrandFaqs.RemoveRange(sega.Skip(iskani.Count));
        }
    }

    private async Task<int> SledvashtaPoziciyaAsync(CancellationToken cancellationToken)
    {
        var posleden = await _context.Brands
            .Select(marka => (int?)marka.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    private Task<bool> SlugEZaetAsync(
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.Brands.Where(marka => marka.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(marka => marka.Id != id);
        }

        return zapitvane.AnyAsync(cancellationToken);
    }

    private const string LipsvashtoLogo = "Избраното лого го няма в библиотеката.";
    private const string LipsvashtaSnimka = "Избраната снимка я няма в библиотеката.";

    private async Task<(string Kod, string Greshka)?> ProveriSnimkaAsync(
        Guid? idNaSnimka,
        string greshka,
        CancellationToken cancellationToken)
    {
        if (idNaSnimka is not { } id)
        {
            return null;
        }

        // И видът, не само съществуването: в библиотеката има и PDF (Р183).
        var ima = await _context.MediaAssets.AnyAsync(
            red => red.Id == id && red.Kind == MediaKind.Image, cancellationToken);

        return ima ? null : ("media.not_found", greshka);
    }

    private static BrandDetail Podroben(
        Brand marka,
        IReadOnlyList<SeriesListItem> serii,
        IReadOnlyList<BrandFaqRow> chzv) => new(
        marka.Id,
        marka.ParentId,
        marka.Name,
        marka.Slug,
        marka.Description,
        marka.MetaTitle,
        marka.MetaDescription,
        marka.LogoMediaAssetId,
        marka.SortOrder,
        marka.IsActive,
        marka.CreatedAt,
        marka.UpdatedAt,
        serii,
        marka.BottomDescription,
        marka.FaqTitle,
        marka.BannerMediaAssetId,
        chzv);

    private static string ZaetSaobshtenie(string slug) =>
        $"Адресът „{slug}“ вече е зает от друга марка.";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
