using Pero.Application.Common.Models;

namespace Pero.Application.Email;

/// <param name="To">До кого отива, с думи: „Клиента“, „Търговеца“.</param>
/// <param name="Trigger">Кога тръгва, с думи: „При преход към „Приета““.</param>
/// <param name="Locked">
/// Писмата за сигурност (`user.*`) се виждат, но не се изключват: без „Нова
/// парола“ човек няма как да си върне достъпа.
/// </param>
public record MarketingEmailRow(
    string Kind,
    string Name,
    string Description,
    string To,
    string Trigger,
    bool Enabled,
    bool Locked);

public record SetMarketingEmailRequest(bool Enabled);

/// <summary>
/// Екранът „Маркетинг → Имейли“ (решение 11): всички системни писма на едно
/// място, с ключ включи/изключи за клиентските и преглед с примерни данни.
/// </summary>
public interface IMarketingEmailService
{
    Task<IReadOnlyList<MarketingEmailRow>> ListAsync(
        CancellationToken cancellationToken = default);

    Task<Result<MarketingEmailRow>> SetAsync(
        string kind,
        SetMarketingEmailRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// HTML-ът на писмото с ПРИМЕРНИ данни — съставени константи, през
    /// СЪЩИТЕ строители като истинските писма: преглед от втори шаблон би се
    /// разминал с пратеното при първата промяна.
    /// </summary>
    Result<string> Preview(string kind);
}
