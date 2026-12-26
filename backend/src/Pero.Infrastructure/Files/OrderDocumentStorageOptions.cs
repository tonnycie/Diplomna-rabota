namespace Pero.Infrastructure.Files;

public class OrderDocumentStorageOptions
{
    public const string SectionName = "OrderDocuments";

    /// <summary>
    /// Папка за документите към поръчките. Относителният път се смята спрямо
    /// работната папка, както при `Media:Root`.
    ///
    /// Не бива да е в папката със снимките, нито обратното (решение Р182):
    /// тогава API-то отказва да тръгне. Публичен адрес тази папка няма.
    /// </summary>
    public string Root { get; set; } = "storage/orders";
}
