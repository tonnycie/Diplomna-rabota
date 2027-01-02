using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.Application.Stock;

/// <summary>
/// Наличността на един вариант, прочетена с ЕДНА заявка. Двете числа вървят
/// заедно: между две отделни четения влиза продажба и рафтът излиза грешен.
/// </summary>
public sealed record StockLevel(
    Guid VariantId,
    string? Sku,
    bool TrackStock,
    StockStatus StockStatus,
    int Stock,
    int Reserved,
    int? LowStockThreshold)
{
    /// <summary>На рафта: за продажба плюс запазеното в поръчки (Р205).</summary>
    public int OnShelf => Stock + Reserved;

    public StockFacts Facts => new(TrackStock, Stock, LowStockThreshold, StockStatus);
}

/// <param name="UnitCost">Доставна цена за брой, без ДДС.</param>
public sealed record StockDelivery(decimal? UnitCost, Guid? SupplierId);

/// <summary>
/// Единственото място, което сменя `Stock` и пише в книгата (Р206).
///
/// Промяната на записан вариант е винаги една и съща: заключване, `UPDATE` с
/// РАЗЛИКАТА, прочитане на новото число, ред в книгата. Никога готово число:
/// продажба, влязла между четенето и записа, би се загубила.
///
/// Всеки, който заключва повече от един вариант, върви по
/// <see cref="Podredi"/>, а редовете на поръчката идват след вариантите. Два
/// различни реда значат две заявки, които се чакат взаимно.
/// </summary>
public class StockLedger
{
    private readonly IPeroDbContext _context;
    private readonly ICurrentUser _tekusht;
    private readonly IAuditLog _dnevnik;
    private readonly IDateTime _clock;

    public StockLedger(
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

    /// <summary>Един ред за всички, които заключват няколко варианта.</summary>
    public static IReadOnlyList<Guid> Podredi(IEnumerable<Guid> varianti) =>
        [.. varianti.Distinct().Order()];

    // --- Четене ----------------------------------------------------------------

    /// <summary>
    /// Наличността и запазеното на избраните варианти. Поръчката влиза в
    /// запазеното чрез движенията си, не чрез редовете си
    /// (<see cref="StockReservation"/>).
    /// </summary>
    public static IQueryable<StockLevel> Nivata(
        IPeroDbContext context,
        IQueryable<ProductVariant> varianti) =>
        varianti.Select(variant => new StockLevel(
            variant.Id,
            variant.Sku,
            variant.TrackStock,
            variant.StockStatus,
            variant.Stock,
            -context.StockMovements
                .Where(red => red.ProductVariantId == variant.Id
                    && context.Orders.Any(porachka =>
                        porachka.Id == red.OrderId
                        && StockReservation.Sastoyaniya.Contains(porachka.Status)))
                .Sum(red => red.Quantity),
            variant.LowStockThreshold));

    // --- Нов вариант -------------------------------------------------------------

    /// <summary>
    /// Началната наличност на вариант, който още не е записан. Редът влиза в
    /// същия `SaveChangesAsync`. При нула няма ред: няма какво да се обясни.
    /// </summary>
    public void DobaviNachalo(ProductVariant variant) =>
        DobaviNachalo(_context, variant, _clock.Now, _tekusht.UserId, _tekusht.Email);

    /// <summary>Същото за сееда, който няма услуги и няма автор.</summary>
    public static void DobaviNachalo(
        IPeroDbContext context,
        ProductVariant variant,
        DateTimeOffset koga,
        Guid? userId = null,
        string? userEmail = null)
    {
        if (variant.Stock == 0)
        {
            return;
        }

        context.StockMovements.Add(new StockMovement
        {
            ProductVariantId = variant.Id,
            Kind = StockMovementKind.Initial,
            Quantity = variant.Stock,
            StockAfter = variant.Stock,
            UserId = userId,
            UserEmail = userEmail,
            CreatedAt = koga,
        });
    }

    // --- Заключване --------------------------------------------------------------

    /// <summary>
    /// Заключва варианта до края на транзакцията и чак тогава го чете. `null`,
    /// когато го няма.
    ///
    /// Записът не сменя нищо. Само четене не стига: базата е с
    /// `READ_COMMITTED_SNAPSHOT` и четенето не чака чужд запис, а вижда старото
    /// число.
    /// </summary>
    public async Task<StockLevel?> ZaklyuchiAsync(
        Guid variantId,
        CancellationToken cancellationToken = default)
    {
        IskaTranzakciya();

        await _context.ProductVariants
            .Where(red => red.Id == variantId)
            .ExecuteUpdateAsync(
                red => red.SetProperty(x => x.Stock, x => x.Stock),
                cancellationToken);

        return await Nivata(
                _context,
                _context.ProductVariants.Where(red => red.Id == variantId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task ZaklyuchiVsichkiAsync(
        IEnumerable<Guid> varianti,
        CancellationToken cancellationToken = default)
    {
        foreach (var variantId in Podredi(varianti))
        {
            await ZaklyuchiAsync(variantId, cancellationToken);
        }
    }

    // --- Ръчните движения ----------------------------------------------------------

    /// <summary>
    /// Преброяване: сравнява се с рафта и се записва разликата (Р205). Подава се
    /// вече заключено ниво.
    /// </summary>
    /// <param name="vidyano">
    /// Рафтът, който човекът е виждал, докато е броял. `null` значи „не сверявай“.
    /// </param>
    public async Task<Result<StockLevel>> PrebroyAsync(
        StockLevel nivo,
        int prebroeno,
        int? vidyano,
        string? prichina,
        CancellationToken cancellationToken = default)
    {
        if (!nivo.TrackStock)
        {
            return NeSeSledi();
        }

        if (vidyano is { } nauchenoto && nauchenoto != nivo.OnShelf)
        {
            return Result<StockLevel>.Failure(
                StockMovementCodes.Changed,
                "Наличността се промени, докато страницата стоеше отворена."
                + $" На рафта трябва да има {nivo.OnShelf}. Преброй пак.");
        }

        var izhod = StockMovementRules.SmetniKorekciya(
            nivo.Stock, prebroeno, prichina, nivo.Reserved);

        // Преброеното съвпада: това не е грешка, а потвърждение. „Нулево
        // количество“ в червено на място, където всичко е наред, учи търговеца
        // да не вярва на съобщенията.
        if (!izhod.Valid && izhod.Kod == StockMovementCodes.ZeroQuantity)
        {
            return Result<StockLevel>.Success(nivo);
        }

        return await ZapishiAsync(
            nivo, StockMovementKind.Adjustment, izhod, prichina, dostavka: null, cancellationToken);
    }

    /// <summary>Отписване: подава се колко бройки изчезват.</summary>
    public Task<Result<StockLevel>> OtpishiAsync(
        StockLevel nivo,
        int broy,
        string? prichina,
        CancellationToken cancellationToken = default) =>
        !nivo.TrackStock
            ? Task.FromResult(NeSeSledi())
            : ZapishiAsync(
                nivo,
                StockMovementKind.Writeoff,
                StockMovementRules.Smetni(
                    new DvizhenieFakti(StockMovementKind.Writeoff, broy, nivo.Stock, prichina)),
                prichina,
                dostavka: null,
                cancellationToken);

    /// <summary>
    /// Получена стока: бройките се ДОБАВЯТ (Р209). С цена — и новата средна
    /// доставна цена на варианта (Р327), в същата транзакция и след заключването:
    /// „налични“ е числото за продажба ПРЕДИ получаването. Без цена средната не
    /// се пипа; поръчка, отказ, връщане, преброяване и отписване — също.
    /// </summary>
    public async Task<Result<StockLevel>> PoluchiAsync(
        StockLevel nivo,
        int broy,
        StockDelivery dostavka,
        string? belezhka,
        CancellationToken cancellationToken = default)
    {
        if (!nivo.TrackStock)
        {
            return NeSeSledi();
        }

        var izhod = await ZapishiAsync(
            nivo,
            StockMovementKind.Receipt,
            StockMovementRules.Smetni(
                new DvizhenieFakti(StockMovementKind.Receipt, broy, nivo.Stock, belezhka)),
            belezhka,
            dostavka,
            cancellationToken);

        if (izhod.Succeeded && dostavka.UnitCost is { } platena)
        {
            var segashna = await _context.ProductVariants
                .AsNoTracking()
                .Where(red => red.Id == nivo.VariantId)
                .Select(red => red.CostPrice)
                .FirstAsync(cancellationToken);

            var nova = AverageCost.Smetni(nivo.Stock, segashna, broy, platena);

            await _context.ProductVariants
                .Where(red => red.Id == nivo.VariantId)
                .ExecuteUpdateAsync(red => red.SetProperty(x => x.CostPrice, nova), cancellationToken);
        }

        return izhod;
    }

    /// <summary>
    /// Доставната цена на ръка (Р327): подава се вече заключено ниво, за да не
    /// се размине с едновременна „Получена стока“. Празното я чисти.
    /// </summary>
    public async Task ZadayDostavnaCenaAsync(
        StockLevel nivo,
        decimal? cena,
        CancellationToken cancellationToken = default)
    {
        IskaTranzakciya();

        await _context.ProductVariants
            .Where(red => red.Id == nivo.VariantId)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.CostPrice, cena), cancellationToken);

        // Без числото (Р330): дневникът се чете и извън „Склад“.
        _dnevnik.Add(
            AuditActions.OrderCostChanged,
            ProductVariant.AuditType,
            nivo.VariantId.ToString(),
            new { nivo.Sku, Izchistena = cena is null },
            _tekusht.UserId,
            _tekusht.Email);
    }

    /// <summary>
    /// Числото за продажба, сменено през самия вариант (Р208). Вариант без
    /// следене го пренебрегва.
    /// </summary>
    public async Task ZadayZaProdazhbaAsync(
        StockLevel nivo,
        int zaProdazhba,
        CancellationToken cancellationToken = default)
    {
        var razlika = zaProdazhba - nivo.Stock;

        if (!nivo.TrackStock || razlika == 0)
        {
            return;
        }

        await ZapishiAsync(
            nivo,
            StockMovementKind.Adjustment,
            new DvizhenieIzhod(true, razlika, zaProdazhba, string.Empty, string.Empty),
            "Сменено с варианта",
            dostavka: null,
            cancellationToken);
    }

    /// <summary>
    /// Включва следенето: преброеното става рафт, а чакащите поръчки свалят
    /// своите бройки сега.
    ///
    /// Поръчка, направена без следене, не е сваляла нищо, а стоката ѝ още е на
    /// рафта и е преброена. Без тази стъпка същите бройки се продават втори път.
    /// Търсят се чак след заключването: поръчка, влязла преди него, вече се
    /// вижда, а следващата ще чака и ще завари следенето включено.
    ///
    /// Самите `TrackStock` и `StockStatus` ги сменя повикващият, в същата
    /// транзакция.
    /// </summary>
    public async Task<Result<StockLevel>> ZapochniSledeneAsync(
        StockLevel nivo,
        int prebroeno,
        string? prichina,
        CancellationToken cancellationToken = default)
    {
        IskaTranzakciya();

        var chakashti = await _context.OrderItems
            .Where(red => red.ProductVariantId == nivo.VariantId
                && StockReservation.Sastoyaniya.Contains(red.Order!.Status)
                && !_context.StockMovements.Any(dvizhenie =>
                    dvizhenie.OrderId == red.OrderId
                    && dvizhenie.ProductVariantId == nivo.VariantId))
            .GroupBy(red => new { red.OrderId, red.Order!.CreatedAt })
            .Select(grupa => new
            {
                grupa.Key.OrderId,
                grupa.Key.CreatedAt,
                Kolichestvo = grupa.Sum(red => red.Quantity),
            })
            .OrderBy(red => red.CreatedAt)
            .ToListAsync(cancellationToken);

        var iskat = nivo.Reserved + chakashti.Sum(red => red.Kolichestvo);

        if (prebroeno < iskat)
        {
            return Result<StockLevel>.Failure(
                StockMovementCodes.BelowReserved,
                StockMovementRules.PodZapazenoto(prebroeno, iskat));
        }

        var obyasnenie = string.IsNullOrWhiteSpace(prichina) ? "Следенето е включено" : prichina;
        var izhod = StockMovementRules.SmetniKorekciya(
            nivo.Stock, prebroeno, obyasnenie, nivo.Reserved);
        var sled = nivo;

        if (izhod.Kod != StockMovementCodes.ZeroQuantity)
        {
            var zapisano = await ZapishiAsync(
                nivo, StockMovementKind.Adjustment, izhod, obyasnenie, dostavka: null, cancellationToken);

            if (!zapisano.Succeeded)
            {
                return zapisano;
            }

            sled = zapisano.Value!;
        }

        foreach (var porachka in chakashti)
        {
            var ostavat = await SmeniAsync(
                nivo.VariantId,
                StockMovementKind.Order,
                -porachka.Kolichestvo,
                new Podrobnosti(PorachkaId: porachka.OrderId),
                cancellationToken);

            sled = sled with { Stock = ostavat, Reserved = sled.Reserved + porachka.Kolichestvo };
        }

        return Result<StockLevel>.Success(sled);
    }

    // --- Поръчката -------------------------------------------------------------------

    /// <summary>
    /// Взима бройките за поръчка. `false`, когато не стигат или статусът е
    /// „Изчерпан“ (Р207).
    ///
    /// Условието е в самия `UPDATE`, не в `if` след четене. Един и същ запис
    /// минава и през варианта без следене: там не сменя нищо, но го заключва и
    /// потвърждава, че още е без следене. Иначе колега включва следенето в същия
    /// миг и поръчката остава неброена.
    /// </summary>
    public async Task<bool> VzemiZaPorachkaAsync(
        Guid variantId,
        int kolichestvo,
        Guid porachkaId,
        CancellationToken cancellationToken = default)
    {
        IskaTranzakciya();

        var zasegnati = await _context.ProductVariants
            .Where(red => red.Id == variantId)
            .Where(StockAvailability.StigaZa(kolichestvo))
            .ExecuteUpdateAsync(
                red => red.SetProperty(
                    x => x.Stock,
                    x => x.TrackStock ? x.Stock - kolichestvo : x.Stock),
                cancellationToken);

        if (zasegnati == 0)
        {
            return false;
        }

        var sled = await _context.ProductVariants
            .AsNoTracking()
            .Where(red => red.Id == variantId)
            .Select(red => new { red.TrackStock, red.Stock })
            .FirstAsync(cancellationToken);

        if (sled.TrackStock)
        {
            // Без автор: поръчка от гост няма служител зад себе си.
            DobaviRed(
                variantId,
                StockMovementKind.Order,
                -kolichestvo,
                sled.Stock,
                new Podrobnosti(PorachkaId: porachkaId));
        }

        return true;
    }

    /// <summary>
    /// Връща точно каквото поръчката е свалила: гледат се движенията ѝ, не
    /// редовете ѝ. Поръчка без следене не е свалила нищо и не връща нищо, а
    /// вариант, на който следенето после е спряно, си получава бройките, за да
    /// излиза книгата.
    ///
    /// Вариантите трябва вече да са заключени.
    /// </summary>
    public async Task VarniOtPorachkaAsync(
        Guid porachkaId,
        string vid,
        CancellationToken cancellationToken = default)
    {
        var svaleni = await _context.StockMovements
            .Where(red => red.OrderId == porachkaId)
            .GroupBy(red => red.ProductVariantId)
            .Select(grupa => new { Variant = grupa.Key, Sbor = grupa.Sum(red => red.Quantity) })
            .ToDictionaryAsync(red => red.Variant, red => -red.Sbor, cancellationToken);

        foreach (var variantId in Podredi(svaleni.Keys))
        {
            if (svaleni[variantId] > 0)
            {
                await SmeniAsync(
                    variantId,
                    vid,
                    svaleni[variantId],
                    new Podrobnosti(PorachkaId: porachkaId, Sluzhitel: true),
                    cancellationToken);
            }
        }
    }

    // --- Изтриването --------------------------------------------------------------------

    /// <summary>
    /// Има ли движения освен началната наличност. Тя не е история (Р206): казва
    /// само с колко се е родил вариантът.
    /// </summary>
    public Task<bool> ImaIstoriyaAsync(
        IReadOnlyCollection<Guid> varianti,
        CancellationToken cancellationToken = default) =>
        _context.StockMovements.AnyAsync(
            red => varianti.Contains(red.ProductVariantId) && red.Kind != StockMovementKind.Initial,
            cancellationToken);

    /// <summary>
    /// Маха началните редове на варианти, които ще се трият: връзката е
    /// `Restrict` и иначе базата отказва.
    ///
    /// Записва веднага, преди изтриването. Продуктът отнася вариантите си с
    /// каскада в самата база, EF не вижда тази зависимост и би изтрил него пръв.
    /// </summary>
    public Task MahniNachalotoAsync(
        IReadOnlyCollection<Guid> varianti,
        CancellationToken cancellationToken = default)
    {
        IskaTranzakciya();

        return _context.StockMovements
            .Where(red => varianti.Contains(red.ProductVariantId)
                && red.Kind == StockMovementKind.Initial)
            .ExecuteDeleteAsync(cancellationToken);
    }

    // --- Общият път ------------------------------------------------------------------------

    /// <summary>Ръчно движение: записва го и го отбелязва в дневника.</summary>
    private async Task<Result<StockLevel>> ZapishiAsync(
        StockLevel nivo,
        string vid,
        DvizhenieIzhod izhod,
        string? prichina,
        StockDelivery? dostavka,
        CancellationToken cancellationToken)
    {
        if (!izhod.Valid)
        {
            return Result<StockLevel>.Failure(izhod.Kod, izhod.Saobshtenie);
        }

        var podrazana = string.IsNullOrWhiteSpace(prichina) ? null : prichina.Trim();

        var sled = await SmeniAsync(
            nivo.VariantId,
            vid,
            izhod.Promyana,
            new Podrobnosti(podrazana, Dostavka: dostavka, Sluzhitel: true),
            cancellationToken);

        // Доставната цена не влиза в дневника: той се чете и извън „Склад“
        // (Р209).
        _dnevnik.Add(
            vid switch
            {
                StockMovementKind.Writeoff => AuditActions.StockWrittenOff,
                StockMovementKind.Receipt => AuditActions.StockReceived,
                _ => AuditActions.StockAdjusted,
            },
            ProductVariant.AuditType,
            nivo.VariantId.ToString(),
            new { nivo.Sku, izhod.Promyana, NalichnostSled = sled, prichina = podrazana },
            _tekusht.UserId,
            _tekusht.Email);

        return Result<StockLevel>.Success(nivo with { Stock = sled });
    }

    /// <summary>
    /// Сменя записан вариант с РАЗЛИКАТА и връща новото число. Условието за
    /// нулата е в самия `UPDATE`; вариантът вече е заключен от повикващия, значи
    /// нула засегнати редове е грешка в кода, не състояние на склада.
    /// </summary>
    private async Task<int> SmeniAsync(
        Guid variantId,
        string vid,
        int razlika,
        Podrobnosti podrobnosti,
        CancellationToken cancellationToken)
    {
        IskaTranzakciya();

        var zasegnati = await _context.ProductVariants
            .Where(red => red.Id == variantId && red.Stock + razlika >= 0)
            .ExecuteUpdateAsync(
                red => red.SetProperty(x => x.Stock, x => x.Stock + razlika),
                cancellationToken);

        if (zasegnati == 0)
        {
            throw new InvalidOperationException(
                $"Движение {vid} {razlika} не мина за вариант {variantId}: вариантът не е заключен.");
        }

        var sled = await _context.ProductVariants
            .AsNoTracking()
            .Where(red => red.Id == variantId)
            .Select(red => red.Stock)
            .FirstAsync(cancellationToken);

        DobaviRed(variantId, vid, razlika, sled, podrobnosti);

        return sled;
    }

    /// <summary>
    /// Часът се взима ТУК, след `UPDATE`-а: дотогава редът е заключен и книгата
    /// остава подредена така, както движенията са се случили.
    /// </summary>
    private void DobaviRed(
        Guid variantId,
        string vid,
        int razlika,
        int sled,
        Podrobnosti podrobnosti) =>
        _context.StockMovements.Add(new StockMovement
        {
            ProductVariantId = variantId,
            Kind = vid,
            Quantity = razlika,
            StockAfter = sled,
            Reason = podrobnosti.Prichina,
            OrderId = podrobnosti.PorachkaId,
            UnitCost = podrobnosti.Dostavka?.UnitCost,
            SupplierId = podrobnosti.Dostavka?.SupplierId,
            UserId = podrobnosti.Sluzhitel ? _tekusht.UserId : null,
            UserEmail = podrobnosti.Sluzhitel ? _tekusht.Email : null,
            CreatedAt = _clock.Now,
        });

    /// <summary>
    /// `ExecuteUpdateAsync` записва веднага. Без транзакция отказ по-нататък би
    /// оставил числото сменено, а реда в книгата незаписан.
    /// </summary>
    private void IskaTranzakciya()
    {
        if (_context.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Наличността се сменя само в отворена транзакция (Р206).");
        }
    }

    private static Result<StockLevel> NeSeSledi() =>
        Result<StockLevel>.Failure(
            StockMovementCodes.NotTracked,
            "Бройките на този продукт не се следят. Включи следенето от „Инвентар“.");

    private readonly record struct Podrobnosti(
        string? Prichina = null,
        Guid? PorachkaId = null,
        StockDelivery? Dostavka = null,
        bool Sluzhitel = false);
}
