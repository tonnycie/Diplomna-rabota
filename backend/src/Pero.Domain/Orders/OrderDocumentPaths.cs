using System.Globalization;
using System.Text.RegularExpressions;

namespace Pero.Domain.Orders;

/// <summary>
/// Пътищата на документите към поръчките: как се строят и как се проверяват
/// (решение Р182). Огледален е на `MediaPaths`, но форматите нарочно не се
/// покриват: нито едното хранилище не приема път на другото.
/// </summary>
public static class OrderDocumentPaths
{
    /// <summary>
    /// `2026/12/PERO-2026-000123/waybill-<32 шестнайсетични>.pdf` и нищо друго.
    ///
    /// Проверява се какво Е позволено, а не какво е забранено, по причината,
    /// записана в `MediaPaths`. Краят е `\z`, а не `$`: в .NET вторият пуска и
    /// нов ред след себе си.
    /// </summary>
    private static readonly Regex Shablon = new(
        @"\A[0-9]{4}/(0[1-9]|1[0-2])/(?<nomer>[A-Z0-9-]{1,32})/(?<vid>[a-z]{1,16})-[0-9a-f]{32}\.pdf\z",
        RegexOptions.CultureInvariant,
        matchTimeout: TimeSpan.FromMilliseconds(100));

    /// <summary>
    /// Пътят за нов документ.
    ///
    /// Годината и месецът са от датата на ПОРЪЧКАТА, не на документа. Иначе
    /// фактура от януари отива в друга папка от товарителницата от декември и
    /// документите на една поръчка вече не са на едно място.
    /// </summary>
    public static string For(
        Guid documentId,
        string orderNumber,
        DateTimeOffset orderCreatedAt,
        string kind)
    {
        // Номерът става име на папка. Отказът е изключение, а не `Result`: той
        // идва от базата, значи невалиден номер тук е грешка в кода.
        if (!EValidenNomer(orderNumber))
        {
            throw new ArgumentException(
                $"„{orderNumber}“ не е номер на поръчка и не може да стане име на папка.",
                nameof(orderNumber));
        }

        if (!OrderDocumentKind.Vsichki.Contains(kind, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Непознат вид документ: „{kind}“.", nameof(kind));
        }

        var kogato = orderCreatedAt.ToUniversalTime();
        var godina = kogato.Year.ToString("D4", CultureInfo.InvariantCulture);
        var mesec = kogato.Month.ToString("D2", CultureInfo.InvariantCulture);

        return $"{godina}/{mesec}/{orderNumber}/{kind.ToLowerInvariant()}-{documentId:N}.pdf";
    }

    /// <summary>Дали пътят е точно от този клас. Вика се и за път, прочетен от базата.</summary>
    public static bool IsSafe(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
        {
            return false;
        }

        var sreshtnato = Shablon.Match(relativePath);

        return sreshtnato.Success
            && EValidenNomer(sreshtnato.Groups["nomer"].Value)
            && OrderDocumentKind.Vsichki.Any(vid => string.Equals(
                vid.ToLowerInvariant(),
                sreshtnato.Groups["vid"].Value,
                StringComparison.Ordinal));
    }

    /// <summary>
    /// Номерът трябва да е ТОЧНО такъв, какъвто го строи `OrderNumber`. Самият
    /// разбор прощава интервали и малки букви, защото чете написаното от човек,
    /// а две изписвания тук биха били две папки за една поръчка.
    /// </summary>
    private static bool EValidenNomer(string? nomer) =>
        OrderNumber.OpitayRazbor(nomer, out var godina, out var poreden)
        && string.Equals(OrderNumber.Sastavi(godina, poreden), nomer, StringComparison.Ordinal);
}
