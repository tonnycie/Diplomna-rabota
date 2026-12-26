using Microsoft.Extensions.Options;
using Pero.Domain.Common;
using Pero.Infrastructure.Media;

namespace Pero.Infrastructure.Files;

/// <summary>
/// Папката със снимките и папката с документите не се застъпват (Р182).
///
/// Отделен клас, а не `Validate(...)` на реда на регистрацията, защото там
/// текстът е постоянен, а тук той казва и двата пътя: „папките се застъпват“
/// без тях праща човека да ги търси в три файла с настройки.
/// </summary>
public class SeparateFoldersValidator : IValidateOptions<OrderDocumentStorageOptions>
{
    private readonly IOptions<MediaStorageOptions> _media;

    public SeparateFoldersValidator(IOptions<MediaStorageOptions> media) => _media = media;

    public ValidateOptionsResult Validate(string? name, OrderDocumentStorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Root))
        {
            return ValidateOptionsResult.Fail("OrderDocuments:Root не бива да е празен.");
        }

        // Празен `Media:Root` спира тук с неговото си съобщение: `Value` минава
        // през проверката му.
        var snimki = Path.GetFullPath(_media.Value.Root);
        var dokumenti = Path.GetFullPath(options.Root);

        return FolderOverlap.Exists(snimki, dokumenti)
            ? ValidateOptionsResult.Fail(
                "Папките за снимки и за документи не бива да се застъпват: "
                + $"Media:Root е „{snimki}“, а OrderDocuments:Root е „{dokumenti}“.")
            : ValidateOptionsResult.Success;
    }
}
