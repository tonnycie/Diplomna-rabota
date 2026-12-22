namespace Pero.Domain.Orders;

/// <summary>Процент или сума (решение Р131).</summary>
public static class CouponKind
{
    /// <summary>„−15% на всичко“. Стойността е дроб: 0,15.</summary>
    public const string Procent = "Percent";

    /// <summary>„10 € отстъпка“. Стойността е сума в евро.</summary>
    public const string Suma = "Amount";

    public static readonly string[] Vsichki = [Procent, Suma];
}

/// <summary>Върху какво важи купонът.</summary>
public static class CouponScope
{
    public const string Vsichko = "All";
    public const string Kategoriya = "Category";
    public const string Marka = "Brand";

    public static readonly string[] Vsichki = [Vsichko, Kategoriya, Marka];
}

/// <param name="Kod">Кодът, както търговецът го е въвел.</param>
/// <param name="Vid">Процент или сума.</param>
/// <param name="Stoynost">Дроб при процент, евро при сума.</param>
/// <param name="MinimalnaSuma">Праг; нула значи „няма праг“.</param>
/// <param name="Ot">От кога важи; null значи „от винаги“.</param>
/// <param name="Do">До кога важи ВКЛЮЧИТЕЛНО; null значи „безсрочно“.</param>
/// <param name="TavanObshto">Колко пъти общо; нула значи „без таван“.</param>
/// <param name="TavanNaKlient">Колко пъти на клиент; нула значи „без таван“.</param>
/// <param name="Obhvat">Всичко, категория или марка.</param>
/// <param name="Aktiven">Изключен купон не важи, колкото и да е в срок.</param>
public readonly record struct CouponFacts(
    string Kod,
    string Vid,
    decimal Stoynost,
    decimal MinimalnaSuma,
    DateTimeOffset? Ot,
    DateTimeOffset? Do,
    int TavanObshto,
    int TavanNaKlient,
    string Obhvat,
    bool Aktiven);

/// <summary>Какво знае количката, когато купонът се проверява.</summary>
/// <param name="Suma">Междинната сума — цялата количка.</param>
/// <param name="SumaVObhvata">
/// Частта от сумата, която купонът ПИПА. При обхват „всичко“ е равна на
/// <paramref name="Suma"/>; при категория или марка е по-малка.
/// </param>
/// <param name="UpotrebiObshto">Колко пъти купонът вече е ползван.</param>
/// <param name="UpotrebiOtKlienta">Колко пъти го е ползвал ТОЗИ клиент.</param>
public readonly record struct CartFacts(
    decimal Suma,
    decimal SumaVObhvata,
    int UpotrebiObshto,
    int UpotrebiOtKlienta);

/// <param name="Vazhi">Може ли купонът да се приложи.</param>
/// <param name="Otstapka">Колко сваля — нула, когато не важи.</param>
/// <param name="Kod">Машинен код на отказа; празен при успех.</param>
/// <param name="Prichina">Причината на български; празна при успех.</param>
public readonly record struct CouponOutcome(
    bool Vazhi,
    decimal Otstapka,
    string Kod,
    string Prichina);

/// <summary>
/// Важи ли купонът и колко сваля (решения Р131–Р134).
///
/// Чиста функция, защото проверката се прави на ДВЕ места: при въвеждане на
/// кода и пак при натискане на „Завърши поръчката“ (Р134). Код, валидиран
/// само веднъж, изтича между двете — клиент, който се е забавил десет минути,
/// би поръчал с изтекъл купон.
///
/// Трите тавана са независими и дават ТРИ РАЗЛИЧНИ отказа (Р133). „Купонът не
/// важи“ без причина кара клиента да пробва същия код още пет пъти.
///
/// Отстъпката НЕ пипа доставката (Р131): доставка с отстъпка би значела, че
/// прагът за безплатна доставка се смята два пъти — веднъж преди и веднъж
/// след нея.
/// </summary>
public static class CouponRules
{
    public static CouponOutcome Proveri(CouponFacts kupon, CartFacts kolichka, DateTimeOffset sega)
    {
        if (!kupon.Aktiven)
        {
            // Изключеният купон се отказва като НЕСЪЩЕСТВУВАЩ, не като
            // „изключен“: иначе отказът потвърждава, че кодът е истински, и
            // подсказва на този, който налучква кодове, че е близо.
            return Otkaz("coupon.not_found", "Няма такъв код.");
        }

        if (kupon.Ot is { } ot && sega < ot)
        {
            return Otkaz("coupon.expired", "Този код още не важи.");
        }

        // `Do` е ВКЛЮЧИТЕЛНО: купон „до 31 декември“ важи през целия 31-ви.
        // Затова се сравнява с края на деня, а не с полунощ — инак купонът
        // умира един ден по-рано, отколкото пише на него.
        if (kupon.Do is { } do_ && sega > do_.Date.AddDays(1).AddTicks(-1))
        {
            return Otkaz("coupon.expired", "Срокът на този код е изтекъл.");
        }

        if (kupon.MinimalnaSuma > 0m && kolichka.Suma < kupon.MinimalnaSuma)
        {
            var ostava = kupon.MinimalnaSuma - kolichka.Suma;

            return Otkaz(
                "coupon.below_minimum",
                $"Кодът важи от {Pari(kupon.MinimalnaSuma)} нагоре. Остават {Pari(ostava)}.");
        }

        if (kupon.TavanObshto > 0 && kolichka.UpotrebiObshto >= kupon.TavanObshto)
        {
            return Otkaz("coupon.limit_reached", "Този код е изчерпан.");
        }

        if (kupon.TavanNaKlient > 0 && kolichka.UpotrebiOtKlienta >= kupon.TavanNaKlient)
        {
            return Otkaz("coupon.already_used", "Вече си ползвал този код.");
        }

        // Обхватът се проверява ПОСЛЕДЕН измежду отказите, защото отговорът му
        // е най-дълъг за писане и най-рядко нужен: купон за категория, пуснат
        // в количка без нито един продукт от нея.
        if (kolichka.SumaVObhvata <= 0m)
        {
            return Otkaz(
                "coupon.not_applicable",
                "Кодът важи за други продукти. В количката няма такъв.");
        }

        var otstapka = Smetni(kupon, kolichka.SumaVObhvata);

        if (otstapka <= 0m)
        {
            return Otkaz("coupon.not_applicable", "Кодът не сваля нищо от тази количка.");
        }

        return new CouponOutcome(true, otstapka, string.Empty, string.Empty);
    }

    /// <summary>
    /// Колко сваля купонът от сумата В ОБХВАТА си.
    ///
    /// Отстъпката никога не надхвърля онова, върху което важи: купон за 50 €
    /// върху количка за 30 € сваля 30, не 50. Поръчка с отрицателна сума не е
    /// поръчка, а искане магазинът да плати на клиента.
    /// </summary>
    public static decimal Smetni(CouponFacts kupon, decimal sumaVObhvata)
    {
        if (sumaVObhvata <= 0m)
        {
            return 0m;
        }

        var surova = kupon.Vid == CouponKind.Procent
            ? sumaVObhvata * kupon.Stoynost
            : kupon.Stoynost;

        var ogranichena = Math.Min(Math.Max(0m, surova), sumaVObhvata);

        return Math.Round(ogranichena, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Валиден ли е самият купон като ЗАПИС — проверката на админ екрана.
    ///
    /// Отделна от <see cref="Proveri"/>: онази пита „важи ли за тази количка
    /// сега“, тази пита „има ли смисъл този ред изобщо“. Купон с процент 1,5
    /// е грешка на въвеждането, не отказ към клиента.
    /// </summary>
    public static bool Validen(string vid, decimal stoynost, out string prichina)
    {
        prichina = string.Empty;

        if (!CouponKind.Vsichki.Contains(vid, StringComparer.Ordinal))
        {
            prichina = "Видът е процент или сума.";
            return false;
        }

        if (stoynost <= 0m)
        {
            prichina = "Стойността е по-голяма от нула.";
            return false;
        }

        // Процентът е ДРОБ, както ставката на ДДС (Р110): „15“ вместо „0,15“
        // е същата печатна грешка и тук тя подарява петнайсет пъти цената.
        if (vid == CouponKind.Procent && stoynost >= 1m)
        {
            prichina = "Процентът се въвежда като десетична дроб: 0,15 за петнайсет процента.";
            return false;
        }

        return true;
    }

    private static CouponOutcome Otkaz(string kod, string prichina) =>
        new(false, 0m, kod, prichina);

    private static string Pari(decimal suma) =>
        suma.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            .Replace('.', ',') + " €";
}
