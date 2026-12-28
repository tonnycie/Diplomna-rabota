using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Media;

namespace Pero.Application.Catalog;

public class ProductContentService : IProductContentService
{
    private readonly IPeroDbContext _context;
    private readonly ICategoryService _kategorii;
    private readonly BundleReader _bandali;

    public ProductContentService(
        IPeroDbContext context,
        ICategoryService kategorii,
        BundleReader bandali)
    {
        _context = context;
        _kategorii = kategorii;
        _bandali = bandali;
    }

    // --- Галерия ----------------------------------------------------------

    public async Task<Result<IReadOnlyList<ProductImageItem>>> ImagesAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<ProductImageItem>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        return Result<IReadOnlyList<ProductImageItem>>.Success(
            await GaleriyaAsync(productId, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<ProductImageItem>>> SetImagesAsync(
        Guid productId,
        ProductImagesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<ProductImageItem>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        var poiskani = request.Images;

        // Снимките трябва да са от библиотеката. Чужд ключ няма нарочно (виж
        // `ProductImage.MediaAssetId`), затова проверката е тук — инак
        // галерията би сочила към нищо и страницата би останала без
        // изображение, без някъде да се е оплакало.
        var idtaNaFaylove = poiskani.Select(red => red.MediaAssetId).Distinct().ToList();

        var namereni = await _context.MediaAssets
            .Where(zapis => idtaNaFaylove.Contains(zapis.Id)
                // PDF също е в библиотеката, но не е снимка (Р183).
                && zapis.Kind == MediaKind.Image)
            .CountAsync(cancellationToken);

        if (namereni != idtaNaFaylove.Count)
        {
            return Result<IReadOnlyList<ProductImageItem>>.Failure(
                "media.not_found", "Една от избраните снимки я няма в библиотеката.");
        }

        var sashtestvuvashti = await _context.ProductImages
            .Where(snimka => snimka.ProductId == productId)
            .ToListAsync(cancellationToken);

        var poId = sashtestvuvashti.ToDictionary(snimka => snimka.Id);

        // Подаден ред с чуждо ид не е липсващ ресурс на този адрес, а
        // стойност в тялото, която сочи накъде ли не — затова 400, както при
        // `media.not_found`.
        var chuzhdo = poiskani
            .Where(red => red.Id is { } id && !poId.ContainsKey(id))
            .Select(red => red.Id!.Value)
            .FirstOrDefault();

        if (chuzhdo != Guid.Empty)
        {
            return Result<IReadOnlyList<ProductImageItem>>.Failure(
                "product.image_not_found", "Един от редовете не е от галерията на този продукт.");
        }

        var ostavashti = poiskani
            .Where(red => red.Id != null)
            .Select(red => red.Id!.Value)
            .ToHashSet();

        var mahnati = sashtestvuvashti
            .Where(snimka => !ostavashti.Contains(snimka.Id))
            .Select(snimka => snimka.Id)
            .ToHashSet();

        if (mahnati.Count > 0)
        {
            // Вариант, който показва махнатата снимка, би останал да сочи към
            // изтрит ред. Тихото изчистване на избора му е промяна, която
            // никой не е поискал — затова отказ, който КАЗВА кои варианти го
            // ползват, за да ги оправи редакторът първо.
            var polzvat = await _context.ProductVariants
                .Where(variant => variant.ProductId == productId
                    && variant.ProductImageId != null
                    && mahnati.Contains(variant.ProductImageId.Value))
                .Select(variant => variant.Sku ?? variant.AxisKey)
                .ToListAsync(cancellationToken);

            if (polzvat.Count > 0)
            {
                return Result<IReadOnlyList<ProductImageItem>>.Failure(
                    "product.image_in_use",
                    $"Снимка от галерията се показва при {polzvat.Count} варианта."
                    + " Смени снимката им, преди да я махнеш.");
            }

            _context.ProductImages.RemoveRange(
                sashtestvuvashti.Where(snimka => mahnati.Contains(snimka.Id)));
        }

        // Редът в списъка е редът в галерията: подредбата се ПРЕСМЯТА от
        // позицията, не се подава. Подадено число би позволило две снимки с
        // един номер, а тогава „първата“ зависи от това кой ред е прочетен
        // пръв.
        for (var poziciya = 0; poziciya < poiskani.Count; poziciya++)
        {
            var red = poiskani[poziciya];
            var rolya = Rolya(red.Role);

            if (red.Id is { } id && poId.TryGetValue(id, out var snimka))
            {
                snimka.MediaAssetId = red.MediaAssetId;
                snimka.Role = rolya;
                snimka.AltText = Prazno(red.AltText);
                snimka.SortOrder = poziciya;

                continue;
            }

            _context.ProductImages.Add(new ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = productId,
                MediaAssetId = red.MediaAssetId,
                Role = rolya,
                AltText = Prazno(red.AltText),
                SortOrder = poziciya,
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<IReadOnlyList<ProductImageItem>>.Success(
            await GaleriyaAsync(productId, cancellationToken));
    }

    // --- 360° изглед --------------------------------------------------------

    public async Task<Result<IReadOnlyList<ProductSpinImageItem>>> SpinImagesAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<ProductSpinImageItem>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        return Result<IReadOnlyList<ProductSpinImageItem>>.Success(
            await KadriteAsync(productId, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<ProductSpinImageItem>>> SetSpinImagesAsync(
        Guid productId,
        ProductSpinImagesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<ProductSpinImageItem>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        var poiskani = request.Images;

        // Кадрите трябва да са от библиотеката и да са снимки — документ не
        // може да е кадър. Същата проверка като при галерията: чужд ключ няма
        // нарочно (виж `ProductImage.MediaAssetId`).
        var idtaNaFaylove = poiskani.Select(red => red.MediaAssetId).Distinct().ToList();

        var namereni = await _context.MediaAssets
            .Where(zapis => idtaNaFaylove.Contains(zapis.Id)
                && zapis.Kind == MediaKind.Image)
            .CountAsync(cancellationToken);

        if (namereni != idtaNaFaylove.Count)
        {
            return Result<IReadOnlyList<ProductSpinImageItem>>.Failure(
                "media.not_found", "Един от избраните кадри го няма в библиотеката.");
        }

        var sashtestvuvashti = await _context.ProductSpinImages
            .Where(kadar => kadar.ProductId == productId)
            .ToListAsync(cancellationToken);

        var poId = sashtestvuvashti.ToDictionary(kadar => kadar.Id);

        // Подаден ред с чуждо ид не е липсващ ресурс на този адрес, а
        // стойност в тялото, която сочи накъде ли не — затова 400, както при
        // галерията.
        var chuzhdo = poiskani
            .Where(red => red.Id is { } id && !poId.ContainsKey(id))
            .Select(red => red.Id!.Value)
            .FirstOrDefault();

        if (chuzhdo != Guid.Empty)
        {
            return Result<IReadOnlyList<ProductSpinImageItem>>.Failure(
                "product.spin_image_not_found",
                "Един от редовете не е от 360° галерията на този продукт.");
        }

        var ostavashti = poiskani
            .Where(red => red.Id != null)
            .Select(red => red.Id!.Value)
            .ToHashSet();

        // Вариантите не сочат към кадри, затова махането тук е без отказа
        // „ползва се от вариант“, който пази галерията. Празен списък маха
        // всичко: 360° изгледът е по избор.
        _context.ProductSpinImages.RemoveRange(
            sashtestvuvashti.Where(kadar => !ostavashti.Contains(kadar.Id)));

        // Редът в списъка е редът на въртене: подредбата се ПРЕСМЯТА от
        // позицията, не се подава — както при галерията.
        for (var poziciya = 0; poziciya < poiskani.Count; poziciya++)
        {
            var red = poiskani[poziciya];

            if (red.Id is { } id && poId.TryGetValue(id, out var kadar))
            {
                kadar.MediaAssetId = red.MediaAssetId;
                kadar.SortOrder = poziciya;

                continue;
            }

            _context.ProductSpinImages.Add(new ProductSpinImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = productId,
                MediaAssetId = red.MediaAssetId,
                SortOrder = poziciya,
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<IReadOnlyList<ProductSpinImageItem>>.Success(
            await KadriteAsync(productId, cancellationToken));
    }

    // --- Спецификации -----------------------------------------------------

    public async Task<Result<ProductSpecsResult>> SpecsAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .AsNoTracking()
            .Where(red => red.Id == productId)
            .Select(red => new { red.Id, red.CategoryId })
            .FirstOrDefaultAsync(cancellationToken);

        if (produkt is null)
        {
            return Result<ProductSpecsResult>.Failure("product.not_found", "Няма такъв продукт.");
        }

        // Наборът на категорията се пита ЕДНАЖ и от едно място: наследяването
        // (Р37) живее в услугата за категории и два пъти написано би се
        // разминало при първата поправка.
        var nabor = await _kategorii.GetAttributesAsync(produkt.CategoryId, cancellationToken);

        List<Guid> vNabora = nabor.Succeeded && nabor.Value is { } spisak
            ? spisak.Attributes.Select(filtar => filtar.AttributeId).ToList()
            : [];

        var stoynosti = await _context.ProductAttributeValues
            .AsNoTracking()
            .Where(svoystvo => svoystvo.ProductId == productId)
            .Select(svoystvo => new
            {
                svoystvo.AttributeId,
                svoystvo.AttributeValueId,
                svoystvo.RawValue,
                ValueName = svoystvo.AttributeValue == null ? null : svoystvo.AttributeValue.Name,
                ShortLabel = svoystvo.AttributeValue == null
                    ? null
                    : svoystvo.AttributeValue.ShortLabel,
                SwatchHex = svoystvo.AttributeValue == null
                    ? null
                    : svoystvo.AttributeValue.SwatchHex,
                SwatchHex2 = svoystvo.AttributeValue == null
                    ? null
                    : svoystvo.AttributeValue.SwatchHex2,
                ValueSortOrder = svoystvo.AttributeValue == null
                    ? 0
                    : svoystvo.AttributeValue.SortOrder,
                svoystvo.IsHighlight,
            })
            .ToListAsync(cancellationToken);

        // Атрибутите, които трябват: онези от набора плюс онези, по които
        // продуктът вече има стойност. Вторите може да са извън набора —
        // продуктът е преместен в друга категория, а стойността е останала.
        var idta = vNabora
            .Concat(stoynosti.Select(red => red.AttributeId))
            .Distinct()
            .ToList();

        var atributi = await _context.Attributes
            .AsNoTracking()
            .Where(atribut => idta.Contains(atribut.Id))
            .Select(atribut => new
            {
                atribut.Id,
                atribut.Name,
                atribut.Slug,
                atribut.InputKind,
                atribut.Unit,
                atribut.AttributeGroupId,
                GroupName = atribut.Group == null ? null : atribut.Group.Name,
                GroupSortOrder = atribut.Group == null ? int.MaxValue : atribut.Group.SortOrder,
                atribut.SortOrder,
            })
            .ToListAsync(cancellationToken);

        var poAtribut = stoynosti
            .GroupBy(red => red.AttributeId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => (IReadOnlyList<ProductSpecValue>)grupa
                    .OrderBy(red => red.ValueSortOrder)
                    .Select(red => new ProductSpecValue(
                        red.AttributeValueId,
                        red.ValueName,
                        red.ShortLabel,
                        red.SwatchHex,
                        red.SwatchHex2,
                        red.RawValue))
                    .ToList());

        // Акцентът е на АТРИБУТА за този продукт, а редовете са по стойност:
        // „материал: месинг и лак“ е едно свойство с две стойности и един
        // акцент. Затова питането е „поне един ред отметнат“, а записът
        // отбелязва всички редове на атрибута.
        var akcenti = stoynosti
            .Where(red => red.IsHighlight)
            .Select(red => red.AttributeId)
            .ToHashSet();

        var redoveNaNabora = vNabora.ToHashSet();

        var svoystva = atributi
            // Редът е редът на екрана: групите по своята подредба, после
            // атрибутите в групата. Останалите извън набора падат най-долу,
            // защото групата им е без подредба тук.
            .OrderBy(atribut => redoveNaNabora.Contains(atribut.Id) ? 0 : 1)
            .ThenBy(atribut => atribut.GroupSortOrder)
            .ThenBy(atribut => atribut.SortOrder)
            .ThenBy(atribut => atribut.Name)
            .Select(atribut => new ProductSpecItem(
                atribut.Id,
                atribut.Name,
                atribut.Slug,
                atribut.InputKind.ToString(),
                atribut.Unit,
                atribut.AttributeGroupId,
                atribut.GroupName,
                atribut.GroupSortOrder,
                atribut.SortOrder,
                redoveNaNabora.Contains(atribut.Id),
                akcenti.Contains(atribut.Id),
                poAtribut.GetValueOrDefault(atribut.Id) ?? []))
            .ToList();

        return Result<ProductSpecsResult>.Success(new ProductSpecsResult(
            productId,
            produkt.CategoryId,
            nabor.Value?.InheritedFromCategoryId,
            nabor.Value?.InheritedFromName,
            svoystva));
    }

    public async Task<Result<ProductSpecsResult>> SetSpecsAsync(
        Guid productId,
        ProductSpecsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductSpecsResult>.Failure("product.not_found", "Няма такъв продукт.");
        }

        var prechka = await ProveriSvoystvaAsync(request.Specs, cancellationToken);

        if (prechka is not null)
        {
            return Result<ProductSpecsResult>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        var sashtestvuvashti = await _context.ProductAttributeValues
            .Where(svoystvo => svoystvo.ProductId == productId)
            .ToListAsync(cancellationToken);

        // Разлика, не „изтрий всичко и напиши наново“: уникалният индекс е
        // върху (продукт, атрибут, стойност) и изтрит ред със същата тройка
        // като новопоявил се може да се сблъска в един запис, защото редът на
        // командите в партидата не е обещан. Същата поука като при филтрите
        // на категория в Етап 4.
        var poiskani = request.Specs
            .Select(red => (red.AttributeId, red.AttributeValueId))
            .ToHashSet();

        foreach (var red in sashtestvuvashti)
        {
            if (poiskani.Contains((red.AttributeId, red.AttributeValueId)))
            {
                var nov = request.Specs.First(iskan =>
                    iskan.AttributeId == red.AttributeId
                    && iskan.AttributeValueId == red.AttributeValueId);

                red.RawValue = Prazno(nov.RawValue);
                red.IsHighlight = nov.IsHighlight;

                continue;
            }

            _context.ProductAttributeValues.Remove(red);
        }

        var nalichni = sashtestvuvashti
            .Select(red => (red.AttributeId, red.AttributeValueId))
            .ToHashSet();

        foreach (var red in request.Specs)
        {
            if (nalichni.Contains((red.AttributeId, red.AttributeValueId)))
            {
                continue;
            }

            _context.ProductAttributeValues.Add(new ProductAttributeValue
            {
                Id = Guid.CreateVersion7(),
                ProductId = productId,
                AttributeId = red.AttributeId,
                AttributeValueId = red.AttributeValueId,
                RawValue = Prazno(red.RawValue),
                IsHighlight = red.IsHighlight,
            });

            nalichni.Add((red.AttributeId, red.AttributeValueId));
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await SpecsAsync(productId, cancellationToken);
    }

    // --- Съвместимост -----------------------------------------------------

    public async Task<Result<ProductCompatibilityResult>> CompatibilityAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductCompatibilityResult>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        return Result<ProductCompatibilityResult>.Success(
            await SavmestimiAsync(productId, cancellationToken));
    }

    public async Task<Result<ProductCompatibilityResult>> SetCompatibilityAsync(
        Guid productId,
        ProductCompatibilityRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductCompatibilityResult>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        var pasvaNa = request.FitsOn;
        var konsumativi = request.Consumables;

        if (pasvaNa.Contains(productId) || konsumativi.Contains(productId))
        {
            return Result<ProductCompatibilityResult>.Failure(
                "product.compatibility_invalid", "Продукт не е съвместим със себе си.");
        }

        var vDvata = pasvaNa.Intersect(konsumativi).ToList();

        if (vDvata.Count > 0)
        {
            // „Пълнителят пасва на писалката“ и „писалката пасва на
            // пълнителя“ наведнъж не значи нищо: посоката носи смисъла.
            return Result<ProductCompatibilityResult>.Failure(
                "product.compatibility_invalid",
                "Един и същ продукт е и в двата списъка. Посоката носи смисъла:"
                + " или този пасва на него, или той на този.");
        }

        var drugi = pasvaNa.Concat(konsumativi).Distinct().ToList();

        var namereni = await _context.Products
            .Where(red => drugi.Contains(red.Id))
            .CountAsync(cancellationToken);

        if (namereni != drugi.Count)
        {
            return Result<ProductCompatibilityResult>.Failure(
                "product.compatibility_invalid", "Един от посочените продукти го няма.");
        }

        var redove = await _context.ProductCompatibility
            .Where(vrazka => vrazka.ProductId == productId
                || vrazka.CompatibleWithProductId == productId)
            .ToListAsync(cancellationToken);

        // Съставен ключ: разлика, не изтриване и създаване наново. Същата
        // причина като при спецификациите и при филтрите на категория.
        Zameni(
            _context.ProductCompatibility,
            redove.Where(vrazka => vrazka.ProductId == productId).ToList(),
            pasvaNa,
            vrazka => vrazka.CompatibleWithProductId,
            drug => new ProductCompatibility
            {
                ProductId = productId,
                CompatibleWithProductId = drug,
            },
            (vrazka, poziciya) => vrazka.SortOrder = poziciya);

        Zameni(
            _context.ProductCompatibility,
            redove.Where(vrazka => vrazka.CompatibleWithProductId == productId).ToList(),
            konsumativi,
            vrazka => vrazka.ProductId,
            drug => new ProductCompatibility
            {
                ProductId = drug,
                CompatibleWithProductId = productId,
            },
            (vrazka, poziciya) => vrazka.SortOrder = poziciya);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ProductCompatibilityResult>.Success(
            await SavmestimiAsync(productId, cancellationToken));
    }

    // --- Свързани продукти --------------------------------------------------

    public async Task<Result<ProductLinksResult>> LinksAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductLinksResult>.Failure("product.not_found", "Няма такъв продукт.");
        }

        return Result<ProductLinksResult>.Success(
            await VrazkiteAsync(productId, cancellationToken));
    }

    public async Task<Result<ProductLinksResult>> SetLinksAsync(
        Guid productId,
        ProductLinksRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductLinksResult>.Failure("product.not_found", "Няма такъв продукт.");
        }

        // Един продукт може да е и в двата списъка (Р212), затова тук няма отказ,
        // какъвто има при съвместимостта.
        var drugi = request.Upsells.Concat(request.Complements).Distinct().ToList();

        if (drugi.Contains(productId))
        {
            return Result<ProductLinksResult>.Failure(
                "product.links_invalid", "Продукт не може да сочи към себе си.");
        }

        var namereni = await _context.Products
            .Where(red => drugi.Contains(red.Id))
            .CountAsync(cancellationToken);

        if (namereni != drugi.Count)
        {
            return Result<ProductLinksResult>.Failure(
                "product.links_invalid", "Един от посочените продукти го няма.");
        }

        var redove = await _context.ProductLinks
            .Where(vrazka => vrazka.ProductId == productId)
            .ToListAsync(cancellationToken);

        foreach (var (vid, poiskani) in new[]
        {
            (ProductLinkKind.Upsell, request.Upsells),
            (ProductLinkKind.Complement, request.Complements),
        })
        {
            Zameni(
                _context.ProductLinks,
                redove.Where(vrazka => vrazka.Kind == vid).ToList(),
                poiskani,
                vrazka => vrazka.LinkedProductId,
                drug => new ProductLink { ProductId = productId, LinkedProductId = drug, Kind = vid },
                (vrazka, poziciya) => vrazka.SortOrder = poziciya);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ProductLinksResult>.Success(
            await VrazkiteAsync(productId, cancellationToken));
    }

    // --- Често купувани заедно ---------------------------------------------

    public async Task<Result<IReadOnlyList<BundleDetail>>> BundlesAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<BundleDetail>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        return Result<IReadOnlyList<BundleDetail>>.Success(
            await ZakachenitEAsync(productId, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<BundleDetail>>> SetBundlesAsync(
        Guid productId,
        ProductBundlesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<BundleDetail>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        var poiskani = request.BundleIds;

        var namereni = await _context.Bundles
            .CountAsync(bandal => poiskani.Contains(bandal.Id), cancellationToken);

        if (namereni != poiskani.Distinct().Count())
        {
            // Стойност в тялото сочи към бъндъл, който го няма — 400, не
            // 404: ресурсът на този адрес (продуктът) си е на мястото.
            return Result<IReadOnlyList<BundleDetail>>.Failure(
                "bundle.not_found", "Един от посочените бъндъли го няма.");
        }

        // Бъндъл, който СЪДЪРЖА този продукт, не се закача към него (Р219):
        // „купи писалката заедно с нея самата“ не е предложение. Обратната
        // посока на същото правило пази `BundleService.UpdateAsync`.
        var sadarzhaGo = await _context.BundleItems
            .AnyAsync(
                red => poiskani.Contains(red.BundleId) && red.ProductId == productId,
                cancellationToken);

        if (sadarzhaGo)
        {
            return Result<IReadOnlyList<BundleDetail>>.Failure(
                "bundle.contains_product", "Бъндълът съдържа самия продукт.");
        }

        var redove = await _context.ProductBundles
            .Where(red => red.ProductId == productId)
            .ToListAsync(cancellationToken);

        // Разлика, не „изтрий и напиши наново“ — същата причина като при
        // съвместимостта: съставният ключ и необещаният ред на командите.
        Zameni(
            _context.ProductBundles,
            redove,
            poiskani,
            red => red.BundleId,
            bandal => new ProductBundle { ProductId = productId, BundleId = bandal },
            (red, poziciya) => red.SortOrder = poziciya);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<IReadOnlyList<BundleDetail>>.Success(
            await ZakachenitEAsync(productId, cancellationToken));
    }

    // --- Вариации (Р221, Р222) ---------------------------------------------

    public async Task<Result<ProductVariationsResult>> VariationsAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductVariationsResult>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        return Result<ProductVariationsResult>.Success(
            await ChlenoveteAsync(productId, cancellationToken));
    }

    public async Task<Result<ProductVariationsResult>> SetVariationsAsync(
        Guid productId,
        ProductVariationsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductVariationsResult>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        var poiskani = request.MemberIds;

        // Семантиката е „групата на {id} вече се състои точно от тези
        // продукти“ — без самия продукт не се знае дали той напуска, или е
        // забравен. Напускането се казва със списък само от самия продукт.
        if (!VariantGroupRules.SadarzhaSamiyaProdukt(poiskani, productId))
        {
            return Result<ProductVariationsResult>.Failure(
                "product.variations_invalid", "Списъкът трябва да съдържа и самия продукт.");
        }

        var namereni = await _context.Products
            .CountAsync(red => poiskani.Contains(red.Id), cancellationToken);

        if (namereni != poiskani.Count)
        {
            return Result<ProductVariationsResult>.Failure(
                "product.variations_invalid", "Един от посочените продукти го няма.");
        }

        // Членствата на поисканите продукти: виждат се и чуждата група
        // (конфликтът), и собствената (за разликовия запис).
        var chlenstva = await _context.VariantGroupMembers
            .Where(chlen => poiskani.Contains(chlen.ProductId))
            .ToListAsync(cancellationToken);

        Guid? moyataGrupa = chlenstva
            .Find(chlen => chlen.ProductId == productId)?.VariantGroupId;

        // Продукт от ДРУГА група е отказ, не тихо сливане (И7): собственикът
        // първо го маха оттам. Продукти от същата група са си наред.
        var chuzhd = chlenstva.Find(chlen =>
            chlen.ProductId != productId
            && (moyataGrupa is null || chlen.VariantGroupId != moyataGrupa));

        if (chuzhd is not null)
        {
            return await KonfliktAsync(chuzhd.ProductId, cancellationToken);
        }

        if (poiskani.Count == 1)
        {
            // Напускане. Без група то е празен запис: нищо не се пише.
            if (moyataGrupa is { } grupata)
            {
                var vsichki = await _context.VariantGroupMembers
                    .Where(chlen => chlen.VariantGroupId == grupata)
                    .OrderBy(chlen => chlen.SortOrder)
                    .ToListAsync(cancellationToken);

                _context.VariantGroupMembers.RemoveRange(
                    vsichki.Where(chlen => chlen.ProductId == productId));

                var ostanali = vsichki
                    .Where(chlen => chlen.ProductId != productId)
                    .ToList();

                RazpusniIliPrenomerirai(grupata, ostanali);
            }
        }
        else if (moyataGrupa is null)
        {
            // Нова група. Ид-то е тук, а не от базата: членовете го искат
            // веднага, а записът е един, най-отдолу.
            var grupa = new VariantGroup { Id = Guid.CreateVersion7() };

            _context.VariantGroups.Add(grupa);

            for (var poziciya = 0; poziciya < poiskani.Count; poziciya++)
            {
                _context.VariantGroupMembers.Add(new VariantGroupMember
                {
                    VariantGroupId = grupa.Id,
                    ProductId = poiskani[poziciya],
                    SortOrder = poziciya,
                });
            }
        }
        else
        {
            // Разликов запис (по подхода на „Zameni“): липсващ ред се трие —
            // изпадналият остава БЕЗ група — нов се добавя, редът се
            // пренарежда. Повторният идентичен запис не променя нищо.
            var grupata = moyataGrupa.Value;

            var nalichni = await _context.VariantGroupMembers
                .Where(chlen => chlen.VariantGroupId == grupata)
                .ToListAsync(cancellationToken);

            Zameni(
                _context.VariantGroupMembers,
                nalichni,
                poiskani,
                chlen => chlen.ProductId,
                drug => new VariantGroupMember { VariantGroupId = grupata, ProductId = drug },
                (chlen, poziciya) => chlen.SortOrder = poziciya);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Уникалният индекс по `ProductId` е опората при едновременни
            // заявки (Р222): изпреварилата е записала продукта в друга група
            // и проверката горе не е могла да го види. Същият учтив отказ,
            // не 500 — диагнозата пита базата наново кой е зает.
            var zaet = await _context.VariantGroupMembers
                .AsNoTracking()
                .Where(chlen => poiskani.Contains(chlen.ProductId)
                    && chlen.ProductId != productId
                    && (moyataGrupa == null || chlen.VariantGroupId != moyataGrupa))
                .Select(chlen => (Guid?)chlen.ProductId)
                .FirstOrDefaultAsync(cancellationToken);

            return zaet is { } produkt
                ? await KonfliktAsync(produkt, cancellationToken)
                : Result<ProductVariationsResult>.Failure(
                    "product.variations_conflict",
                    "Продукт от списъка вече е във вариации на друг продукт."
                    + " Първо го махни оттам.");
        }

        return Result<ProductVariationsResult>.Success(
            await ChlenoveteAsync(productId, cancellationToken));
    }

    /// <summary>
    /// Групата СЛЕД прилагането: под два члена се разпуска — редовете ѝ и
    /// самата тя (Р222), а жива група се преномерира плътно, за да няма
    /// дупки в реда след напускане.
    /// </summary>
    private void RazpusniIliPrenomerirai(Guid grupaId, List<VariantGroupMember> ostanali)
    {
        if (!VariantGroupRules.ZhivaGrupa(ostanali.Count))
        {
            _context.VariantGroupMembers.RemoveRange(ostanali);
            _context.VariantGroups.Remove(new VariantGroup { Id = grupaId });

            return;
        }

        for (var poziciya = 0; poziciya < ostanali.Count; poziciya++)
        {
            ostanali[poziciya].SortOrder = poziciya;
        }
    }

    private async Task<Result<ProductVariationsResult>> KonfliktAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var ime = await _context.Products
            .AsNoTracking()
            .Where(red => red.Id == productId)
            .Select(red => red.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return Result<ProductVariationsResult>.Failure(
            "product.variations_conflict",
            $"„{ime}“ вече е във вариации на друг продукт. Първо го махни оттам.");
    }

    private async Task<ProductVariationsResult> ChlenoveteAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var grupaId = await _context.VariantGroupMembers
            .AsNoTracking()
            .Where(chlen => chlen.ProductId == productId)
            .Select(chlen => (Guid?)chlen.VariantGroupId)
            .FirstOrDefaultAsync(cancellationToken);

        // Продукт без група връща списък само със себе си: табът пак има
        // какво да покаже, а записът „само себе си“ е и напускането.
        List<(Guid Id, int SortOrder)> redove = grupaId is null
            ? [(productId, 0)]
            : (await _context.VariantGroupMembers
                .AsNoTracking()
                .Where(chlen => chlen.VariantGroupId == grupaId)
                .OrderBy(chlen => chlen.SortOrder)
                .ThenBy(chlen => chlen.ProductId)
                .Select(chlen => new { chlen.ProductId, chlen.SortOrder })
                .ToListAsync(cancellationToken))
                .Select(chlen => (Id: chlen.ProductId, chlen.SortOrder))
                .ToList();

        var danni = await DanniZaProduktiAsync(
            redove.Select(red => red.Id).ToList(), cancellationToken);

        return new ProductVariationsResult(Podredi(redove, danni));
    }

    private async Task<IReadOnlyList<BundleDetail>> ZakachenitEAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var redove = await _context.ProductBundles
            .AsNoTracking()
            .Where(red => red.ProductId == productId)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.BundleId)
            .Select(red => red.BundleId)
            .ToListAsync(cancellationToken);

        var detaili = (await _bandali.DetailiAsync(redove, cancellationToken))
            .ToDictionary(bandal => bandal.Id);

        // Редът на закачане, не редът на четене: табът показва списъка така,
        // както собственикът го е наредил.
        return redove
            .Where(detaili.ContainsKey)
            .Select(id => detaili[id])
            .ToList();
    }

    private async Task<ProductLinksResult> VrazkiteAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var vrazki = await _context.ProductLinks
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == productId)
            .OrderBy(vrazka => vrazka.SortOrder)
            // Копието стои на мястото на оригинала си (Р180), тоест със същото число.
            // Без втори ключ двете биха се разменяли от четене на четене.
            .ThenBy(vrazka => vrazka.LinkedProduct!.Number)
            .Select(vrazka => new { vrazka.Kind, vrazka.LinkedProductId, vrazka.SortOrder })
            .ToListAsync(cancellationToken);

        var danni = await DanniZaProduktiAsync(
            vrazki.Select(vrazka => vrazka.LinkedProductId).Distinct().ToList(), cancellationToken);

        IReadOnlyList<CompatibleProductItem> Spisak(ProductLinkKind vid) => Podredi(
            vrazki
                .Where(vrazka => vrazka.Kind == vid)
                .Select(vrazka => (vrazka.LinkedProductId, vrazka.SortOrder))
                .ToList(),
            danni);

        return new ProductLinksResult(
            Spisak(ProductLinkKind.Upsell), Spisak(ProductLinkKind.Complement));
    }

    // --- Помощници --------------------------------------------------------

    /// <summary>
    /// Разликата между наличните редове и поисканите ид-та, с подредба по
    /// реда в списъка. Общо за двете посоки на съвместимостта и за двата вида
    /// връзки, защото разминаване между тях значи списък, който се подрежда на
    /// едното място и не на другото.
    /// </summary>
    private static void Zameni<TVrazka>(
        DbSet<TVrazka> tablica,
        List<TVrazka> nalichni,
        IReadOnlyList<Guid> poiskani,
        Func<TVrazka, Guid> drugata,
        Func<Guid, TVrazka> nov,
        Action<TVrazka, int> naMyasto)
        where TVrazka : class
    {
        var ostavat = poiskani.ToHashSet();

        foreach (var vrazka in nalichni.Where(red => !ostavat.Contains(drugata(red))))
        {
            tablica.Remove(vrazka);
        }

        for (var poziciya = 0; poziciya < poiskani.Count; poziciya++)
        {
            var veche = nalichni.Find(red => drugata(red) == poiskani[poziciya]);

            if (veche is not null)
            {
                naMyasto(veche, poziciya);

                continue;
            }

            var red = nov(poiskani[poziciya]);

            naMyasto(red, poziciya);

            tablica.Add(red);
        }
    }

    private async Task<(string Kod, string Greshka)?> ProveriSvoystvaAsync(
        IReadOnlyList<ProductSpecInput> svoystva,
        CancellationToken cancellationToken)
    {
        if (svoystva.Count == 0)
        {
            return null;
        }

        var idta = svoystva.Select(red => red.AttributeId).Distinct().ToList();

        var atributi = await _context.Attributes
            .AsNoTracking()
            .Where(atribut => idta.Contains(atribut.Id))
            .Select(atribut => new { atribut.Id, atribut.Name, atribut.InputKind })
            .ToListAsync(cancellationToken);

        if (atributi.Count != idta.Count)
        {
            return ("attribute.not_found", "Един от посочените атрибути го няма.");
        }

        var stoynosti = svoystva
            .Where(red => red.AttributeValueId != null)
            .Select(red => red.AttributeValueId!.Value)
            .Distinct()
            .ToList();

        var namereni = await _context.AttributeValues
            .AsNoTracking()
            .Where(stoynost => stoynosti.Contains(stoynost.Id))
            .Select(stoynost => new { stoynost.Id, stoynost.AttributeId })
            .ToListAsync(cancellationToken);

        if (namereni.Count != stoynosti.Count)
        {
            return ("attribute_value.not_found", "Една от посочените стойности я няма.");
        }

        foreach (var atribut in atributi)
        {
            var moite = svoystva.Where(red => red.AttributeId == atribut.Id).ToList();
            var rechnikov = AttributeRules.AllowsValues(atribut.InputKind);

            foreach (var red in moite)
            {
                // Точно едната от двете колони (Р43). Проверката е и във
                // валидатора, за да стане грешка по поле, и в базата — тук е
                // трети път, защото услугата се вика и от сеитбата, където
                // валидатор няма.
                if ((red.AttributeValueId is null) == string.IsNullOrWhiteSpace(red.RawValue))
                {
                    return ("product.spec_invalid",
                        $"„{atribut.Name}“ иска точно едно: стойност от речника или текст.");
                }

                if (rechnikov && red.AttributeValueId is null)
                {
                    return ("product.spec_invalid",
                        $"„{atribut.Name}“ приема стойност от речника си, не свободен текст.");
                }

                if (!rechnikov && red.AttributeValueId is not null)
                {
                    return ("product.spec_invalid",
                        $"„{atribut.Name}“ няма речник от стойности.");
                }

                if (red.AttributeValueId is { } stoynost
                    && namereni.Find(nameren => nameren.Id == stoynost) is { } nameren
                    && nameren.AttributeId != atribut.Id)
                {
                    return ("attribute_value.not_found",
                        $"Стойност от друг атрибут при „{atribut.Name}“.");
                }
            }

            // Множественият избор е единственият вид с няколко стойности.
            // „Дебелина на перото: EF и M“ не е свойство на един продукт —
            // това са два варианта.
            if (moite.Count > 1 && atribut.InputKind != AttributeInputKind.MultiSelect)
            {
                return ("product.spec_invalid",
                    $"„{atribut.Name}“ приема една стойност, а са подадени {moite.Count}.");
            }

            if (atribut.InputKind == AttributeInputKind.Number
                && moite.Find(red => !Chislo(red.RawValue)) is not null)
            {
                // Единицата е на атрибута (Р36), затова тук стои „139“, не
                // „139 мм“. Инак сортиране и лента „от–до“ в Етап 7 са
                // невъзможни върху тази колона.
                return ("product.spec_invalid",
                    $"„{atribut.Name}“ иска число без мерна единица.");
            }

            if (atribut.InputKind == AttributeInputKind.Boolean
                && moite.Find(red => !DaIliNe(red.RawValue)) is not null)
            {
                return ("product.spec_invalid", $"„{atribut.Name}“ иска „true“ или „false“.");
            }
        }

        return null;
    }

    private async Task<IReadOnlyList<ProductImageItem>> GaleriyaAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var snimki = await _context.ProductImages
            .AsNoTracking()
            .Where(snimka => snimka.ProductId == productId)
            .OrderBy(snimka => snimka.SortOrder)
            .ThenBy(snimka => snimka.Id)
            .Select(snimka => new
            {
                snimka.Id,
                snimka.MediaAssetId,
                snimka.SortOrder,
                snimka.Role,
                snimka.AltText,
            })
            .ToListAsync(cancellationToken);

        // Данните на файловете — с ЕДНА заявка за цялата галерия. Подзаявка
        // на ред значи шест заявки за шест снимки, а проучването иска
        // минимум шест.
        var idtaNaFaylove = snimki.Select(snimka => snimka.MediaAssetId).Distinct().ToList();

        var faylove = await _context.MediaAssets
            .AsNoTracking()
            .Where(zapis => idtaNaFaylove.Contains(zapis.Id))
            .Select(zapis => new
            {
                zapis.Id,
                zapis.AltText,
                zapis.Title,
                zapis.OriginalFileName,
                zapis.Width,
                zapis.Height,
                ImaMiniatyura = zapis.Renditions.Any(
                    versiya => versiya.Variant == MediaVariants.Thumb),
            })
            .ToListAsync(cancellationToken);

        var poFayl = faylove.ToDictionary(zapis => zapis.Id);

        // Вариантите, които показват дадена снимка — с ЕДНА заявка, не по
        // една на ред.
        var poSnimka = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.ProductId == productId && variant.ProductImageId != null)
            .Select(variant => new { Snimka = variant.ProductImageId!.Value, variant.Id })
            .ToListAsync(cancellationToken);

        var varianti = poSnimka
            .GroupBy(red => red.Snimka)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => (IReadOnlyList<Guid>)grupa.Select(red => red.Id).ToList());

        return snimki
            .Select(snimka =>
            {
                var fayl = poFayl.GetValueOrDefault(snimka.MediaAssetId);

                return new ProductImageItem(
                    snimka.Id,
                    snimka.MediaAssetId,
                    snimka.SortOrder,
                    snimka.Role?.ToString(),
                    snimka.AltText,
                    fayl?.AltText,
                    MediaUrls.Za(snimka.MediaAssetId),
                    fayl?.ImaMiniatyura == true
                        ? MediaUrls.Za(snimka.MediaAssetId, MediaVariants.Thumb)
                        : null,
                    fayl?.Width ?? 0,
                    fayl?.Height ?? 0,
                    varianti.GetValueOrDefault(snimka.Id) ?? [],
                    fayl?.Title ?? fayl?.OriginalFileName ?? string.Empty);
            })
            .ToList();
    }

    /// <summary>
    /// Кадрите на 360° галерията, с данните на файловете с ЕДНА заявка — по
    /// образеца на <see cref="GaleriyaAsync"/>: подзаявка на ред значи
    /// двайсет и четири заявки за едно завъртане.
    /// </summary>
    private async Task<IReadOnlyList<ProductSpinImageItem>> KadriteAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var kadri = await _context.ProductSpinImages
            .AsNoTracking()
            .Where(kadar => kadar.ProductId == productId)
            .OrderBy(kadar => kadar.SortOrder)
            .ThenBy(kadar => kadar.Id)
            .Select(kadar => new { kadar.Id, kadar.MediaAssetId, kadar.SortOrder })
            .ToListAsync(cancellationToken);

        var idtaNaFaylove = kadri.Select(kadar => kadar.MediaAssetId).Distinct().ToList();

        var faylove = await _context.MediaAssets
            .AsNoTracking()
            .Where(zapis => idtaNaFaylove.Contains(zapis.Id))
            .Select(zapis => new
            {
                zapis.Id,
                zapis.Title,
                zapis.OriginalFileName,
                zapis.Width,
                zapis.Height,
                ImaMiniatyura = zapis.Renditions.Any(
                    versiya => versiya.Variant == MediaVariants.Thumb),
            })
            .ToListAsync(cancellationToken);

        var poFayl = faylove.ToDictionary(zapis => zapis.Id);

        return kadri
            .Select(kadar =>
            {
                var fayl = poFayl.GetValueOrDefault(kadar.MediaAssetId);

                return new ProductSpinImageItem(
                    kadar.Id,
                    kadar.MediaAssetId,
                    kadar.SortOrder,
                    MediaUrls.Za(kadar.MediaAssetId),
                    fayl?.ImaMiniatyura == true
                        ? MediaUrls.Za(kadar.MediaAssetId, MediaVariants.Thumb)
                        : null,
                    fayl?.Width ?? 0,
                    fayl?.Height ?? 0,
                    fayl?.Title ?? fayl?.OriginalFileName ?? string.Empty);
            })
            .ToList();
    }

    private async Task<ProductCompatibilityResult> SavmestimiAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var vrazki = await _context.ProductCompatibility
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == productId
                || vrazka.CompatibleWithProductId == productId)
            .Select(vrazka => new
            {
                vrazka.ProductId,
                vrazka.CompatibleWithProductId,
                vrazka.SortOrder,
            })
            .ToListAsync(cancellationToken);

        var pasvaNa = vrazki
            .Where(vrazka => vrazka.ProductId == productId)
            .OrderBy(vrazka => vrazka.SortOrder)
            .Select(vrazka => (Id: vrazka.CompatibleWithProductId, vrazka.SortOrder))
            .ToList();

        var konsumativi = vrazki
            .Where(vrazka => vrazka.CompatibleWithProductId == productId)
            .OrderBy(vrazka => vrazka.SortOrder)
            .Select(vrazka => (Id: vrazka.ProductId, vrazka.SortOrder))
            .ToList();

        var danni = await DanniZaProduktiAsync(
            pasvaNa.Select(red => red.Id).Concat(konsumativi.Select(red => red.Id)).ToList(),
            cancellationToken);

        return new ProductCompatibilityResult(
            Podredi(pasvaNa, danni),
            Podredi(konsumativi, danni));
    }

    private static IReadOnlyList<CompatibleProductItem> Podredi(
        List<(Guid Id, int SortOrder)> vrazki,
        Dictionary<Guid, CompatibleProductItem> danni) =>
        vrazki
            .Where(vrazka => danni.ContainsKey(vrazka.Id))
            .Select(vrazka => danni[vrazka.Id] with { SortOrder = vrazka.SortOrder })
            .ToList();

    // Тялото е в `ProductCardData`: същата заявка пълни и редовете на
    // бъндъла (Р218), а две копия биха се разминали при първата промяна.
    private Task<Dictionary<Guid, CompatibleProductItem>> DanniZaProduktiAsync(
        List<Guid> idta,
        CancellationToken cancellationToken) =>
        ProductCardData.ZaProduktiAsync(_context, idta, cancellationToken);

    private static ProductImageRole? Rolya(string? stoynost) =>
        Enum.TryParse<ProductImageRole>(stoynost, ignoreCase: true, out var rolya)
            ? rolya
            : null;

    private static bool Chislo(string? stoynost) =>
        decimal.TryParse(
            stoynost,
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out _);

    private static bool DaIliNe(string? stoynost) =>
        string.Equals(stoynost, "true", StringComparison.OrdinalIgnoreCase)
        || string.Equals(stoynost, "false", StringComparison.OrdinalIgnoreCase);

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
