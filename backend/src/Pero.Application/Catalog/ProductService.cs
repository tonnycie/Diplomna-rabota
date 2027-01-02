using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Application.Stock;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Reports;
using Pero.Domain.Seo;
using Pero.Domain.Stock;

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
    private readonly StockLedger _kniga;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly IDateTime _chasovnik;
    private readonly ICurrentUser _potrebitel;
    private readonly ILogger<ProductService> _logger;

    public ProductService(
        IPeroDbContext context,
        ProductCopier kopirach,
        StockLedger kniga,
        IRedirectWriter prenasochvaniya,
        IDateTime chasovnik,
        ICurrentUser potrebitel,
        ILogger<ProductService> logger)
    {
        _context = context;
        _kopirach = kopirach;
        _kniga = kniga;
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
                // По връзките (Р229): филтърът намира продукта по всяка от
                // категориите му, не само по основната.
                var pat = await _context.Categories
                    .AsNoTracking()
                    .Where(red => red.Id == kategoriya)
                    .Select(red => red.Path)
                    .FirstOrDefaultAsync(cancellationToken);

                produkti = string.IsNullOrEmpty(pat)
                    ? produkti.Where(produkt => _context.ProductCategories.Any(vrazka =>
                        vrazka.ProductId == produkt.Id && vrazka.CategoryId == kategoriya))
                    : produkti.Where(produkt => _context.ProductCategories.Any(vrazka =>
                        vrazka.ProductId == produkt.Id
                        && vrazka.Category != null
                        && vrazka.Category.Path.StartsWith(pat)));
            }
            else
            {
                produkti = produkti.Where(produkt => _context.ProductCategories.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.CategoryId == kategoriya));
            }
        }

        if (query.BrandId is { } marka)
        {
            // По връзките (Р229), както категорията.
            produkti = produkti.Where(produkt => _context.ProductBrands.Any(vrazka =>
                vrazka.ProductId == produkt.Id && vrazka.BrandId == marka));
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
            produkti = produkti.Where(produkt => produkt.Variants.AsQueryable()
                .Where(variant => variant.IsActive)
                .Any(StockAvailability.PodPragaSi));
        }

        if (query.HasVariations == true)
        {
            produkti = produkti.Where(produkt =>
                _context.VariantGroupMembers.Any(chlen => chlen.ProductId == produkt.Id));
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

                VariantCount = produkt.Variants.AsQueryable().Count(VariantsInUse.VUpotreba),
                MinPrice = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
                MaxPrice = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Max(variant => (decimal?)variant.Price),
                TotalStock = produkt.Variants
                    .Where(variant => variant.IsActive && variant.TrackStock)
                    .Sum(variant => variant.Stock),
                BelowThreshold = produkt.Variants.AsQueryable()
                    .Where(variant => variant.IsActive)
                    .Any(StockAvailability.PodPragaSi),

                // Продукт с всички варианти изключени остава с нулата си: „не се
                // следи“ би значело, че се продава без броене.
                TracksStock = produkt.Variants.Any(variant => variant.IsActive && variant.TrackStock)
                    || !produkt.Variants.Any(variant => variant.IsActive),
                produkt.CreatedAt,
                produkt.MetaTitle,
                produkt.MetaDescription,

                FirstSku = produkt.Variants.AsQueryable()
                    .Where(VariantsInUse.VUpotreba)
                    .Where(variant => variant.Sku != null)
                    .OrderBy(variant => variant.SortOrder)
                    .ThenBy(variant => variant.Id)
                    .Select(variant => variant.Sku)
                    .FirstOrDefault(),
                SkuCount = produkt.Variants.AsQueryable()
                    .Where(VariantsInUse.VUpotreba)
                    .Count(variant => variant.Sku != null),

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
                produkt.Number,
                produkt.TracksStock))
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

        // Наборите (Р229): винаги попълнени, по една заявка — както таговете.
        var kategorii = await _context.ProductCategories
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == id)
            .Select(vrazka => vrazka.CategoryId)
            .ToListAsync(cancellationToken);

        var marki = await _context.ProductBrands
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == id)
            .Select(vrazka => vrazka.BrandId)
            .ToListAsync(cancellationToken);

        var lipsi = await LipsiAsync(produkt, cancellationToken);
        var varianti = await Podredeni(id)
            .AsNoTracking()
            .Where(VariantsInUse.VUpotreba)
            .ToListAsync(cancellationToken);
        var (inventar, nalichnost) = await InventarAsync(varianti, cancellationToken);

        // Както при „Инвентар“: само при точно един вариант в употреба (Р214).
        var dostavka = varianti is [var edinstven]
            ? new ProductShipping(
                edinstven.Id,
                edinstven.WeightGrams,
                edinstven.LengthCm,
                edinstven.WidthCm,
                edinstven.HeightCm,
                edinstven.ShippingClassId)
            : null;

        // Менюто „Вид на продукта“ трябва да знае има ли група още при
        // зареждане (Р223). Отделно питане, защото продуктът горе се чете
        // цял, не през проекция; уникалният индекс по ProductId го прави
        // търсене по ключ.
        var imaVariacii = await _context.VariantGroupMembers
            .AsNoTracking()
            .AnyAsync(chlen => chlen.ProductId == id, cancellationToken);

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
            Cenata(varianti),
            _chasovnik.Now,
            inventar,
            nalichnost,
            dostavka,
            imaVariacii,
            produkt.ScheduledFor,
            kategorii,
            marki));
    }

    /// <summary>
    /// Табът „Инвентар“ и кутията „Наличност“. Табът е само при точно един
    /// вариант в употреба (Р208, Р211), кутията винаги.
    /// </summary>
    private async Task<(ProductInventory? Inventar, ProductStockSummary Nalichnost)> InventarAsync(
        List<ProductVariant> varianti,
        CancellationToken cancellationToken)
    {
        // При няколко варианта се броят активните, както в списъка. Единственият
        // се брои и изключен: табът показва точно него.
        var broeni = StockAvailability.Broeni(varianti, variant => variant.IsActive);
        var idta = varianti.Select(variant => variant.Id).ToList();
        var broeniId = broeni.Select(variant => variant.Id).ToList();

        // Наличността и запазеното идват заедно (Р205), не от прочетените горе
        // варианти: между двете четения може да влезе продажба.
        var niva = await StockLedger.Nivata(
                _context,
                _context.ProductVariants.AsNoTracking().Where(red => idta.Contains(red.Id)))
            .ToListAsync(cancellationToken);

        var otpreni = _chasovnik.Now.AddDays(-30);

        var prodadeni = await _context.OrderItems
            .Where(red => red.ProductVariantId != null
                && broeniId.Contains(red.ProductVariantId.Value)
                && !RevenueOrders.Izklyucheni.Contains(red.Order!.Status)
                && red.Order.CreatedAt >= otpreni)
            .SumAsync(red => red.Quantity, cancellationToken);

        var vKutiyata = niva.Where(nivo => broeniId.Contains(nivo.VariantId)).ToList();
        var sledeni = vKutiyata.Where(nivo => nivo.TrackStock).ToList();
        var sledi = sledeni.Count > 0 || vKutiyata.Count == 0;

        var nalichnost = new ProductStockSummary(
            sledi,
            StockAvailability.SastoyanieNaProdukta(vKutiyata.Select(nivo => nivo.Facts).ToList()),
            varianti.Count,
            sledi ? sledeni.Sum(nivo => nivo.Stock) : null,
            sledi ? sledeni.Sum(nivo => nivo.Reserved) : null,
            sledi ? sledeni.Sum(nivo => nivo.OnShelf) : null,
            prodadeni,
            broeni.Min(variant => variant.ExpectedOn));

        if (varianti is not [var edinstven] || niva is not [var negovo])
        {
            return (null, nalichnost);
        }

        var inventar = new ProductInventory(
            edinstven.Id,
            edinstven.Sku,
            edinstven.Gtin,
            edinstven.Mpn,
            negovo.TrackStock,
            negovo.TrackStock ? negovo.OnShelf : null,
            negovo.TrackStock ? negovo.Reserved : null,
            negovo.TrackStock ? negovo.Stock : null,
            negovo.LowStockThreshold,
            negovo.StockStatus.ToString(),
            edinstven.ExpectedOn);

        return (inventar, nalichnost);
    }

    /// <summary>
    /// Една цена за целия продукт (Р204): тази на варианта, който магазинът
    /// показва пръв. `null` само при продукт без нито един вариант.
    /// </summary>
    private static ProductPricing? Cenata(List<ProductVariant> varianti) =>
        Vodesht(varianti) is { } vodesht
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
            variant.Id, new Dictionary<Guid, Guid>(), variant.IsActive,
            StockAvailability.MozheDaSeKupi(StockFacts.Of(variant)))));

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

        var kategorii = Nabor(request.CategoryId, request.CategoryIds);
        var marki = Nabor(request.BrandId, request.BrandIds);

        var prechka = await ProveriVrazkiteAsync(
            kategorii, request.BrandId, marki, request.ProductSeriesId, request.TagIds,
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

        // Връзките (Р229) влизат в същия запис като продукта: няма миг, в
        // който основната да е без ред в таблиците на наборите.
        await ZadayKategoriiAsync(id, kategorii, cancellationToken);
        await ZadayMarkiAsync(id, marki, cancellationToken);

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
                && await ZaetoSkuAsync(sku, null, cancellationToken) is { } zaetoPriZapis)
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
        _kniga.DobaviNachalo(variant);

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

        var kategorii = Nabor(request.CategoryId, request.CategoryIds);
        var marki = Nabor(request.BrandId, request.BrandIds);

        var prechka = await ProveriVrazkiteAsync(
            kategorii, request.BrandId, marki, request.ProductSeriesId, request.TagIds,
            cancellationToken);

        if (prechka is not null)
        {
            return Result<ProductDetail>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        // Полетата, цената и движението са едно: всичко или нищо (Р208). Излизане
        // без `CommitAsync` връща и вече сменените бройки.
        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        StockLevel? nivo = null;

        if (request.Inventory is not null)
        {
            nivo = await ZaklyuchiEdinstveniyaAsync(id, cancellationToken);

            if (nivo is null)
            {
                return Result<ProductDetail>.Failure(
                    "product.inventory_per_variant",
                    "Продуктът има варианти. Презареди страницата.");
            }
        }

        Guid? zaDostavka = null;

        if (request.Shipping is not null)
        {
            // Теглото не се мени от поръчки и не иска заключване (Р214).
            zaDostavka = nivo?.VariantId ?? await EdinstveniyatAsync(id, cancellationToken);

            if (zaDostavka is null)
            {
                return Result<ProductDetail>.Failure(
                    "product.shipping_per_variant",
                    "Продуктът има варианти. Презареди страницата.");
            }
        }

        // Четат се след заключването, за да са от сега. Проверките са преди
        // първата промяна и преди пренасочването на адреса: отказ заради цената не
        // бива да остави нищо записано.
        var varianti = request.Pricing is null && nivo is null && zaDostavka is null
            ? []
            : await Podredeni(id).ToListAsync(cancellationToken);

        if (request.Pricing is { } iskana && ProveriCenata(varianti, iskana) is { } otkaz)
        {
            return Result<ProductDetail>.Failure(otkaz.Kod, otkaz.Greshka);
        }

        // Непознат клас е отказ до полето (Р318), преди първата промяна: изтрит
        // от друг администратор клас би паднал чак в базата като 500.
        if (request.Shipping?.ShippingClassId is { } klas
            && !await _context.ShippingClasses.AnyAsync(red => red.Id == klas, cancellationToken))
        {
            return Result<ProductDetail>.Failure(
                "product.shipping_class_unknown",
                "Няма такъв клас за доставка. Избери друг от списъка.");
        }

        if (request.Inventory is { } iskan
            && await ZadayInventaraAsync(
                varianti.First(variant => variant.Id == nivo!.VariantId),
                nivo!,
                iskan,
                cancellationToken) is { } otkazan)
        {
            return Result<ProductDetail>.Failure(otkazan.Kod, otkazan.Greshka);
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

        // Наборите вървят ВИНАГИ, за разлика от таговете: `null` в заявката
        // значи „само основната“ (Р229). Основната се пише само заедно с
        // връзките, в една транзакция — инвариантът живее тук.
        await ZadayKategoriiAsync(id, kategorii, cancellationToken);
        await ZadayMarkiAsync(id, marki, cancellationToken);

        if (request.Pricing is { } cena)
        {
            ZadayCenata(varianti, cena);
        }

        if (request.Shipping is { } dostavka)
        {
            ZadayDostavkata(varianti.First(variant => variant.Id == zaDostavka), dostavka);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await tranzakciya.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            await tranzakciya.RollbackAsync(cancellationToken);

            if (await ZaetAdresAsync(novSlug, id, cancellationToken) is { } zaetPriZapis)
            {
                _logger.LogWarning(greshka, "Два продукта с адрес {Slug}", novSlug);

                return Result<ProductDetail>.Failure("taxonomy.slug_taken", zaetPriZapis);
            }

            // Двама служители може да запишат един код едновременно: проверката
            // горе е минала и при двамата, а индексът пуска единия.
            if (request.Inventory is { } inventar
                && await ZaetiNomeraAsync(nivo!.VariantId, inventar, cancellationToken)
                    is { } zaeti)
            {
                _logger.LogWarning(greshka, "Два артикула с един номер ({Kod})", zaeti.Kod);

                return Result<ProductDetail>.Failure(zaeti.Kod, zaeti.Greshka);
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    /// <summary>
    /// Единственият вариант в употреба, заключен до края на записа. `null`,
    /// когато не е точно един: „Инвентар“ не знае за кой от няколкото става дума
    /// (Р208, Р211).
    /// </summary>
    private async Task<StockLevel?> ZaklyuchiEdinstveniyaAsync(
        Guid productId,
        CancellationToken cancellationToken) =>
        await EdinstveniyatAsync(productId, cancellationToken) is { } edinstven
            ? await _kniga.ZaklyuchiAsync(edinstven, cancellationToken)
            : null;

    /// <summary>Вариантът в употреба, когато е точно един (Р211).</summary>
    private async Task<Guid?> EdinstveniyatAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var idta = await _context.ProductVariants
            .Where(variant => variant.ProductId == productId)
            .Where(VariantsInUse.VUpotreba)
            .Select(variant => variant.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

        return idta is [var edinstven] ? edinstven : null;
    }

    /// <summary>
    /// Празното поле значи „не е мерено“, не „не пипай“ (Р214); празният клас —
    /// „без клас“ (Р318). Доставката тръгва цялата, щом е пипано едно поле.
    /// </summary>
    private static void ZadayDostavkata(ProductVariant variant, ProductShippingRequest dostavka)
    {
        variant.WeightGrams = (int?)dostavka.WeightGrams;
        variant.LengthCm = dostavka.LengthCm;
        variant.WidthCm = dostavka.WidthCm;
        variant.HeightCm = dostavka.HeightCm;
        variant.ShippingClassId = dostavka.ShippingClassId;
    }

    /// <summary>
    /// Проверява и записва „Инвентар“ (Р208). Бройките минават през книгата,
    /// останалото е в следения вариант и се записва с продукта.
    /// </summary>
    private async Task<(string Kod, string Greshka)?> ZadayInventaraAsync(
        ProductVariant variant,
        StockLevel nivo,
        ProductInventoryRequest inventar,
        CancellationToken cancellationToken)
    {
        if (await ZaetiNomeraAsync(variant.Id, inventar, cancellationToken) is { } zaeti)
        {
            return zaeti;
        }

        // Минала дата, която вече е записана, не бива да спира останалите полета.
        if (inventar.ExpectedOn != variant.ExpectedOn
            && inventar.ExpectedOn < ShopTime.DateOf(_chasovnik.Now))
        {
            return ("product.expected_on_passed", "Датата вече е минала.");
        }

        if (await ZadaySledenetoAsync(variant, nivo, inventar, cancellationToken) is { } otkaz)
        {
            return otkaz;
        }

        variant.Sku = Prazno(inventar.Sku);
        variant.Gtin = Gtin.Izchisti(inventar.Gtin);
        variant.Mpn = Prazno(inventar.Mpn);
        variant.LowStockThreshold = inventar.LowStockThreshold;
        variant.ExpectedOn = inventar.ExpectedOn;

        return null;
    }

    private async Task<(string Kod, string Greshka)?> ZadaySledenetoAsync(
        ProductVariant variant,
        StockLevel nivo,
        ProductInventoryRequest inventar,
        CancellationToken cancellationToken)
    {
        if (!inventar.TrackStock)
        {
            // Старото число остава в книгата и не излиза никъде (Р207).
            variant.TrackStock = false;
            variant.StockStatus = Enum.Parse<StockStatus>(inventar.StockStatus!);

            return null;
        }

        if (!nivo.TrackStock)
        {
            if (inventar.OnShelf is not { } prebroeno)
            {
                return ("product.stock_count_required",
                    "Преброй бройките на рафта и въведи числото.");
            }

            var vklyucheno = await _kniga.ZapochniSledeneAsync(
                nivo, prebroeno, inventar.Reason, cancellationToken);

            if (!vklyucheno.Succeeded)
            {
                return (vklyucheno.Code!, vklyucheno.Error!);
            }

            // Следващото махане на отметката пак започва от „Изчерпан“.
            variant.TrackStock = true;
            variant.StockStatus = StockStatus.OutOfStock;

            return null;
        }

        if (inventar.OnShelf is not { } novo)
        {
            return null;
        }

        // Същото число, видяно вярно: няма движение и не се иска причина.
        if (novo == nivo.OnShelf && (inventar.SeenOnShelf ?? novo) == nivo.OnShelf)
        {
            return null;
        }

        var prebroyavane = await _kniga.PrebroyAsync(
            nivo, novo, inventar.SeenOnShelf, inventar.Reason, cancellationToken);

        return prebroyavane.Succeeded ? null : (prebroyavane.Code!, prebroyavane.Error!);
    }

    /// <summary>
    /// Зает код или баркод, или `null`, когато и двата са свободни. Гледат се и
    /// изключените варианти на същия продукт: номерът е уникален и сред тях.
    /// </summary>
    private async Task<(string Kod, string Greshka)?> ZaetiNomeraAsync(
        Guid variantId,
        ProductInventoryRequest inventar,
        CancellationToken cancellationToken)
    {
        if (Prazno(inventar.Sku) is { } sku
            && await ZaetoSkuAsync(sku, variantId, cancellationToken) is { } zaetoSku)
        {
            return ("product.sku_taken", zaetoSku);
        }

        if (Gtin.Izchisti(inventar.Gtin) is not { } gtin)
        {
            return null;
        }

        var drugiyat = await _context.ProductVariants
            .Where(red => red.Gtin == gtin && red.Id != variantId)
            .Select(red => red.Product!.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return drugiyat is null
            ? null
            : ("product.gtin_taken", $"Този баркод вече е на друг продукт: „{drugiyat}“.");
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

        var varianti = await _context.ProductVariants
            .Where(variant => variant.ProductId == id)
            .Select(variant => variant.Id)
            .ToListAsync(cancellationToken);

        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        // Въпросът се задава чак след заключването: поръчка, влязла междувременно,
        // е история и продуктът вече не бива да се трие.
        await _kniga.ZaklyuchiVsichkiAsync(varianti, cancellationToken);

        if (await ImaIstoriyaAsync(id, varianti, cancellationToken))
        {
            produkt.Status = ProductStatus.Discontinued;

            await _context.SaveChangesAsync(cancellationToken);
            await tranzakciya.CommitAsync(cancellationToken);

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

        // Същото за свързаните продукти (Р212): който е предлагал изтрития, вече не го
        // предлага. Неговите собствени редове ги отнася каскадата.
        var predlagatGo = await _context.ProductLinks
            .Where(vrazka => vrazka.LinkedProductId == id)
            .ToListAsync(cancellationToken);

        foreach (var vrazka in predlagatGo)
        {
            _context.ProductLinks.Remove(vrazka);
        }

        await _kniga.MahniNachalotoAsync(varianti, cancellationToken);

        // Бъндълите, в чийто СЪСТАВ е продуктът, се помнят отсега: каскадата
        // ще им изтрие редовете, а после се пита кой е останал празен.
        var vSastavaNa = await _context.BundleItems
            .Where(red => red.ProductId == id)
            .Select(red => red.BundleId)
            .Distinct()
            .ToListAsync(cancellationToken);

        // Групата вариации — по същата причина: каскадата ще махне
        // членството на продукта, а после се пита дали групата не е
        // останала с един член (Р222).
        var grupaVariacii = await _context.VariantGroupMembers
            .Where(chlen => chlen.ProductId == id)
            .Select(chlen => (Guid?)chlen.VariantGroupId)
            .FirstOrDefaultAsync(cancellationToken);

        _context.Products.Remove(produkt);

        await _context.SaveChangesAsync(cancellationToken);

        // Р219: публикуван бъндъл, останал БЕЗ НИТО ЕДИН продукт, става
        // чернова — в същата транзакция, та магазинът никога да не види
        // публикувано „предложение“ без редове. Редовете на състава и
        // закачанията ги чисти каскадата (по един път към всяка таблица).
        if (vSastavaNa.Count > 0)
        {
            var izprazneni = await _context.Bundles
                .Where(bandal => vSastavaNa.Contains(bandal.Id)
                    && bandal.Status == BundleStatus.Published
                    && !bandal.Items.Any())
                .ToListAsync(cancellationToken);

            if (izprazneni.Count > 0)
            {
                foreach (var bandal in izprazneni)
                {
                    bandal.Status = BundleStatus.Draft;
                }

                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        // Р222: група, останала с ЕДИН член, се разпуска в същата
        // транзакция — изпадналият остава без група, не със „своя“ група от
        // един. Жива група се преномерира плътно, за да не остане дупка в
        // реда на кръгчетата след изтрития.
        if (grupaVariacii is { } grupata)
        {
            var ostanali = await _context.VariantGroupMembers
                .Where(chlen => chlen.VariantGroupId == grupata)
                .OrderBy(chlen => chlen.SortOrder)
                .ToListAsync(cancellationToken);

            if (!VariantGroupRules.ZhivaGrupa(ostanali.Count))
            {
                _context.VariantGroupMembers.RemoveRange(ostanali);
                _context.VariantGroups.Remove(new VariantGroup { Id = grupata });
            }
            else
            {
                for (var poziciya = 0; poziciya < ostanali.Count; poziciya++)
                {
                    ostanali[poziciya].SortOrder = poziciya;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
        }

        await tranzakciya.CommitAsync(cancellationToken);

        return Result<ProductDeleteResult>.Success(new ProductDeleteResult(Deleted: true));
    }

    /// <summary>
    /// Поръчван ли е продуктът или има движение в склада (Р178).
    ///
    /// Питат се и двете таблици: поръчки отпреди M0015 и поръчки без следене
    /// нямат движение, а ръчната корекция няма поръчка. Началната наличност не е
    /// история (Р206).
    /// </summary>
    private async Task<bool> ImaIstoriyaAsync(
        Guid id,
        IReadOnlyCollection<Guid> varianti,
        CancellationToken cancellationToken) =>
        await _context.OrderItems.AnyAsync(
            red => red.ProductId == id
                || (red.ProductVariantId != null
                    && varianti.Contains(red.ProductVariantId.Value)),
            cancellationToken)
        || await _kniga.ImaIstoriyaAsync(varianti, cancellationToken);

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
            Trashed: vKoshcheto,
            PendingReview: poSastoyanie.GetValueOrDefault(ProductStatus.PendingReview),
            Scheduled: poSastoyanie.GetValueOrDefault(ProductStatus.Scheduled));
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
            // или 404 (Р173). Насрочването пада (Р225): иначе фоновата задача
            // би публикувала продукт, който собственикът е пратил в кошчето.
            produkt.Status = ProductStatus.Trashed;
            produkt.ScheduledFor = null;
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

        // В кошчето тя вече е паднала, но правилото е на прехода (Р225): всяка
        // смяна на статус освен насрочването я чисти.
        produkt.ScheduledFor = null;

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
        // скриването и връщането не го правят нов продукт. Насрочването е
        // изпълнено или прескочено — и в двата случая часът му пада (Р225).
        produkt.PublishedAt ??= _chasovnik.Now;
        produkt.ScheduledFor = null;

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

        // Всяка смяна на статус освен насрочването чисти часа (Р225).
        produkt.ScheduledFor = null;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<ProductStatusOutcome>> SetStatusAsync(
        Guid id,
        ProductStatusChangeRequest request,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductStatusOutcome>.Failure("product.not_found", "Няма такъв продукт.");
        }

        if (produkt.Status == ProductStatus.Trashed)
        {
            return Result<ProductStatusOutcome>.Failure("product.trashed", VKoshchetoSaobshtenie);
        }

        // Валидаторът пуска само четирите цели на менюто; тук се чете пак,
        // защото услугата не бива да разчита, че всеки я вика през него.
        if (!Enum.TryParse<ProductStatus>(request.Status, ignoreCase: false, out var cel)
            || cel is not (ProductStatus.Draft
                or ProductStatus.PendingReview
                or ProductStatus.Published
                or ProductStatus.Scheduled))
        {
            return Result<ProductStatusOutcome>.Failure(
                "product.status_invalid",
                "Статусът е „Чернова“, „Очакваща преглед“, „Публична“ или „Насрочен“.");
        }

        // Повторният идентичен запис не променя нищо — няма нов ред в
        // дневника и `PublishedAt` остава, каквато е.
        if (produkt.Status == cel
            && (cel != ProductStatus.Scheduled || produkt.ScheduledFor == request.ScheduledFor))
        {
            var sashtiyat = await GetAsync(id, cancellationToken);

            return Result<ProductStatusOutcome>.Success(
                new ProductStatusOutcome(true, sashtiyat.Value!, []));
        }

        switch (cel)
        {
            case ProductStatus.Published:
            {
                // Същият път като `/publish` (Р42): при липси — същият 400.
                var lipsi = await LipsiAsync(produkt, cancellationToken);

                if (lipsi.Count > 0)
                {
                    var nepalen = await GetAsync(id, cancellationToken);

                    return Result<ProductStatusOutcome>.Success(
                        new ProductStatusOutcome(false, nepalen.Value!, lipsi));
                }

                produkt.Status = ProductStatus.Published;
                produkt.PublishedAt ??= _chasovnik.Now;
                produkt.ScheduledFor = null;

                break;
            }

            case ProductStatus.Scheduled:
            {
                // Публикуваният не се насрочва: той вече е навън, а „пусни го
                // пак в 18:00“ няма какво да значи за търсачките.
                if (produkt.Status == ProductStatus.Published)
                {
                    return Result<ProductStatusOutcome>.Failure(
                        "product.already_published", "Продуктът вече е публикуван.");
                }

                // Строго в бъдещето по часовника на СЪРВЪРА: клиентската
                // проверка е само удобство.
                if (request.ScheduledFor is not { } chas || chas <= _chasovnik.Now)
                {
                    return Result<ProductStatusOutcome>.Failure(
                        "product.schedule_in_past", "Не може да се избере такава дата.");
                }

                // Пълнотата се проверява ОЩЕ ПРИ НАСРОЧВАНЕТО (Р225): човекът
                // е тук сега, а в уречения час няма кой да прочете отказа.
                var lipsi = await LipsiAsync(produkt, cancellationToken);

                if (lipsi.Count > 0)
                {
                    var nepalen = await GetAsync(id, cancellationToken);

                    return Result<ProductStatusOutcome>.Success(
                        new ProductStatusOutcome(false, nepalen.Value!, lipsi));
                }

                produkt.Status = ProductStatus.Scheduled;
                produkt.ScheduledFor = chas;

                break;
            }

            default:
            {
                // Чернова или очакваща преглед: винаги може (освен от
                // кошчето), а насрочването пада (Р225).
                produkt.Status = cel;
                produkt.ScheduledFor = null;

                break;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        var sled = await GetAsync(id, cancellationToken);

        return Result<ProductStatusOutcome>.Success(
            new ProductStatusOutcome(true, sled.Value!, []));
    }

    public async Task<int> PublishDueScheduledAsync(CancellationToken cancellationToken = default)
    {
        // Ид-тата, не ентитата: всеки продукт минава в своя транзакция, за да
        // не спре един счупен всичките.
        var uzreli = await _context.Products
            .AsNoTracking()
            .Where(red => red.Status == ProductStatus.Scheduled
                && red.ScheduledFor != null
                && red.ScheduledFor <= _chasovnik.Now)
            .Select(red => red.Id)
            .ToListAsync(cancellationToken);

        var publikuvani = 0;

        foreach (var id in uzreli)
        {
            var produkt = await _context.Products
                .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

            // Междувременно изтрит или върнат в чернова: вече не е работа на
            // задачата.
            if (produkt is not { Status: ProductStatus.Scheduled })
            {
                continue;
            }

            var lipsi = await LipsiAsync(produkt, cancellationToken);

            if (lipsi.Count > 0)
            {
                // Станал е непълен след насрочването (някой е махнал снимката,
                // да речем): връща се в чернова, а причината отива в лога,
                // защото в този час няма екран, на който да се покаже.
                produkt.Status = ProductStatus.Draft;
                produkt.ScheduledFor = null;

                _logger.LogWarning(
                    "Насроченият продукт {Ime} ({Id}) се върна в чернова: {Lipsi}",
                    produkt.Name,
                    produkt.Id,
                    string.Join("; ", lipsi.Select(lipsa => lipsa.Message)));
            }
            else
            {
                // Същият път като `/publish`: `PublishedAt` е мигът на
                // ПУБЛИКУВАНЕТО, не на насрочването, и се пази от първия път.
                produkt.Status = ProductStatus.Published;
                produkt.PublishedAt ??= _chasovnik.Now;
                produkt.ScheduledFor = null;
                publikuvani++;
            }

            await _context.SaveChangesAsync(cancellationToken);
        }

        return publikuvani;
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

    /// <summary>
    /// Пълният набор от заявката (Р229): `null` значи „само основната“, а
    /// подаденият списък се дедупликира (като при таговете) и основната влиза
    /// винаги — инвариантът „основната е сред връзките“ се осигурява и тук,
    /// не само във валидатора. Основната е първа, после редът на списъка.
    /// </summary>
    private static List<Guid> Nabor(Guid osnovna, IReadOnlyList<Guid>? spisak)
    {
        var nabor = new List<Guid> { osnovna };

        foreach (var id in spisak ?? [])
        {
            if (!nabor.Contains(id))
            {
                nabor.Add(id);
            }
        }

        return nabor;
    }

    private async Task<(string Kod, string Greshka)?> ProveriVrazkiteAsync(
        IReadOnlyCollection<Guid> categoryIds,
        Guid brandId,
        IReadOnlyCollection<Guid> brandIds,
        Guid? seriesId,
        IReadOnlyList<Guid>? tagIds,
        CancellationToken cancellationToken)
    {
        // Наборите идват дедупликирани от `Nabor`: всяко ид от тях минава
        // същата проверка като някогашната единствена категория и марка, със
        // заварените кодове.
        var namereniKategorii = await _context.Categories
            .CountAsync(red => categoryIds.Contains(red.Id), cancellationToken);

        if (namereniKategorii != categoryIds.Count)
        {
            return ("category.not_found", "Избраната категория не съществува.");
        }

        var namereniMarki = await _context.Brands
            .CountAsync(red => brandIds.Contains(red.Id), cancellationToken);

        if (namereniMarki != brandIds.Count)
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
    /// Синхронизира връзките с категориите (Р229) по образеца на
    /// <see cref="ZadayTagoveAsync"/>: маха само свалените, добавя само
    /// новите. Наборът идва готов от <see cref="Nabor"/> — с основната вътре.
    /// Това е ЕДИНСТВЕНОТО място, което пише в `ProductCategories`.
    /// </summary>
    private async Task ZadayKategoriiAsync(
        Guid productId,
        IReadOnlyList<Guid> categoryIds,
        CancellationToken cancellationToken)
    {
        var sega = await _context.ProductCategories
            .Where(vrazka => vrazka.ProductId == productId)
            .ToListAsync(cancellationToken);

        var iskani = categoryIds.Distinct().ToHashSet();

        foreach (var vrazka in sega.Where(red => !iskani.Contains(red.CategoryId)))
        {
            _context.ProductCategories.Remove(vrazka);
        }

        var nalichni = sega.Select(red => red.CategoryId).ToHashSet();

        foreach (var kategoriya in iskani.Where(red => !nalichni.Contains(red)))
        {
            _context.ProductCategories.Add(new ProductCategory
            {
                ProductId = productId,
                CategoryId = kategoriya,
            });
        }
    }

    /// <summary>Същото за марките; единственото място, което пише в `ProductBrands`.</summary>
    private async Task ZadayMarkiAsync(
        Guid productId,
        IReadOnlyList<Guid> brandIds,
        CancellationToken cancellationToken)
    {
        var sega = await _context.ProductBrands
            .Where(vrazka => vrazka.ProductId == productId)
            .ToListAsync(cancellationToken);

        var iskani = brandIds.Distinct().ToHashSet();

        foreach (var vrazka in sega.Where(red => !iskani.Contains(red.BrandId)))
        {
            _context.ProductBrands.Remove(vrazka);
        }

        var nalichni = sega.Select(red => red.BrandId).ToHashSet();

        foreach (var marka in iskani.Where(red => !nalichni.Contains(red)))
        {
            _context.ProductBrands.Add(new ProductBrand
            {
                ProductId = productId,
                BrandId = marka,
            });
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
        Guid? bezVariant,
        CancellationToken cancellationToken)
    {
        var darzhiGo = await _context.ProductVariants
            .Where(red => red.Sku == sku && (bezVariant == null || red.Id != bezVariant))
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
                    .Where(variant => variant.IsActive && variant.TrackStock)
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
