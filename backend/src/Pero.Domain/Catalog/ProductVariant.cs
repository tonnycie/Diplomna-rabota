using Pero.Domain.Common;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;

namespace Pero.Domain.Catalog;

/// <summary>
/// Вариант: онова, което клиентът слага в количката.
///
/// Ф2.1 иска „вариативни продукти, при които всеки вариант има собствена
/// цена, снимка и наличност“, а Ф2.2 — наличност „по продукт и по отделен
/// вариант“. Проучването добавя най-важното структурно изискване в целия
/// документ: вариантите са варианти на ЕДНА страница, не отделни продукти.
///
/// У конкурента „с кутия“ и „без кутия“ са различни продукти и един модел
/// заема четири адреса. Измеримата цена на това е четворна: отзивите не
/// стигат прага от пет (продукт с 5 отзива има 270% по-висока вероятност за
/// покупка, при скъпите +380%); наличността не се вижда сравнително;
/// изчерпаният вариант е задънен край; сигналите за класиране се разреждат
/// между дузина почти еднакви адреса.
/// </summary>
public class ProductVariant : BaseEntity, IAuditable
{
    public const string AuditType = "product_variant";

    public const int SkuMaxLength = 64;

    public const int MpnMaxLength = 70;

    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    /// <summary>
    /// Артикулен номер, уникален в целия магазин. Проучването иска кодът да е
    /// видим в заглавния блок и да се обновява при смяна на варианта — тоест
    /// той е на варианта, не на продукта.
    ///
    /// Може да е празен при ЧЕРНОВА: редакторът често описва продукта, преди
    /// доставчикът да е дал номерата. Публикуването го иска (Р42), а
    /// уникалността е филтриран индекс — инак два чернови варианта без номер
    /// биха се ударили един в друг, защото SQL Server брои два NULL-а за
    /// еднакви в уникален индекс.
    /// </summary>
    public string? Sku { get; set; }

    /// <summary>
    /// Подписът на съчетанието (Р39). Празен при продукт без оси.
    /// Уникален в рамките на продукта — виж <see cref="VariantAxisKey"/>.
    /// </summary>
    public string AxisKey { get; set; } = string.Empty;

    /// <summary>
    /// Редовната цена в евро, с включен ДДС. Левовете се изчисляват при
    /// показване с фиксирания курс 1,95583 (Р48) — две колони биха позволили
    /// да се разминат.
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Промоционалната цена. Показва се зачертана редовната САМО когато тя е
    /// най-ниската от последните 30 дни — изчислява се от
    /// `ProductPriceHistory` в Етап 8, не по ръчна преценка.
    /// </summary>
    public decimal? SalePrice { get; set; }

    public DateTimeOffset? SaleStartsAt { get; set; }

    /// <summary>
    /// Край на промоцията. Проучването иска намалението да не продължава
    /// повече от месец: постоянно зачертана цена при луксозен предмет
    /// понижава възприеманата стойност, а тя е част от продукта.
    /// </summary>
    public DateTimeOffset? SaleEndsAt { get; set; }

    /// <summary>
    /// GTIN: баркодът на опаковката, само цифрите (Р210). Уникален в магазина,
    /// както артикулният номер, и излиза в данните за Google.
    /// </summary>
    public string? Gtin { get; set; }

    /// <summary>MPN: как производителят нарича точно този модел (Р210).</summary>
    public string? Mpn { get; set; }

    /// <summary>
    /// Бройките ЗА ПРОДАЖБА, не на рафта (Р205): поръчката ги сваля веднага, а
    /// стоката стои на рафта, докато се изпрати.
    ///
    /// Сменя се само от `StockLedger`, винаги с ред в книгата (Р206). Дали нещо
    /// може да се купи, се пита в <see cref="StockAvailability"/>, не тук: при
    /// вариант без следене числото е останало отпреди.
    /// </summary>
    public int Stock { get; set; }

    /// <summary>
    /// Следят ли се бройките. Без следене решава <see cref="StockStatus"/>
    /// (Р207).
    /// </summary>
    public bool TrackStock { get; set; } = true;

    /// <summary>Статусът на вариант без следене. При следен не значи нищо.</summary>
    public StockStatus StockStatus { get; set; }

    /// <summary>
    /// Кога се очаква нова стока. Засега се вижда само в панела; получената
    /// стока я изчиства.
    /// </summary>
    public DateOnly? ExpectedOn { get; set; }

    /// <summary>
    /// Прагът за сигнала „ниска наличност“ (Ф2.2). Самият сигнал е Етап 13,
    /// където е и останалото складово; полето влиза сега, за да не се пипа
    /// таблицата втори път.
    /// </summary>
    public int? LowStockThreshold { get; set; }

    /// <summary>
    /// Снимката, която галерията показва при този вариант — ред от
    /// `ProductImages`, не от медийната библиотека направо. Така галерията на
    /// продукта и изборът на варианта не могат да се разминат.
    ///
    /// Без чужд ключ нарочно, по две причини: SQL Server отказва два пътя на
    /// каскада към една таблица (продукт → варианти и продукт → снимки), а и
    /// указателите към снимки в този проект не носят чужд ключ никъде —
    /// услугата проверява, че редът съществува.
    /// </summary>
    public Guid? ProductImageId { get; set; }

    /// <summary>
    /// Брой в опаковка (Р50). „Патрончета Z11, 6 броя“ показва и цена на
    /// патронче — проучването иска цена за мерна единица при консумативите.
    /// Изчислява се от цената и това число; въведена отделно, тя се разминава
    /// с цената при първата промоция.
    /// </summary>
    public int? PackSize { get; set; }

    /// <summary>
    /// Теглото с опаковката, в грамове (Р214). На варианта, като цената и
    /// наличността: „Патрончета, 6 броя“ и „30 броя“ тежат различно. Празно, тук
    /// и при трите размера, значи „не е мерено“.
    /// </summary>
    public int? WeightGrams { get; set; }

    /// <summary>Дължината на опакования артикул в сантиметри, с един знак.</summary>
    public decimal? LengthCm { get; set; }

    public decimal? WidthCm { get; set; }

    public decimal? HeightCm { get; set; }

    /// <summary>
    /// Класът за доставка (Р318); празно — без клас. Надбавката на поръчката е
    /// най-високата сред класовете на продуктите в нея (Р319).
    /// </summary>
    public Guid? ShippingClassId { get; set; }

    public ShippingClass? ShippingClass { get; set; }

    /// <summary>
    /// Доставната цена за брой, без ДДС — среднопретеглената на получената стока
    /// (Р327). Вижда се само с политика `Orders` (Р330) и не влиза в дневника.
    /// Празно значи „не е известна“, не нула: нулата би изглеждала като подарък.
    /// </summary>
    public decimal? CostPrice { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Редът на бутоните в селектора. EF · F · M, не по азбука.</summary>
    public int SortOrder { get; set; }

    public ICollection<ProductVariantValue> Values { get; set; } = new List<ProductVariantValue>();

    public string AuditEntityType => AuditType;

    /// <summary>
    /// Сменя цената и периода ѝ заедно и казва дали нещо е различно. По отговора
    /// се решава има ли нов ред в историята: пише се и когато се сменят само
    /// датите, защото и те решават коя цена важи (Р203).
    /// </summary>
    public bool SetPricing(decimal price, decimal? salePrice, SalePeriod period)
    {
        var smenena = Price != price
            || SalePrice != salePrice
            || SaleStartsAt != period.StartsAt
            || SaleEndsAt != period.EndsAt;

        Price = price;
        SalePrice = salePrice;
        SaleStartsAt = period.StartsAt;
        SaleEndsAt = period.EndsAt;

        return smenena;
    }
}
