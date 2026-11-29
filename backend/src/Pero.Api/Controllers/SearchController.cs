using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Api.Search;

namespace Pero.Api.Controllers;

[Route("api/search")]
public class SearchController : ApiControllerBase
{
    /// <summary>Праг от три знака — под него панелът не се отваря.</summary>
    private const int MinimumLength = 3;

    /// <summary>Най-много пет реда в панела; броят на всички е в Total.</summary>
    private const int Limit = 5;

    [HttpGet("suggest")]
    [AllowAnonymous]
    public IActionResult Suggest([FromQuery] string? q)
    {
        var query = (q ?? string.Empty).Trim();

        if (query.Length < MinimumLength)
        {
            return Ok(new SuggestResponse([], 0));
        }

        // InvariantCultureIgnoreCase, а не Ordinal: сравнението на главни и
        // малки букви на кирилица работи само защото в 0.1 оставихме
        // InvariantGlobalization = false.
        var hits = TemporaryCatalog.Items
            .Where(item =>
                item.Name.Contains(query, StringComparison.InvariantCultureIgnoreCase)
                || item.Kind.Contains(query, StringComparison.InvariantCultureIgnoreCase))
            .ToList();

        return Ok(new SuggestResponse(hits.Take(Limit).ToList(), hits.Count));
    }
}