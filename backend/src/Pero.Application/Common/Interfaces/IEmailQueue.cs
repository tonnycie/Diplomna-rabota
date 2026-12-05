namespace Pero.Application.Common.Interfaces;

public interface IEmailQueue
{
    /// <summary>
    /// Слага имейла в опашката. НЕ го изпраща — изпращането е работа на
    /// фоновата задача. Редът влиза в `ChangeTracker`-а и се записва при
    /// следващия `SaveChangesAsync`, тоест в същата транзакция като
    /// действието, което го е породило: ако поканата не успее да се запише,
    /// имейлът за нея не се праща.
    /// </summary>
    void Enqueue(string to, string kind, string subject, string htmlBody, string textBody);
}
