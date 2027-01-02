using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.Application.Stock;

/// <summary>
/// Складът: четене на наличностите и ръчните движения (Етап 13).
///
/// Самата промяна е в <see cref="StockLedger"/>, общ за всички (Р206). Тук са
/// само онези движения, които човек прави нарочно: корекция, отписване и
/// получена стока. Поръчката и отказът ползват същата книга вътре в своите
/// транзакции: движение от поръчка без поръчката е безсмислено и обратно.
/// </summary>
public class StockService : IStockService
{
    private readonly IPeroDbContext _context;
    private readonly StockLedger _kniga;

    public StockService(IPeroDbContext context, StockLedger kniga)
    {
        _context = context;
        _kniga = kniga;
    }

    public async Task<StockPage> ListAsync(
        StockFilters filtri,
        CancellationToken cancellationToken = default)
    {
        // Продуктът в кошчето и изчерпаният не се продават и не се броят
        // (Р173, Р178). Книгата на движенията им обаче остава: тя обяснява
        // минали числа. Изключен вариант също не се брои на рафта (Р211).
        var zayavka = _context.ProductVariants
            .AsNoTracking()
            .Where(VariantsInUse.VUpotreba)
            .Where(variant => variant.Product!.Status != ProductStatus.Trashed
                && variant.Product.Status != ProductStatus.Discontinued);

        if (!string.IsNullOrWhiteSpace(filtri.Tarsene))
        {
            var tarsene = $"%{filtri.Tarsene.Trim()}%";

            zayavka = zayavka.Where(variant =>
                EF.Functions.Like(variant.Product!.Name, tarsene)
                || (variant.Sku != null && EF.Functions.Like(variant.Sku, tarsene)));
        }

        // Двата филтъра се ПРЕСИЧАТ, не се обединяват: „под прага и изчерпан“
        // е изчерпан с праг, а не всичко от двете. „Изчерпан“ е „не може да се
        // купи“ (Р207), значи и вариант без следене, спрян със статуса.
        if (filtri.SamoIzcherpani)
        {
            zayavka = zayavka.Where(StockAvailability.Neprodavaem);
        }

        if (filtri.SamoPodPraga)
        {
            zayavka = zayavka.Where(StockAvailability.PodPragaSi);
        }

        // „Без доставна цена“ — за попълването направо в таблицата (Р327).
        if (filtri.BezDostavnaCena)
        {
            zayavka = zayavka.Where(variant => variant.CostPrice == null);
        }

        var obshto = await zayavka.CountAsync(cancellationToken);

        var stranica = Math.Max(filtri.Page, 1);
        var golemina = Math.Clamp(filtri.PageSize, 1, 200);

        // Без следене най-отдолу и без старото число: то не бива да ги подрежда.
        var idta = await zayavka
            .OrderByDescending(variant => variant.TrackStock)
            .ThenBy(variant => variant.TrackStock ? variant.Stock : 0)
            .ThenBy(variant => variant.Product!.Name)
            .ThenBy(variant => variant.Sku)
            .Skip((stranica - 1) * golemina)
            .Take(golemina)
            .Select(variant => variant.Id)
            .ToListAsync(cancellationToken);

        return new StockPage(
            await RedoveAsync(idta, cancellationToken), obshto, stranica, golemina);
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
            join edin in _context.Suppliers.AsNoTracking()
                on dvizhenie.SupplierId equals edin.Id into dostavchici
            from dostavchik in dostavchici.DefaultIfEmpty()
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
                dvizhenie.CreatedAt,
                dvizhenie.UnitCost,
                dostavchik != null ? dostavchik.Name : null);

        return await redove.Take(200).ToListAsync(cancellationToken);
    }

    public Task<Result<StockRow>> AdjustAsync(
        Guid productVariantId,
        AdjustStockRequest request,
        CancellationToken cancellationToken = default) =>
        PrimeniAsync(
            productVariantId,
            nivo => _kniga.PrebroyAsync(
                nivo, request.NewStock, request.SeenOnShelf, request.Reason, cancellationToken),
            cancellationToken);

    public Task<Result<StockRow>> WriteOffAsync(
        Guid productVariantId,
        WriteOffStockRequest request,
        CancellationToken cancellationToken = default) =>
        PrimeniAsync(
            productVariantId,
            nivo => _kniga.OtpishiAsync(
                nivo, request.Quantity, request.Reason, cancellationToken),
            cancellationToken);

    public Task<Result<StockRow>> ReceiveAsync(
        Guid productVariantId,
        ReceiveStockRequest request,
        CancellationToken cancellationToken = default) =>
        PrimeniAsync(
            productVariantId,
            async nivo =>
            {
                // Доставчикът е след варианта, никога преди него: две доставки от
                // един нов доставчик иначе се чакат взаимно.
                var (nameren, dostavchik) = await DostavchikatAsync(request, cancellationToken);

                if (!nameren)
                {
                    return Result<StockLevel>.Failure(
                        "stock.supplier_not_found", "Няма такъв доставчик.");
                }

                var polucheno = await _kniga.PoluchiAsync(
                    nivo,
                    request.Quantity,
                    new StockDelivery(request.UnitCost, dostavchik),
                    request.Note,
                    cancellationToken);

                if (polucheno.Succeeded)
                {
                    // Очакваното е дошло. Следващата дата се въвежда наново.
                    await _context.ProductVariants
                        .Where(red => red.Id == productVariantId)
                        .ExecuteUpdateAsync(
                            red => red.SetProperty(x => x.ExpectedOn, (DateOnly?)null),
                            cancellationToken);
                }

                return polucheno;
            },
            cancellationToken);

    /// <summary>Горната граница на доставната цена — над нея е сигурна печатна грешка.</summary>
    public const decimal DostavnaCenaMaks = 1_000_000m;

    public async Task<Result<StockCostView>> CostAsync(
        Guid productVariantId,
        CancellationToken cancellationToken = default)
    {
        var red = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.Id == productVariantId)
            .Select(variant => new StockCostView(variant.Id, variant.CostPrice))
            .FirstOrDefaultAsync(cancellationToken);

        return red is null
            ? Result<StockCostView>.Failure("stock.variant_not_found", "Няма такъв вариант.")
            : Result<StockCostView>.Success(red);
    }

    /// <summary>
    /// Доставната цена на ръка (Р327) — през същото заключване на варианта като
    /// „Получена стока“. Работи и без следене на наличност: там получаването е
    /// отказано и това е единственият начин.
    /// </summary>
    public async Task<Result<StockCostView>> SetCostAsync(
        Guid productVariantId,
        SetStockCostRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.CostPrice is { } cena
            && (cena <= 0m || cena > DostavnaCenaMaks || decimal.Round(cena, 2) != cena))
        {
            return Result<StockCostView>.Failure(
                "stock.invalid_cost",
                "Доставната цена е над 0 и до 1 000 000 €, с до две цифри след запетаята. Празното я изчиства.");
        }

        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        var nivo = await _kniga.ZaklyuchiAsync(productVariantId, cancellationToken);

        if (nivo is null)
        {
            return Result<StockCostView>.Failure("stock.variant_not_found", "Няма такъв вариант.");
        }

        await _kniga.ZadayDostavnaCenaAsync(nivo, request.CostPrice, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        return Result<StockCostView>.Success(new StockCostView(productVariantId, request.CostPrice));
    }

    public async Task<IReadOnlyList<SupplierItem>> SuppliersAsync(
        CancellationToken cancellationToken = default) =>
        await _context.Suppliers
            .AsNoTracking()
            .OrderBy(dostavchik => dostavchik.Name)
            .Select(dostavchik => new SupplierItem(dostavchik.Id, dostavchik.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LowStockRow>> LowStockAsync(
        CancellationToken cancellationToken = default)
    {
        // Изключените варианти не влизат: търговецът ги е спрял нарочно и
        // напомняне за тях е шум. Изчерпаните БЕЗ праг също не влизат: празен
        // праг значи „без предупреждение“ (Р150). Вариант без следене няма число,
        // което да падне под праг (Р207). Продуктите в кошчето и изчерпаните
        // пропадат по същата причина като изключените (Р173, Р178); оттук идва и
        // дневното писмо.
        var redove = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.IsActive
                && variant.Product!.Status != ProductStatus.Trashed
                && variant.Product.Status != ProductStatus.Discontinued)
            .Where(StockAvailability.PodPragaSi)
            .Select(variant => new
            {
                variant.Id,
                variant.Product!.Name,
                variant.Sku,
                variant.Stock,
                variant.LowStockThreshold,
            })
            .ToListAsync(cancellationToken);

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
    /// Избраният, намереният по име или новият доставчик. `Nameren` е `false` само
    /// при непознат идентификатор; без доставчик е законно.
    /// </summary>
    private async Task<(bool Nameren, Guid? Id)> DostavchikatAsync(
        ReceiveStockRequest request,
        CancellationToken cancellationToken)
    {
        if (request.SupplierId is { } izbran)
        {
            return (
                await _context.Suppliers.AnyAsync(red => red.Id == izbran, cancellationToken),
                izbran);
        }

        if (string.IsNullOrWhiteSpace(request.NewSupplierName))
        {
            return (true, null);
        }

        var ime = request.NewSupplierName.Trim();

        if (await PoImeAsync(ime, cancellationToken) is { } sashtestvuvasht)
        {
            return (true, sashtestvuvasht);
        }

        var nov = new Supplier { Id = Guid.CreateVersion7(), Name = ime };

        _context.Suppliers.Add(nov);

        try
        {
            // Записва се веднага, за да се види тук, а не в края, дали някой друг
            // не го е създал в същия миг. Транзакцията остава отворена.
            await _context.SaveChangesAsync(cancellationToken);

            return (true, nov.Id);
        }
        catch (DbUpdateException)
        {
            // Излиза от следените: иначе следващият запис пак би го опитал.
            _context.Suppliers.Remove(nov);

            if (await PoImeAsync(ime, cancellationToken) is { } chuzhd)
            {
                return (true, chuzhd);
            }

            throw;
        }
    }

    /// <summary>Сравнението на базата не различава главни и малки букви.</summary>
    private async Task<Guid?> PoImeAsync(string ime, CancellationToken cancellationToken) =>
        await _context.Suppliers
            .Where(dostavchik => dostavchik.Name == ime)
            .Select(dostavchik => (Guid?)dostavchik.Id)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Общият път на ръчните движения: заключва варианта, пуска движението и
    /// записва всичко в ЕДНА транзакция. Отказ я връща цялата.
    /// </summary>
    private async Task<Result<StockRow>> PrimeniAsync(
        Guid productVariantId,
        Func<StockLevel, Task<Result<StockLevel>>> dvizhenie,
        CancellationToken cancellationToken)
    {
        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        var nivo = await _kniga.ZaklyuchiAsync(productVariantId, cancellationToken);

        if (nivo is null)
        {
            return Result<StockRow>.Failure("stock.variant_not_found", "Няма такъв вариант.");
        }

        var izhod = await dvizhenie(nivo);

        if (!izhod.Succeeded)
        {
            return Result<StockRow>.Failure(izhod.Code!, izhod.Error!);
        }

        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        return Result<StockRow>.Success(
            (await RedoveAsync([productVariantId], cancellationToken))[0]);
    }

    /// <summary>
    /// Редовете на избраните варианти, в подадения ред. Наличността и запазеното
    /// идват от една заявка (Р205).
    /// </summary>
    private async Task<IReadOnlyList<StockRow>> RedoveAsync(
        IReadOnlyList<Guid> idta,
        CancellationToken cancellationToken)
    {
        var varianti = _context.ProductVariants
            .AsNoTracking()
            .Where(variant => idta.Contains(variant.Id));

        var opisaniya = await varianti
            .Select(variant => new
            {
                variant.Id,
                variant.ProductId,
                variant.Product!.Name,
                variant.Product.Slug,
                variant.IsActive,
                variant.CostPrice,
            })
            .ToDictionaryAsync(red => red.Id, cancellationToken);

        var niva = await StockLedger.Nivata(_context, varianti)
            .ToDictionaryAsync(nivo => nivo.VariantId, cancellationToken);

        var etiketi = await VariantLabels.ZaVariantiteAsync(_context, idta, cancellationToken);

        // Вариант, изтрит между двете заявки, просто отпада от страницата.
        return [.. idta
            .Where(id => opisaniya.ContainsKey(id) && niva.ContainsKey(id))
            .Select(id =>
            {
                var opisanie = opisaniya[id];
                var nivo = niva[id];

                return new StockRow(
                    id,
                    opisanie.ProductId,
                    opisanie.Name,
                    opisanie.Slug,
                    etiketi.GetValueOrDefault(id),
                    nivo.Sku,
                    StockAvailability.Pokazano(nivo.Facts),
                    nivo.LowStockThreshold,
                    opisanie.IsActive,
                    StockAvailability.PodPraga(nivo.Facts),
                    !StockAvailability.MozheDaSeKupi(nivo.Facts),
                    nivo.TrackStock
                        ? LowStock.Speshnost(new NalichnostFakti(
                            nivo.Sku, nivo.Stock, nivo.LowStockThreshold))
                        : double.MaxValue,
                    nivo.TrackStock ? nivo.Reserved : null,
                    nivo.TrackStock ? nivo.OnShelf : null,
                    nivo.TrackStock,
                    nivo.StockStatus.ToString(),
                    opisanie.CostPrice);
            })];
    }
}
