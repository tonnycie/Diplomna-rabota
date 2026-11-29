using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;

namespace Pero.Api.Seo;

/// <summary>
/// Сглобява модела на страницата от настройките на сайта. Текстовете за
/// отделните типове идват отвън — в следващите етапи от базата.
/// </summary>
public class SeoPageFactory
{
    // Кирилицата остава четима, но ъгловите скоби и амперсандът се екранират.
    // Това не е козметика: JSON-LD се отпечатва вътре в <script>, а стойност,
    // която съдържа </script>, би излязла от блока. Настройките се пълнят от
    // администратора, тоест са външен вход.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic),
    };

    private readonly IPeroDbContext _context;

    public SeoPageFactory(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<SeoPage> BuildAsync(
        HttpRequest request,
        string title,
        string description,
        string heading,
        string intro,
        bool noIndex = false,
        CancellationToken cancellationToken = default)
    {
        var settings = await _context.SiteSettings.ToDictionaryAsync(
            setting => setting.Key,
            setting => setting.Value ?? string.Empty,
            cancellationToken);

        var siteName = settings.GetValueOrDefault("Site.Name", "Перо");
        var origin = $"{request.Scheme}://{request.Host}";

        var organization = JsonSerializer.Serialize(
            new Dictionary<string, object?>
            {
                ["@context"] = "https://schema.org",
                ["@type"] = "Organization",
                ["name"] = siteName,
                ["description"] = settings.GetValueOrDefault("Site.Tagline"),
                ["url"] = origin,
                ["email"] = settings.GetValueOrDefault("Site.Email"),
                ["telephone"] = settings.GetValueOrDefault("Site.Phone"),
                ["address"] = new Dictionary<string, object?>
                {
                    ["@type"] = "PostalAddress",
                    ["streetAddress"] = settings.GetValueOrDefault("Site.Address"),
                    ["addressCountry"] = "BG",
                },
            },
            JsonOptions);

        return new SeoPage
        {
            Title = $"{title} — {siteName}",
            Description = description,
            CanonicalUrl = origin + request.Path,
            SiteName = siteName,
            Heading = heading,
            Intro = intro,
            NoIndex = noIndex,
            JsonLd = [organization],
        };
    }
}