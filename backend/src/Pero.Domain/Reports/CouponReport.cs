using System.Globalization;
using System.Linq.Expressions;
using Pero.Domain.Common;
using Pero.Domain.Orders;

namespace Pero.Domain.Reports;

/// <summary>Състоянието на кода в „Кодове за отстъпка“. Низ, както всичко изброимо в API-то.</summary>
public static class CouponState
{
    public const string Valid = "valid";

    public const string NotStarted = "not_started";

    public const string Expired = "expired";

    public const string Disabled = "disabled";

    public const string Exhausted = "exhausted";
}

/// <summary>
/// Кодът в „Анализи → Кодове за отстъпка“ (задача „Анализи → четири справки“,
/// 2.4): видът, валидността и състоянието — днешните, както в „Купони“.
///
/// Датите на купона се пазят като полунощ по българско време (така ги праща
/// формата в „Купони“), затова денят е българският (`ShopTime.DateOf`):
/// полунощ на 1 декември в София е 30 ноември по UTC.
/// </summary>
public static class CouponReport
{
    public const string PredstavkaKupon = "c:";

    public const string PredstavkaTekst = "t:";

    /// <summary>
    /// Текстът на кода, както е в поръчката, без интервалите в краищата;
    /// празен текст е „без код“ (`null`).
    /// </summary>
    public static string? Tekst(string? kod) => string.IsNullOrWhiteSpace(kod) ? null : kod.Trim();

    /// <summary>
    /// Ключът на кода по решение 7 — един и същ за „Поръчки“ (сборът „кодове“)
    /// и „Кодове за отстъпка“ (редът): `c:` + купонът, а без купон `t:` +
    /// текстът с главни букви (текстът се сравнява без значение на главни и
    /// малки). Без купон и без текст — `null`, тоест поръчката е без код.
    /// </summary>
    public static string? Klyuch(Guid? kupon, string? kod) =>
        kupon is { } id ? PredstavkaKupon + id
        : Tekst(kod) is { } tekst ? PredstavkaTekst + tekst.ToUpperInvariant()
        : null;

    /// <summary>
    /// „С код за отстъпка“ за заявката към базата: има код точно когато
    /// <see cref="Klyuch"/> не е `null`. EF го превежда като
    /// `CouponId IS NOT NULL OR LTRIM(RTRIM(CouponCode)) &lt;&gt; N''`.
    /// </summary>
    public static readonly Expression<Func<Order, bool>> SKod =
        porachka => porachka.CouponId != null || !string.IsNullOrWhiteSpace(porachka.CouponCode);

    /// <summary>„Процент · 15%“, „Процент · 12,5%“, „Сума · 10,00 €“.</summary>
    /// <param name="stoynost">Дроб при процент (0,15), евро при сума.</param>
    public static string Vid(string vid, decimal stoynost) =>
        vid == CouponKind.Procent
            ? $"Процент · {(stoynost * 100m).ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',')}%"
            : $"Сума · {ReportText.Pari(stoynost)}";

    /// <summary>„1–31 дек. 2026“, „от 01.12.2026“, „до 31.12.2026“, „безсрочен“.</summary>
    public static string Validnost(DateTimeOffset? ot, DateTimeOffset? doKoga) => (ot, doKoga) switch
    {
        ({ } nachalo, { } kray) => ReportText.Obhvat(ShopTime.DateOf(nachalo), ShopTime.DateOf(kray)),
        ({ } nachalo, null) => $"от {ReportText.Den(ShopTime.DateOf(nachalo))}",
        (null, { } kray) => $"до {ReportText.Den(ShopTime.DateOf(kray))}",
        _ => "безсрочен",
    };

    /// <summary>
    /// Едно от <see cref="CouponState"/>. Редът при няколко причини е като в
    /// „Купони“ (`zashtoNeVazhi`): изключен, още не е започнал, изтекъл,
    /// изчерпан. Последният ден е ВКЛЮЧИТЕЛНО: купон „до 31 декември“ важи
    /// целия 31-ви. „Изчерпан“ гледа ВСИЧКИ употреби, не само тези в периода.
    /// </summary>
    /// <param name="tavan">Таван общо; нула значи „без таван“.</param>
    /// <param name="upotrebi">Колко пъти е ползван изобщо.</param>
    /// <param name="dnes">Българският „днес“.</param>
    public static string Sastoyanie(
        bool aktiven,
        DateTimeOffset? ot,
        DateTimeOffset? doKoga,
        int tavan,
        int upotrebi,
        DateOnly dnes)
    {
        if (!aktiven)
        {
            return CouponState.Disabled;
        }

        if (ot is { } nachalo && dnes < ShopTime.DateOf(nachalo))
        {
            return CouponState.NotStarted;
        }

        if (doKoga is { } kray && dnes > ShopTime.DateOf(kray))
        {
            return CouponState.Expired;
        }

        if (tavan > 0 && upotrebi >= tavan)
        {
            return CouponState.Exhausted;
        }

        return CouponState.Valid;
    }

    /// <summary>Думите на „Купони“; валиден код е без дума.</summary>
    public static string TekstNaSastoyanieto(string sastoyanie) => sastoyanie switch
    {
        CouponState.NotStarted => "още не е започнал",
        CouponState.Expired => "изтекъл",
        CouponState.Disabled => "изключен",
        CouponState.Exhausted => "изчерпан",
        _ => string.Empty,
    };
}
