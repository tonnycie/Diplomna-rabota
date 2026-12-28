using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Продуктите (Ф1.2). Четенето е под политика „служител“, писането под
/// „каталог“ — като при четирите оси.
///
/// Публикуването е отделна точка, не поле в PUT: то е решение („това вече
/// може да се купи“), а не стойност, и има свое правило за пълнота. Поле в
/// PUT би значело, че всяко записване минава през проверката за публикуване,
/// а чернова се записва десет пъти, преди да е пълна.
/// </summary>
[Authorize(Policy = Policies.Staff)]
public class ProductsController : ApiControllerBase
{
    private readonly IProductService _produkti;

    public ProductsController(IProductService produkti)
    {
        _produkti = produkti;
    }

    [HttpGet("api/products")]
    public async Task<IActionResult> Search(
        [FromQuery] ProductQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _produkti.SearchAsync(query, cancellationToken));

    /// <summary>
    /// Броячите над таблицата (Р173). Политиката е „служител“, както при
    /// списъка: редакторът вижда същите редове, значи и същите числа.
    /// </summary>
    [HttpGet("api/products/counts")]
    public async Task<IActionResult> Counts(CancellationToken cancellationToken) =>
        Ok(await _produkti.CountsAsync(cancellationToken));

    [HttpGet("api/products/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _produkti.GetAsync(id, cancellationToken));

    [HttpPost("api/products")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        ProductCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _produkti.CreateAsync(request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value);
    }

    [HttpPut("api/products/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        ProductUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _produkti.UpdateAsync(id, request, cancellationToken));

    /// <summary>
    /// Окончателното изтриване, само от кошчето (Р178). Отговорът е 200 с тяло,
    /// не 204: поръчваният продукт не се трие и панелът трябва да го каже.
    /// </summary>
    [HttpDelete("api/products/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _produkti.DeleteAsync(id, cancellationToken));

    /// <summary>
    /// Мести избраните в кошчето (Р173). `POST`, не `DELETE`: нищо не се трие,
    /// а `DELETE` на един продукт остава окончателното изтриване.
    /// </summary>
    [HttpPost("api/products/trash")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Trash(
        ProductTrashRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _produkti.TrashAsync(request, cancellationToken));

    [HttpPost("api/products/{id:guid}/restore")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _produkti.RestoreAsync(id, cancellationToken));

    /// <summary>
    /// Публикува, ако продуктът е пълен. Инак 400 с ИЗБРОЕНИТЕ липси, в
    /// същата форма, която връща и валидаторът (`errors` по поле) — така
    /// панелът ги показва със същия код, с който показва и грешките в полета.
    /// </summary>
    [HttpPost("api/products/{id:guid}/publish")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _produkti.PublishAsync(id, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        var izhod = rezultat.Value!;

        return izhod.Published ? Ok(izhod.Product) : NepalenProdukt(izhod.Gaps);
    }

    [HttpPost("api/products/{id:guid}/unpublish")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _produkti.UnpublishAsync(id, cancellationToken));

    /// <summary>
    /// Смяната на статус от лентата (Р224, Р225). Към „Публична“ минава през
    /// същата проверка за пълнота като `/publish` и при липси връща същия
    /// отговор; „Скрит“, „Изчерпан“ и кошчето си имат свои пътища и
    /// валидаторът ги отказва.
    /// </summary>
    [HttpPost("api/products/{id:guid}/status")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> SetStatus(
        Guid id,
        ProductStatusChangeRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _produkti.SetStatusAsync(id, request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        var izhod = rezultat.Value!;

        return izhod.Applied ? Ok(izhod.Product) : NepalenProdukt(izhod.Gaps);
    }

    private ObjectResult NepalenProdukt(IReadOnlyList<ProductPublishGapDto> lipsi)
    {
        var poPoleta = lipsi
            .GroupBy(lipsa => lipsa.Field)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa.Select(lipsa => lipsa.Message).ToArray());

        var problem = new ValidationProblemDetails(poPoleta)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = Zaglavie(lipsi.Count),
            Instance = $"{Request.Method} {Request.Path}",
        };

        problem.Extensions["code"] = "product.incomplete";
        problem.Extensions["traceId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        return StatusCode(StatusCodes.Status400BadRequest, problem);
    }

    private static string Zaglavie(int lipsi) => lipsi == 1
        ? "Продуктът не е готов за публикуване: остава едно нещо."
        : $"Продуктът не е готов за публикуване: остават {lipsi} неща.";

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
