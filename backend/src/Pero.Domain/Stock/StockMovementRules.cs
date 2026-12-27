namespace Pero.Domain.Stock;

/// <summary>
/// Видовете движения в склада (Р146).
///
/// Пази се като НИЗ, по същата причина като `OrderStatus`: видът влиза в
/// отчети и филтри, а числото зад enum се мени при вмъкване на нов вид и
/// пренарежда историята мълчаливо.
/// </summary>
public static class StockMovementKind
{
    /// <summary>Поръчка — изход. Пише се от `OrderService` в същата транзакция.</summary>
    public const string Order = "Order";

    /// <summary>Отказана поръчка — връщане на бройките.</summary>
    public const string Cancel = "Cancel";

    /// <summary>Върната стока след доставка.</summary>
    public const string Return = "Return";

    /// <summary>Ръчна корекция: преброяване, намерена бройка, сгрешен запис.</summary>
    public const string Adjustment = "Adjustment";

    /// <summary>Отписване: счупено, изгубено, негодно за продажба.</summary>
    public const string Writeoff = "Writeoff";

    /// <summary>
    /// Начална наличност: с колко бройки се е родил вариантът (Р206). Не е
    /// история: продукт само с нея може да се изтрие окончателно.
    /// </summary>
    public const string Initial = "Initial";

    /// <summary>Получена стока: само тук има доставна цена и доставчик (Р209).</summary>
    public const string Receipt = "Receipt";

    public static readonly string[] Vsichki =
    [
        Order,
        Cancel,
        Return,
        Adjustment,
        Writeoff,
        Initial,
        Receipt,
    ];

    public static bool Poznat(string vid) => Vsichki.Contains(vid, StringComparer.Ordinal);
}

/// <summary>
/// Кодовете на отказите от правилата. Съществуват като имена, защото и
/// слоят на приложението, и контролерът ги четат: `stock.negative_result`
/// става 409, а приложението гледа `stock.zero_quantity`, за да различи
/// „няма промяна“ от „сбъркана заявка“. Низ, писан на три места, се разминава
/// при първата преименувана грешка.
/// </summary>
public static class StockMovementCodes
{
    public const string UnknownKind = "stock.unknown_kind";

    public const string ZeroQuantity = "stock.zero_quantity";

    public const string ReasonRequired = "stock.reason_required";

    public const string NegativeResult = "stock.negative_result";

    /// <summary>Преброеното е по-малко от запазеното в поръчки (Р205).</summary>
    public const string BelowReserved = "stock.below_reserved";

    /// <summary>Рафтът вече е друг от онзи, който човекът е видял (Р205).</summary>
    public const string Changed = "stock.changed";

    /// <summary>Бройките на варианта не се следят (Р207).</summary>
    public const string NotTracked = "stock.not_tracked";
}

/// <param name="Vid">Видът на движението; решава знака и дали иска причина.</param>
/// <param name="Kolichestvo">
/// Винаги ПОЛОЖИТЕЛНО число — колко бройки участват. Знакът се слага от вида,
/// не от повикващия: подадено отрицателно количество при изход би дало вход, и
/// грешката щеше да се види чак в сбора на склада.
/// </param>
/// <param name="NalichnostPredi">Наличността, каквато е в мига преди движението.</param>
/// <param name="Prichina">Текстът, който обяснява движението. Задължителен при корекция и отписване.</param>
public readonly record struct DvizhenieFakti(
    string Vid,
    int Kolichestvo,
    int NalichnostPredi,
    string? Prichina);

/// <param name="Valid">Може ли движението да се запише.</param>
/// <param name="Promyana">Промяната СЪС ЗНАК: отрицателна при изход.</param>
/// <param name="NalichnostSled">Наличността след движението.</param>
/// <param name="Kod">Кодът на отказа; празен при успех.</param>
/// <param name="Saobshtenie">Човешкото обяснение на отказа.</param>
public readonly record struct DvizhenieIzhod(
    bool Valid,
    int Promyana,
    int NalichnostSled,
    string Kod,
    string Saobshtenie);

/// <summary>
/// Правилата на складовото движение, като чисти функции.
///
/// Книгата е append-only и неин сбор ТРЯБВА да дава наличността на варианта
/// (Р144, критерий 2). Затова знакът не е по преценка на повикващия, а
/// свойство на вида: `Order` и `Writeoff` вадят, `Cancel`, `Return`, `Initial` и
/// `Receipt` вдигат, а `Adjustment` е единственият, който може и двете.
/// </summary>
public static class StockMovementRules
{
    /// <summary>
    /// Знакът по вид. `Adjustment` връща нула — там знакът идва от самата
    /// корекция и затова тя се смята по друг път (вж. <see cref="SmetniKorekciya"/>).
    /// </summary>
    public static int Znak(string vid) => vid switch
    {
        StockMovementKind.Order => -1,
        StockMovementKind.Writeoff => -1,
        StockMovementKind.Cancel => 1,
        StockMovementKind.Return => 1,
        StockMovementKind.Initial => 1,
        StockMovementKind.Receipt => 1,
        _ => 0,
    };

    /// <summary>
    /// Иска ли видът причина.
    ///
    /// Поръчката, отказът и връщането носят поръчка, която обяснява всичко, а
    /// началната наличност и получената стока се обясняват от самия вид.
    /// Корекцията и отписването не носят нищо — и точно те са движенията, за
    /// които някой след месец ще пита „защо“.
    /// </summary>
    public static bool IskaPrichina(string vid) =>
        vid is StockMovementKind.Adjustment or StockMovementKind.Writeoff;

    public static DvizhenieIzhod Smetni(DvizhenieFakti fakti)
    {
        if (!StockMovementKind.Poznat(fakti.Vid))
        {
            return Otkaz(StockMovementCodes.UnknownKind, "Непознат вид движение.");
        }

        if (fakti.Kolichestvo <= 0)
        {
            return Otkaz(StockMovementCodes.ZeroQuantity, "Количеството трябва да е поне една бройка.");
        }

        if (IskaPrichina(fakti.Vid) && string.IsNullOrWhiteSpace(fakti.Prichina))
        {
            return Otkaz(StockMovementCodes.ReasonRequired, "Напиши защо променяш наличността.");
        }

        var promyana = Znak(fakti.Vid) * fakti.Kolichestvo;
        var sled = fakti.NalichnostPredi + promyana;

        // Отрицателна наличност е състояние, от което няма излизане: каталогът
        // я чете като изчерпано, а всяко следващо връщане я вдига до нула и
        // пак изглежда вярно. По-добре отказ тук.
        if (sled < 0)
        {
            return Otkaz(
                StockMovementCodes.NegativeResult,
                $"В наличност има {fakti.NalichnostPredi} бр., а движението иска {fakti.Kolichestvo}.");
        }

        return new DvizhenieIzhod(true, promyana, sled, string.Empty, string.Empty);
    }

    /// <summary>
    /// Корекцията е различна: подава се ПРЕБРОЕНОТО НА РАФТА, не промяна.
    ///
    /// Човек, който брои склада, знае колко е преброил — не колко е разликата.
    /// Искането на разлика го кара да смята наум, а сгрешеното наум смятане е
    /// точно начинът, по който наличността се разминава.
    ///
    /// По същата причина запазеното го вади правилото, не човекът (Р205): на
    /// рафта има и стока, която вече е продадена, но още не е изпратена. Записано
    /// като наличност, преброеното би я пуснало за продажба втори път. Навън
    /// излиза разликата, защото записва се тя, никога готово число.
    /// </summary>
    /// <param name="nalichnostPredi">Числото за продажба.</param>
    /// <param name="prebroeno">Колко е преброил човекът на рафта.</param>
    /// <param name="prichina">Задължителна.</param>
    /// <param name="zapazeno">Бройките в поръчки, които още не са изпратени.</param>
    public static DvizhenieIzhod SmetniKorekciya(
        int nalichnostPredi,
        int prebroeno,
        string? prichina,
        int zapazeno = 0)
    {
        if (prebroeno < 0)
        {
            return Otkaz(StockMovementCodes.NegativeResult, "Наличността не може да е отрицателна.");
        }

        if (prebroeno < zapazeno)
        {
            return Otkaz(StockMovementCodes.BelowReserved, PodZapazenoto(prebroeno, zapazeno));
        }

        if (string.IsNullOrWhiteSpace(prichina))
        {
            return Otkaz(StockMovementCodes.ReasonRequired, "Напиши защо променяш наличността.");
        }

        var promyana = prebroeno - (nalichnostPredi + zapazeno);

        if (promyana == 0)
        {
            return Otkaz(StockMovementCodes.ZeroQuantity, "Новата наличност е същата като сегашната.");
        }

        return new DvizhenieIzhod(
            true, promyana, nalichnostPredi + promyana, string.Empty, string.Empty);
    }

    public static string PodZapazenoto(int prebroeno, int zapazeno) =>
        $"Преброил си {prebroeno}, а {zapazeno} са запазени в поръчки."
        + " Провери рафта или откажи поръчка.";

    private static DvizhenieIzhod Otkaz(string kod, string saobshtenie) =>
        new(false, 0, 0, kod, saobshtenie);
}
