namespace Pero.Application.Common.Interfaces;

public interface IEmailQueue
{
    /// <summary>
    /// Слага имейла в опашката. НЕ го изпраща — изпращането е работа на
    /// фоновата задача. Редът влиза в `ChangeTracker`-а и се записва при
    /// следващия `SaveChangesAsync`, тоест в същата транзакция като
    /// действието, което го е породило: ако поканата не успее да се запише,
    /// имейлът за нея не се праща.
    ///
    /// Тук е и проверката „включен ли е видът“ (`EmailSettings`, екранът
    /// „Маркетинг“) — това е най-тясното място: всичко, което нарежда писмо,
    /// минава оттук, значи и масовата смяна я получава наготово. Изключен вид
    /// значи „не нареждай“, тихо. Видовете `user.*` НЕ минават през
    /// проверката: писмо за парола не бива да може да се изключи.
    /// </summary>
    Task EnqueueAsync(
        string to,
        string kind,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default);
}
