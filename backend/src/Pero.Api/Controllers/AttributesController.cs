using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Catalog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Атрибутите — четвъртата ос (Ф2.1). Четенето е под политика „служител“,
/// писането под „каталог“, като при останалите три оси.
///
/// Стойностите висят под атрибута при създаване и списък, а се четат и
/// променят по свой адрес — същото разпределение като при сериите на марка:
/// стойност без атрибут не съществува, но панелът не бива да помни чия е
/// дадена стойност, за да я поправи.
/// </summary>
[Authorize(Policy = Policies.Staff)]
public class AttributesController : ApiControllerBase
{
    private readonly IAttributeService _atributi;

    public AttributesController(IAttributeService atributi)
    {
        _atributi = atributi;
    }

    [HttpGet("api/attributes")]
    public async Task<IActionResult> Search(
        [FromQuery] AttributeQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _atributi.SearchAsync(query, cancellationToken));

    [HttpGet("api/attributes/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _atributi.GetAsync(id, cancellationToken));

    [HttpPost("api/attributes")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Create(
        AttributeCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _atributi.CreateAsync(request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value);
    }

    [HttpPut("api/attributes/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Update(
        Guid id,
        AttributeUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _atributi.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("api/attributes/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _atributi.DeleteAsync(id, cancellationToken));

    [HttpGet("api/attributes/{attributeId:guid}/values")]
    public async Task<IActionResult> ListValues(
        Guid attributeId,
        CancellationToken cancellationToken) =>
        Otgovor(await _atributi.ListValuesAsync(attributeId, cancellationToken));

    /// <summary>
    /// Таблицата „Конфигуриране на термини“: страницирани стойности с брой
    /// продукти на всяка. Литерален сегмент след values — не се бърка с
    /// reorder, а ид-то на атрибута е в пътя, както при списъка.
    /// </summary>
    [HttpGet("api/attributes/{attributeId:guid}/values/table")]
    public async Task<IActionResult> ValuesTable(
        Guid attributeId,
        [FromQuery] AttributeValueTableQuery query,
        CancellationToken cancellationToken) =>
        Otgovor(await _atributi.GetValuesTableAsync(attributeId, query, cancellationToken));

    /// <summary>
    /// Масово действие върху избраните стойности. Винаги 200 с отчет:
    /// частичният успех (стойност в употреба се пропуска, с причина) е
    /// очакваният изход, не грешка на заявката.
    /// </summary>
    [HttpPost("api/attribute-values/bulk")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> BulkValues(
        AttributeValueBulkRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _atributi.BulkValuesAsync(request, cancellationToken));

    [HttpPost("api/attributes/{attributeId:guid}/values")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> CreateValue(
        Guid attributeId,
        AttributeValueCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _atributi.CreateValueAsync(attributeId, request, cancellationToken);

        if (!rezultat.Succeeded)
        {
            return Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return Created($"/api/attribute-values/{rezultat.Value!.Id}", rezultat.Value);
    }

    [HttpPost("api/attributes/{attributeId:guid}/values/reorder")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> ReorderValues(
        Guid attributeId,
        AttributeValueReorderRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _atributi.ReorderValuesAsync(attributeId, request, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    [HttpPut("api/attribute-values/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> UpdateValue(
        Guid id,
        AttributeValueUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _atributi.UpdateValueAsync(id, request, cancellationToken));

    [HttpDelete("api/attribute-values/{id:guid}")]
    [Authorize(Policy = Policies.Catalog)]
    public async Task<IActionResult> DeleteValue(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _atributi.DeleteValueAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
