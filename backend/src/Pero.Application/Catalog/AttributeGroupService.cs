using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

public class AttributeGroupService : IAttributeGroupService
{
    private readonly IPeroDbContext _context;

    public AttributeGroupService(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<AttributeGroupItem>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.AttributeGroups
            .AsNoTracking()
            .OrderBy(grupa => grupa.SortOrder)
            .ThenBy(grupa => grupa.Name)
            .Select(grupa => new AttributeGroupItem(
                grupa.Id,
                grupa.Name,
                grupa.SortOrder,
                grupa.Attributes.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<AttributeGroupItem>> CreateAsync(
        AttributeGroupCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var grupa = new AttributeGroup
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name.Trim(),
            SortOrder = await SledvashtaPoziciyaAsync(cancellationToken),
        };

        _context.AttributeGroups.Add(grupa);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<AttributeGroupItem>.Success(
            new AttributeGroupItem(grupa.Id, grupa.Name, grupa.SortOrder, 0));
    }

    public async Task<Result<AttributeGroupItem>> UpdateAsync(
        Guid id,
        AttributeGroupUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var grupa = await _context.AttributeGroups
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (grupa is null)
        {
            return Result<AttributeGroupItem>.Failure(
                "attribute_group.not_found", "Няма такава група.");
        }

        grupa.Name = request.Name.Trim();
        grupa.SortOrder = request.SortOrder ?? grupa.SortOrder;

        await _context.SaveChangesAsync(cancellationToken);

        var broy = await _context.Attributes
            .CountAsync(atribut => atribut.AttributeGroupId == id, cancellationToken);

        return Result<AttributeGroupItem>.Success(
            new AttributeGroupItem(grupa.Id, grupa.Name, grupa.SortOrder, broy));
    }

    public async Task<Result<bool>> ReorderAsync(
        AttributeGroupReorderRequest request,
        CancellationToken cancellationToken = default)
    {
        var grupi = await _context.AttributeGroups.ToListAsync(cancellationToken);

        var poiskani = request.Ids;

        if (poiskani.Count != grupi.Count
            || poiskani.Distinct().Count() != poiskani.Count
            || grupi.Exists(grupa => !poiskani.Contains(grupa.Id)))
        {
            return Result<bool>.Failure(
                "attribute_group.reorder_mismatch",
                "Подредбата трябва да изброи всички групи, всяка по веднъж.");
        }

        var poId = grupi.ToDictionary(grupa => grupa.Id);

        for (var nomer = 0; nomer < poiskani.Count; nomer++)
        {
            poId[poiskani[nomer]].SortOrder = nomer;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<int>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var grupa = await _context.AttributeGroups
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (grupa is null)
        {
            return Result<int>.Failure("attribute_group.not_found", "Няма такава група.");
        }

        // Атрибутите остават, без група. Чуждият ключ е `SetNull`, значи
        // базата го прави сама — тук се брои само колко, за да го каже
        // панелът предварително.
        var ostavat = await _context.Attributes
            .CountAsync(atribut => atribut.AttributeGroupId == id, cancellationToken);

        _context.AttributeGroups.Remove(grupa);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<int>.Success(ostavat);
    }

    private async Task<int> SledvashtaPoziciyaAsync(CancellationToken cancellationToken)
    {
        var posleden = await _context.AttributeGroups
            .Select(grupa => (int?)grupa.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }
}
