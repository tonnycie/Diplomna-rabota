namespace Pero.Domain.Seo;

/// <summary>
/// Ключовете на SEO настройките в `SiteSettings` (решение Р51).
///
/// Нова таблица няма нарочно: настройките са двойки ключ–стойност с една
/// употреба — четат се при рендиране и се пишат от един екран. Таблица с по
/// колона на настройка иска миграция при всяка нова, а шаблоните ще се
/// добавят с всеки нов вид страница.
///
/// Данните за самия магазин (име, девиз, имейл, телефон, адрес) остават под
/// `Site.` от Етап 0 — хедърът, футърът и `/api/settings/public` ги четат
/// оттам. Тук влиза само онова, което е SEO: шаблоните, допълнителните полета
/// за разметката, `robots.txt` и двата предпазителя. Две места за името на
/// магазина биха се разминали при първата промяна.
/// </summary>
public static class SeoSettingKeys
{
    public const string Prefiks = "Seo.";

    public static string Zaglavie(SeoPageKind kind) => $"Seo.Title.{kind}";

    public static string Opisanie(SeoPageKind kind) => $"Seo.Description.{kind}";

    /// <summary>
    /// Произходът за каноничните адреси и за sitemap-а. Празно значи „вземи
    /// го от заявката“ — вярно в развойна среда и зад правилно настроен
    /// посредник. Полето съществува, защото зад посредник без
    /// `X-Forwarded-Proto` (Етап 23) заявката лъже, а канонически адрес с
    /// „http“ вместо „https“ е грешка, която се вижда едва в индекса.
    /// </summary>
    public const string KanonichenProizhod = "Seo.CanonicalOrigin";

    public const string VtoroIme = "Seo.Site.AlternateName";

    public const string PravnoIme = "Seo.Org.LegalName";

    public const string DdsNomer = "Seo.Org.VatId";

    public const string Logo = "Seo.Org.LogoMediaAssetId";

    public const string Grad = "Seo.Org.City";

    public const string PoshtenskiKod = "Seo.Org.PostalCode";

    public const string Darzhava = "Seo.Org.Country";

    /// <summary>Профилите в други сайтове, по един на ред — `sameAs` в разметката.</summary>
    public const string SashtoKato = "Seo.Org.SameAs";

    public const string Robots = "Seo.Robots";

    public const string IndeksiraChernovi = "Seo.Index.Drafts";

    public const string IndeksiraFiltrirani = "Seo.Index.Filtered";

    /// <summary>
    /// Съдържанието на `robots.txt` по подразбиране. Адресът на sitemap-а се
    /// добавя от контролера, за да е винаги с истинския произход.
    /// </summary>
    public const string RobotsNaPodrazbirane = """
        User-agent: *
        Allow: /

        Disallow: /api/
        Disallow: /hangfire
        Disallow: /swagger
        Disallow: /dev/
        """;

    /// <summary>
    /// Редът, който изключва целия магазин от търсачките. Проверява се
    /// буквално: „Disallow: /“ без нищо след наклонената черта. Това е
    /// най-скъпата възможна печатна грешка в този екран — конкурентът държи
    /// `noindex, nofollow` на всички категорийни страници (проверено
    /// 21.10.2026) и SEO въпросът там е академичен, докато тагът стои.
    /// </summary>
    public static bool ZabranyavaVsichko(string? robots)
    {
        if (string.IsNullOrWhiteSpace(robots))
        {
            return false;
        }

        return robots
            .Split('\n')
            .Select(red => red.Trim())
            .Any(red => red.Equals("Disallow: /", StringComparison.OrdinalIgnoreCase));
    }
}
