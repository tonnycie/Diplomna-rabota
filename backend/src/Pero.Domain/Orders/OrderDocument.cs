namespace Pero.Domain.Orders;

/// <summary>
/// Какъв е документът. Низ, както <see cref="OrderStatus"/>. С малки букви
/// влиза и в името на файла: виж <see cref="OrderDocumentPaths"/>.
/// </summary>
public static class OrderDocumentKind
{
    /// <summary>Товарителница. Винаги е на пратка.</summary>
    public const string Tovaritelnica = "Waybill";

    /// <summary>
    /// Фактура. Днешната е HTML, който се сглобява при всяко отваряне и не се
    /// пази (Р149); видът чака деня, в който ще има файл.
    /// </summary>
    public const string Faktura = "Invoice";

    public static readonly string[] Vsichki = [Tovaritelnica, Faktura];
}

/// <summary>
/// Документ към поръчка: записът за един файл в хранилището за документи
/// (решение Р181).
///
/// Само се добавя, както `OrderNote`: издаден документ не се редактира, а се
/// издава нов. Затова не наследява `BaseEntity` и няма `UpdatedAt`.
///
/// Файлът НЕ минава през медийната библиотека (Р182). Адресът `/media/{id}` се
/// отваря без вход, а товарителницата носи име, телефон и адрес.
/// </summary>
public class OrderDocument
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Задължително, и когато документът е на пратка.</summary>
    public Guid OrderId { get; set; }

    /// <summary>
    /// Пратката, ако документът е на пратка. Фактурата не е. Че пратката е от
    /// СЪЩАТА поръчка, пази чуждият ключ в базата.
    /// </summary>
    public Guid? ShipmentId { get; set; }

    /// <summary>Едно от <see cref="OrderDocumentKind"/>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Името при изтегляне. Пътят на диска не се строи от него.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Относителният път, от <see cref="OrderDocumentPaths"/>.</summary>
    public string StoredPath { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Кой го е направил. Празно, когато го е направила системата.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Имейлът като ТЕКСТ, по правилото на `AuditLogs`: човекът може да си отиде.</summary>
    public string? UserEmail { get; set; }
}
