namespace Pero.Domain.Email;

/// <summary>
/// Имейл, чакащ изпращане. Всички имейли минават оттук, не направо към
/// пощенския сървър — решение 8 от плана. Три причини:
/// забавяне на сървъра не бави заявката на потребителя; отказ не губи
/// имейла, защото редът остава и се опитва пак; и остава следа какво е
/// пратено, когато някой каже „не съм получил нищо“.
/// Нарочно НЕ е IAuditable: всеки изпратен имейл в дневника на действията
/// би го превърнал в пощенски дневник и би заличил човешките действия.
/// </summary>
public class OutboxEmail
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string To { get; set; } = string.Empty;

    /// <summary>За какво е: „user.invite“, „user.password_reset“.</summary>
    public string Kind { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string HtmlBody { get; set; } = string.Empty;

    /// <summary>
    /// Същото съдържание като обикновен текст. Не е излишно: пощенските
    /// филтри гледат с подозрение на писма само с HTML, а част от четците
    /// показват текстовата част.
    /// </summary>
    public string TextBody { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public int Attempts { get; set; }

    /// <summary>
    /// Кога си струва следващият опит. Без него отказан имейл се опитва
    /// всяка минута до края на времето.
    /// </summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    public string? LastError { get; set; }

    public bool IsSent => SentAt is not null;
}
