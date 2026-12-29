using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Exports;

namespace Pero.Application.Exports;

/// <summary>
/// Профилите на експорта. Колоните и филтрите живеят като JSON в по една
/// колона (`10-baza-danni.md`): четат се и се пишат само целите, никога по
/// една, и подредбата им Е данни — списък от редове в таблица би я носил в
/// отделна колона само за да я пренареди после в паметта.
/// </summary>
public class ExportProfileService : IExportProfileService
{
    /// <summary>
    /// camelCase, както говори и API-то: човекът, който отвори колоната в
    /// базата, вижда същите имена, които вижда и в DevTools.
    /// </summary>
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPeroDbContext _context;

    public ExportProfileService(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ExportProfileDto>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var profili = await _context.ExportProfiles
            .AsNoTracking()
            .OrderBy(profil => profil.Name)
            .ThenBy(profil => profil.Id)
            .ToListAsync(cancellationToken);

        return profili.Select(Dto).ToList();
    }

    public async Task<Result<ExportProfileDto>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var profil = await _context.ExportProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        return profil is null
            ? Result<ExportProfileDto>.Failure("export_profile.not_found", "Няма такъв профил.")
            : Result<ExportProfileDto>.Success(Dto(profil));
    }

    public async Task<Result<ExportProfileDto>> CreateAsync(
        ExportProfileSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        var profil = new ExportProfile { Id = Guid.CreateVersion7() };

        Popalni(profil, request);

        _context.ExportProfiles.Add(profil);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ExportProfileDto>.Success(Dto(profil));
    }

    public async Task<Result<ExportProfileDto>> UpdateAsync(
        Guid id,
        ExportProfileSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        var profil = await _context.ExportProfiles
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (profil is null)
        {
            return Result<ExportProfileDto>.Failure("export_profile.not_found", "Няма такъв профил.");
        }

        Popalni(profil, request);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ExportProfileDto>.Success(Dto(profil));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var profil = await _context.ExportProfiles
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (profil is null)
        {
            return Result<bool>.Failure("export_profile.not_found", "Няма такъв профил.");
        }

        // Твърдо изтриване: профилът е настройка, не история. Одитният ред
        // (автоматичен, по IAuditable) остава да каже кой и кога го е махнал.
        _context.ExportProfiles.Remove(profil);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    /// <summary>Общото на създаване и промяна. Валидаторът вече е пуснал заявката.</summary>
    private static void Popalni(ExportProfile profil, ExportProfileSaveRequest request)
    {
        profil.Name = request.Name.Trim();
        profil.Template = Enum.Parse<ExportTemplate>(request.Template, ignoreCase: true);
        profil.Format = Enum.Parse<ExportFileFormat>(request.Format, ignoreCase: true);
        profil.ColumnsJson = JsonSerializer.Serialize(request.Columns, Json);
        profil.FiltersJson = JsonSerializer.Serialize(request.Filters ?? new ExportFilters(), Json);
        profil.IncludeMeta = request.IncludeMeta;
    }

    private static ExportProfileDto Dto(ExportProfile profil) => new(
        profil.Id,
        profil.Name,
        profil.Template.ToString(),
        profil.Format.ToString(),
        Koloni(profil.ColumnsJson),
        Filtri(profil.FiltersJson),
        profil.IncludeMeta,
        profil.CreatedAt,
        profil.UpdatedAt);

    /// <summary>
    /// Колоните от JSON. Повреден JSON (ръчна редакция в базата) не бива да
    /// събаря целия списък профили — профилът излиза с празни колони и
    /// прозорецът зарежда подразбирането.
    /// </summary>
    internal static ExportColumnChoice[] Koloni(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ExportColumnChoice[]>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static ExportFilters Filtri(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ExportFilters>(json, Json) ?? new ExportFilters();
        }
        catch (JsonException)
        {
            return new ExportFilters();
        }
    }
}
