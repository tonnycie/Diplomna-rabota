using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Api.Navigation;

namespace Pero.Api.Controllers;

[Route("api/navigation")]
public class NavigationController : ApiControllerBase
{
    /// <summary>
    /// Менюто на витрината. В Етап 0 идва от временна структура в кода, в
    /// Етап 3 — от таблицата с категории. Формата на отговора не се променя,
    /// затова компонентите не знаят разликата.
    /// </summary>
    [HttpGet("menu")]
    [AllowAnonymous]
    public IActionResult Menu() => Ok(TemporaryMenu.Items);
}
