using System.Text.RegularExpressions;

namespace Pero.Domain.Shipping;

/// <summary>
/// Офис или автомат, избран от картата на куриера (Р314, Р316).
///
/// Пази се в поръчката като СТОЙНОСТИ (Р122, Р316), както адресът — не в
/// `CourierOffices`. Общата таблица е резервният списък на магазина; ако всеки
/// посетител можеше да пише в нея, списъкът на следващия клиент би бил чужд
/// вход.
/// </summary>
/// <param name="Carrier">„Еконт“ или „Спиди“ — точно така, както се пази в поръчката.</param>
/// <param name="Code">Номерът на обекта у куриера: `9018`, `4089`.</param>
/// <param name="IsAutomat">Автомат (Еконтомат, автомат на Спиди) или гише.</param>
public sealed record MapOffice(
    string Carrier,
    string Code,
    string Name,
    bool IsAutomat,
    string City,
    string Address);

/// <summary>
/// Какво се приема от картата и как се записва (2.2).
///
/// Данните идват от браузъра, а в него — от чужда страница. Затова всяко поле
/// има таван (колоните в базата, иначе записът пада чак там като 500) и никакви
/// управляващи знаци: нов ред в името на офиса би разцепил реда в товарителницата
/// и в текстовото писмо.
/// </summary>
public static partial class MapOfficeRules
{
    public const string Ekont = "Еконт";
    public const string Spidi = "Спиди";

    public const int NomerMaks = 20;
    public const int ImeMaks = 160;
    public const int GradMaks = 120;
    public const int AdresMaks = 300;

    /// <summary>Колоната `Orders.OfficeLabel`. Най-дългият текст на <see cref="Tekst"/> се побира в нея.</summary>
    public const int TekstMaks = 500;

    /// <summary>Двата куриера, чиито карти магазинът вгражда.</summary>
    public static readonly IReadOnlyList<string> Prevozvachi = [Spidi, Ekont];

    /// <summary>Същият офис без интервалите в краищата на текстовете.</summary>
    public static MapOffice Normalizirai(MapOffice ofis) =>
        ofis with
        {
            Code = (ofis.Code ?? string.Empty).Trim(),
            Name = (ofis.Name ?? string.Empty).Trim(),
            City = (ofis.City ?? string.Empty).Trim(),
            Address = (ofis.Address ?? string.Empty).Trim(),
        };

    /// <summary>
    /// Приема ли се офисът. Подава се вече нормализиран: интервалите в краищата
    /// не са грешка на клиента, а управляващият знак вътре е.
    /// </summary>
    public static bool Validen(MapOffice ofis) =>
        Prevozvachi.Contains(ofis.Carrier, StringComparer.Ordinal)
        && ofis.Code is not null
        && FormaNaNomera().IsMatch(ofis.Code)
        && Tekstovo(ofis.Name, ImeMaks)
        && Tekstovo(ofis.City, GradMaks)
        && Tekstovo(ofis.Address, AdresMaks);

    /// <summary>
    /// Текстът за поръчката: „Спиди ПЛОВДИВ - МАРИЯ ЛУИЗА (867) — ул. Гео Милев No 10“.
    /// Превозвачът е отпред, защото името на офиса у Спиди не го казва, а номерът е
    /// в скоби, защото по него гишето намира пратката.
    /// </summary>
    public static string Tekst(MapOffice ofis) =>
        $"{ofis.Carrier} {ofis.Name} ({ofis.Code}) — {ofis.Address}";

    /// <summary>
    /// Подхожда ли офисът на метода — същото правило като за локалния офис
    /// (<see cref="OfficeRules.Podhozhda"/>), не негово копие.
    /// </summary>
    public static bool Podhozhda(string kod, string? prevozvachNaMetoda, MapOffice ofis) =>
        OfficeRules.Podhozhda(kod, prevozvachNaMetoda, ofis.Carrier, ofis.IsAutomat);

    private static bool Tekstovo(string? stoynost, int maks) =>
        !string.IsNullOrWhiteSpace(stoynost)
        && stoynost.Length <= maks
        && !stoynost.Any(char.IsControl);

    [GeneratedRegex(@"^[A-Za-z0-9-]{1,20}\z", RegexOptions.CultureInvariant)]
    private static partial Regex FormaNaNomera();
}
