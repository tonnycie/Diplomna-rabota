namespace Pero.Application.Common.Interfaces;

public interface ICurrentUser
{
    Guid? UserId { get; }

    string? Email { get; }

    /// <summary>
    /// Адресът, от който идва заявката. Налично е и преди вход — дневникът
    /// трябва да запише откъде е дошъл неуспешният опит.
    /// Null извън заявка: фонова задача, сеед, миграция.
    /// </summary>
    string? Ip { get; }

    bool IsAuthenticated { get; }

    bool IsInRole(string role);
}
