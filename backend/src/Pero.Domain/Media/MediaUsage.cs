namespace Pero.Domain.Media;

/// <summary>
/// Къде се ползва една снимка, с думи, и защо не може да се изтрие (Р189).
///
/// Отказ, който казва само „ползва се“, праща човека да обикаля каталога.
/// </summary>
public static class MediaUsage
{
    /// <summary>Толкова места се изброяват по име. Останалите са само брой.</summary>
    public const int NayMnogo = 5;

    public const string Logo = "логото в SEO настройките";

    /// <summary>
    /// И продуктът в кошчето държи снимката, защото може да се върне (Р173).
    /// Казва се къде е: в списъка с продукти човекът няма да го намери.
    /// </summary>
    public static string Produkt(string ime, bool vKoshcheto) =>
        $"продукт „{ime}“" + (vKoshcheto ? " (в кошчето)" : string.Empty);

    /// <summary>
    /// Снимка, вмъкната в текста на описанието (Р227). Отделно от галерията:
    /// човекът трябва да знае, че тя стои В ТЕКСТА, не в реда със снимките.
    /// </summary>
    public static string OpisanieNaProdukt(string ime, bool vKoshcheto) =>
        $"описанието на продукт „{ime}“" + (vKoshcheto ? " (в кошчето)" : string.Empty);

    /// <summary>
    /// Кадър от 360° галерията. Отделно от галерията по същата причина:
    /// секцията в лентата е друга и човекът трябва да знае коя да отвори.
    /// </summary>
    public static string Spin360(string ime, bool vKoshcheto) =>
        $"360° изглед на продукт „{ime}“" + (vKoshcheto ? " (в кошчето)" : string.Empty);

    /// <summary>
    /// Публикация в блога (задача „Блог“): картинката ѝ или снимка в текста — едно
    /// място на публикация. Статията в кошчето също държи снимката.
    /// </summary>
    public static string Publikaciya(string ime, bool vKoshcheto) =>
        $"публикация „{ime}“" + (vKoshcheto ? " (в кошчето)" : string.Empty);

    public static string Kategoriya(string ime) => $"категория „{ime}“";

    public static string Marka(string ime) => $"марка „{ime}“";

    public static string Seriya(string ime) => $"серия „{ime}“";

    public static string Etiket(string ime) => $"етикет „{ime}“";

    public static string Stoynost(string ime, string atribut) => $"стойност „{ime}“ на „{atribut}“";

    public static string Porachka(string nomer) => $"поръчка {nomer}";

    /// <param name="mesta">Местата с имената им. Стигат първите <see cref="NayMnogo"/>.</param>
    /// <param name="obshto">Колко са всичките: повече са от подадените имена.</param>
    public static string Otkaz(IReadOnlyCollection<string> mesta, int obshto)
    {
        var izbroeni = mesta.Take(NayMnogo).ToList();
        var ostanali = obshto - izbroeni.Count;

        if (ostanali > 0)
        {
            izbroeni.Add(ostanali == 1 ? "още 1 място" : $"още {ostanali} места");
        }

        var parvite = string.Join(", ", izbroeni.SkipLast(1));
        var spisak = izbroeni.Count > 1 ? $"{parvite} и {izbroeni[^1]}" : izbroeni[0];

        return $"Снимката се ползва и не може да се изтрие: {spisak}.";
    }
}
