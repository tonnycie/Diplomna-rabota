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

    /// <summary>
    /// Пет на час. По-хлабаво от „забравена парола“, защото истински човек
    /// понякога опитва пак с друга парола или друг имейл; по-строго от входа,
    /// защото всяка успешна заявка създава профил И праща писмо.
    ///
    /// Дялът е по адрес на връзката, значи споделен адрес (офис, училище) дели
    /// петте — затова не са три.
    /// </summary>
    public RateLimitRule Register { get; set; } = new() { PermitLimit = 5, WindowMinutes = 60 };

    /// <summary>
    /// Пет коментара на десет минути по адрес (задача „Блог“, 6.1): всеки чака
    /// преглед от човек, тоест всеки излишен е работа за някого.
    /// </summary>
    public RateLimitRule Comment { get; set; } = new() { PermitLimit = 5, WindowMinutes = 10 };
}

/// <summary>Колко заявки за колко време.</summary>
public sealed class RateLimitRule
{
    public int PermitLimit { get; set; } = 10;

    public int WindowMinutes { get; set; } = 5;

    public TimeSpan Window => TimeSpan.FromMinutes(WindowMinutes);
}
