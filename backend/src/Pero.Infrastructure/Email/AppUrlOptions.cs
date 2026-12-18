namespace Pero.Infrastructure.Email;

public class AppUrlOptions
{
    public const string SectionName = "Urls";

    /// <summary>Основата на административния панел. Наклонената черта в края е без значение.</summary>
    public string AdminBase { get; set; } = "https://localhost:5174";

    /// <summary>
    /// Основата на витрината (Етап 9). Клиентските писма сочат тук: клиент,
    /// забравил паролата си, няма работа в административния панел.
    /// </summary>
    public string StorefrontBase { get; set; } = "http://localhost:5173";

    public string ResetPasswordPath { get; set; } = "/nova-parola";

    public string AcceptInvitePath { get; set; } = "/dobre-doshli";

    public string ConfirmEmailPath { get; set; } = "/potvardi-imeyl";
}
