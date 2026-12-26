using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.Application.Stock;

/// <summary>
/// Складът: четене на наличностите и ръчните движения (Етап 13).
///
/// Движенията от поръчка НЕ минават оттук — те се пишат от `OrderService` и
/// `OrderAdminService`, вътре в техните транзакции. Тук са само онези, които
/// човек прави нарочно: корекция и отписване.
///
/// Разделението не е произволно. Движение от поръчка без поръчката е
/// безсмислено и обратно; извикване на отделна услуга би значело втора
/// транзакция, а втора транзакция значи наличност, свалена без поръчка, в
/// деня, в който първата падне.
/// </summary>
public class StockService : IStockService
{
    private readonly IPeroDbContext _context;
    private readonly ICurrentUser _tekusht;
    private readonly IAuditLog _dnevnik;
    private readonly IDateTime _clock;

    public StockService(
        IPeroDbContext context,
        ICurrentUser tekusht,
        IAuditLog dnevnik,
        IDateTime clock)
    {
        _context = context;
        _tekusht = tekusht;
        _dnevnik = dnevnik;
        _clock = clock;
    }

    public async Task<StockPage> ListAsync(
        StockFilters filtri,
        CancellationToken cancellationToken = default)
    {
        var zayavka =
            from variant in _context.ProductVariants.AsNoTracking()
            join produkt in _context.Products.AsNoTracking()
                on variant.ProductId equals produkt.Id

            // Продуктът в кошчето и изчерпаният не се продават и не се броят
            // (Р173, Р178). Книгата на движенията им обаче остава: тя обяснява
            // минали числа.
            where produkt.Status != ProductStatus.Trashed
                && produkt.Status != ProductStatus.Discontinued
            select new
            {
                variant.Id,
                variant.ProductId,
                ProduktIme = produkt.Name,
                ProduktSlug = produkt.Slug,
                variant.Sku,
                variant.Stock,
                variant.LowStockThreshold,
                variant.IsActive,
            };

        if (!string.IsNullOrWhiteSpace(filtri.Tarsene))
        {
            var tarsene = filtri.Tarsene.Trim();

            zayavka = zayavka.Where(red =>
                EF.Functions.Like(red.ProduktIme, $"%{tarsene}%")
                || (red.Sku != null && EF.Functions.Like(red.Sku, $"%{tarsene}%")));
        }

        // Двата филтъра се ПРЕСИЧАТ, не се обединяват: „под прага и изчерпан“
        // е изчерпан с праг, а не всичко от двете.
        if (filtri.SamoIzcherpani)
        {
            zayavka = zayavka.Where(red => red.Stock <= 0);
        }

        if (filtri.SamoPodPraga)
        {
            zayavka = zayavka.Where(red =>
                red.LowStockThreshold != null && red.Stock <= red.LowStockThreshold);
        }

        var obshto = await zayavka.CountAsync(cancellationToken);

        var stranica = Math.Max(filtri.Page, 1);
        var golemina = Math.Clamp(filtri.PageSize, 1, 200);

        var redove = await zayavka
            .OrderBy(red => red.Stock)
            .ThenBy(red => red.ProduktIme)
            .ThenBy(red => red.Sku)
            .Skip((stranica - 1) * golemina)
            .Take(golemina)
            .ToListAsync(cancellationToken);

        var etiketi = await VariantLabels.ZaVariantiteAsync(
            _context,
            redove.Select(red => red.Id).ToList(),
            cancellationToken);

        var izgledi = redove
            .Select(red =>
            {
                var fakti = new NalichnostFakti(red.Sku, red.Stock, red.LowStockThreshold);

                return new StockRow(
                    red.Id,
                    red.ProductId,
                    red.ProduktIme,
                    red.ProduktSlug,
                    etiketi.GetValueOrDefault(red.Id),
                    red.Sku,
                    red.Stock,
                    red.LowStockThreshold,
                    red.IsActive,
                    LowStock.PodPraga(fakti),
                    LowStock.Izcherpan(fakti),
                    LowStock.Speshnost(fakti));
            })
            .ToList();

        return new StockPage(izgledi, obshto, stranica, golemina);
    }

    public async Task<IReadOnlyList<StockMovementView>> MovementsAsync(
        Guid productVariantId,
        CancellationToken cancellationToken = default)
    {
        // Номерът на поръчката се взима с присъединяване, не с втора заявка на
        // ред: двайсет движения значат двайсет обиколки до базата.
        var redove =
            from dvizhenie in _context.StockMovements.AsNoTracking()
            where dvizhenie.ProductVariantId == productVariantId
            join porachka in _context.Orders.AsNoTracking()
                on dvizhenie.OrderId equals porachka.Id into porachki
            from porachka in porachki.DefaultIfEmpty()
            orderby dvizhenie.CreatedAt descending, dvizhenie.Id descending
            select new StockMovementView(
                dvizhenie.Id,
                dvizhenie.Kind,
                dvizhenie.Quantity,
                dvizhenie.StockAfter,
                dvizhenie.Reason,
                dvizhenie.OrderId,
                porachka != null ? porachka.Number : null,
                dvizhenie.UserEmail,
                dvizhenie.CreatedAt);

        return await redove.Take(200).ToListAsync(cancellationToken);
    }

    public Task<Result<StockRow>> AdjustAsync(
        Guid productVariantId,
        AdjustStockRequest request,
        CancellationToken cancellationToken = default) =>
        PrimeniAsync(
            productVariantId,
            nalichnost => StockMovementRules.SmetniKorekciya(
                nalichnost,
                request.NewStock,
                request.Reason),
            StockMovementKind.Adjustment,
            request.Reason,
            cancellationToken);

    public Task<Result<StockRow>> WriteOffAsync(
        Guid productVariantId,
        WriteOffStockRequest request,
        CancellationToken cancellationToken = default) =>
        PrimeniAsync(
            productVariantId,
            nalichnost => StockMovementRules.Smetni(new DvizhenieFakti(
                StockMovementKind.Writeoff,
                request.Quantity,
                nalichnost,
                request.Reason)),
            StockMovementKind.Writeoff,
            request.Reason,
            cancellationToken);

    public async Task<IReadOnlyList<LowStockRow>> LowStockAsync(
        CancellationToken cancellationToken = default)
    {
        // Изключените варианти не влизат: търговецът ги е спрял нарочно и
        // напомняне за тях е шум. Изчерпаните БЕЗ праг също не влизат —
        // вариант без праг не се следи (Р150). Продуктите в кошчето и
        // изчерпаните пропадат по същата причина като изключените (Р173, Р178);
        // оттук идва и дневното писмо.
        var redove = await (
            from variant in _context.ProductVariants.AsNoTracking()
            join produkt in _context.Products.AsNoTracking()
                on variant.ProductId equals produkt.Id
            where produkt.Status != ProductStatus.Trashed
                && produkt.Status != ProductStatus.Discontinued
                && variant.IsActive
                && variant.LowStockThreshold != null
                && variant.Stock <= variant.LowStockThreshold
            select new
            {
                variant.Id,
                produkt.Name,
                variant.Sku,
                variant.Stock,
                variant.LowStockThreshold,
            }).ToListAsync(cancellationToken);

        var etiketi = await VariantLabels.ZaVariantiteAsync(
            _context,
            redove.Select(red => red.Id).ToList(),
            cancellationToken);

        return LowStock.Podredi(
            redove.Select(red => new LowStockRow(
                red.Name,
                etiketi.GetValueOrDefault(red.Id),
                red.Sku,
                red.Stock,
                red.LowStockThreshold)),
            red => new NalichnostFakti(red.Sku, red.Nalichnost, red.Prag));
    }

    /// <summary>
    /// Общият път на ръчните движения: прочети, провери правилото, запиши
    /// реда И новата наличност в ЕДНА транзакция.
    ///
    /// Вариантът се чете СЪС следене (без `AsNoTracking`), защото се променя;
    /// правилото се смята върху прочетената стойност, а не върху подадена
    /// отвън — подадената може да е остаряла с няколко секунди, точно колкото
    /// трае отварянето на диалога.
    /// </summary>
    private async Task<Result<StockRow>> PrimeniAsync(
        Guid productVariantId,
        Func<int, DvizhenieIzhod> pravilo,
        string vid,
        string? prichina,
        CancellationToken cancellationToken)
    {
        var variant = await _context.ProductVariants
            .FirstOrDefaultAsync(red => red.Id == productVariantId, cancellationToken);

        if (variant is null)
        {
            return Result<StockRow>.Failure("stock.variant_not_found", "Няма такъв вариант.");
        }

        var izhod = pravilo(variant.Stock);

        // Корекция към СЪЩОТО число не е грешка, а липса на промяна: човекът е
        // преброил склада и числото е съвпаднало. Екранът го предлага попълнено
        // с текущата наличност, значи „Запази“ без промяна е едно натискане
        // разстояние — а „Нулево количество“ в червено на място, където всичко
        // е наред, учи търговеца да не вярва на съобщенията. Отписването на
        // нула си остава отказ: то е искане, не потвърждение.
        if (!izhod.Valid
            && izhod.Kod == StockMovementCodes.ZeroQuantity
            && vid == StockMovementKind.Adjustment)
        {
            return Result<StockRow>.Success(await RedAsync(variant, cancellationToken));
        }

        if (!izhod.Valid)
        {
            return Result<StockRow>.Failure(izhod.Kod, izhod.Saobshtenie);
        }

        var sega = _clock.Now;

        variant.Stock = izhod.NalichnostSled;

        _context.StockMovements.Add(new StockMovement
        {
            Id = Guid.CreateVersion7(),
            ProductVariantId = variant.Id,
            Kind = vid,
            Quantity = izhod.Promyana,
            StockAfter = izhod.NalichnostSled,
            Reason = prichina?.Trim(),
            OrderId = null,
            UserId = _tekusht.UserId,
            UserEmail = _tekusht.Email,
            CreatedAt = sega,
        });

        _dnevnik.Add(
            vid == StockMovementKind.Writeoff ? AuditActions.StockWrittenOff : AuditActions.StockAdjusted,
            "product_variant",
            variant.Id.ToString(),
            new { variant.Sku, izhod.Promyana, izhod.NalichnostSled, prichina },
            _tekusht.UserId,
            _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<StockRow>.Success(await RedAsync(variant, cancellationToken));
    }

    /// <summary>Редът на един вариант, какъвто го чака екранът след действие.</summary>
    private async Task<StockRow> RedAsync(
        ProductVariant variant,
        CancellationToken cancellationToken)
    {
        var produkt = await _context.Products
            .AsNoTracking()
            .Where(red => red.Id == variant.ProductId)
            .Select(red => new { red.Name, red.Slug })
            .FirstAsync(cancellationToken);

        var fakti = new NalichnostFakti(variant.Sku, variant.Stock, variant.LowStockThreshold);

        return new StockRow(
            variant.Id,
            variant.ProductId,
            produkt.Name,
            produkt.Slug,
            await VariantLabels.ZaVariantAsync(_context, variant.Id, cancellationToken),
            variant.Sku,
            variant.Stock,
            variant.LowStockThreshold,
            variant.IsActive,
            LowStock.PodPraga(fakti),
            LowStock.Izcherpan(fakti),
            LowStock.Speshnost(fakti));
    }
}
