using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Media;
using Pero.Domain.Seo;
using Pero.Domain.Stock;

namespace Pero.Application.Catalog;

/// <summary>
/// Продуктовата страница с една заявка на блок (решение Р74).
///
/// **Защо изобщо е отделна услуга.** `ProductService` от Етап 5 е админски:
/// връща `ProductDetail` с състояние, липси за публикуване и SEO полета, и НЕ
/// носи галерията, вариантите и спецификациите наведнъж. Витрината иска точно
/// обратното — всичко за показване, нищо за редактиране. Опит да се обслужат
/// двете от един изглед би значел или админски полета в публичен отговор, или
/// две форми в един метод; същата причина, поради която Р60 раздели
/// `/api/catalog` от `/api/products`.
///
/// **Какво НЕ прави.** Не решава кои секции да се рисуват — това е чиста
/// функция в домейна (<see cref="ProductSections"/>) и отговорът носи
/// резултата ѝ. Не смята и зачертаната цена (<see cref="ReferencePrice"/>),
/// нито състоянията на бутоните (<see cref="VariantMatrix"/>). Услугата чете
/// от базата и подава на правилата — така правилата са покрити с единични
/// тестове, без да се вдига база.
/// </summary>
public class ProductPageService : IProductPageService
{
    private readonly IPeroDbContext _context;
    private readonly CatalogCards _karti;

    public ProductPageService(IPeroDbContext context, CatalogCards karti)
    {
        _context = context;
        _karti = karti;
    }

    public async Task<Result<ProductPage>> PageAsync(
        string slug,
        string? variant,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .AsNoTracking()
            .Include(red => red.Brand)
            .Include(red => red.ProductSeries)
            .Include(red => red.Category)
            .FirstOrDefaultAsync(red => red.Slug == slug, cancellationToken);

        if (produkt is null)
        {
            return Result<ProductPage>.Failure(
                "catalog.product_not_found", "Няма такъв продукт.");
        }

        // Р41 и Р79: свалените от продажба са 410, не 404. Контролерът
        // превежда кода в статус; тук се казва само КОЙ отказ е.
        if (ProductStatusRules.IsWithdrawn(produkt.Status, produkt.PublishedAt))
        {
            return Result<ProductPage>.Failure(
                "catalog.product_withdrawn", "Продуктът е свален от продажба.");
        }

        // В кошчето, изчерпан, очакващ преглед или насрочен и никога
        // непубликуван (Р173, Р178, Р224): отвън никой не го е виждал, затова
        // отговорът е същият като за непознат адрес. Без това той би се
        // отворил долу като чернова — а прегледът преди публикуване е право
        // само на черновата; страница в магазина има само публикуваният.
        if (produkt.Status is ProductStatus.Trashed
            or ProductStatus.Discontinued
            or ProductStatus.PendingReview
            or ProductStatus.Scheduled)
        {
            return Result<ProductPage>.Failure(
                "catalog.product_not_found", "Няма такъв продукт.");
        }

        // Черновата НЕ е отказ: редакторът трябва да види страницата, преди
        // да я публикува (същото правило като в Етап 6). Но тя носи `noindex`
        // — затова състоянието излиза в отговора. До проверката на Етап 8
        // правилото беше само записано в интерфейса: страницата се отваряше,
        // а `meta robots` идваше от настройките по адрес, тоест „index“.

        var varianti = await VariantiAsync(produkt.Id, cancellationToken);
        var osi = await OsiAsync(produkt.Id, cancellationToken);
        var izbran = IzberiVariant(varianti, variant);

        var galeriya = await GaleriyaAsync(produkt.Id, cancellationToken);
        var podredena = GalleryRules.Podredi(galeriya.Select(ToShot));
        var zavartane = await ZavartaneAsync(produkt.Id, cancellationToken);

        var svoystva = await SvoystvaAsync(produkt.Id, cancellationToken);
        var akcenti = svoystva
            .SelectMany(grupa => grupa.Rows)
            .Where(red => red.IsHighlight)
            .Take(ProductSections.MaksimumAkcenti)
            .ToList();

        // Посоката в таблицата е една: `ProductId` е КОНСУМАТИВЪТ, а
        // `CompatibleWithProductId` — инструментът, на който пасва. Значи
        // „съвместими консумативи“ при инструмента чете ОБРАТНАТА колона, а
        // „подходящо за“ при консуматива — правата. Беше наопаки до проверката
        // на Етап 8: писалката показваше своите инструменти (празно), а
        // патрончето — своите консумативи (пак празно), и двете секции мълчаха
        // една за друга, без нито една грешка.
        var savmestimi = await SavmestimiAsync(produkt.Id, obratno: true, cancellationToken);
        var podhodyashto = await SavmestimiAsync(produkt.Id, obratno: false, cancellationToken);
        var poVisokKlas = await UpsellsAsync(produkt.Id, cancellationToken);
        var variacii = await VariaciiAsync(produkt.Id, cancellationToken);

        // Избраното на ръка вече е по-горе на същата страница (Р212), а
        // братята от групата вариации са в редицата кръгчета (И8): един
        // продукт не стои на страницата два пъти.
        var alternativi = await AlternativiAsync(
            produkt,
            poVisokKlas.Select(karta => karta.Id)
                .Concat(variacii.Select(vrazka => vrazka.ProductId))
                .ToList(),
            cancellationToken);

        var fakti = new ProductFacts(
            produkt.Kind,
            HasVariantAxes: osi.Count > 0 && varianti.Count > 1,
            produkt.EngravingAllowed,
            akcenti.Count,
            HasAxisHelp: osi.Any(os => !string.IsNullOrWhiteSpace(os.HelpText)),
            savmestimi.Count,
            podhodyashto.Count,
            alternativi.Count,
            poVisokKlas.Count,
            VariationCount: variacii.Count);

        var sekcii = Enum.GetValues<ProductSection>()
            .Where(sekciya => ProductSections.Pokazva(sekciya, fakti))
            .Select(sekciya => sekciya.ToString())
            .ToList();

        var trohi = await TrohiAsync(produkt, cancellationToken);
        var izglednaOs = await SelektoriAsync(osi, varianti, izbran, cancellationToken);

        var aktivna = GalleryRules.Aktiven(podredena, izbran?.ImageId);
        var kratko = ReadMore.Split(produkt.ShortDescription);
        var opisanie = ReadMore.Split(produkt.Description);
        var ceni = varianti.Where(red => red.IsActive).Select(red => red.Price).ToList();

        // Един час за целия отговор: взет два пъти, той би дал в секундата на
        // края стара цена с вече минал край.
        var sega = DateTimeOffset.UtcNow;

        return Result<ProductPage>.Success(new ProductPage(
            produkt.Id,
            produkt.Name,
            produkt.Slug,
            PublicPaths.Product(produkt.Slug),
            produkt.Kind.ToString(),
            ProductKindLabel.Na(produkt.Kind),

            produkt.Brand?.Name ?? string.Empty,
            produkt.Brand is null ? null : PublicPaths.Brand(produkt.Brand.Slug),
            produkt.ProductSeries?.Name,
            produkt.ProductSeries is null || produkt.Brand is null
                ? null
                : PublicPaths.Series(produkt.Brand.Slug, produkt.ProductSeries.Slug),

            kratko.Visible,
            kratko.Rest,
            produkt.ShortDescriptionText,
            opisanie.Visible,
            opisanie.Rest,

            trohi,
            galeriya,
            aktivna,

            izglednaOs,
            await IzgledNaVariantaAsync(izbran, sega, cancellationToken),
            fakti.HasVariantAxes,

            akcenti,
            svoystva,

            // Пита се СЕКЦИЯТА, не отметката. Патронче с вдигната отметка
            // „гравиране“ е законно състояние в панела — матрицата 11.3 го
            // отрязва, защото консуматив не се гравира. Отговор, който носи
            // условията на гравиране за секция, която не се показва, е
            // противоречие в себе си: витрината или ще ги покаже, или ще
            // покаже половин секция.
            sekcii.Contains(nameof(ProductSection.Engraving))
                ? new ProductEngraving(
                    produkt.EngravingMaxChars,
                    produkt.EngravingPrice,
                    Money.Leva(produkt.EngravingPrice),
                    produkt.EngravingExtraDays)
                : null,

            new ProductLegal(
                produkt.ManufacturerName ?? string.Empty,
                produkt.ManufacturerAddress ?? string.Empty,
                produkt.EuResponsibleName,
                produkt.EuResponsibleAddress,
                produkt.SafetyWarnings),

            savmestimi,
            podhodyashto,
            alternativi,

            sekcii,

            ceni.Count == 0 ? null : ceni.Min(),
            ceni.Count == 0 ? null : ceni.Max(),
            varianti.Any(red => red.IsActive && StockAvailability.MozheDaSeKupi(red.Nalichnost)),
            produkt.Status == ProductStatus.Draft,
            sega,
            poVisokKlas,
            variacii,
            zavartane));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogCard>> WithdrawnAlternativesAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        var produkt = await _context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Slug == slug, cancellationToken);

        // Същото правило като в `PageAsync`, питано след четенето: EF не го
        // превежда към SQL, а преписано в заявката би се разминало с него.
        return produkt is null
            || !ProductStatusRules.IsWithdrawn(produkt.Status, produkt.PublishedAt)
                ? []
                : await AlternativiAsync(produkt, [], cancellationToken);
    }

    // --- Вариантите --------------------------------------------------------

    /// <summary>Един вариант, прочетен от базата, с осите си.</summary>
    private sealed record VariantRed(
        Guid Id,
        string? Sku,
        decimal Price,
        decimal? SalePrice,
        DateTimeOffset? SaleStartsAt,
        DateTimeOffset? SaleEndsAt,
        StockFacts Nalichnost,
        int? PackSize,
        Guid? ImageId,
        bool IsActive,
        Dictionary<Guid, Guid> Axes,
        Dictionary<string, string> AxisLabels,
        string? Gtin,
        string? Mpn);

    /// <summary>Една ос на вариация, с стойностите си.</summary>
    private sealed record OsRed(
        Guid AttributeId,
        string Name,
        string Slug,
        string? HelpText,
        AttributeInputKind Kind,
        int SortOrder,
        List<OsStoynost> Values);

    private sealed record OsStoynost(
        Guid Id,
        string Name,
        string? ShortLabel,
        string? SwatchHex,
        string? SwatchHex2,
        Guid? SwatchMediaAssetId,
        int SortOrder);

    /// <summary>
    /// Включените варианти с осите си: две заявки, не N+1. Осите на един вариант
    /// се събират в речник атрибут → стойност, защото точно този вид ги иска
    /// <see cref="VariantMatrix"/>.
    ///
    /// Изключеният не влиза: заради него страницата би показала избор, какъвто
    /// няма (Р211).
    /// </summary>
    private async Task<List<VariantRed>> VariantiAsync(
        Guid produkt,
        CancellationToken cancellationToken)
    {
        var redove = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.ProductId == produkt && variant.IsActive)
            // Подредбата решава кой вариант е по подразбиране (`PoPodrazbirane`
            // взема първия наличен), затова тя трябва да е СМИСЛЕНА, а не само
            // стабилна. Артикулният номер е вторият ключ, защото `SortOrder` е
            // нула, докато търговецът не я е пипал — а подредба само по `Id`
            // връща случаен вариант: идентификаторите са Guid v7, които са
            // нарастващи по МИЛИСЕКУНДА, и варианти, записани в една и съща
            // милисекунда, се подреждат на случаен принцип. Точно това въртеше
            // цената на продуктовата страница от пуск на пуск.
            .OrderBy(variant => variant.SortOrder)
            .ThenBy(variant => variant.Sku)
            .ThenBy(variant => variant.Id)
            .Select(variant => new
            {
                variant.Id,
                variant.Sku,
                variant.Price,
                variant.SalePrice,
                variant.SaleStartsAt,
                variant.SaleEndsAt,
                variant.TrackStock,
                variant.Stock,
                variant.LowStockThreshold,
                variant.StockStatus,
                variant.PackSize,
                variant.ProductImageId,
                variant.IsActive,
                variant.Gtin,
                variant.Mpn,
            })
            .ToListAsync(cancellationToken);

        var osi = await _context.ProductVariantValues
            .AsNoTracking()
            .Where(os =>
                os.ProductVariant != null
                && os.ProductVariant.ProductId == produkt
                && os.ProductVariant.IsActive)
            .Select(os => new
            {
                os.ProductVariantId,
                os.AttributeId,
                os.AttributeValueId,
                AtributIme = os.Attribute!.Name,
                StoynostIme = os.AttributeValue!.Name,
            })
            .ToListAsync(cancellationToken);

        var poVariant = osi.GroupBy(os => os.ProductVariantId).ToDictionary(
            grupa => grupa.Key,
            grupa => grupa.ToList());

        return redove
            .Select(red =>
            {
                var negovite = poVariant.GetValueOrDefault(red.Id) ?? [];

                return new VariantRed(
                    red.Id,
                    red.Sku,
                    red.Price,
                    red.SalePrice,
                    red.SaleStartsAt,
                    red.SaleEndsAt,
                    new StockFacts(
                        red.TrackStock, red.Stock, red.LowStockThreshold, red.StockStatus),
                    red.PackSize,
                    red.ProductImageId,
                    red.IsActive,
                    negovite.ToDictionary(os => os.AttributeId, os => os.AttributeValueId),
                    negovite.ToDictionary(os => os.AtributIme, os => os.StoynostIme),
                    red.Gtin,
                    red.Mpn);
            })
            .ToList();
    }

    /// <summary>
    /// Осите на продукта: атрибутите, по които вариантите му се различават, с
    /// всичките си стойности и с помощния си текст (Р31 — секция 11 от
    /// проучването).
    ///
    /// Стойностите идват от атрибута, не от вариантите: ако продуктът няма
    /// зелен вариант, зеленото просто не се показва. Показват се само
    /// стойностите, които ПОНЕ ЕДИН включен вариант носи — инак селекторът би бил пълен
    /// с невъзможни бутони.
    /// </summary>
    private async Task<List<OsRed>> OsiAsync(Guid produkt, CancellationToken cancellationToken)
    {
        var redove = await _context.ProductVariantValues
            .AsNoTracking()
            .Where(os =>
                os.ProductVariant != null
                && os.ProductVariant.ProductId == produkt
                && os.ProductVariant.IsActive
                && os.Attribute != null
                && os.AttributeValue != null)
            .Select(os => new
            {
                os.AttributeId,
                AtributIme = os.Attribute!.Name,
                AtributAdres = os.Attribute.Slug,
                os.Attribute.HelpText,
                os.Attribute.InputKind,
                AtributRed = os.Attribute.SortOrder,
                os.AttributeValueId,
                StoynostIme = os.AttributeValue!.Name,
                os.AttributeValue.ShortLabel,
                os.AttributeValue.SwatchHex,
                os.AttributeValue.SwatchHex2,
                os.AttributeValue.SwatchMediaAssetId,
                StoynostRed = os.AttributeValue.SortOrder,
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => red.AttributeId)
            .Select(grupa => new OsRed(
                grupa.Key,
                grupa.First().AtributIme,
                grupa.First().AtributAdres,
                grupa.First().HelpText,
                grupa.First().InputKind,
                grupa.First().AtributRed,
                grupa
                    .GroupBy(red => red.AttributeValueId)
                    .Select(poStoynost => poStoynost.First())
                    .OrderBy(red => red.StoynostRed)
                    .ThenBy(red => red.StoynostIme)
                    .Select(red => new OsStoynost(
                        red.AttributeValueId,
                        red.StoynostIme,
                        red.ShortLabel,
                        red.SwatchHex,
                        red.SwatchHex2,
                        red.SwatchMediaAssetId,
                        red.StoynostRed))
                    .ToList()))
            .OrderBy(os => os.SortOrder)
            .ThenBy(os => os.Name)
            .ToList();
    }

    /// <summary>
    /// Кой вариант се показва. Артикулният номер от адреса бие всичко (Р75);
    /// непознат или изключен номер НЕ е отказ, а се пренебрегва — стара
    /// връзка към изваден вариант не бива да е задънен край.
    /// </summary>
    private static VariantRed? IzberiVariant(List<VariantRed> varianti, string? poiskan)
    {
        if (!string.IsNullOrWhiteSpace(poiskan))
        {
            var poSku = varianti.FirstOrDefault(red =>
                red.IsActive
                && red.Sku is not null
                && string.Equals(red.Sku, poiskan.Trim(), StringComparison.OrdinalIgnoreCase));

            if (poSku is not null)
            {
                return poSku;
            }
        }

        var fakti = varianti.Select(ToFact).ToList();
        var podrazbirane = VariantMatrix.PoPodrazbirane(fakti);

        return podrazbirane is { } izbran
            ? varianti.FirstOrDefault(red => red.Id == izbran.VariantId)
            : null;
    }

    private static VariantFact ToFact(VariantRed red) =>
        new(red.Id, red.Axes, red.IsActive, StockAvailability.MozheDaSeKupi(red.Nalichnost));

    // --- Селекторите и избраният вариант ------------------------------------

    /// <summary>
    /// Бутоните по ос, с трите състояния (Р75, Р76). Състоянието не се смята
    /// тук, а в <see cref="VariantMatrix"/> — услугата само подава фактите.
    /// </summary>
    private Task<IReadOnlyList<ProductAxis>> SelektoriAsync(
        List<OsRed> osi,
        List<VariantRed> varianti,
        VariantRed? izbran,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        var fakti = varianti.Select(ToFact).ToList();
        var izbor = izbran?.Axes ?? new Dictionary<Guid, Guid>();

        IReadOnlyList<ProductAxis> selektori = osi
            .Select(os => new ProductAxis(
                os.AttributeId,
                os.Name,
                os.Slug,
                os.HelpText,
                os.Kind.ToString(),
                os.Values
                    .Select(stoynost =>
                    {
                        var sastoyanie = VariantMatrix
                            .Sastoyanie(fakti, izbor, os.AttributeId, stoynost.Id);

                        return new ProductAxisValue(
                            stoynost.Id,
                            stoynost.Name,
                            stoynost.ShortLabel,
                            stoynost.SwatchHex,
                            stoynost.SwatchHex2,
                            stoynost.SwatchMediaAssetId,
                            sastoyanie.ToString(),
                            izbor.TryGetValue(os.AttributeId, out var izbrana)
                                && izbrana == stoynost.Id,

                            // Невъзможната стойност никъде не води (Р76): тя е
                            // видима и НЕАКТИВНА. Иначе Razor я рисува като
                            // неактивен надпис, а React ѝ дава връзка — и
                            // критерий 7 („същото без JavaScript“) пада заради
                            // едно поле.
                            sastoyanie == AxisValueState.Impossible
                                ? null
                                : KamKoyVariant(varianti, izbor, os.AttributeId, stoynost.Id));
                    })
                    .ToList()))
            .ToList();

        return Task.FromResult(selektori);
    }

    /// <summary>
    /// Към кой вариант води натискането на една стойност.
    ///
    /// Първо се пробва ТОЧНОТО съчетание: текущият избор със сменена само
    /// тази ос. Това е каквото посетителят очаква — „същата писалка, но
    /// синя“.
    ///
    /// Когато такъв вариант няма, но стойността ИМА свой вариант с друга
    /// стойност по другата ос, изборът не е задънен край: води се към първия
    /// такъв. Това е случаят на непълното съчетание — стойността съществува,
    /// просто не с този избор по другите оси.
    ///
    /// Извиква се само за стойности, които НЕ са невъзможни: невъзможната е
    /// неактивна по Р76 и повикващият ѝ дава `null`.
    /// </summary>
    private static string? KamKoyVariant(
        List<VariantRed> varianti,
        IReadOnlyDictionary<Guid, Guid> izbor,
        Guid os,
        Guid stoynost)
    {
        var nov = new Dictionary<Guid, Guid>(izbor) { [os] = stoynost };

        if (VariantMatrix.Nameri(varianti.Select(ToFact), nov) is { } tochen)
        {
            return varianti.First(red => red.Id == tochen.VariantId).Sku;
        }

        return varianti
            .FirstOrDefault(red =>
                red.IsActive
                && red.Axes.TryGetValue(os, out var negova)
                && negova == stoynost)
            ?.Sku;
    }

    /// <summary>
    /// Изгледът на избрания вариант, със зачертаната цена по правилото за 30
    /// дни (Р78). Историята се чете само за ТОЗИ вариант: цената е негова
    /// (Р40), значи и правилото е негово. Редовете ѝ казват какво е записано, а
    /// правилото пита какво е важало: превръща ги <see cref="PriceTimeline"/>
    /// (Р203).
    /// </summary>
    private async Task<ProductVariantView?> IzgledNaVariantaAsync(
        VariantRed? variant,
        DateTimeOffset sega,
        CancellationToken cancellationToken)
    {
        if (variant is null)
        {
            return null;
        }

        var tekushta = TekushtaCena(variant, sega);

        var istoriya = await _context.ProductPriceHistory
            .AsNoTracking()
            .Where(red => red.ProductVariantId == variant.Id)
            .Select(red => new PriceRecord(
                red.ChangedAt, red.Price, red.SalePrice, red.SaleStartsAt, red.SaleEndsAt))
            .ToListAsync(cancellationToken);

        var zachertana = ReferencePrice.Zachertana(
            PriceTimeline.Build(istoriya, sega), sega, tekushta);

        return new ProductVariantView(
            variant.Id,
            variant.Sku,
            tekushta,
            Money.Leva(tekushta),
            zachertana,
            Money.Leva(zachertana),
            ReferencePrice.Procent(zachertana, tekushta),
            StockAvailability.Pokazano(variant.Nalichnost),
            StockAvailability.MozheDaSeKupi(variant.Nalichnost),
            StockAvailability.PosledniBroyki(variant.Nalichnost),
            variant.ImageId,
            CenaZaEdinica(tekushta, variant.PackSize),
            variant.PackSize,
            variant.AxisLabels,
            VariantPrice.ActiveUntil(
                variant.SalePrice, variant.SaleStartsAt, variant.SaleEndsAt, sega),
            StockAvailability.NayMnogo(variant.Nalichnost),
            variant.Gtin,
            variant.Mpn);
    }

    /// <summary>
    /// Цената, която посетителят вижда. Самото правило живее в домейна
    /// (<see cref="VariantPrice"/>), защото количката е третият му читател —
    /// тук остава само разопаковането на реда.
    /// </summary>
    private static decimal TekushtaCena(VariantRed variant, DateTimeOffset sega) =>
        VariantPrice.Tekushta(
            variant.Price,
            variant.SalePrice,
            variant.SaleStartsAt,
            variant.SaleEndsAt,
            sega);

    /// <summary>
    /// Цената за брой (Р50). Изчислява се, не се въвежда: въведена, се
    /// разминава с цената при първата промоция.
    /// </summary>
    private static decimal? CenaZaEdinica(decimal cena, int? vOpakovka) =>
        vOpakovka is { } broy && broy > 1
            ? Math.Round(cena / broy, 2, MidpointRounding.AwayFromZero)
            : null;

    // --- Галерията ----------------------------------------------------------

    private async Task<IReadOnlyList<ProductGalleryImage>> GaleriyaAsync(
        Guid produkt,
        CancellationToken cancellationToken)
    {
        var redove = await _context.ProductImages
            .AsNoTracking()
            .Where(snimka => snimka.ProductId == produkt)
            .Select(snimka => new
            {
                snimka.Id,
                snimka.MediaAssetId,
                snimka.Role,
                snimka.SortOrder,
                snimka.AltText,
                OtBibliotekata = _context.MediaAssets
                    .Where(fayl => fayl.Id == snimka.MediaAssetId)
                    .Select(fayl => fayl.AltText)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return GalleryRules
            .Podredi(redove.Select(red => new GalleryShot(red.Id, red.Role, red.SortOrder)))
            .Select(podredena =>
            {
                var red = redove.First(snimka => snimka.Id == podredena.ImageId);

                return new ProductGalleryImage(
                    red.Id,
                    red.MediaAssetId,
                    red.Role?.ToString(),
                    EtiketNaRolyata(red.Role),
                    ImageAltText.Za(red.AltText, red.OtBibliotekata) ?? string.Empty);
            })
            .ToList();
    }

    /// <summary>
    /// Адресите на кадрите за 360° изглед, по реда на въртене. Версията е
    /// `gallery`: визуализаторът показва един кадър на цял панел, а `zoom` би
    /// смъкнал двайсет и четири файла по мегабайт за едно завъртане.
    /// </summary>
    private async Task<IReadOnlyList<string>> ZavartaneAsync(
        Guid produkt,
        CancellationToken cancellationToken)
    {
        var kadri = await _context.ProductSpinImages
            .AsNoTracking()
            .Where(kadar => kadar.ProductId == produkt)
            .OrderBy(kadar => kadar.SortOrder)
            .ThenBy(kadar => kadar.Id)
            .Select(kadar => kadar.MediaAssetId)
            .ToListAsync(cancellationToken);

        return kadri
            .Select(id => MediaUrls.Za(id, MediaVariants.Gallery))
            .ToList();
    }

    private static GalleryShot ToShot(ProductGalleryImage snimka) =>
        new(
            snimka.Id,
            Enum.TryParse<ProductImageRole>(snimka.Role, out var rolya) ? rolya : null,
            0);

    /// <summary>
    /// Етикетът на ролята, за екранния четец. „Мащабна референция“ казва
    /// повече от „снимка 3 от 7“ — а при точки вместо миниатюри 50% от
    /// участниците изобщо не намират допълнителните изображения.
    /// </summary>
    private static string? EtiketNaRolyata(ProductImageRole? rolya) => rolya switch
    {
        ProductImageRole.Main => "Основна снимка",
        ProductImageRole.Scale => "Мащабна референция",
        ProductImageRole.Texture => "Близък план",
        ProductImageRole.InHand => "В ръка",
        ProductImageRole.Box => "Кутия и комплектация",
        ProductImageRole.Detail => "Детайл",
        _ => null,
    };

    // --- Спецификациите -----------------------------------------------------

    /// <summary>
    /// Спецификациите, групирани по `AttributeGroups` (Етап 4). Ред без група
    /// отива в „Общи“ — празна група със заглавие е същият дефект като празна
    /// секция.
    ///
    /// Таблицата е ТЕКСТОВА нарочно (секция 12 от проучването): текстът се
    /// сравнява между варианти, между продукти и между сайтове, а снимка на
    /// таблица не се чете нито от екранен четец, нито от AI агент.
    /// </summary>
    private async Task<IReadOnlyList<ProductSpecGroup>> SvoystvaAsync(
        Guid produkt,
        CancellationToken cancellationToken)
    {
        var redove = await _context.ProductAttributeValues
            .AsNoTracking()
            .Where(svoystvo => svoystvo.ProductId == produkt)
            .Select(svoystvo => new
            {
                svoystvo.AttributeId,
                Etiket = svoystvo.Attribute!.Name,
                Edinica = svoystvo.Attribute.Unit,
                AtributRed = svoystvo.Attribute.SortOrder,
                Grupa = svoystvo.Attribute.Group == null
                    ? null
                    : svoystvo.Attribute.Group.Name,
                GrupaRed = svoystvo.Attribute.Group == null
                    ? int.MaxValue
                    : svoystvo.Attribute.Group.SortOrder,
                Rechnikova = svoystvo.AttributeValue == null
                    ? null
                    : svoystvo.AttributeValue.Name,
                svoystvo.RawValue,
                svoystvo.IsHighlight,
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => new { red.Grupa, red.GrupaRed })
            .OrderBy(grupa => grupa.Key.GrupaRed)
            .ThenBy(grupa => grupa.Key.Grupa)
            .Select(grupa => new ProductSpecGroup(
                grupa.Key.Grupa ?? "Общи",
                grupa
                    .GroupBy(red => red.AttributeId)
                    .OrderBy(poAtribut => poAtribut.First().AtributRed)
                    .ThenBy(poAtribut => poAtribut.First().Etiket)
                    .Select(poAtribut => new ProductSpecRow(
                        poAtribut.First().Etiket,
                        string.Join(
                            ", ",
                            poAtribut.Select(red =>
                                Stoynost(red.Rechnikova, red.RawValue, red.Edinica))),
                        poAtribut.Any(red => red.IsHighlight)))
                    .ToList()))
            .ToList();
    }

    /// <summary>
    /// Текстът на една стойност: от речника, или суровата с единицата.
    /// Единицата се слепва тук, защото спецификацията пази „139“, а не
    /// „139 мм“ (Р36).
    /// </summary>
    private static string Stoynost(string? rechnikova, string? surova, string? edinica)
    {
        if (!string.IsNullOrWhiteSpace(rechnikova))
        {
            return rechnikova;
        }

        var tekst = (surova ?? string.Empty).Trim();

        return string.IsNullOrEmpty(edinica) ? tekst : $"{tekst} {edinica}";
    }

    // --- Свързаните продукти ------------------------------------------------

    /// <summary>
    /// Съвместимите, в двете посоки (Р44). `obratno` сменя коя колона се
    /// чете: инструментът пита „кои консумативи стават за мен“, консумативът
    /// — „за кои инструменти ставам аз“, и двата въпроса четат ЕДНИ И СЪЩИ
    /// редове. Точно затова таблицата е една.
    /// </summary>
    private async Task<IReadOnlyList<CatalogCard>> SavmestimiAsync(
        Guid produkt,
        bool obratno,
        CancellationToken cancellationToken)
    {
        var idta = await _context.ProductCompatibility
            .AsNoTracking()
            .Where(red => obratno
                ? red.CompatibleWithProductId == produkt
                : red.ProductId == produkt)
            .OrderBy(red => red.SortOrder)
            .Select(red => obratno ? red.ProductId : red.CompatibleWithProductId)
            .ToListAsync(cancellationToken);

        return await PublikuvaniKartiAsync(idta, cancellationToken);
    }

    /// <summary>
    /// „От по-висок клас“ (Р212), в реда от панела. Обратното четене няма смисъл:
    /// че друг предлага този продукт, не го прави по-добър от него.
    /// </summary>
    private async Task<IReadOnlyList<CatalogCard>> UpsellsAsync(
        Guid produkt,
        CancellationToken cancellationToken)
    {
        var idta = await _context.ProductLinks
            .AsNoTracking()
            .Where(red => red.ProductId == produkt && red.Kind == ProductLinkKind.Upsell)
            .OrderBy(red => red.SortOrder)
            .ThenBy(red => red.LinkedProduct!.Number)
            .Select(red => red.LinkedProductId)
            .ToListAsync(cancellationToken);

        return await PublikuvaniKartiAsync(idta, cancellationToken);
    }

    /// <summary>Картите на закачените продукти, в подадения ред.</summary>
    private async Task<IReadOnlyList<CatalogCard>> PublikuvaniKartiAsync(
        List<Guid> idta,
        CancellationToken cancellationToken)
    {
        if (idta.Count == 0)
        {
            return [];
        }

        // Само публикуваните: връзка към чернова би показала карта, която
        // води до страница с `noindex` и без цена.
        var publikuvani = await _context.Products
            .AsNoTracking()
            .Where(red => idta.Contains(red.Id) && red.Status == ProductStatus.Published)
            .Select(red => red.Id)
            .ToListAsync(cancellationToken);

        var podredeni = idta.Where(publikuvani.Contains).ToList();

        return await _karti.KartiAsync(podredeni, null, cancellationToken);
    }

    /// <summary>
    /// Редицата „Вариации“ (Р221): публикуваните членове на групата на
    /// продукта, по общия ред, включително самият продукт. Миниатюрата е
    /// ГЛАВНАТА снимка на члена — същото четене като при картите (главна по
    /// роля, после по ред), не нов път. Продукт без група връща празно.
    /// </summary>
    private async Task<IReadOnlyList<ProductVariationLink>> VariaciiAsync(
        Guid produktId,
        CancellationToken cancellationToken)
    {
        var grupaId = await _context.VariantGroupMembers
            .AsNoTracking()
            .Where(chlen => chlen.ProductId == produktId)
            .Select(chlen => (Guid?)chlen.VariantGroupId)
            .FirstOrDefaultAsync(cancellationToken);

        if (grupaId is null)
        {
            return [];
        }

        // Само публикуваните: член в чернова или в кошчето не се показва, но
        // и не пада от групата — кошчето не пипа членството (Р222).
        var chlenove = await _context.VariantGroupMembers
            .AsNoTracking()
            .Where(chlen => chlen.VariantGroupId == grupaId
                && chlen.Product!.Status == ProductStatus.Published)
            .OrderBy(chlen => chlen.SortOrder)
            .ThenBy(chlen => chlen.ProductId)
            .Select(chlen => new
            {
                chlen.ProductId,
                chlen.Product!.Name,
                chlen.Product.Slug,
            })
            .ToListAsync(cancellationToken);

        if (chlenove.Count == 0)
        {
            return [];
        }

        var idta = chlenove.Select(chlen => chlen.ProductId).ToList();

        var snimki = await _context.ProductImages
            .AsNoTracking()
            .Where(snimka => idta.Contains(snimka.ProductId))
            .Select(snimka => new
            {
                snimka.ProductId,
                snimka.MediaAssetId,
                Glavna = snimka.Role == ProductImageRole.Main,
                snimka.SortOrder,
            })
            .ToListAsync(cancellationToken);

        var glavni = snimki
            .GroupBy(snimka => snimka.ProductId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .OrderByDescending(snimka => snimka.Glavna)
                    .ThenBy(snimka => snimka.SortOrder)
                    .First().MediaAssetId);

        return chlenove
            .Select(chlen => new ProductVariationLink(
                chlen.ProductId,
                chlen.Name,
                PublicPaths.Product(chlen.Slug),
                glavni.TryGetValue(chlen.ProductId, out var snimka) ? snimka : null,
                chlen.ProductId == produktId))
            .ToList();
    }

    /// <summary>
    /// Алтернативите (Р82): същата категория, подредени по близост на цената.
    ///
    /// Без препоръчваща система нарочно — тя иска поведение на посетители,
    /// каквото магазинът още не събира, а „случайни продукти от категорията“
    /// е по-лошо от нищо. Близостта на цената е единственото, което магазинът
    /// знае в деня на пускането, и то върши точно работата на секцията:
    /// „какво, ако не този“.
    /// </summary>
    /// <param name="vechePokazani">
    /// Продуктите, които страницата вече показва: един продукт не стои на нея два
    /// пъти (Р212).
    /// </param>
    private async Task<IReadOnlyList<CatalogCard>> AlternativiAsync(
        Product produkt,
        IReadOnlyList<Guid> vechePokazani,
        CancellationToken cancellationToken)
    {
        var kategoriya = produkt.CategoryId;

        var negovata = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.ProductId == produkt.Id && variant.IsActive)
            .MinAsync(variant => (decimal?)variant.Price, cancellationToken);

        var kandidati = await _context.Products
            .AsNoTracking()
            .Where(red =>
                red.Id != produkt.Id
                && !vechePokazani.Contains(red.Id)
                && red.CategoryId == kategoriya
                && red.Status == ProductStatus.Published)
            .Select(red => new
            {
                red.Id,
                Cena = red.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
            })
            .ToListAsync(cancellationToken);

        var idta = kandidati
            .OrderBy(red => negovata is null || red.Cena is null
                ? decimal.MaxValue
                : Math.Abs(red.Cena.Value - negovata.Value))
            .ThenBy(red => red.Id)
            .Take(CatalogLimits.AlternativiNaStranica)
            .Select(red => red.Id)
            .ToList();

        return await _karti.KartiAsync(idta, kategoriya, cancellationToken);
    }

    /// <summary>
    /// Трохите: каталожната пътека плюс марката и серията (секция 0.3).
    ///
    /// Проучването брои, че около 1 от 3 посетители влиза направо на
    /// продуктова страница, отвън. За него трохите са единственият контекст —
    /// и затова тук те носят и марката, която категорийната пътека не казва.
    /// </summary>
    private async Task<IReadOnlyList<CatalogCrumb>> TrohiAsync(
        Product produkt,
        CancellationToken cancellationToken)
    {
        var trohi = new List<CatalogCrumb>();

        if (produkt.Category is { } kategoriya)
        {
            var patNaIdta = CategoryTree.IdsInPath(kategoriya.Path);

            var redove = await _context.Categories
                .AsNoTracking()
                .Where(red => patNaIdta.Contains(red.Id))
                .Select(red => new { red.Id, red.Name, red.Slug })
                .ToListAsync(cancellationToken);

            var poId = redove.ToDictionary(red => red.Id);

            trohi.AddRange(patNaIdta
                .Where(poId.ContainsKey)
                .Select(id => new CatalogCrumb(
                    poId[id].Name,
                    PublicPaths.Category(poId[id].Slug))));
        }

        if (produkt.Brand is { } marka)
        {
            trohi.Add(new CatalogCrumb(marka.Name, PublicPaths.Brand(marka.Slug)));

            if (produkt.ProductSeries is { } seriya)
            {
                trohi.Add(new CatalogCrumb(
                    seriya.Name,
                    PublicPaths.Series(marka.Slug, seriya.Slug)));
            }
        }

        trohi.Add(new CatalogCrumb(produkt.Name, PublicPaths.Product(produkt.Slug)));

        return trohi;
    }
}
