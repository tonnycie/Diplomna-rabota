namespace Pero.Domain.Orders;

/// <param name="Ot">Сегашното състояние.</param>
/// <param name="Kam">Исканото състояние.</param>
/// <param name="TovaritelnicaIma">Има ли въведен номер на товарителница.</param>
/// <param name="PoIskaneNaKlienta">
/// Истина, когато отмяната идва от витрината, не от панела. Клиентът има
/// по-тесен прозорец (Р147).
/// </param>
public readonly record struct PrehodFakti(
    string Ot,
    string Kam,
    bool TovaritelnicaIma,
    bool PoIskaneNaKlienta);

/// <param name="Mozhe">Разрешен ли е преходът.</param>
/// <param name="VrashtaNalichnost">Трябва ли складът да получи бройките обратно.</param>
/// <param name="PrashtaPismo">Трябва ли клиентът да узнае.</param>
/// <param name="Kod">Кодът на отказа; празен при успех.</param>
/// <param name="Saobshtenie">Човешкото обяснение на отказа.</param>
public readonly record struct PrehodIzhod(
    bool Mozhe,
    bool VrashtaNalichnost,
    bool PrashtaPismo,
    string Kod,
    string Saobshtenie);

/// <summary>
/// Какво ИЗИСКВА, какво ПРАВИ и какво СЪОБЩАВА всеки преход (Етап 13).
///
/// `OrderStatusTransitions` от Етап 12 казва кои преходи съществуват. Този
/// клас казва какво се случва при тях — и трите неща са отделни въпроси:
///
/// - **изисква**: изпращане без номер на товарителница е изпращане, за което
///   клиентът не може да попита къде е пратката му;
/// - **прави**: отказът връща бройките в склада, инак отказаната поръчка ги
///   държи завинаги и мълчаливо;
/// - **съобщава**: клиентът узнава за ВСЯКА смяна (Р233, отменя Р152) —
///   изискване на собственика: писмото е следата, която поръчката оставя у
///   клиента, и мълчалив преход значи клиент, който звъни да пита.
///
/// Трите са в ЕДНА функция нарочно: разделени, те се разминават — преход,
/// който връща наличност, но не праща писмо, е решение, а не пропуск, и
/// трябва да се вижда на един ред.
/// </summary>
public static class OrderWorkflow
{
    public static PrehodIzhod Proveri(PrehodFakti fakti)
    {
        if (fakti.Ot == fakti.Kam)
        {
            return Otkaz("order.invalid_transition", "Поръчката вече е в това състояние.");
        }

        if (!OrderStatusTransitions.Mozhe(fakti.Ot, fakti.Kam))
        {
            return Otkaz(
                "order.invalid_transition",
                OrderStatusTransitions.Prichina(fakti.Ot, fakti.Kam));
        }

        // Клиентът отменя САМО докато поръчката е нова (Р147). Прозорецът се
        // мери по състоянието, не по часовник: поръчка, приета за обработка
        // след десет минути, вече е в нечии ръце.
        if (fakti.PoIskaneNaKlienta)
        {
            if (fakti.Kam != OrderStatus.Otkazana)
            {
                return Otkaz(
                    "order.invalid_transition",
                    "Клиентът може само да откаже поръчка.");
            }

            if (fakti.Ot != OrderStatus.Nova)
            {
                return Otkaz(
                    "order.cancel_too_late",
                    "Поръчката вече се обработва. Обади ни се и ще видим какво можем.");
            }
        }

        if (fakti.Kam == OrderStatus.Izpratena && !fakti.TovaritelnicaIma)
        {
            return Otkaz(
                "order.tracking_required",
                "Въведи номер на товарителницата, преди да отбележиш поръчката като изпратена.");
        }

        return new PrehodIzhod(
            Mozhe: true,
            VrashtaNalichnost: VrashtaLiNalichnost(fakti.Kam),
            PrashtaPismo: PrashtaLiPismo(fakti.Kam),
            Kod: string.Empty,
            Saobshtenie: string.Empty);
    }

    /// <summary>
    /// Отказът и връщането вдигат наличността обратно.
    ///
    /// Върнатата стока може да е негодна — тогава тя се отписва отделно
    /// (`Writeoff`). Два различни въпроса: „върна ли се“ и „става ли за
    /// продажба“, и смесването им крие втория.
    /// </summary>
    public static bool VrashtaLiNalichnost(string kam) =>
        kam is OrderStatus.Otkazana or OrderStatus.Vrasteno;

    /// <summary>
    /// Истина за ВСЕКИ разрешен преход (Р233, отменя Р152): клиентът винаги
    /// узнава. „Нова“ не е тук, защото към нея преход няма — раждането на
    /// поръчката си има свое писмо (`order.placed`).
    ///
    /// Дали писмото наистина тръгва, решава и настройката на вида
    /// (`EmailSettings`, екранът „Маркетинг“) — но тя живее при опашката, не
    /// тук: правилото на домейна казва „има новина“, настройката — „магазинът
    /// е замълчал нарочно“.
    /// </summary>
    public static bool PrashtaLiPismo(string kam) =>
        kam is OrderStatus.Prieta
            or OrderStatus.Izpratena
            or OrderStatus.Dostavena
            or OrderStatus.Otkazana
            or OrderStatus.Vrasteno;

    private static PrehodIzhod Otkaz(string kod, string saobshtenie) =>
        new(false, false, false, kod, saobshtenie);
}
