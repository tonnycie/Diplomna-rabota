namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Изричен запис в дневника — за действията, които автоматичният запис не
/// хваща: вход, изход, отмяна на сесии. Или нямат променено ентити, или
/// причината им не се чете от самите промени.
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// Добавя реда в `ChangeTracker`-а; записва се при следващия
    /// `SaveChangesAsync`, тоест в същата транзакция като действието, което
    /// описва. Ако действието се провали и транзакцията падне, редът в
    /// дневника пада с него — дневникът не твърди неща, които не са станали.
    /// </summary>
    /// <param name="userId">
    /// Кого засяга. Подава се там, където `ICurrentUser` още не знае — при
    /// вход потребителят не е автентикиран, докато токенът не е издаден.
    /// Null значи „вземи от текущата заявка“.
    /// </param>
    void Add(
        string action,
        string? entityType = null,
        string? entityId = null,
        object? changes = null,
        Guid? userId = null,
        string? userEmail = null);
}
