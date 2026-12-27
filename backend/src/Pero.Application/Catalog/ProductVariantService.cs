using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Stock;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.Application.Catalog;

public class ProductVariantService : IProductVariantService
{
    /// <summary>
    /// Таван на един пуск на матрицата. Не е технически лимит: три оси по
    /// четири стойности са 64 реда, които никой не поддържа на ръка, а една
    /// сбъркана отметка прави стотици. По-добре отказ с число, отколкото
    /// таблица, която редакторът трябва да чисти ред по ред.
    /// </summary>
    private const int MaxNaedno = 48;

    private readonly IPeroDbContext _context;
    private readonly StockLedger _kniga;
    private readonly IDateTime _chasovnik;
    private readonly ICurrentUser _potrebitel;
    private readonly ILogger<ProductVariantService> _logger;

    public ProductVariantService(
        IPeroDbContext context,
        StockLedger kniga,
        IDateTime chasovnik,
        ICurrentUser potrebitel,
        ILogger<ProductVariantService> logger)
    {
        _context = context;
        _kniga = kniga;
        _chasovnik = chasovnik;
        _potrebitel = potrebitel;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<ProductVariantItem>>> ListAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<IReadOnlyList<ProductVariantItem>>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        return Result<IReadOnlyList<ProductVariantItem>>.Success(
            await VariantiAsync(productId, cancellationToken));
    }

    public async Task<Result<ProductVariantItem>> CreateAsync(
        Guid productId,
        VariantCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<ProductVariantItem>.Failure("product.not_found", "Няма такъв продукт.");
        }

        var osi = request.Axes ?? [];
        var prechka = await ProveriOsiteAsync(osi, cancellationToken);

        if (prechka is not null)
        {
            return Result<ProductVariantItem>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        var podpis = VariantAxisKey.Build(
            osi.Select(os => (os.AttributeId, os.AttributeValueId)));

        if (await SachetanieEZaetoAsync(productId, podpis, null, cancellationToken))
        {
            return Result<ProductVariantItem>.Failure(
                "product.axis_combination_taken", ZaetoSachetanieSaobshtenie());
        }

        if (Prazno(request.Sku) is { } sku
            && await ZaetoSkuAsync(sku, null, cancellationToken) is { } zaetoSku)
        {
            return Result<ProductVariantItem>.Failure("product.sku_taken", zaetoSku);
        }

        if (await SnimkataNeEOtProduktaAsync(productId, request.ProductImageId, cancellationToken))
        {
            return Result<ProductVariantItem>.Failure(
                "product.image_not_found", ChuzhdaSnimkaSaobshtenie());
        }

        var id = Guid.CreateVersion7();

        var variant = new ProductVariant
        {
            Id = id,
            ProductId = productId,
            Sku = Prazno(request.Sku),
            AxisKey = podpis,
            Price = request.Price,
            SalePrice = request.SalePrice,
            SaleStartsAt = request.SaleStartsAt,
            SaleEndsAt = request.SaleEndsAt,
            Stock = request.Stock,
            LowStockThreshold = request.LowStockThreshold,
            ProductImageId = request.ProductImageId,
            PackSize = request.PackSize,
            IsActive = request.IsActive,
            SortOrder = await SledvashtaPoziciyaAsync(productId, cancellationToken),
        };

        _context.ProductVariants.Add(variant);
        _kniga.DobaviNachalo(variant);

        foreach (var os in osi)
        {
            _context.ProductVariantValues.Add(new ProductVariantValue
            {
                ProductVariantId = id,
                AttributeId = os.AttributeId,
                AttributeValueId = os.AttributeValueId,
            });
        }

        ZapishiCena(variant);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            var otkaz = await DiagnozaAsync(greshka, productId, podpis, request.Sku, id,
                cancellationToken);

            if (otkaz is not null)
            {
                return Result<ProductVariantItem>.Failure(otkaz.Value.Kod, otkaz.Value.Greshka);
            }

            throw;
        }

        return await EdinAsync(id, cancellationToken);
    }

    public async Task<Result<ProductVariantItem>> UpdateAsync(
        Guid variantId,
        VariantUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        // Числото минава през книгата, а тя записва веднага (Р206). Транзакцията
        // държи двете заедно: отказ заради зает номер не оставя движение.
        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        // Първо заключването, после четенето: иначе вариантът в паметта е от
        // преди чужда промяна.
        var nivo = await _kniga.ZaklyuchiAsync(variantId, cancellationToken);
        var variant = await _context.ProductVariants
            .FirstOrDefaultAsync(red => red.Id == variantId, cancellationToken);

        if (nivo is null || variant is null)
        {
            return Result<ProductVariantItem>.Failure(
                "product_variant.not_found", "Няма такъв вариант.");
        }

        var podpis = variant.AxisKey;

        if (request.Axes is not null)
        {
            var prechka = await ProveriOsiteAsync(request.Axes, cancellationToken);

            if (prechka is not null)
            {
                return Result<ProductVariantItem>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
            }

            podpis = VariantAxisKey.Build(
                request.Axes.Select(os => (os.AttributeId, os.AttributeValueId)));

            if (podpis != variant.AxisKey
                && await SachetanieEZaetoAsync(
                    variant.ProductId, podpis, variantId, cancellationToken))
            {
                return Result<ProductVariantItem>.Failure(
                    "product.axis_combination_taken", ZaetoSachetanieSaobshtenie());
            }
        }

        if (Prazno(request.Sku) is { } sku
            && await ZaetoSkuAsync(sku, variantId, cancellationToken) is { } zaetoSku)
        {
            return Result<ProductVariantItem>.Failure("product.sku_taken", zaetoSku);
        }

        if (await SnimkataNeEOtProduktaAsync(
            variant.ProductId, request.ProductImageId, cancellationToken))
        {
            return Result<ProductVariantItem>.Failure(
                "product.image_not_found", ChuzhdaSnimkaSaobshtenie());
        }

        variant.Sku = Prazno(request.Sku);
        variant.AxisKey = podpis;
        variant.LowStockThreshold = request.LowStockThreshold;
        variant.ProductImageId = request.ProductImageId;
        variant.PackSize = request.PackSize;
        variant.IsActive = request.IsActive;

        if (request.SortOrder is { } poziciya)
        {
            variant.SortOrder = poziciya;
        }

        if (request.Axes is not null)
        {
            var sega = await _context.ProductVariantValues
                .Where(red => red.ProductVariantId == variantId)
                .ToListAsync(cancellationToken);

            foreach (var red in sega)
            {
                _context.ProductVariantValues.Remove(red);
            }

            foreach (var os in request.Axes)
            {
                _context.ProductVariantValues.Add(new ProductVariantValue
                {
                    ProductVariantId = variantId,
                    AttributeId = os.AttributeId,
                    AttributeValueId = os.AttributeValueId,
                });
            }
        }

        // Историята се пише само при ПРОМЯНА на цената или на периода ѝ (Р203):
        // инак всяко записване на наличност би сложило ред и правилото за 30
        // дни би гледало в шум.
        if (variant.SetPricing(
            request.Price,
            request.SalePrice,
            new SalePeriod(request.SaleStartsAt, request.SaleEndsAt)))
        {
            ZapishiCena(variant);
        }

        await _kniga.ZadayZaProdazhbaAsync(nivo, request.Stock, cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await tranzakciya.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            await tranzakciya.RollbackAsync(cancellationToken);

            var otkaz = await DiagnozaAsync(greshka, variant.ProductId, podpis, request.Sku,
                variantId, cancellationToken);

            if (otkaz is not null)
            {
                return Result<ProductVariantItem>.Failure(otkaz.Value.Kod, otkaz.Value.Greshka);
            }

            throw;
        }

        return await EdinAsync(variantId, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid variantId,
        CancellationToken cancellationToken = default)
    {
        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        await _kniga.ZaklyuchiAsync(variantId, cancellationToken);

        var variant = await _context.ProductVariants
            .FirstOrDefaultAsync(red => red.Id == variantId, cancellationToken);

        if (variant is null)
        {
            return Result<bool>.Failure("product_variant.not_found", "Няма такъв вариант.");
        }

        var ostavatDrugi = await _context.ProductVariants
            .AnyAsync(red => red.ProductId == variant.ProductId && red.Id != variantId,
                cancellationToken);

        if (!ostavatDrugi)
        {
            // Следствие от Р40: продукт без вариант няма цена, няма наличност
            // и не може да влезе в количка. Заместителят на изтриването е
            // изключване на варианта или изтриване на продукта.
            return Result<bool>.Failure(
                "product.variant_required",
                "Това е последният вариант. Продукт без вариант не може да се купи —"
                + " изключи варианта или изтрий продукта.");
        }

        // Заключен е отгоре: поръчка, която идва сега, чака и после не го намира.
        if (await _kniga.ImaIstoriyaAsync([variantId], cancellationToken))
        {
            return Result<bool>.Failure("product_variant.has_history", ImaIstoriyaSaobshtenie);
        }

        await _kniga.MahniNachalotoAsync([variantId], cancellationToken);
        _context.ProductVariants.Remove(variant);

        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<VariantGenerateResult>> GenerateAsync(
        Guid productId,
        VariantGenerateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Products.AnyAsync(red => red.Id == productId, cancellationToken))
        {
            return Result<VariantGenerateResult>.Failure(
                "product.not_found", "Няма такъв продукт.");
        }

        if (request.Axes.Count == 0 || request.Axes.Any(os => os.ValueIds.Count == 0))
        {
            return Result<VariantGenerateResult>.Failure(
                "product.axis_not_variant",
                "Всяка ос иска поне една избрана стойност.");
        }

        if (request.Axes.Count > VariantAxisKey.MaxAxes)
        {
            return Result<VariantGenerateResult>.Failure(
                "product.axis_not_variant",
                $"Най-много {VariantAxisKey.MaxAxes} оси. Повече значи стотици варианта.");
        }

        var ploski = request.Axes
            .SelectMany(os => os.ValueIds.Select(stoynost =>
                new VariantAxisInput(os.AttributeId, stoynost)))
            .ToList();

        var prechka = await ProveriOsiteAsync(ploski, cancellationToken, pozvoliPovtoreni: true);

        if (prechka is not null)
        {
            return Result<VariantGenerateResult>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        if (request.Axes.Select(os => os.AttributeId).Distinct().Count() != request.Axes.Count)
        {
            return Result<VariantGenerateResult>.Failure(
                "product.axis_not_variant", "Една ос е посочена два пъти.");
        }

        var brayRedove = request.Axes.Aggregate(
            1, (sbor, os) => sbor * os.ValueIds.Distinct().Count());

        if (brayRedove > MaxNaedno)
        {
            return Result<VariantGenerateResult>.Failure(
                "product.too_many_variants",
                $"Това съчетание прави {brayRedove} варианта, а таванът е {MaxNaedno}."
                + " Намали стойностите по някоя ос.");
        }

        var sashtestvuvashti = await _context.ProductVariants
            .Where(red => red.ProductId == productId)
            .ToListAsync(cancellationToken);

        var zaeti = sashtestvuvashti.Select(red => red.AxisKey).ToHashSet(StringComparer.Ordinal);

        // Продуктът е бил без оси: единственият му вариант е онзи, който
        // създаването слага (Р40). Матрицата го замества — продукт с оси не
        // може да има и „общ“ вариант без ос, защото той би се продавал като
        // отделен артикул без цвят и без перо.
        var prazen = sashtestvuvashti.Count == 1 && sashtestvuvashti[0].AxisKey.Length == 0
            ? sashtestvuvashti[0]
            : null;

        var cena = request.Price ?? prazen?.Price ?? 0m;

        // Следенето и статусът са от празния вариант: матрицата го разделя, не
        // прави нов продукт. Без следене старото му число не значи нищо.
        var sledi = prazen?.TrackStock ?? true;
        var status = prazen?.StockStatus ?? StockStatus.OutOfStock;
        var nalichnost = sledi ? request.Stock ?? prazen?.Stock ?? 0 : 0;
        var poziciya = sashtestvuvashti.Count == 0
            ? 0
            : sashtestvuvashti.Max(red => red.SortOrder) + 1;

        var sachetaniya = Sachetaniya(request.Axes);
        var sazdadeni = 0;
        var preskocheni = 0;
        var nomer = 1;

        foreach (var sachetanie in sachetaniya)
        {
            var podpis = VariantAxisKey.Build(
                sachetanie.Select(os => (os.AttributeId, os.AttributeValueId)));

            if (zaeti.Contains(podpis))
            {
                preskocheni++;

                continue;
            }

            var id = Guid.CreateVersion7();

            var variant = new ProductVariant
            {
                Id = id,
                ProductId = productId,
                Sku = Prazno(request.SkuPrefix) is { } osnova ? $"{osnova}-{nomer}" : null,
                AxisKey = podpis,
                Price = cena,
                Stock = nalichnost,
                TrackStock = sledi,
                StockStatus = status,
                IsActive = true,
                SortOrder = poziciya++,
            };

            _context.ProductVariants.Add(variant);
            _kniga.DobaviNachalo(variant);

            foreach (var os in sachetanie)
            {
                _context.ProductVariantValues.Add(new ProductVariantValue
                {
                    ProductVariantId = id,
                    AttributeId = os.AttributeId,
                    AttributeValueId = os.AttributeValueId,
                });
            }

            ZapishiCena(variant);

            zaeti.Add(podpis);
            sazdadeni++;
            nomer++;
        }

        var mahnatPrazen = 0;

        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        if (prazen is not null && sazdadeni > 0)
        {
            await _kniga.ZaklyuchiAsync(prazen.Id, cancellationToken);

            // Отказва се целият пуск. Останал до матрицата, старият вариант би се
            // продавал като отделен артикул без цвят и без перо.
            if (await _kniga.ImaIstoriyaAsync([prazen.Id], cancellationToken))
            {
                return Result<VariantGenerateResult>.Failure(
                    "product_variant.has_history", ImaIstoriyaSaobshtenie);
            }

            await _kniga.MahniNachalotoAsync([prazen.Id], cancellationToken);
            _context.ProductVariants.Remove(prazen);
            mahnatPrazen = 1;
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await tranzakciya.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            _logger.LogWarning(greshka, "Матрицата на продукт {ProductId} не се записа", productId);

            return Result<VariantGenerateResult>.Failure(
                "product.sku_taken",
                "Един от артикулните номера вече се ползва. Смени основата за номерата.");
        }

        var varianti = await VariantiAsync(productId, cancellationToken);

        return Result<VariantGenerateResult>.Success(
            new VariantGenerateResult(sazdadeni, preskocheni, mahnatPrazen, varianti));
    }

    public async Task<Result<bool>> ReorderAsync(
        Guid productId,
        VariantReorderRequest request,
        CancellationToken cancellationToken = default)
    {
        var varianti = await _context.ProductVariants
            .Where(red => red.ProductId == productId)
            .ToListAsync(cancellationToken);

        if (varianti.Count == 0)
        {
            return Result<bool>.Failure("product.not_found", "Няма такъв продукт.");
        }

        var poiskani = request.Ids;

        // Цялата подредба наведнъж, както при категориите и стойностите:
        // частична оставя два варианта с един номер.
        if (poiskani.Count != varianti.Count
            || poiskani.Distinct().Count() != poiskani.Count
            || poiskani.Any(id => varianti.All(variant => variant.Id != id)))
        {
            return Result<bool>.Failure(
                "product.variant_required",
                "Подредбата иска всички варианти на продукта, всеки по веднъж.");
        }

        for (var nomer = 0; nomer < poiskani.Count; nomer++)
        {
            var variant = varianti.First(red => red.Id == poiskani[nomer]);

            variant.SortOrder = nomer;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<IReadOnlyList<VariantPriceHistoryItem>>> PriceHistoryAsync(
        Guid variantId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.ProductVariants.AnyAsync(red => red.Id == variantId, cancellationToken))
        {
            return Result<IReadOnlyList<VariantPriceHistoryItem>>.Failure(
                "product_variant.not_found", "Няма такъв вариант.");
        }

        var redove = await _context.ProductPriceHistory
            .AsNoTracking()
            .Where(red => red.ProductVariantId == variantId)
            .OrderByDescending(red => red.ChangedAt)
            .Select(red => new VariantPriceHistoryItem(
                red.ChangedAt,
                red.Price,
                red.SalePrice,
                red.ChangedByUserId,
                red.SaleStartsAt,
                red.SaleEndsAt))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<VariantPriceHistoryItem>>.Success(redove);
    }

    // --- Помощници ------------------------------------------------------

    /// <summary>
    /// Декартовото произведение на осите. Редът е редът на осите в заявката:
    /// първата ос се мени най-бавно, значи таблицата излиза групирана по нея
    /// — както редакторът я е избрал.
    /// </summary>
    private static List<List<VariantAxisInput>> Sachetaniya(
        IReadOnlyList<VariantAxisSelection> osi)
    {
        var rezultat = new List<List<VariantAxisInput>> { new() };

        foreach (var os in osi)
        {
            var sledvashto = new List<List<VariantAxisInput>>();

            foreach (var dotuk in rezultat)
            {
                foreach (var stoynost in os.ValueIds.Distinct())
                {
                    var nov = new List<VariantAxisInput>(dotuk)
                    {
                        new(os.AttributeId, stoynost),
                    };

                    sledvashto.Add(nov);
                }
            }

            rezultat = sledvashto;
        }

        return rezultat;
    }

    private void ZapishiCena(ProductVariant variant)
    {
        // Append-only ред при всяка промяна на цена (Р45). Пише се от Етап 5,
        // чете се от Етап 8: зачертаната цена се показва само когато
        // редовната е най-ниската от последните 30 дни. Наваксване няма —
        // цената от миналия месец не може да се възстанови после.
        _context.ProductPriceHistory.Add(
            ProductPriceHistory.Of(variant, _chasovnik.Now, _potrebitel.UserId));
    }

    /// <summary>
    /// Снимката на варианта е ред от галерията на СЪЩИЯ продукт, не от
    /// библиотеката направо и не от чужда галерия. Чужд ключ няма (виж
    /// `ProductVariant.ProductImageId`), затова проверката е тук — инак
    /// витрината в Етап 8 би показала при варианта снимка на друг продукт,
    /// без някъде да се е оплакало.
    /// </summary>
    private async Task<bool> SnimkataNeEOtProduktaAsync(
        Guid productId,
        Guid? productImageId,
        CancellationToken cancellationToken)
    {
        if (productImageId is not { } snimka)
        {
            return false;
        }

        return !await _context.ProductImages.AnyAsync(
            red => red.Id == snimka && red.ProductId == productId,
            cancellationToken);
    }

    private static string ChuzhdaSnimkaSaobshtenie() =>
        "Избраната снимка не е от галерията на този продукт.";

    private async Task<(string Kod, string Greshka)?> ProveriOsiteAsync(
        IReadOnlyList<VariantAxisInput> osi,
        CancellationToken cancellationToken,
        bool pozvoliPovtoreni = false)
    {
        if (osi.Count == 0)
        {
            return null;
        }

        if (!pozvoliPovtoreni)
        {
            if (osi.Select(os => os.AttributeId).Distinct().Count() != osi.Count)
            {
                return ("product.axis_not_variant", "Една ос е посочена два пъти.");
            }

            if (osi.Count > VariantAxisKey.MaxAxes)
            {
                return ("product.axis_not_variant",
                    $"Най-много {VariantAxisKey.MaxAxes} оси на вариант.");
            }
        }

        var idta = osi.Select(os => os.AttributeId).Distinct().ToList();

        var atributi = await _context.Attributes
            .AsNoTracking()
            .Where(atribut => idta.Contains(atribut.Id))
            .Select(atribut => new { atribut.Id, atribut.Name, atribut.IsVariantAxis })
            .ToListAsync(cancellationToken);

        if (atributi.Count != idta.Count)
        {
            return ("attribute.not_found", "Един от посочените атрибути го няма.");
        }

        var neOs = atributi.Find(atribut => !atribut.IsVariantAxis);

        if (neOs is not null)
        {
            // Етап 4 реши кои атрибути могат да са оси; тук само се проверява.
            // Вариант по „материал“ (множествен избор) би значел артикул, който
            // е и месинг, и лак — тоест два продукта, не два варианта.
            return ("product.axis_not_variant",
                $"„{neOs.Name}“ не е отметнат като ос на вариант. Отметни го в атрибута.");
        }

        var stoynosti = osi.Select(os => os.AttributeValueId).Distinct().ToList();

        var namereni = await _context.AttributeValues
            .AsNoTracking()
            .Where(stoynost => stoynosti.Contains(stoynost.Id))
            .Select(stoynost => new { stoynost.Id, stoynost.AttributeId })
            .ToListAsync(cancellationToken);

        if (namereni.Count != stoynosti.Count)
        {
            return ("attribute_value.not_found", "Една от посочените стойности я няма.");
        }

        foreach (var os in osi)
        {
            var stoynost = namereni.Find(red => red.Id == os.AttributeValueId);

            if (stoynost is null || stoynost.AttributeId != os.AttributeId)
            {
                return ("attribute_value.not_found",
                    "Стойност от друг атрибут. Стойностите се избират от речника на оста.");
            }
        }

        return null;
    }

    private async Task<(string Kod, string Greshka)?> DiagnozaAsync(
        DbUpdateException greshka,
        Guid productId,
        string podpis,
        string? sku,
        Guid bezNego,
        CancellationToken cancellationToken)
    {
        // Положителна диагноза: пита се кое точно е заето, вместо да се чете
        // текстът на грешката от базата.
        if (await SachetanieEZaetoAsync(productId, podpis, bezNego, cancellationToken))
        {
            _logger.LogWarning(greshka, "Две едновременни заявки за съчетание {Podpis}", podpis);

            return ("product.axis_combination_taken", ZaetoSachetanieSaobshtenie());
        }

        if (Prazno(sku) is { } nomer
            && await ZaetoSkuAsync(nomer, bezNego, cancellationToken) is { } zaeto)
        {
            _logger.LogWarning(greshka, "Два артикула с номер {Sku}", nomer);

            return ("product.sku_taken", zaeto);
        }

        return null;
    }

    private Task<bool> SachetanieEZaetoAsync(
        Guid productId,
        string podpis,
        Guid? bezNego,
        CancellationToken cancellationToken) =>
        _context.ProductVariants.AnyAsync(
            red => red.ProductId == productId
                && red.AxisKey == podpis
                && (bezNego == null || red.Id != bezNego),
            cancellationToken);

    /// <summary>Защо номерът е зает, или `null`, когато е свободен.</summary>
    private async Task<string?> ZaetoSkuAsync(
        string sku,
        Guid? bezNego,
        CancellationToken cancellationToken)
    {
        var darzhiGo = await _context.ProductVariants
            .Where(red => red.Sku == sku && (bezNego == null || red.Id != bezNego))
            .Select(red => (ProductStatus?)red.Product!.Status)
            .FirstOrDefaultAsync(cancellationToken);

        return darzhiGo is { } sastoyanie ? SkuMessages.Taken(sku, sastoyanie) : null;
    }

    private async Task<int> SledvashtaPoziciyaAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var posledna = await _context.ProductVariants
            .Where(red => red.ProductId == productId)
            .MaxAsync(red => (int?)red.SortOrder, cancellationToken);

        return (posledna ?? -1) + 1;
    }

    private async Task<Result<ProductVariantItem>> EdinAsync(
        Guid variantId,
        CancellationToken cancellationToken)
    {
        var variant = await _context.ProductVariants
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == variantId, cancellationToken);

        if (variant is null)
        {
            return Result<ProductVariantItem>.Failure(
                "product_variant.not_found", "Няма такъв вариант.");
        }

        var osi = await OsiteAsync([variantId], cancellationToken);

        return Result<ProductVariantItem>.Success(
            Kakto(variant, osi.GetValueOrDefault(variantId) ?? []));
    }

    private async Task<IReadOnlyList<ProductVariantItem>> VariantiAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var varianti = await _context.ProductVariants
            .AsNoTracking()
            .Where(red => red.ProductId == productId)
            // Артикулният номер преди идентификатора: докато търговецът не е
            // пренареждал, `SortOrder` е нула за всички и редът в панела иначе
            // е случаен (Guid v7 растат по милисекунда, а наборът варианти се
            // записва в една и съща). Същата подредба има и витрината.
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.Sku)
            .ThenBy(red => red.Id)
            .ToListAsync(cancellationToken);

        var osi = await OsiteAsync(
            varianti.Select(variant => variant.Id).ToList(), cancellationToken);

        return varianti
            .Select(variant => Kakto(variant, osi.GetValueOrDefault(variant.Id) ?? []))
            .ToList();
    }

    /// <summary>
    /// Осите на изброените варианти — с ЕДНА заявка. По една на вариант прави
    /// дванайсет заявки за една таблица с дванайсет реда.
    /// </summary>
    private async Task<Dictionary<Guid, List<VariantAxisValue>>> OsiteAsync(
        IReadOnlyList<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        if (variantIds.Count == 0)
        {
            return [];
        }

        var redove = await _context.ProductVariantValues
            .AsNoTracking()
            .Where(red => variantIds.Contains(red.ProductVariantId))
            .Select(red => new
            {
                red.ProductVariantId,
                red.AttributeId,
                AttributeName = red.Attribute!.Name,
                AttributeSort = red.Attribute!.SortOrder,
                red.AttributeValueId,
                ValueName = red.AttributeValue!.Name,
                red.AttributeValue!.ShortLabel,
                red.AttributeValue!.SwatchHex,
                red.AttributeValue!.SwatchHex2,
                ValueSort = red.AttributeValue!.SortOrder,
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => red.ProductVariantId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .OrderBy(red => red.AttributeSort)
                    .ThenBy(red => red.ValueSort)
                    .Select(red => new VariantAxisValue(
                        red.AttributeId,
                        red.AttributeName,
                        red.AttributeValueId,
                        red.ValueName,
                        red.ShortLabel,
                        red.SwatchHex,
                        red.SwatchHex2))
                    .ToList());
    }

    private static ProductVariantItem Kakto(
        ProductVariant variant,
        IReadOnlyList<VariantAxisValue> osi) =>
        new(
            variant.Id,
            variant.ProductId,
            variant.Sku,
            variant.AxisKey,
            variant.Price,
            variant.SalePrice,
            variant.SaleStartsAt,
            variant.SaleEndsAt,
            StockAvailability.Pokazano(StockFacts.Of(variant)),
            variant.LowStockThreshold,
            variant.ProductImageId,
            variant.PackSize,
            variant.IsActive,
            variant.SortOrder,
            osi);

    private const string ImaIstoriyaSaobshtenie =
        "Вариантът има движения в склада. Изключи го, вместо да го триеш.";

    private static string ZaetoSachetanieSaobshtenie() =>
        "Вече има вариант с това съчетание. Едно съчетание — един артикул,"
        + " инак магазинът продава едно нещо под две имена и с две наличности.";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
