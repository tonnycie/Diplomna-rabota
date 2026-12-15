namespace Pero.Domain.Catalog;

/// <summary>
/// Числата на каталога, всяко с източника си. На едно място, защото иначе
/// „48“ се явява в услугата, в Razor изгледа и в React — и трите страни
/// после не могат да се разминат само на едно от тях.
/// </summary>
public static class CatalogLimits
{
    /// <summary>
    /// Продукти на страница (решение Р62). Baymard иска 50–150 на десктоп;
    /// сървърът не знае устройството, затова числото е едно и е в долния
    /// край на препоръката. 48 се дели на 2, 3 и 4 — тоест последният ред на
    /// решетката е пълен при всяка от трите ширини на макета.
    /// </summary>
    public const int ProduktiNaStranica = 48;

    /// <summary>
    /// Таван на страницата, която още се сервира. 200 страници по 48 са
    /// 9600 продукта; адрес `?page=100000` не бива да става скъпа заявка.
    /// </summary>
    public const int MaksimalnaStranica = 200;

    /// <summary>
    /// Колко продукта предлага празният резултат (Р70). Три-четири: повече
    /// изглежда като „ето ти друго“, по-малко — като грешка.
    /// </summary>
    public const int PredlozheniyaPriPrazenRezultat = 4;

    /// <summary>
    /// Мостри в картата, преди „+N цвята“ (Р68). Пет кръгчета се четат
    /// наведнъж; повече правят картата да изглежда като палитра.
    /// </summary>
    public const int MostriVKartata = 5;

    /// <summary>
    /// Редове „свойство“ в картата. 1–3 от набора на категорията: третият
    /// ред вече е на границата на височината от макета.
    /// </summary>
    public const int SpecifikaciiVKartata = 3;

    /// <summary>Подсказки: до 5 продукта, до 3 категории, до 3 марки.</summary>
    public const int PodskazkiProdukti = 5;

    public const int PodskazkiTaksonomiya = 3;

    /// <summary>
    /// Прагът на живото търсене: от три знака нагоре. Същият праг е в
    /// макета на хедъра от Етап 0 — две букви съвпадат с половин каталог.
    /// </summary>
    public const int MinimumZnaciZaTarsene = 3;

    /// <summary>Нови продукти на началната страница: два реда по четири.</summary>
    public const int NoviProduktiNaNachalnata = 8;

    /// <summary>
    /// Марки на началната страница. Макетът показва лента с логота; осем е
    /// колкото влизат, без да се свият до неразпознаваемост.
    /// </summary>
    public const int MarkiNaNachalnata = 8;
}
