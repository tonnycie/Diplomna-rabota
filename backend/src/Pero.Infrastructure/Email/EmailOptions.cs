namespace Pero.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    public string FromAddress { get; set; } = "no-reply@pero.bg";

    public string FromName { get; set; } = "Перо";

    /// <summary>
    /// Папка за `.eml` файловете. Относителният път се смята спрямо работната
    /// папка — същото както при логовете на Serilog, за да стоят едно до друго.
    /// </summary>
    public string PickupDirectory { get; set; } = "logs/emails";

    /// <summary>
    /// След толкова неуспешни опита писмото се оставя. Остава в базата с
    /// `LastError`, за да се види защо, вместо да изчезне.
    /// </summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Колко писма се вземат наведнъж, за да не блокира задачата.</summary>
    public int BatchSize { get; set; } = 20;
}
