using Pero.Application.Catalog;

namespace Pero.Api.Catalog;

/// <summary>
/// Чете заявката към каталога от адреса.
///
/// На едно място, защото я ползват ДВА контролера: `CatalogController` за
/// React и `SeoController` за сървърното рендиране (Р67). Един и същ адрес
/// трябва да значи едно и също, независимо кой го иска — а два преписа на
/// това четене се разминават при първия нов параметър.
///
/// `page`, `sort` и `q` се четат поименно; всичко останало минава като
/// филтър, включително `cena`. Филтрите НЕ са изброени, защото ключовете им
/// са slug-ове на атрибути и растат с всеки нов филтър (Р63).
/// </summary>
internal static class CatalogQueryFactory
{
    public static CatalogQuery Ot(HttpRequest request, string? q = null)
    {
        var filtri = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var dvoyka in request.Query)
        {
            if (dvoyka.Key is "page" or "sort" or "q")
            {
                continue;
            }

            // Повторен параметър (`?cvyat=cheren&cvyat=sin`) идва слепен със
            // запетая от `StringValues` — тоест точно във вида, който Р63
            // чака, и отметките в HTML формата работят без допълнителен код.
            filtri[dvoyka.Key] = dvoyka.Value.ToString();
        }

        return new CatalogQuery
        {
            Sort = request.Query["sort"],
            Page = int.TryParse(request.Query["page"], out var nomer) && nomer > 0 ? nomer : 1,
            Search = q,
            Filters = filtri,
        };
    }
}
