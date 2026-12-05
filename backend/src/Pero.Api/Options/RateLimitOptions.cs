namespace Pero.Api.Options;

/// <summary>
/// Числата на ограничаването, прочетени от конфигурацията. В кода стоят само
/// стойностите по подразбиране, за да работи приложението и когато секцията
/// липсва — крайна точка без лимит е по-лошо от крайна точка с груб лимит.
/// </summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// Изключването оставя политиките регистрирани, но без лимит. Иначе
    /// атрибутът в контролера сочи несъществуваща политика и приложението
    /// пада при първата заявка към нея.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Десет на пет минути. Човек, който не си помни паролата, стига;
    /// скрипт, който обхожда имейли, не.
    /// </summary>
    public RateLimitRule Login { get; set; } = new() { PermitLimit = 10, WindowMinutes = 5 };

    /// <summary>
    /// Три на час — по-строго от входа, защото всяко писмо тръгва навън.
    /// </summary>
    public RateLimitRule PasswordReset { get; set; } = new() { PermitLimit = 3, WindowMinutes = 60 };

    /// <summary>Нулиране и приемане на покана: опитите по токен.</summary>
    public RateLimitRule Token { get; set; } = new() { PermitLimit = 10, WindowMinutes = 5 };
}

/// <summary>Колко заявки за колко време.</summary>
public sealed class RateLimitRule
{
    public int PermitLimit { get; set; } = 10;

    public int WindowMinutes { get; set; } = 5;

    public TimeSpan Window => TimeSpan.FromMinutes(WindowMinutes);
}
