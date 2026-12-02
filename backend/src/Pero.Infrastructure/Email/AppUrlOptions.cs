namespace Pero.Infrastructure.Email;

public class AppUrlOptions
{
    public const string SectionName = "Urls";

    /// <summary>Основата на административния панел. Наклонената черта в края е без значение.</summary>
    public string AdminBase { get; set; } = "https://localhost:5174";

    public string ResetPasswordPath { get; set; } = "/nova-parola";

    public string AcceptInvitePath { get; set; } = "/dobre-doshli";
}
