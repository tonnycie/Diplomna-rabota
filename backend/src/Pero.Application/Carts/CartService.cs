using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Carts;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;

using DomainFreeShipping = Pero.Domain.Carts.FreeShipping;

namespace Pero.Application.Carts;

/// <summary>
/// Количката (Етап 10).
///
/// Всеки изход минава през <see cref="IzgledAsync"/>: петте операции
/// приключват с четене на цялата количка (Р102), значи няма втори път, по
/// който число да стигне до екрана. Предложенията (Р213) са карти от каталога и не
/// носят число на количката.
/// </summary>
public class CartService : ICartService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;
    private readonly CatalogCards _karti;

    public CartService(IPeroDbContext context, IDateTime clock, CatalogCards karti)
    {
        _context = context;
        _clock = clock;
        _karti = karti;
    }

    public async Task<Result<CartView>> GetAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default)
    {
        var kolichka = await NameriAsync(owner, cancellationToken);

        return Result<CartView>.Success(
            kolichka is null
                ? await PrazenIzgledAsync(cancellationToken)
                : await IzgledAsync(kolichka.Id, cancellationToken));
    }

    public async Task<IReadOnlyList<CatalogCard>> SuggestionsAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default)
    {
        if (await NameriAsync(owner, cancellationToken) is not { } kolichka)
        {
            return [];
        }

        var redove = await _context.CartItems
            .AsNoTracking()
            .Where(red => red.CartId == kolichka.Id)
            .OrderBy(red => red.CreatedAt)
            .Select(red => red.ProductVariant!.ProductId)
            .ToListAsync(cancellationToken);

        // Един продукт може да е на два реда, с два надписа за гравиране (Р98).
        var vKolichkata = redove.Distinct().ToList();

        if (vKolichkata.Count == 0)
        {
            return [];
        }

        var dopalvashti = await _context.ProductLinks
            .AsNoTracking()
            .Where(vrazka => vrazka.Kind == ProductLinkKind.Complement
                && vKolichkata.Contains(vrazka.ProductId))
            .OrderBy(vrazka => vrazka.SortOrder)
            .ThenBy(vrazka => vrazka.LinkedProduct!.Number)
            .Select(vrazka => new { Na = vrazka.ProductId, Predlozhen = vrazka.LinkedProductId })
            .ToListAsync(cancellationToken);

        // Консумативът е `ProductId`, а продуктът от количката е инструментът, на
        // който пасва (Р44).
        var konsumativi = await _context.ProductCompatibility
            .AsNoTracking()
            .Where(vrazka => vKolichkata.Contains(vrazka.CompatibleWithProductId))
            .OrderBy(vrazka => vrazka.SortOrder)
            .ThenBy(vrazka => vrazka.Product!.Number)
            .Select(vrazka => new
            {
                Na = vrazka.CompatibleWithProductId,
                Predlozhen = vrazka.ProductId,
            })
            .ToListAsync(cancellationToken);

        var poProdukt = dopalvashti.ToLookup(red => red.Na, red => red.Predlozhen);
        var rezerva = konsumativi.ToLookup(red => red.Na, red => red.Predlozhen);

        // Дали има допълващи, казва списъкът, не състоянието им: скрит за седмица
        // допълващ не бива да пуска консумативи, които никой не е избирал за тук.
        var kandidati = vKolichkata
            .SelectMany(produkt => poProdukt.Contains(produkt) ? poProdukt[produkt] : rezerva[produkt])
            .Except(vKolichkata)
            .ToList();

        var publikuvani = await _context.Products
            .AsNoTracking()
            .Where(produkt => kandidati.Contains(produkt.Id)
                && produkt.Status == ProductStatus.Published)
            .Select(produkt => produkt.Id)
            .ToListAsync(cancellationToken);

        return await _karti.KartiAsync(
            kandidati
                .Where(publikuvani.Contains)
                .Take(CatalogLimits.PredlozheniyaVKolichkata)
                .ToList(),
            null,
            cancellationToken);
    }

    public async Task<Result<CartView>> AddAsync(
        CartOwner owner,
        AddToCartRequest request,
        CancellationToken cancellationToken = default)
    {
        var variant = await _context.ProductVariants
            .AsNoTracking()
            .Where(red => red.Id == request.ProductVariantId)
            .Select(red => new
            {
                red.Id,
                red.TrackStock,
                red.Stock,
                red.LowStockThreshold,
                red.StockStatus,
                red.IsActive,
                red.Price,
                red.SalePrice,
                red.SaleStartsAt,
                red.SaleEndsAt,
                ProduktStatus = red.Product!.Status,
                red.Product!.EngravingAllowed,
                red.Product!.EngravingMaxChars,
                red.Product!.EngravingPrice,
                red.Product!.EngravingExtraDays,
            })
            .FirstOrDefaultAsync(cancellationToken);

        // Скрит или свален продукт НЕ може да се добави. Р104 важи за ред,
        // който вече е в количката — там редът остава видим, защото човекът
        // помни, че го е сложил. Да се добави такъв ред отново е друго: това
        // би значело магазин, който приема поръчка за нещо, което е спрял.
        if (variant is null
            || !variant.IsActive
            || variant.ProduktStatus != ProductStatus.Published)
        {
            return Result<CartView>.Failure(
                "cart.variant_not_found",
                "Този продукт вече не се предлага.");
        }

        if (request.Quantity < CartLimits.MinimumKolichestvoNaRed
            || request.Quantity > CartLimits.MaksimumKolichestvoNaRed)
        {
            return Result<CartView>.Failure(
                "cart.quantity_out_of_range",
                $"Количеството е от {CartLimits.MinimumKolichestvoNaRed} до "
                    + $"{CartLimits.MaksimumKolichestvoNaRed} броя.");
        }

        var nalichnost = new StockFacts(
            variant.TrackStock, variant.Stock, variant.LowStockThreshold, variant.StockStatus);

        if (!StockAvailability.MozheDaSeKupi(nalichnost))
        {
            return Result<CartView>.Failure(
                "cart.out_of_stock",
                "Този вариант е изчерпан.");
        }

        var gravirane = EngravingRules.Proveri(
            request.EngravingText,
            variant.EngravingAllowed,
            variant.EngravingMaxChars,
            variant.EngravingPrice,
            variant.EngravingExtraDays);

        if (!gravirane.Prieto)
        {
            return gravirane.Otkaz == EngravingRejection.NePozvolyava
                ? Result<CartView>.Failure(
                    "cart.engraving_not_allowed",
                    "Този продукт не се гравира.")
                : Result<CartView>.Failure(
                    "cart.engraving_too_long",
                    "Текстът за гравиране е твърде дълъг.");
        }

        var kolichka = await NameriAsync(owner, cancellationToken)
            ?? await SazdayAsync(owner, cancellationToken);

        var sastestvusht = await _context.CartItems
            .FirstOrDefaultAsync(
                red => red.CartId == kolichka.Id
                    && red.ProductVariantId == variant.Id
                    && red.EngravingText == gravirane.Tekst,
                cancellationToken);

        var edinichna = CartMath.EdinichnaCena(
            VariantPrice.Tekushta(
                variant.Price,
                variant.SalePrice,
                variant.SaleStartsAt,
                variant.SaleEndsAt,
                _clock.Now),
            gravirane.Cena);

        if (sastestvusht is null)
        {
            var broyRedove = await _context.CartItems
                .CountAsync(red => red.CartId == kolichka.Id, cancellationToken);

            if (broyRedove >= CartLimits.MaksimumRedove)
            {
                return Result<CartView>.Failure(
                    "cart.too_many_lines",
                    $"Количката побира до {CartLimits.MaksimumRedove} различни продукта.");
            }

            _context.CartItems.Add(new CartItem
            {
                CartId = kolichka.Id,
                ProductVariantId = variant.Id,
                Quantity = Math.Min(request.Quantity, StockAvailability.NayMnogo(nalichnost)),
                EngravingText = gravirane.Tekst,
                PriceAtAdd = edinichna,
            });
        }
        else
        {
            // Таванът на реда се прилага МЪЛЧАЛИВО при събиране, а не с отказ:
            // човекът е натиснал „добави“ втори път, количката има какво да
            // покаже, и отказ тук би изглеждал като провал на действието.
            // Предупреждението за наличност го поема изгледът.
            sastestvusht.Quantity = Math.Min(
                sastestvusht.Quantity + request.Quantity,
                CartLimits.MaksimumKolichestvoNaRed);
        }

        await ZapishiAsync(kolichka, cancellationToken);

        return Result<CartView>.Success(await IzgledAsync(kolichka.Id, cancellationToken));
    }

    public async Task<Result<CartView>> UpdateQuantityAsync(
        CartOwner owner,
        Guid itemId,
        UpdateCartItemRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Quantity < CartLimits.MinimumKolichestvoNaRed
            || request.Quantity > CartLimits.MaksimumKolichestvoNaRed)
        {
            return Result<CartView>.Failure(
                "cart.quantity_out_of_range",
                $"Количеството е от {CartLimits.MinimumKolichestvoNaRed} до "
                    + $"{CartLimits.MaksimumKolichestvoNaRed} броя.");
        }

        var kolichka = await NameriAsync(owner, cancellationToken);

        if (kolichka is null)
        {
            return Result<CartView>.Failure("cart.item_not_found", "Този ред го няма.");
        }

        var red = await _context.CartItems
            .FirstOrDefaultAsync(
                item => item.Id == itemId && item.CartId == kolichka.Id,
                cancellationToken);

        // Чужд ред не се отличава от несъществуващ — същото правило като при
        // адресите (Етап 9): отделен 403 потвърждава, че редът съществува.
        if (red is null)
        {
            return Result<CartView>.Failure("cart.item_not_found", "Този ред го няма.");
        }

        red.Quantity = request.Quantity;
        await ZapishiAsync(kolichka, cancellationToken);

        return Result<CartView>.Success(await IzgledAsync(kolichka.Id, cancellationToken));
    }

    public async Task<Result<CartView>> RemoveAsync(
        CartOwner owner,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var kolichka = await NameriAsync(owner, cancellationToken);

        if (kolichka is null)
        {
            return Result<CartView>.Failure("cart.item_not_found", "Този ред го няма.");
        }

        var red = await _context.CartItems
            .FirstOrDefaultAsync(
                item => item.Id == itemId && item.CartId == kolichka.Id,
                cancellationToken);

        if (red is null)
        {
            return Result<CartView>.Failure("cart.item_not_found", "Този ред го няма.");
        }

        _context.CartItems.Remove(red);
        await ZapishiAsync(kolichka, cancellationToken);

        return Result<CartView>.Success(await IzgledAsync(kolichka.Id, cancellationToken));
    }

    public async Task<Result<CartView>> ClearAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default)
    {
        var kolichka = await NameriAsync(owner, cancellationToken);

        if (kolichka is null)
        {
            return Result<CartView>.Success(await PrazenIzgledAsync(cancellationToken));
        }

        var redove = await _context.CartItems
            .Where(red => red.CartId == kolichka.Id)
            .ToListAsync(cancellationToken);

        _context.CartItems.RemoveRange(redove);
        await ZapishiAsync(kolichka, cancellationToken);

        return Result<CartView>.Success(await IzgledAsync(kolichka.Id, cancellationToken));
    }

    public async Task SliyAsync(
        Guid guestCartId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var gost = await _context.Carts
            .Include(kolichka => kolichka.Items)
            .FirstOrDefaultAsync(
                kolichka => kolichka.Id == guestCartId && kolichka.UserId == null,
                cancellationToken);

        if (gost is null || gost.Items.Count == 0)
        {
            // Нищо за пренасяне. Празната гост-количка все пак се маха, за да
            // не остане запис без причина да съществува.
            if (gost is not null)
            {
                _context.Carts.Remove(gost);
                await _context.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        var negovata = await _context.Carts
            .Include(kolichka => kolichka.Items)
            .FirstOrDefaultAsync(kolichka => kolichka.UserId == userId, cancellationToken);

        if (negovata is null)
        {
            // Няма профилна количка: гост-количката СТАВА профилна. По-евтино
            // от пренасяне ред по ред и без миг, в който редовете са на две
            // места.
            gost.UserId = userId;
            gost.LastActivityAt = _clock.Now;
            await _context.SaveChangesAsync(cancellationToken);
            return;
        }

        foreach (var red in gost.Items)
        {
            var sashtiyat = negovata.Items.FirstOrDefault(
                negov => negov.ProductVariantId == red.ProductVariantId
                    && negov.EngravingText == red.EngravingText);

            if (sashtiyat is null)
            {
                if (negovata.Items.Count >= CartLimits.MaksimumRedove)
                {
                    // Таванът спира пренасянето, но не и входа: вход, който
                    // пада заради пълна количка, е по-лош от количка, в която
                    // липсва ред.
                    break;
                }

                negovata.Items.Add(new CartItem
                {
                    CartId = negovata.Id,
                    ProductVariantId = red.ProductVariantId,
                    Quantity = red.Quantity,
                    EngravingText = red.EngravingText,
                    PriceAtAdd = red.PriceAtAdd,
                });
            }
            else
            {
                sashtiyat.Quantity = Math.Min(
                    sashtiyat.Quantity + red.Quantity,
                    CartLimits.MaksimumKolichestvoNaRed);
            }
        }

        negovata.LastActivityAt = _clock.Now;
        _context.Carts.Remove(gost);
        await _context.SaveChangesAsync(cancellationToken);
    }

    // --- Самоличност --------------------------------------------------------

    /// <summary>
    /// Количката на този собственик, или null. Влезлият ползва профилната си
    /// количка дори когато бисквитката още носи стар ключ от преди входа —
    /// затова `UserId` се проверява ПЪРВИ.
    /// </summary>
    private async Task<Cart?> NameriAsync(CartOwner owner, CancellationToken cancellationToken)
    {
        if (owner.UserId is { } potrebitel)
        {
            return await _context.Carts
                .FirstOrDefaultAsync(kolichka => kolichka.UserId == potrebitel, cancellationToken);
        }

        if (owner.GuestCartId is { } klyuch)
        {
            return await _context.Carts
                .FirstOrDefaultAsync(
                    kolichka => kolichka.Id == klyuch && kolichka.UserId == null,
                    cancellationToken);
        }

        return null;
    }

    private async Task<Cart> SazdayAsync(CartOwner owner, CancellationToken cancellationToken)
    {
        var kolichka = new Cart
        {
            UserId = owner.UserId,
            LastActivityAt = _clock.Now,
        };

        // Ключът на гост-количката идва от бисквитката, ако браузърът носи
        // такава: иначе човек, който добавя от два таба, получава две колички.
        if (owner.UserId is null && owner.GuestCartId is { } klyuch && klyuch != Guid.Empty)
        {
            kolichka.Id = klyuch;
        }

        _context.Carts.Add(kolichka);
        await _context.SaveChangesAsync(cancellationToken);

        return kolichka;
    }

    /// <summary>
    /// Записва промяната и отбелязва количката като пипната.
    ///
    /// <c>NameriAsync</c> и <c>SazdayAsync</c> нарочно четат БЕЗ
    /// `AsNoTracking`: единицата трябва да е проследена, за да стигне
    /// `LastActivityAt` до базата. Изгледът, който се чете след това, е
    /// отделна заявка и той е без проследяване.
    /// </summary>
    private async Task ZapishiAsync(Cart kolichka, CancellationToken cancellationToken)
    {
        kolichka.LastActivityAt = _clock.Now;
        await _context.SaveChangesAsync(cancellationToken);
    }

    // --- Изгледът -----------------------------------------------------------

    private async Task<CartView> PrazenIzgledAsync(CancellationToken cancellationToken)
    {
        var prag = await PragAsync(cancellationToken);
        var sastoyanie = DomainFreeShipping.Sastoyanie(0m, prag);

        return new CartView(
            Items: [],
            ItemCount: 0,
            LineCount: 0,
            Subtotal: 0m,
            SubtotalLeva: 0m,
            HasUnavailable: false,
            MaxEngravingExtraDays: 0,
            FreeShipping: Lenta(sastoyanie));
    }

    private async Task<CartView> IzgledAsync(Guid cartId, CancellationToken cancellationToken)
    {
        var sega = _clock.Now;

        var redove = await _context.CartItems
            .AsNoTracking()
            .Where(red => red.CartId == cartId)
            .OrderBy(red => red.CreatedAt)
            .Select(red => new
            {
                red.Id,
                red.ProductVariantId,
                red.Quantity,
                red.EngravingText,
                red.PriceAtAdd,
                Variant = new
                {
                    red.ProductVariant!.Sku,
                    red.ProductVariant!.Price,
                    red.ProductVariant!.SalePrice,
                    red.ProductVariant!.SaleStartsAt,
                    red.ProductVariant!.SaleEndsAt,
                    red.ProductVariant!.TrackStock,
                    red.ProductVariant!.Stock,
                    red.ProductVariant!.LowStockThreshold,
                    red.ProductVariant!.StockStatus,
                    red.ProductVariant!.IsActive,
                    red.ProductVariant!.ProductImageId,

                    // Класът — в СЪЩАТА заявка (LEFT JOIN): броят заявки на
                    // количката не бива да расте заради надбавката (Р319).
                    KlasIme = red.ProductVariant!.ShippingClass!.Name,
                    KlasNadbavka = (decimal?)red.ProductVariant!.ShippingClass!.Surcharge,
                },
                Produkt = new
                {
                    Id = red.ProductVariant!.ProductId,
                    red.ProductVariant!.Product!.Name,
                    red.ProductVariant!.Product!.Slug,
                    red.ProductVariant!.Product!.Status,
                    red.ProductVariant!.Product!.EngravingPrice,
                    red.ProductVariant!.Product!.EngravingExtraDays,
                },
            })
            .ToListAsync(cancellationToken);

        var etiketi = await EtiketiAsync(
            redove.Select(red => red.ProductVariantId).ToList(),
            cancellationToken);

        var snimki = await SnimkiAsync(
            redove.Select(red => red.Produkt.Id).Distinct().ToList(),
            redove.Select(red => red.Variant.ProductImageId).OfType<Guid>().Distinct().ToList(),
            cancellationToken);

        var izgledi = new List<CartItemView>(redove.Count);
        var fakti = new List<CartLineFacts>(redove.Count);

        // Надбавката е от редовете в сумата (Р104) — със същия белег `dostapen`,
        // за да не се разминат: недостъпният ред не оскъпява доставката.
        var zaNadbavkata = new List<SurchargeLine>(redove.Count);

        foreach (var red in redove)
        {
            var dostapen = red.Variant.IsActive
                && red.Produkt.Status == ProductStatus.Published;

            zaNadbavkata.Add(new SurchargeLine(red.Variant.KlasIme, red.Variant.KlasNadbavka, dostapen));

            var cenaNaVariant = VariantPrice.Tekushta(
                red.Variant.Price,
                red.Variant.SalePrice,
                red.Variant.SaleStartsAt,
                red.Variant.SaleEndsAt,
                sega);

            // Гравирането се надценява по ТЕКУЩАТА цена на продукта, не по
            // онази при добавянето: услугата е същата и се плаща днес.
            var cenaNaGravirane = red.EngravingText is null
                ? null
                : red.Produkt.EngravingPrice is > 0m
                    ? red.Produkt.EngravingPrice
                    : null;

            var edinichna = CartMath.EdinichnaCena(cenaNaVariant, cenaNaGravirane);

            var nalichnost = new StockFacts(
                red.Variant.TrackStock,
                red.Variant.Stock,
                red.Variant.LowStockThreshold,
                red.Variant.StockStatus);

            var preduprezhdenie = Preduprezhdenie(
                dostapen,
                nalichnost,
                red.Quantity,
                edinichna,
                red.PriceAtAdd);

            var snimka = red.Variant.ProductImageId is { } svoya
                && snimki.PoSnimka.TryGetValue(svoya, out var negovata)
                    ? negovata
                    : snimki.PoProdukt.GetValueOrDefault(red.Produkt.Id);

            izgledi.Add(new CartItemView(
                Id: red.Id,
                ProductId: red.Produkt.Id,
                ProductVariantId: red.ProductVariantId,
                ProductName: red.Produkt.Name,
                ProductSlug: red.Produkt.Slug,
                VariantSku: red.Variant.Sku,
                VariantLabel: etiketi.GetValueOrDefault(red.ProductVariantId),
                ImageMediaAssetId: snimka?.MediaAssetId,
                ImageAlt: snimka?.AltText,
                Quantity: red.Quantity,
                UnitPrice: edinichna,
                UnitPriceLeva: Money.Leva(edinichna),
                LineTotal: dostapen ? edinichna * red.Quantity : 0m,
                LineTotalLeva: dostapen ? Money.Leva(edinichna * red.Quantity) : 0m,
                PriceAtAdd: red.PriceAtAdd,
                EngravingText: red.EngravingText,
                EngravingPrice: cenaNaGravirane,
                EngravingExtraDays: red.EngravingText is null
                    ? 0
                    : red.Produkt.EngravingExtraDays ?? 0,
                Available: dostapen,
                Stock: StockAvailability.Pokazano(nalichnost),
                Warning: preduprezhdenie.ToString(),
                MaxQuantity: StockAvailability.NayMnogo(nalichnost)));

            fakti.Add(new CartLineFacts(red.Quantity, edinichna, dostapen));
        }

        var sumi = CartMath.Sumi(fakti);
        var prag = await PragAsync(cancellationToken);
        var sastoyanie = DomainFreeShipping.Sastoyanie(sumi.MezhdinnaSuma, prag);

        var nadbavka = ShippingSurcharge.Izberi(zaNadbavkata);

        return new CartView(
            Items: izgledi,
            ItemCount: sumi.BroyArtikuli,
            LineCount: sumi.BroyRedove,
            Subtotal: sumi.MezhdinnaSuma,
            SubtotalLeva: Money.Leva(sumi.MezhdinnaSuma),
            HasUnavailable: sumi.ImaNedostapni,
            MaxEngravingExtraDays: izgledi.Count == 0
                ? 0
                : izgledi.Max(red => red.EngravingExtraDays),
            FreeShipping: Lenta(sastoyanie),
            Surcharge: nadbavka?.Amount ?? 0m,
            SurchargeName: nadbavka?.Name);
    }

    /// <summary>
    /// Кое предупреждение носи редът. Редът е един, затова и
    /// предупреждението е едно: показани наведнъж, две предупреждения на един
    /// ред се четат като две различни причини да не се купи.
    ///
    /// Подредбата е по тежест: недостъпният продукт изяжда всичко останало
    /// (безсмислено е да се казва, че цената му се е променила), изчерпаният —
    /// недостига, а промяната на цената е последна, защото е единствената, при
    /// която редът пак може да се купи такъв, какъвто е.
    /// </summary>
    private static CartLineWarning Preduprezhdenie(
        bool dostapen,
        StockFacts nalichnost,
        int kolichestvo,
        decimal edinichna,
        decimal priDobavyane)
    {
        if (!dostapen)
        {
            return CartLineWarning.Nedostapen;
        }

        if (!StockAvailability.MozheDaSeKupi(nalichnost))
        {
            return CartLineWarning.Izcherpan;
        }

        if (!StockAvailability.Stiga(nalichnost, kolichestvo))
        {
            return CartLineWarning.NedostatachnaNalichnost;
        }

        return edinichna != priDobavyane
            ? CartLineWarning.PromenenaCena
            : CartLineWarning.Nyama;
    }

    private static FreeShippingView Lenta(FreeShippingFacts fakti) =>
        new(
            Show: fakti.Pokazva,
            Reached: fakti.Dostignat,
            Threshold: fakti.Prag,
            ThresholdLeva: Money.Leva(fakti.Prag),
            Remaining: fakti.Ostatak,
            RemainingLeva: Money.Leva(fakti.Ostatak),
            Progress: fakti.Dyal);

    private async Task<decimal> PragAsync(CancellationToken cancellationToken)
    {
        var stoynost = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == ShopSettingKeys.PragBezplatnaDostavka)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return DomainFreeShipping.OtNastroyka(stoynost);
    }

    /// <summary>
    /// Етикетът на варианта („Черен · Средно“) — стойностите по осите, слети в
    /// един ред. Количката не показва селектор, значи не ѝ трябват осите
    /// поотделно; трябва ѝ един човешки ред под името на продукта.
    /// </summary>
    private Task<Dictionary<Guid, string>> EtiketiAsync(
        IReadOnlyCollection<Guid> varianti,
        CancellationToken cancellationToken) =>
        // Етап 13 извади правилото в `VariantLabels`: складът го поиска втори
        // път, а два преписа на една подредба се разминават при първия нов
        // атрибут — и тогава количката казва „Черна · EF“, а складът
        // „EF · Черна“ за един и същ вариант.
        VariantLabels.ZaVariantiteAsync(_context, varianti, cancellationToken);

    private async Task<(Dictionary<Guid, SnimkaRed> PoProdukt, Dictionary<Guid, SnimkaRed> PoSnimka)>
        SnimkiAsync(
            IReadOnlyCollection<Guid> produkti,
            IReadOnlyCollection<Guid> snimki,
            CancellationToken cancellationToken)
    {
        if (produkti.Count == 0)
        {
            return ([], []);
        }

        var redove = await _context.ProductImages
            .AsNoTracking()
            .Where(snimka => produkti.Contains(snimka.ProductId) || snimki.Contains(snimka.Id))
            .Select(snimka => new
            {
                snimka.Id,
                snimka.ProductId,
                snimka.MediaAssetId,
                snimka.AltText,
                OtBibliotekata = _context.MediaAssets
                    .Where(fayl => fayl.Id == snimka.MediaAssetId)
                    .Select(fayl => fayl.AltText)
                    .FirstOrDefault(),
                Glavna = snimka.Role == ProductImageRole.Main,
                snimka.SortOrder,
            })
            .ToListAsync(cancellationToken);

        // Вариантът със своя снимка я ползва; останалите падат на главната на
        // продукта. Същата подредба като в галерията: главната, после по ред.
        var poProdukt = redove
            .GroupBy(snimka => snimka.ProductId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .OrderByDescending(snimka => snimka.Glavna)
                    .ThenBy(snimka => snimka.SortOrder)
                    .Select(snimka => new SnimkaRed(
                        snimka.MediaAssetId,
                        ImageAltText.Za(snimka.AltText, snimka.OtBibliotekata)))
                    .First());

        var poSnimka = redove.ToDictionary(
            snimka => snimka.Id,
            snimka => new SnimkaRed(
                snimka.MediaAssetId,
                ImageAltText.Za(snimka.AltText, snimka.OtBibliotekata)));

        return (poProdukt, poSnimka);
    }

    /// <summary>
    /// Клас, не struct: продукт без нито една снимка е законно състояние, а
    /// `GetValueOrDefault` върху struct връща нула вместо „няма“ — тоест ид
    /// `00000000-…`, което витрината би поискала от хранилището.
    /// </summary>
    private sealed record SnimkaRed(Guid MediaAssetId, string? AltText);
}
