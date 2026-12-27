using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Seo;

namespace Pero.Application.Catalog;

/// <summary>
/// Продуктите: мястото, където се събират четирите оси от Етап 3 и 4.
///
/// Вариантите, галерията, спецификациите и съвместимостта имат свои крайни
/// точки, но ПЪРВИЯТ вариант се създава тук, заедно с продукта: всеки продукт
/// има поне един (Р40), а продукт без вариант не може да се сложи в количка.
/// </summary>
public class ProductService : IProductService
{
    private const string VKoshchetoSaobshtenie =
        "Продуктът е в кошчето. Върни го, преди да го променяш.";

    private const string NeEVKoshchetoSaobshtenie = "Продуктът не е в кошчето.";

    private readonly IPeroDbContext _context;
    private readonly ProductCopier _kopirach;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly IDateTime _chasovnik;
    private readonly ICurrentUser _potrebitel;
    private readonly ILogger<ProductService> _logger;

    public ProductService(
        IPeroDbContext context,
        ProductCopier kopirach,
        IRedirectWriter prenasochvaniya,
        IDateTime chasovnik,
        ICurrentUser potrebitel,
        ILogger<ProductService> logger)
    {
        _context = context;
        _kopirach = kopirach;
        _prenasochvaniya = prenasochvaniya;
        _chasovnik = chasovnik;
        _potrebitel = potrebitel;
        _logger = logger;
    }

    public async Task<PagedResult<ProductListItem>> SearchAsync(
        ProductQuery query,
        CancellationToken cancellationToken = default)
    {
        var produkti = _context.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            produkti = produkti.Where(produkt =>
                EF.Functions.Like(produkt.Name, tarsene)
                || EF.Functions.Like(produkt.Slug, tarsene)
                || produkt.Variants.Any(variant =>
                    variant.Sku != null && EF.Functions.Like(variant.Sku, tarsene)));
        }

        if (query.CategoryId is { } kategoriya)
        {
            if (query.IncludeSubcategories)
            {
                // Пътят на категорията е префикс на пътищата на поддървото ѝ
                // (Етап 3). Без това филтърът „Писалки“ скрива всичко в
                // „Писалки / Lamy“ — тоест лъже при всяко дърво с две нива.
                var pat = await _context.Categories
                    .AsNoTracking()
                    .Where(red => red.Id == kategoriya)
                    .Select(red => red.Path)
                    .FirstOrDefaultAsync(cancellationToken);

                produkti = string.IsNullOrEmpty(pat)
                    ? produkti.Where(produkt => produkt.CategoryId == kategoriya)
                    : produkti.Where(produkt =>
                        produkt.Category != null && produkt.Category.Path.StartsWith(pat));
            }
            else
            {
                produkti = produkti.Where(produkt => produkt.CategoryId == kategoriya);
            }
        }

        if (query.BrandId is { } marka)
        {
            produkti = produkti.Where(produkt => produkt.BrandId == marka);
        }

        if (query.TagId is { } tag)
        {
            produkti = produkti.Where(produkt =>
                _context.ProductTags.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.TagId == tag));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind)
            && Enum.TryParse<ProductKind>(query.Kind, ignoreCase: true, out var vid))
        {
            produkti = produkti.Where(produkt => produkt.Kind == vid);
        }

        if (!string.IsNullOrWhiteSpace(query.Status)
            && Enum.TryParse<ProductStatus>(query.Status, ignoreCase: true, out var sastoyanie))
        {
            produkti = produkti.Where(produkt => produkt.Status == sastoyanie);
        }
        else
        {
            // Кошчето се показва само когато е поискано (Р173).
            produkti = produkti.Where(produkt => produkt.Status != ProductStatus.Trashed);
        }

        if (query.LowStock == true)
        {
            produkti = produkti.Where(produkt => produkt.Variants.Any(variant =>
                variant.IsActive
                && variant.LowStockThreshold != null
                && variant.Stock <= variant.LowStockThreshold));
        }

        var obshto = await produkti.CountAsync(cancellationToken);

        var stranica = await Podredi(produkti, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(produkt => new
            {
                produkt.Id,
                produkt.Name,
                produkt.Slug,
                produkt.Kind,
                produkt.Status,
                produkt.CategoryId,
                CategoryName = produkt.Category == null ? string.Empty : produkt.Category.Name,
                produkt.BrandId,
                BrandName = produkt.Brand == null ? string.Empty : produkt.Brand.Name,
                SeriesName = produkt.ProductSeries == null ? null : produkt.ProductSeries.Name,

                // Главната снимка: по роля, инак първата по подредба.
                MainImage = produkt.Images
                    .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
                    .ThenBy(snimka => snimka.SortOrder)
                    .Select(snimka => (Guid?)snimka.MediaAssetId)
                    .FirstOrDefault(),

                VariantCount = produkt.Variants.Count,
                MinPrice = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
                MaxPrice = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Max(variant => (decimal?)variant.Price),
                TotalStock = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Sum(variant => variant.Stock),
                BelowThreshold = produkt.Variants.Any(variant =>
                    variant.IsActive
                    && variant.LowStockThreshold != null
                    && variant.Stock <= variant.LowStockThreshold),
                produkt.CreatedAt,
                produkt.MetaTitle,
                produkt.MetaDescription,

                FirstSku = produkt.Variants
                    .Where(variant => variant.Sku != null)
                    .OrderBy(variant => variant.SortOrder)
                    .ThenBy(variant => variant.Id)
                    .Select(variant => variant.Sku)
                    .FirstOrDefault(),
                SkuCount = produkt.Variants.Count(variant => variant.Sku != null),

                // Имената влизат в същата заявка, като съединение: отделно
                // четене за всеки ред би било двеста заявки на страница.
                TagNames = _context.ProductTags
                    .Where(vrazka => vrazka.ProductId == produkt.Id)
                    .OrderBy(vrazka => vrazka.Tag!.SortOrder)
                    .ThenBy(vrazka => vrazka.Tag!.Name)
                    .Select(vrazka => vrazka.Tag!.Name)
                    .ToList(),
                produkt.Number,
            })
            .ToListAsync(cancellationToken);

        var redove = stranica
            .Select(produkt => new ProductListItem(
                produkt.Id,
                produkt.Name,
                produkt.Slug,
                produkt.Kind.ToString(),
                produkt.Status.ToString(),
                produkt.CategoryId,
                produkt.CategoryName,
                produkt.BrandId,
                produkt.BrandName,
                produkt.SeriesName,
                produkt.MainImage,
                produkt.VariantCount,
                produkt.MinPrice,
                produkt.MaxPrice,
                produkt.TotalStock,
                produkt.BelowThreshold,
                produkt.CreatedAt,
                produkt.MetaTitle,
                produkt.MetaDescription,
                produkt.FirstSku,
                produkt.SkuCount,
                produkt.TagNames,
                produkt.Number))
            .ToList();

        return new PagedResult<ProductListItem>(redove, query.Page, query.PageSize, obshto);
    }

    public async Task<Result<ProductDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .AsNoTracking()
            .Include(red => red.Category)
            .Include(red => red.Brand)
            .Include(red => red.ProductSeries)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductDetail>.Failure("product.not_found", "Няма такъв продукт.");
        }

        var tagove = await _context.ProductTags
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == id)
            .Select(vrazka => vrazka.TagId)
            .ToListAsync(cancellationToken);

        var lipsi = await LipsiAsync(produkt, cancellationToken);
        var cena = await CenataAsync(id, cancellationToken);

        return Result<ProductDetail>.Success(new ProductDetail(
            produkt.Id,
            produkt.Name,
            produkt.Slug,
            produkt.Kind.ToString(),
            produkt.Status.ToString(),
            produkt.CategoryId,
            produkt.Category?.Name ?? string.Empty,
            produkt.BrandId,
            produkt.Brand?.Name ?? string.Empty,
            produkt.ProductSeriesId,
            produkt.ProductSeries?.Name,
            produkt.ShortDescription,
            produkt.Description,
            produkt.MetaTitle,
            produkt.MetaDescription,
            produkt.ManufacturerName,
            produkt.ManufacturerAddress,
            produkt.EuResponsibleName,
            produkt.EuResponsibleAddress,
            produkt.SafetyWarnings,
            produkt.EngravingAllowed,
            produkt.EngravingMaxChars,
            produkt.EngravingPrice,
            produkt.EngravingExtraDays,
            tagove,
            produkt.PublishedAt,
            produkt.SortOrder,
            lipsi,
            produkt.CreatedAt,
            produkt.UpdatedAt,
            cena,
            _chasovnik.Now));
    }

    /// <summary>
    /// Една цена за целия продукт (Р204): тази на варианта, който магазинът
    /// показва пръв. `null` само при продукт без нито един вариант.
    /// </summary>
    private async Task<ProductPricing?> CenataAsync(Guid id, CancellationToken cancellationToken)
    {
        var varianti = await Podredeni(id).AsNoTracking().ToListAsync(cancellationToken);

        return Vodesht(varianti) is { } vodesht
            ? new ProductPricing(
                vodesht.Price,
                vodesht.SalePrice,
                Den(vodesht.SaleStartsAt),
                Den(vodesht.SaleEndsAt),
                vodesht.SaleStartsAt,
                vodesht.SaleEndsAt,
                varianti.Any(variant =>
                    (variant.Price, variant.SalePrice, variant.SaleStartsAt, variant.SaleEndsAt)
                    != (vodesht.Price, vodesht.SalePrice, vodesht.SaleStartsAt, vodesht.SaleEndsAt)))
            : null;
    }

    /// <summary>Вариантите в реда, в който ги чете продуктовата страница.</summary>
    private IQueryable<ProductVariant> Podredeni(Guid productId) =>
        _context.ProductVariants
            .Where(variant => variant.ProductId == productId)
            .OrderBy(variant => variant.SortOrder)
            .ThenBy(variant => variant.Sku)
            .ThenBy(variant => variant.Id);

    /// <summary>
    /// Вариантът, чиято цена се показва в панела. Правилото е това на магазина
    /// (<see cref="VariantMatrix.PoPodrazbirane"/>): служителят и клиентът
    /// трябва да виждат едно число.
    /// </summary>
    private static ProductVariant? Vodesht(IReadOnlyList<ProductVariant> varianti)
    {
        var izbran = VariantMatrix.PoPodrazbirane(varianti.Select(variant => new VariantFact(
            variant.Id, new Dictionary<Guid, Guid>(), variant.IsActive, variant.Stock > 0)));

        return izbran is { } fakt
            ? varianti.First(variant => variant.Id == fakt.VariantId)
            : varianti.FirstOrDefault();
    }

    private static DateOnly? Den(DateTimeOffset? moment) =>
        moment is { } izvesten ? ShopTime.DateOf(izvesten) : null;

    public async Task<Result<ProductDetail>> CreateAsync(
        ProductCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var vid = Enum.Parse<ProductKind>(request.Kind, ignoreCase: true);
        var cena = request.Price ?? 0m;
        var nalichnost = request.Stock ?? 0;

        ProductCopySource? original = null;

        if (request.CopyFromId is { } otKogo)
        {
            var prochetenoto = await _kopirach.ReadAsync(otKogo, cena, cancellationToken);

            if (!prochetenoto.Succeeded)
            {
                return Result<ProductDetail>.Failure(prochetenoto.Code!, prochetenoto.Error!);
            }

            original = prochetenoto.Value;
        }

        var prechka = await ProveriVrazkiteAsync(
            request.CategoryId, request.BrandId, request.ProductSeriesId, request.TagIds,
            cancellationToken);

        if (prechka is not null)
        {
            return Result<ProductDetail>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        // При копие с няколко варианта номерата се попълват след записа и
        // подаденият не се чете (Р180), значи не може и да е зает.
        var sku = original is { Variants.Count: > 1 } ? null : Prazno(request.Sku);

        var slug = Slug.Create(
            string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await ZaetAdresAsync(slug, null, cancellationToken) is { } zaetAdres)
        {
            return Result<ProductDetail>.Failure("taxonomy.slug_taken", zaetAdres);
        }

        if (sku is not null
            && await ZaetoSkuAsync(sku, null, cancellationToken) is { } zaetoSku)
        {
            return Result<ProductDetail>.Failure("product.sku_taken", zaetoSku);
        }

        var id = Guid.CreateVersion7();

        var produkt = new Product
        {
            Id = id,
            Name = request.Name.Trim(),
            Slug = slug,
            Kind = vid,
            Status = ProductStatus.Draft,
            CategoryId = request.CategoryId,
            BrandId = request.BrandId,
            ProductSeriesId = request.ProductSeriesId,
            Description = HtmlSanitizer.Clean(request.Description),
            MetaTitle = Prazno(request.MetaTitle),
            MetaDescription = Prazno(request.MetaDescription),
            ManufacturerName = (request.ManufacturerName ?? string.Empty).Trim(),
            ManufacturerAddress = (request.ManufacturerAddress ?? string.Empty).Trim(),
            EuResponsibleName = Prazno(request.EuResponsibleName),
            EuResponsibleAddress = Prazno(request.EuResponsibleAddress),
            SafetyWarnings = Prazno(request.SafetyWarnings),
            EngravingAllowed = request.EngravingAllowed,
            EngravingMaxChars = request.EngravingMaxChars,
            EngravingPrice = request.EngravingPrice,
            EngravingExtraDays = request.EngravingExtraDays,
            SortOrder = await SledvashtaPoziciyaAsync(request.CategoryId, cancellationToken),
        };

        produkt.SetShortDescription(request.ShortDescription);

        _context.Products.Add(produkt);

        if (original is null)
        {
            DobaviParviyaVariant(id, sku, cena, nalichnost);
        }
        else
        {
            _kopirach.Add(original, id, sku, cena, nalichnost);
        }

        foreach (var tag in request.TagIds ?? [])
        {
            _context.ProductTags.Add(new ProductTag { ProductId = id, TagId = tag });
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            // Положителна диагноза, не предположение по текста на грешката:
            // пита се кое точно е заето, преди да се обяви причина.
            if (await ZaetAdresAsync(slug, id, cancellationToken) is { } zaetPriZapis)
            {
                _logger.LogWarning(greshka, "Два продукта с адрес {Slug}", slug);

                return Result<ProductDetail>.Failure("taxonomy.slug_taken", zaetPriZapis);
            }

            if (sku is not null
                && await ZaetoSkuAsync(sku, id, cancellationToken) is { } zaetoPriZapis)
            {
                _logger.LogWarning(greshka, "Два артикула с номер {Sku}", sku);

                return Result<ProductDetail>.Failure("product.sku_taken", zaetoPriZapis);
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    /// <summary>
    /// Първият вариант, с празен подпис: продукт без оси има точно един и
    /// уникалният индекс пази точно този случай (Р40).
    /// </summary>
    private void DobaviParviyaVariant(Guid productId, string? sku, decimal cena, int nalichnost)
    {
        var variant = new ProductVariant
        {
            Id = Guid.CreateVersion7(),
            ProductId = productId,
            Sku = sku,
            AxisKey = string.Empty,
            Price = cena,
            Stock = nalichnost,
            IsActive = true,
            SortOrder = 0,
        };

        _context.ProductVariants.Add(variant);

        // Първият ред в историята на цените (Р45). Пише се ТУК, а не при
        // първата промяна: иначе продукт, на който цената никога не е
        // пипана, стига до Етап 8 с празна история и правилото „най-ниската
        // от последните 30 дни“ няма с какво да сравни. Историята започва от
        // деня, в който цената е станала цена.
        _context.ProductPriceHistory.Add(
            ProductPriceHistory.Of(variant, _chasovnik.Now, _potrebitel.UserId));
    }

    public async Task<Result<ProductDetail>> UpdateAsync(
        Guid id,
        ProductUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductDetail>.Failure("product.not_found", "Няма такъв продукт.");
        }

        var vid = Enum.Parse<ProductKind>(request.Kind, ignoreCase: true);

        var prechka = await ProveriVrazkiteAsync(
            request.CategoryId, request.BrandId, request.ProductSeriesId, request.TagIds,
            cancellationToken);

        if (prechka is not null)
        {
            return Result<ProductDetail>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        // Преди първата промяна и преди пренасочването на адреса: отказ заради
        // цената не бива да остави нищо записано.
        var varianti = request.Pricing is null
            ? []
            : await Podredeni(id).ToListAsync(cancellationToken);

        if (request.Pricing is { } iskana && ProveriCenata(varianti, iskana) is { } otkaz)
        {
            return Result<ProductDetail>.Failure(otkaz.Kod, otkaz.Greshka);
        }

        var starSlug = produkt.Slug;
        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, starSlug, StringComparison.Ordinal))
        {
            if (await ZaetAdresAsync(novSlug, id, cancellationToken) is { } zaetAdres)
            {
                return Result<ProductDetail>.Failure("taxonomy.slug_taken", zaetAdres);
            }

            // 301, не 404 (Р23). Продуктът е онова, което купувачите
            // споделят и запазват най-често.
            await _prenasochvaniya.WriteAsync(
                PublicPaths.Product(starSlug),
                PublicPaths.Product(novSlug),
                UrlRedirect.ReasonProductSlug,
                cancellationToken: cancellationToken);
        }

        produkt.Name = request.Name.Trim();
        produkt.Slug = novSlug;
        produkt.Kind = vid;
        produkt.CategoryId = request.CategoryId;
        produkt.BrandId = request.BrandId;
        produkt.ProductSeriesId = request.ProductSeriesId;
        produkt.SetShortDescription(request.ShortDescription);
        produkt.Description = HtmlSanitizer.Clean(request.Description);
        produkt.MetaTitle = Prazno(request.MetaTitle);
        produkt.MetaDescription = Prazno(request.MetaDescription);
        produkt.ManufacturerName = (request.ManufacturerName ?? string.Empty).Trim();
        produkt.ManufacturerAddress = (request.ManufacturerAddress ?? string.Empty).Trim();
        produkt.EuResponsibleName = Prazno(request.EuResponsibleName);
        produkt.EuResponsibleAddress = Prazno(request.EuResponsibleAddress);
        produkt.SafetyWarnings = Prazno(request.SafetyWarnings);
        produkt.EngravingAllowed = request.EngravingAllowed;
        produkt.EngravingMaxChars = request.EngravingMaxChars;
        produkt.EngravingPrice = request.EngravingPrice;
        produkt.EngravingExtraDays = request.EngravingExtraDays;

        if (request.SortOrder is { } poziciya)
        {
            produkt.SortOrder = poziciya;
        }

        if (request.TagIds is not null)
        {
            await ZadayTagoveAsync(id, request.TagIds, cancellationToken);
        }

        if (request.Pricing is { } cena)
        {
            ZadayCenata(varianti, cena);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await ZaetAdresAsync(novSlug, id, cancellationToken) is { } zaetPriZapis)
            {
                _logger.LogWarning(greshka, "Два продукта с адрес {Slug}", novSlug);

                return Result<ProductDetail>.Failure("taxonomy.slug_taken", zaetPriZapis);
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    private (string Kod, string Greshka)? ProveriCenata(
        List<ProductVariant> varianti, ProductPricingRequest cena)
    {
        if (Vodesht(varianti) is not { } variant)
        {
            return ("product_variant.not_found", "Продуктът няма вариант, на който да се запише цена.");
        }

        // Само при промяна по промоцията: редовната цена на продукт с изтекла
        // промоция трябва да може да се сменя, без първо да се чистят датите.
        var promociyataSeSmenya = cena.SalePrice != variant.SalePrice
            || cena.SaleFrom != Den(variant.SaleStartsAt)
            || cena.SaleTo != Den(variant.SaleEndsAt);

        return promociyataSeSmenya && cena.SaleTo < ShopTime.DateOf(_chasovnik.Now)
            ? ("product.sale_end_passed",
                "Крайната дата вече е минала. Смени я или изчисти двете дати.")
            : null;
    }

    /// <summary>
    /// Сменя само цената и периода ѝ (Р201), на всички варианти заедно (Р204): и
    /// на изключените, за да не върнат старата, когато бъдат включени.
    /// Наличността не се пипа: тя се мени от поръчките, докато страницата стои
    /// отворена.
    /// </summary>
    private void ZadayCenata(List<ProductVariant> varianti, ProductPricingRequest cena)
    {
        var sega = _chasovnik.Now;

        // Датите на екрана са на водещия вариант, значи и запазените моменти.
        var vodesht = Vodesht(varianti)!;
        var zapisan = new SalePeriod(vodesht.SaleStartsAt, vodesht.SaleEndsAt);

        var period = cena.SalePrice is null
            ? default
            : SalePeriod.FromDates(cena.SaleFrom, cena.SaleTo, zapisan, sega);

        foreach (var variant in varianti)
        {
            if (variant.SetPricing(cena.Price!.Value, cena.SalePrice, period))
            {
                _context.ProductPriceHistory.Add(
                    ProductPriceHistory.Of(variant, sega, _potrebitel.UserId));
            }
        }
    }

    public async Task<Result<ProductDeleteResult>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductDeleteResult>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        // Тук, а не само в панела: колега може да е върнал продукта, докато
        // чужд екран още го показва в кошчето.
        if (produkt.Status != ProductStatus.Trashed)
        {
            return Result<ProductDeleteResult>.Failure(
                "product.not_trashed", NeEVKoshchetoSaobshtenie);
        }

        if (await ImaIstoriyaAsync(id, cancellationToken))
        {
            produkt.Status = ProductStatus.Discontinued;

            await _context.SaveChangesAsync(cancellationToken);

            return Result<ProductDeleteResult>.Success(new ProductDeleteResult(Deleted: false));
        }

        // Обратната страна на съвместимостта. SQL Server отказва два пътя на
        // каскада към една таблица, затова редовете, в които продуктът е
        // ВТОРАТА страна, се махат изрично — инак изтриването пада с чужд
        // ключ, а пълнителят остава закачен за писалка, която я няма.
        var obratni = await _context.ProductCompatibility
            .Where(vrazka => vrazka.CompatibleWithProductId == id)
            .ToListAsync(cancellationToken);

        foreach (var vrazka in obratni)
        {
            _context.ProductCompatibility.Remove(vrazka);
        }

        _context.Products.Remove(produkt);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ProductDeleteResult>.Success(new ProductDeleteResult(Deleted: true));
    }

    /// <summary>
    /// Поръчван ли е продуктът или има движение в склада (Р178).
    ///
    /// Питат се и двете таблици: поръчки отпреди M0015 нямат движение, а
    /// ръчната корекция няма поръчка.
    /// </summary>
    private async Task<bool> ImaIstoriyaAsync(Guid id, CancellationToken cancellationToken)
    {
        var varianti = _context.ProductVariants
            .Where(variant => variant.ProductId == id)
            .Select(variant => variant.Id);

        return await _context.OrderItems.AnyAsync(
                red => red.ProductId == id
                    || (red.ProductVariantId != null
                        && varianti.Contains(red.ProductVariantId.Value)),
                cancellationToken)
            || await _context.StockMovements.AnyAsync(
                red => varianti.Contains(red.ProductVariantId), cancellationToken);
    }

    public async Task<ProductCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        // Една заявка за всички числа: отделните броения виждат базата в
        // различни мигове и сборът им може да не излезе.
        var poSastoyanie = await _context.Products
            .GroupBy(produkt => produkt.Status)
            .Select(grupa => new { Sastoyanie = grupa.Key, Broy = grupa.Count() })
            .ToDictionaryAsync(red => red.Sastoyanie, red => red.Broy, cancellationToken);

        var vKoshcheto = poSastoyanie.GetValueOrDefault(ProductStatus.Trashed);

        return new ProductCounts(
            All: poSastoyanie.Values.Sum() - vKoshcheto,
            Published: poSastoyanie.GetValueOrDefault(ProductStatus.Published),
            Drafts: poSastoyanie.GetValueOrDefault(ProductStatus.Draft),
            Hidden: poSastoyanie.GetValueOrDefault(ProductStatus.Hidden),
            Discontinued: poSastoyanie.GetValueOrDefault(ProductStatus.Discontinued),
            Trashed: vKoshcheto);
    }

    public async Task<ProductTrashResult> TrashAsync(
        ProductTrashRequest request,
        CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToList();

        // Следени ентита, не `ExecuteUpdateAsync`: той минава покрай
        // `ChangeTracker` и дневникът остава празен (Р8).
        var produkti = await _context.Products
            .Where(red => iskani.Contains(red.Id) && red.Status != ProductStatus.Trashed)
            .ToListAsync(cancellationToken);

        foreach (var produkt in produkti)
        {
            // `PublishedAt` не се пипа: по нея се решава дали адресът е 410
            // или 404 (Р173).
            produkt.Status = ProductStatus.Trashed;
        }

        // Един запис за всички: или целият избор е в кошчето, или нищо.
        await _context.SaveChangesAsync(cancellationToken);

        return new ProductTrashResult(produkti.Count, iskani.Count - produkti.Count);
    }

    public async Task<Result<ProductDetail>> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductDetail>.Failure("product.not_found", "Няма такъв продукт.");
        }

        if (produkt.Status != ProductStatus.Trashed)
        {
            return Result<ProductDetail>.Failure("product.not_trashed", NeEVKoshchetoSaobshtenie);
        }

        produkt.Status = ProductStatus.Draft;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<ProductPublishOutcome>> PublishAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductPublishOutcome>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        if (produkt.Status == ProductStatus.Trashed)
        {
            return Result<ProductPublishOutcome>.Failure("product.trashed", VKoshchetoSaobshtenie);
        }

        var lipsi = await LipsiAsync(produkt, cancellationToken);

        if (lipsi.Count > 0)
        {
            var detayl = await GetAsync(id, cancellationToken);

            return Result<ProductPublishOutcome>.Success(
                new ProductPublishOutcome(false, detayl.Value!, lipsi));
        }

        produkt.Status = ProductStatus.Published;

        // Датата се пази от първото публикуване: тя е „откога го има“, а
        // скриването и връщането не го правят нов продукт.
        produkt.PublishedAt ??= _chasovnik.Now;

        await _context.SaveChangesAsync(cancellationToken);

        var sled = await GetAsync(id, cancellationToken);

        return Result<ProductPublishOutcome>.Success(
            new ProductPublishOutcome(true, sled.Value!, []));
    }

    public async Task<Result<ProductDetail>> UnpublishAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductDetail>.Failure("product.not_found", "Няма такъв продукт.");
        }

        if (produkt.Status == ProductStatus.Trashed)
        {
            return Result<ProductDetail>.Failure("product.trashed", VKoshchetoSaobshtenie);
        }

        produkt.Status = ProductStatus.Hidden;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    /// <summary>
    /// Събира фактите за правилото и го пита. Правилото е чиста функция в
    /// домейна; тук е само заявката.
    /// </summary>
    private async Task<List<ProductPublishGapDto>> LipsiAsync(
        Product produkt,
        CancellationToken cancellationToken)
    {
        var snimki = await _context.ProductImages
            .CountAsync(snimka => snimka.ProductId == produkt.Id, cancellationToken);

        var varianti = await _context.ProductVariants
            .Where(variant => variant.ProductId == produkt.Id && variant.IsActive)
            .Select(variant => new { variant.Price, variant.Sku })
            .ToListAsync(cancellationToken);

        var fakti = new ProductPublishFacts(
            HasCategory: produkt.CategoryId != Guid.Empty,
            HasBrand: produkt.BrandId != Guid.Empty,

            // Видимият текст, не низът: `<p></p>` не е описание.
            HasShortDescription: produkt.ShortDescriptionText.Length > 0,
            HasDescription: HtmlText.Plain(produkt.Description).Length > 0,
            HasManufacturer: !string.IsNullOrWhiteSpace(produkt.ManufacturerName)
                && !string.IsNullOrWhiteSpace(produkt.ManufacturerAddress),
            HasEuResponsible: !string.IsNullOrWhiteSpace(produkt.EuResponsibleName)
                && !string.IsNullOrWhiteSpace(produkt.EuResponsibleAddress),
            ImageCount: snimki,
            ActiveVariantCount: varianti.Count,
            VariantsWithoutPrice: varianti.Count(variant => variant.Price <= 0m),
            VariantsWithoutSku: varianti.Count(variant => string.IsNullOrWhiteSpace(variant.Sku)));

        return ProductPublishRules.Missing(fakti)
            .Select(lipsa => new ProductPublishGapDto(lipsa.Field, lipsa.Message))
            .ToList();
    }

    private async Task<(string Kod, string Greshka)?> ProveriVrazkiteAsync(
        Guid categoryId,
        Guid brandId,
        Guid? seriesId,
        IReadOnlyList<Guid>? tagIds,
        CancellationToken cancellationToken)
    {
        if (!await _context.Categories.AnyAsync(red => red.Id == categoryId, cancellationToken))
        {
            return ("category.not_found", "Избраната категория не съществува.");
        }

        if (!await _context.Brands.AnyAsync(red => red.Id == brandId, cancellationToken))
        {
            return ("brand.not_found", "Избраната марка не съществува.");
        }

        if (seriesId is { } seriya)
        {
            // Серията трябва да е на ТАЗИ марка: „Sonnet“ на Parker не стои
            // върху продукт на Waterman, а чуждият ключ сам не го пази.
            var naMarkata = await _context.ProductSeries.AnyAsync(
                red => red.Id == seriya && red.BrandId == brandId, cancellationToken);

            if (!naMarkata)
            {
                return ("series.not_found", "Избраната серия не е на тази марка.");
            }
        }

        if (tagIds is { Count: > 0 })
        {
            var namereni = await _context.Tags
                .CountAsync(red => tagIds.Contains(red.Id), cancellationToken);

            if (namereni != tagIds.Distinct().Count())
            {
                return ("tag.not_found", "Един от избраните тагове го няма.");
            }
        }

        return null;
    }

    private async Task ZadayTagoveAsync(
        Guid productId,
        IReadOnlyList<Guid> tagIds,
        CancellationToken cancellationToken)
    {
        var sega = await _context.ProductTags
            .Where(vrazka => vrazka.ProductId == productId)
            .ToListAsync(cancellationToken);

        var iskani = tagIds.Distinct().ToHashSet();

        foreach (var vrazka in sega.Where(red => !iskani.Contains(red.TagId)))
        {
            _context.ProductTags.Remove(vrazka);
        }

        var nalichni = sega.Select(red => red.TagId).ToHashSet();

        foreach (var tag in iskani.Where(red => !nalichni.Contains(red)))
        {
            _context.ProductTags.Add(new ProductTag { ProductId = productId, TagId = tag });
        }
    }

    /// <summary>
    /// Защо адресът е зает, или `null`, когато е свободен. Кошчето се казва
    /// изрично (Р173): иначе служителят търси в списъка продукт, който не
    /// вижда.
    /// </summary>
    private async Task<string?> ZaetAdresAsync(
        string slug,
        Guid? bezNego,
        CancellationToken cancellationToken)
    {
        var darzhiGo = await _context.Products
            .Where(red => red.Slug == slug && (bezNego == null || red.Id != bezNego))
            .Select(red => (ProductStatus?)red.Status)
            .FirstOrDefaultAsync(cancellationToken);

        return darzhiGo switch
        {
            null => null,
            ProductStatus.Trashed =>
                $"Адресът „{slug}“ е зает от продукт в кошчето. Върни го или избери друг адрес.",
            _ => $"Адресът „{slug}“ е зает от друг продукт. Избери друг или добави модела в него.",
        };
    }

    /// <summary>Същото за артикулния номер.</summary>
    private async Task<string?> ZaetoSkuAsync(
        string sku,
        Guid? bezProdukt,
        CancellationToken cancellationToken)
    {
        var darzhiGo = await _context.ProductVariants
            .Where(red => red.Sku == sku && (bezProdukt == null || red.ProductId != bezProdukt))
            .Select(red => (ProductStatus?)red.Product!.Status)
            .FirstOrDefaultAsync(cancellationToken);

        return darzhiGo is { } sastoyanie ? SkuMessages.Taken(sku, sastoyanie) : null;
    }

    private async Task<int> SledvashtaPoziciyaAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var posledna = await _context.Products
            .Where(red => red.CategoryId == categoryId)
            .MaxAsync(red => (int?)red.SortOrder, cancellationToken);

        return (posledna ?? -1) + 1;
    }

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private static IQueryable<Product> Podredi(IQueryable<Product> produkti, ProductQuery query) =>
        query.Sort switch
        {
            ProductSortFields.Name => PoKlyuch(produkti, produkt => produkt.Name, query.Desc),
            ProductSortFields.Slug => PoKlyuch(produkti, produkt => produkt.Slug, query.Desc),
            ProductSortFields.Status => PoKlyuch(produkti, produkt => produkt.Status, query.Desc),
            ProductSortFields.SortOrder =>
                PoKlyuch(produkti, produkt => produkt.SortOrder, query.Desc),
            ProductSortFields.CreatedAt =>
                PoKlyuch(produkti, produkt => produkt.CreatedAt, query.Desc),

            // Цената и наличността са на вариантите, не на продукта: подрежда
            // се по най-ниската цена и по сбора — същото, което таблицата
            // показва в колоната.
            ProductSortFields.Price => PoKlyuch(
                produkti,
                produkt => produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
                query.Desc),
            ProductSortFields.Stock => PoKlyuch(
                produkti,
                produkt => produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Sum(variant => variant.Stock),
                query.Desc),

            // Празно: по категория и ръчната подредба в нея — както ще
            // изглежда решетката на витрината.
            _ => produkti
                .OrderBy(produkt => produkt.SortOrder)
                .ThenBy(produkt => produkt.Name)
                .ThenBy(produkt => produkt.Id),
        };

    private static IQueryable<Product> PoKlyuch<TKlyuch>(
        IQueryable<Product> produkti,
        Expression<Func<Product, TKlyuch>> klyuch,
        bool obratno) =>
        (obratno ? produkti.OrderByDescending(klyuch) : produkti.OrderBy(klyuch))
            .ThenBy(produkt => produkt.Id);
}
