using System.Linq.Expressions;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Media;

namespace Pero.Application.Catalog;

/// <summary>
/// Атрибутите и речниците им. Стойностите са тук, а не в отделна услуга,
/// защото всяко действие по тях минава през едно и също питане: носи ли този
/// ВИД атрибут речник изобщо. Разделени, проверката щеше да е на две места.
/// </summary>
public class AttributeService : IAttributeService
{
    private readonly IPeroDbContext _context;
    private readonly ILogger<AttributeService> _logger;

    public AttributeService(IPeroDbContext context, ILogger<AttributeService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<PagedResult<AttributeListItem>> SearchAsync(
        AttributeQuery query,
        CancellationToken cancellationToken = default)
    {
        var atributi = _context.Attributes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            atributi = atributi.Where(atribut =>
                EF.Functions.Like(atribut.Name, tarsene)
                || EF.Functions.Like(atribut.Slug, tarsene));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind)
            && Enum.TryParse<AttributeInputKind>(query.Kind, ignoreCase: true, out var vid))
        {
            atributi = atributi.Where(atribut => atribut.InputKind == vid);
        }

        if (query.GroupId is { } grupa)
        {
            atributi = atributi.Where(atribut => atribut.AttributeGroupId == grupa);
        }

        if (query.IsVariantAxis is { } os)
        {
            atributi = atributi.Where(atribut => atribut.IsVariantAxis == os);
        }

        if (query.IsFilterable is { } filtar)
        {
            atributi = atributi.Where(atribut => atribut.IsFilterable == filtar);
        }

        if (query.IsActive is { } aktivni)
        {
            atributi = atributi.Where(atribut => atribut.IsActive == aktivni);
        }

        var obshto = await atributi.CountAsync(cancellationToken);

        // Анонимен тип, после `ToString()` в паметта — видът е enum с
        // преобразуване към низ, а превода му в SQL не бива да се разчита.
        var stranica = await Podredi(atributi, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(atribut => new
            {
                atribut.Id,
                atribut.Name,
                atribut.Slug,
                atribut.InputKind,
                atribut.AttributeGroupId,
                GroupName = atribut.Group == null ? null : atribut.Group.Name,
                atribut.IsVariantAxis,
                atribut.IsFilterable,
                atribut.Unit,
                ValueCount = atribut.Values.Count,
                atribut.SortOrder,
                atribut.IsActive,
                atribut.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var pregledi = await PregledNaStoynostiteAsync(
            stranica.Select(atribut => atribut.Id).ToList(), cancellationToken);

        var redove = stranica
            .Select(atribut => new AttributeListItem(
                atribut.Id,
                atribut.Name,
                atribut.Slug,
                atribut.InputKind.ToString(),
                atribut.AttributeGroupId,
                atribut.GroupName,
                atribut.IsVariantAxis,
                atribut.IsFilterable,
                atribut.Unit,
                atribut.ValueCount,
                pregledi.GetValueOrDefault(atribut.Id).Tekst,
                pregledi.GetValueOrDefault(atribut.Id).ImaOshte,
                atribut.SortOrder,
                atribut.IsActive,
                atribut.CreatedAt))
            .ToList();

        return new PagedResult<AttributeListItem>(redove, query.Page, query.PageSize, obshto);
    }

    public async Task<Result<AttributeDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var atribut = await _context.Attributes
            .AsNoTracking()
            .Include(red => red.Group)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (atribut is null)
        {
            return Result<AttributeDetail>.Failure("attribute.not_found", "Няма такъв атрибут.");
        }

        var stoynosti = await StoynostiAsync(id, cancellationToken);

        return Result<AttributeDetail>.Success(Podroben(atribut, stoynosti));
    }

    public async Task<Result<AttributeDetail>> CreateAsync(
        AttributeCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        // Видът минава през валидатора, значи стигне ли дотук, се разбора.
        var vid = Enum.Parse<AttributeInputKind>(request.InputKind, ignoreCase: true);

        var prechka = ProveriSachetanieto(vid, request.IsVariantAxis, request.IsFilterable,
            request.HelpText, request.Unit);

        if (prechka is not null)
        {
            return Result<AttributeDetail>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        if (request.AttributeGroupId is { } grupa
            && !await _context.AttributeGroups.AnyAsync(red => red.Id == grupa, cancellationToken))
        {
            return Result<AttributeDetail>.Failure(
                "attribute_group.not_found", "Избраната група не съществува.");
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await SlugEZaetAsync(slug, null, cancellationToken))
        {
            return Result<AttributeDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
        }

        var id = Guid.CreateVersion7();

        var atribut = new ProductAttribute
        {
            Id = id,
            AttributeGroupId = request.AttributeGroupId,
            Name = request.Name.Trim(),
            Slug = slug,
            InputKind = vid,
            IsVariantAxis = request.IsVariantAxis,
            IsFilterable = request.IsFilterable,
            HelpText = Prazno(request.HelpText),
            Unit = Prazno(request.Unit),
            SortOrder = await SledvashtaPoziciyaAsync(request.AttributeGroupId, cancellationToken),
            IsActive = request.IsActive,
        };

        _context.Attributes.Add(atribut);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(slug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Два атрибута с адрес {Slug}", slug);

                return Result<AttributeDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(slug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<AttributeDetail>> UpdateAsync(
        Guid id,
        AttributeUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var atribut = await _context.Attributes
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (atribut is null)
        {
            return Result<AttributeDetail>.Failure("attribute.not_found", "Няма такъв атрибут.");
        }

        var vid = Enum.Parse<AttributeInputKind>(request.InputKind, ignoreCase: true);

        var prechka = ProveriSachetanieto(vid, request.IsVariantAxis, request.IsFilterable,
            request.HelpText, request.Unit);

        if (prechka is not null)
        {
            return Result<AttributeDetail>.Failure(prechka.Value.Kod, prechka.Value.Greshka);
        }

        // Смяна на вид към такъв без речник, при вече въведени стойности.
        // Отказва се: стойностите не се губят тихо, а човекът решава дали да
        // ги изтрие.
        if (vid != atribut.InputKind && !AttributeRules.AllowsValues(vid))
        {
            var imaStoynosti = await _context.AttributeValues
                .AnyAsync(stoynost => stoynost.AttributeId == id, cancellationToken);

            if (imaStoynosti)
            {
                return Result<AttributeDetail>.Failure(
                    "attribute.has_values",
                    $"Атрибутът има стойности, а вид „{vid}“ не носи речник. "
                    + "Изтрий стойностите или остави вида.");
            }
        }

        if (request.AttributeGroupId is { } grupa
            && !await _context.AttributeGroups.AnyAsync(red => red.Id == grupa, cancellationToken))
        {
            return Result<AttributeDetail>.Failure(
                "attribute_group.not_found", "Избраната група не съществува.");
        }

        var starSlug = atribut.Slug;

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, starSlug, StringComparison.Ordinal)
            && await SlugEZaetAsync(novSlug, id, cancellationToken))
        {
            return Result<AttributeDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
        }

        atribut.AttributeGroupId = request.AttributeGroupId;
        atribut.Name = request.Name.Trim();
        atribut.Slug = novSlug;
        atribut.InputKind = vid;
        atribut.IsVariantAxis = request.IsVariantAxis;
        atribut.IsFilterable = request.IsFilterable;
        atribut.HelpText = Prazno(request.HelpText);
        atribut.Unit = Prazno(request.Unit);
        atribut.SortOrder = request.SortOrder ?? atribut.SortOrder;
        atribut.IsActive = request.IsActive;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Два атрибута с адрес {Slug}", novSlug);

                return Result<AttributeDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<int>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var atribut = await _context.Attributes
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (atribut is null)
        {
            return Result<int>.Failure("attribute.not_found", "Няма такъв атрибут.");
        }

        // Етап 5: атрибут, който продукт носи, не се трие. Брои се и като
        // ос на вариант, и като спецификация — и в двата случая изтриването
        // би оставило или два неразличими артикула, или ред в таблицата със
        // спецификации без етикет.
        var kakoOs = await _context.ProductVariantValues
            .CountAsync(stoynost => stoynost.AttributeId == id, cancellationToken);

        var kakoSpecifikaciya = await _context.ProductAttributeValues
            .CountAsync(svoystvo => svoystvo.AttributeId == id, cancellationToken);

        if (kakoOs + kakoSpecifikaciya > 0)
        {
            return Result<int>.Failure(
                "attribute.has_products",
                $"„{atribut.Name}“ се ползва от продукти: {kakoOs} като ос на вариант и"
                + $" {kakoSpecifikaciya} като спецификация. Махни го от тях или го скрий.");
        }

        // Стойностите отиват с него — чуждият ключ е каскада, защото стойност
        // без атрибут е безсмислена. Тук се брои само колко, за да го каже
        // панелът предварително.
        var stoynosti = await _context.AttributeValues
            .CountAsync(stoynost => stoynost.AttributeId == id, cancellationToken);

        _context.Attributes.Remove(atribut);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<int>.Success(stoynosti);
    }

    // --- Стойности ------------------------------------------------------

    public async Task<Result<IReadOnlyList<AttributeValueItem>>> ListValuesAsync(
        Guid attributeId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Attributes.AnyAsync(red => red.Id == attributeId, cancellationToken))
        {
            return Result<IReadOnlyList<AttributeValueItem>>.Failure(
                "attribute.not_found", "Няма такъв атрибут.");
        }

        var stoynosti = await StoynostiAsync(attributeId, cancellationToken);

        return Result<IReadOnlyList<AttributeValueItem>>.Success(stoynosti);
    }

    public async Task<Result<PagedResult<AttributeValueRow>>> GetValuesTableAsync(
        Guid attributeId,
        AttributeValueTableQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Attributes.AnyAsync(red => red.Id == attributeId, cancellationToken))
        {
            return Result<PagedResult<AttributeValueRow>>.Failure(
                "attribute.not_found", "Няма такъв атрибут.");
        }

        // Всички стойности на атрибута наведнъж: речникът е десетки редове, а
        // търсенето и подредбата по брой искат целия списък — същото решение
        // като при таблицата на категориите.
        var stoynosti = await _context.AttributeValues
            .AsNoTracking()
            .Where(stoynost => stoynost.AttributeId == attributeId)
            .OrderBy(stoynost => stoynost.SortOrder)
            .ThenBy(stoynost => stoynost.Name)
            .ThenBy(stoynost => stoynost.Id)
            .ToListAsync(cancellationToken);

        var broyove = await BroyovePoStoynostAsync(attributeId, cancellationToken);

        var tarsene = query.Search?.Trim();

        if (!string.IsNullOrEmpty(tarsene))
        {
            // В паметта, не в SQL: редовете са вече тук. ToLowerInvariant
            // слага и кирилицата под един регистър.
            var iglichka = tarsene.ToLowerInvariant();

            stoynosti = stoynosti
                .Where(stoynost =>
                    stoynost.Name.ToLowerInvariant().Contains(iglichka, StringComparison.Ordinal)
                    || (stoynost.ShortLabel is not null && stoynost.ShortLabel
                        .ToLowerInvariant().Contains(iglichka, StringComparison.Ordinal))
                    || stoynost.Slug.Contains(iglichka, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        stoynosti = PodrediStoynostite(stoynosti, broyove, query);

        var stranica = stoynosti
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(stoynost => new AttributeValueRow(
                stoynost.Id,
                stoynost.AttributeId,
                stoynost.Name,
                stoynost.ShortLabel,
                stoynost.Slug,
                stoynost.SwatchHex,
                stoynost.SwatchHex2,
                stoynost.SwatchMediaAssetId,
                stoynost.Description,
                stoynost.SortOrder,
                stoynost.IsActive,
                broyove.GetValueOrDefault(stoynost.Id)))
            .ToList();

        return Result<PagedResult<AttributeValueRow>>.Success(
            new PagedResult<AttributeValueRow>(
                stranica, query.Page, query.PageSize, stoynosti.Count));
    }

    public async Task<AttributeValueBulkResult> BulkValuesAsync(
        AttributeValueBulkRequest request,
        CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToList();

        var namereni = await _context.AttributeValues
            .Where(stoynost => iskani.Contains(stoynost.Id))
            .ToListAsync(cancellationToken);

        var naRazpolozhenie = namereni.Select(stoynost => stoynost.Id).ToHashSet();

        // Липсващо ид значи „някой я изтри, докато таблицата стоеше отворена“
        // — ред в отчета, не грешка за целия избор. Повторното изтриване
        // минава оттук и казва какво е станало, вместо да гърми.
        var propusnati = iskani
            .Where(id => !naRazpolozhenie.Contains(id))
            .Select(id => new AttributeValueBulkSkipped(id, string.Empty, "Няма такава стойност."))
            .ToList();

        // Валидаторът пуска само изтриването; друго масово действие няма.
        var uspeli = await IztriyStoynostiMasovoAsync(namereni, propusnati, cancellationToken);

        // Един запис за всичко: стойностите са следени ентита, значи одитният
        // дневник получава по ред за всяка изтрита, както при единичното.
        await _context.SaveChangesAsync(cancellationToken);

        return new AttributeValueBulkResult(uspeli, propusnati);
    }

    public async Task<Result<AttributeValueItem>> CreateValueAsync(
        Guid attributeId,
        AttributeValueCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var atribut = await _context.Attributes
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == attributeId, cancellationToken);

        if (atribut is null)
        {
            return Result<AttributeValueItem>.Failure("attribute.not_found", "Няма такъв атрибут.");
        }

        if (!AttributeRules.AllowsValues(atribut.InputKind))
        {
            return Result<AttributeValueItem>.Failure(
                "attribute.values_not_allowed",
                $"Вид „{atribut.InputKind}“ не носи речник от стойности. "
                + "Стойността му се въвежда при продукта.");
        }

        var snimka = await ProveriSnimkaAsync(request.SwatchMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<AttributeValueItem>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await StoynostZaetaAsync(attributeId, slug, null, cancellationToken))
        {
            return Result<AttributeValueItem>.Failure(
                "taxonomy.slug_taken",
                $"„{atribut.Name}“ вече има стойност с адрес „{slug}“.");
        }

        var stoynost = new AttributeValue
        {
            Id = Guid.CreateVersion7(),
            AttributeId = attributeId,
            Name = request.Name.Trim(),
            ShortLabel = Prazno(request.ShortLabel),
            Slug = slug,
            SwatchHex = Prazno(request.SwatchHex),
            SwatchHex2 = Prazno(request.SwatchHex2),
            SwatchMediaAssetId = request.SwatchMediaAssetId,
            Description = Prazno(request.Description),
            SortOrder = await SledvashtaStoynostAsync(attributeId, cancellationToken),
            IsActive = request.IsActive,
        };

        _context.AttributeValues.Add(stoynost);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await StoynostZaetaAsync(attributeId, slug, stoynost.Id, cancellationToken))
            {
                _logger.LogWarning(
                    greshka, "Две стойности на {Atribut} с адрес {Slug}", attributeId, slug);

                return Result<AttributeValueItem>.Failure(
                    "taxonomy.slug_taken",
                    $"„{atribut.Name}“ вече има стойност с адрес „{slug}“.");
            }

            throw;
        }

        return Result<AttributeValueItem>.Success(Elemente(stoynost));
    }

    public async Task<Result<AttributeValueItem>> UpdateValueAsync(
        Guid valueId,
        AttributeValueUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var stoynost = await _context.AttributeValues
            .FirstOrDefaultAsync(red => red.Id == valueId, cancellationToken);

        if (stoynost is null)
        {
            return Result<AttributeValueItem>.Failure(
                "attribute_value.not_found", "Няма такава стойност.");
        }

        var snimka = await ProveriSnimkaAsync(request.SwatchMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<AttributeValueItem>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? stoynost.Slug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, stoynost.Slug, StringComparison.Ordinal)
            && await StoynostZaetaAsync(stoynost.AttributeId, novSlug, valueId, cancellationToken))
        {
            return Result<AttributeValueItem>.Failure(
                "taxonomy.slug_taken", $"Вече има стойност с адрес „{novSlug}“ под този атрибут.");
        }

        stoynost.Name = request.Name.Trim();
        stoynost.ShortLabel = Prazno(request.ShortLabel);
        stoynost.Slug = novSlug;
        stoynost.SwatchHex = Prazno(request.SwatchHex);
        stoynost.SwatchHex2 = Prazno(request.SwatchHex2);
        stoynost.SwatchMediaAssetId = request.SwatchMediaAssetId;
        stoynost.Description = Prazno(request.Description);
        stoynost.SortOrder = request.SortOrder ?? stoynost.SortOrder;
        stoynost.IsActive = request.IsActive;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await StoynostZaetaAsync(stoynost.AttributeId, novSlug, valueId, cancellationToken))
            {
                _logger.LogWarning(greshka, "Две стойности с адрес {Slug}", novSlug);

                return Result<AttributeValueItem>.Failure(
                    "taxonomy.slug_taken",
                    $"Вече има стойност с адрес „{novSlug}“ под този атрибут.");
            }

            throw;
        }

        return Result<AttributeValueItem>.Success(Elemente(stoynost));
    }

    public async Task<Result<bool>> ReorderValuesAsync(
        Guid attributeId,
        AttributeValueReorderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Attributes.AnyAsync(red => red.Id == attributeId, cancellationToken))
        {
            return Result<bool>.Failure("attribute.not_found", "Няма такъв атрибут.");
        }

        var stoynosti = await _context.AttributeValues
            .Where(red => red.AttributeId == attributeId)
            .ToListAsync(cancellationToken);

        var poiskani = request.Ids;

        if (poiskani.Count != stoynosti.Count
            || poiskani.Distinct().Count() != poiskani.Count
            || stoynosti.Exists(red => !poiskani.Contains(red.Id)))
        {
            return Result<bool>.Failure(
                "attribute_value.reorder_mismatch",
                "Подредбата трябва да изброи всички стойности на този атрибут, всяка по веднъж.");
        }

        var poId = stoynosti.ToDictionary(red => red.Id);

        for (var nomer = 0; nomer < poiskani.Count; nomer++)
        {
            poId[poiskani[nomer]].SortOrder = nomer;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> DeleteValueAsync(
        Guid valueId,
        CancellationToken cancellationToken = default)
    {
        var stoynost = await _context.AttributeValues
            .FirstOrDefaultAsync(red => red.Id == valueId, cancellationToken);

        if (stoynost is null)
        {
            return Result<bool>.Failure("attribute_value.not_found", "Няма такава стойност.");
        }

        // Етап 5: стойност, която вариант носи, не се трие. „Черен лак“,
        // изтрит под шест варианта, прави шест артикула без цвят — тоест
        // неразличими един от друг в селектора.
        var kakoOs = await _context.ProductVariantValues
            .CountAsync(red => red.AttributeValueId == valueId, cancellationToken);

        var kakoSpecifikaciya = await _context.ProductAttributeValues
            .CountAsync(red => red.AttributeValueId == valueId, cancellationToken);

        if (kakoOs + kakoSpecifikaciya > 0)
        {
            return Result<bool>.Failure(
                "attribute_value.has_products",
                $"„{stoynost.Name}“ се ползва от продукти: {kakoOs} варианта и"
                + $" {kakoSpecifikaciya} спецификации. Махни я от тях или я скрий.");
        }

        _context.AttributeValues.Remove(stoynost);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    // --- Общо -----------------------------------------------------------

    /// <summary>
    /// Трите правила от <see cref="AttributeRules"/>, приложени към едно
    /// съчетание. Панелът не бива да стига дотук — там отметката „ос“ е
    /// изключена, когато видът не може, а полето за единица се показва само
    /// при число. Това е преградата отзад.
    /// </summary>
    private static (string Kod, string Greshka)? ProveriSachetanieto(
        AttributeInputKind vid,
        bool os,
        bool filtar,
        string? pomosht,
        string? edinica)
    {
        if (os && !AttributeRules.CanBeVariantAxis(vid))
        {
            return ("attribute.axis_requires_list",
                "Ос на вариация може да е само списък или мостра: вариантите са бутони, "
                + "а бутон без краен списък от стойности не съществува.");
        }

        if (AttributeRules.RequiresHelpText(os, filtar) && string.IsNullOrWhiteSpace(pomosht))
        {
            return ("attribute.help_required",
                "Ос и филтър искат помощен текст: „стъб перо“ е дума, която купувачът "
                + "на първа писалка не знае.");
        }

        if (!string.IsNullOrWhiteSpace(edinica) && !AttributeRules.AllowsUnit(vid))
        {
            return ("attribute.unit_not_allowed",
                "Единица има само числото. При списък единицата влиза в името на стойността.");
        }

        return null;
    }

    private static IQueryable<ProductAttribute> Podredi(
        IQueryable<ProductAttribute> atributi,
        AttributeQuery query) =>
        query.Sort switch
        {
            AttributeSortFields.Name => PoKlyuch(atributi, atribut => atribut.Name, query.Desc),
            AttributeSortFields.Slug => PoKlyuch(atributi, atribut => atribut.Slug, query.Desc),
            AttributeSortFields.Kind => PoKlyuch(atributi, atribut => atribut.InputKind, query.Desc),
            AttributeSortFields.SortOrder =>
                PoKlyuch(atributi, atribut => atribut.SortOrder, query.Desc),
            AttributeSortFields.Values =>
                PoKlyuch(atributi, atribut => atribut.Values.Count, query.Desc),
            AttributeSortFields.CreatedAt =>
                PoKlyuch(atributi, atribut => atribut.CreatedAt, query.Desc),

            // Празно: по група, после по ръчната подредба — както ще изглежда
            // таблицата със спецификации.
            _ => atributi
                .OrderBy(atribut => atribut.SortOrder)
                .ThenBy(atribut => atribut.Name)
                .ThenBy(atribut => atribut.Id),
        };

    private static IQueryable<ProductAttribute> PoKlyuch<TKlyuch>(
        IQueryable<ProductAttribute> atributi,
        Expression<Func<ProductAttribute, TKlyuch>> klyuch,
        bool obratno) =>
        (obratno ? atributi.OrderByDescending(klyuch) : atributi.OrderBy(klyuch))
            .ThenBy(atribut => atribut.Id);

    private Task<List<AttributeValueItem>> StoynostiAsync(
        Guid attributeId,
        CancellationToken cancellationToken) =>
        _context.AttributeValues
            .AsNoTracking()
            .Where(stoynost => stoynost.AttributeId == attributeId)
            .OrderBy(stoynost => stoynost.SortOrder)
            .ThenBy(stoynost => stoynost.Name)
            .Select(stoynost => new AttributeValueItem(
                stoynost.Id,
                stoynost.AttributeId,
                stoynost.Name,
                stoynost.ShortLabel,
                stoynost.Slug,
                stoynost.SwatchHex,
                stoynost.SwatchHex2,
                stoynost.SwatchMediaAssetId,
                stoynost.Description,
                stoynost.SortOrder,
                stoynost.IsActive))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Броят продукти на всяка стойност на атрибута, с ЕДНА заявка за всички
    /// редове. Продуктът се брои ВЕДНЪЖ, както и да носи стойността —
    /// спецификация (`ProductAttributeValues`), ос на вариант
    /// (`ProductVariantValues` през варианта) или и двете: двата пътя се
    /// събират и повторенията падат с `Distinct`.
    ///
    /// Кошчето (`ProductStatus.Trashed`, Р173) не се брои: продуктът там не се
    /// вижда никъде в панела и броят би сочел нещо, което човекът не може да
    /// отвори. Твърдо изтрит продукт няма редове. Всички останали състояния СЕ
    /// броят — термин върху чернова пак е в употреба.
    /// </summary>
    private async Task<Dictionary<Guid, int>> BroyovePoStoynostAsync(
        Guid attributeId,
        CancellationToken cancellationToken)
    {
        var specifikacii = _context.ProductAttributeValues
            .AsNoTracking()
            .Where(svoystvo => svoystvo.AttributeId == attributeId
                && svoystvo.AttributeValueId != null
                && svoystvo.Product!.Status != ProductStatus.Trashed)
            .Select(svoystvo => new
            {
                StoynostId = svoystvo.AttributeValueId!.Value,
                svoystvo.ProductId,
            });

        var osi = _context.ProductVariantValues
            .AsNoTracking()
            .Where(red => red.AttributeId == attributeId
                && red.ProductVariant!.Product!.Status != ProductStatus.Trashed)
            .Select(red => new
            {
                StoynostId = red.AttributeValueId,
                red.ProductVariant!.ProductId,
            });

        var dvoyki = await specifikacii.Concat(osi).Distinct().ToListAsync(cancellationToken);

        return dvoyki
            .GroupBy(dvoyka => dvoyka.StoynostId)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Count());
    }

    private static List<AttributeValue> PodrediStoynostite(
        List<AttributeValue> stoynosti,
        Dictionary<Guid, int> broyove,
        AttributeValueTableQuery query) =>
        query.Sort switch
        {
            AttributeValueSortFields.Name => (query.Desc
                    ? stoynosti.OrderByDescending(red => red.Name, StringComparer.OrdinalIgnoreCase)
                    : stoynosti.OrderBy(red => red.Name, StringComparer.OrdinalIgnoreCase))
                .ThenBy(red => red.Id)
                .ToList(),
            AttributeValueSortFields.Count => (query.Desc
                    ? stoynosti.OrderByDescending(red => broyove.GetValueOrDefault(red.Id))
                    : stoynosti.OrderBy(red => broyove.GetValueOrDefault(red.Id)))
                .ThenBy(red => red.Id)
                .ToList(),

            // Празно: редът на речника (`SortOrder`) — както го е наредил
            // човекът с влаченето в редактора. Непознато поле не стига дотук.
            _ => stoynosti,
        };

    /// <summary>
    /// Масовото изтриване, през СЪЩИТЕ правила като единичното: стойност,
    /// която продукт носи — като ос или като спецификация, с всеки статус,
    /// и кошчето — се пропуска, с причина в отчета. Употребата на всички
    /// избрани се чете с една заявка, не с по две на ред.
    /// </summary>
    private async Task<int> IztriyStoynostiMasovoAsync(
        List<AttributeValue> izbrani,
        List<AttributeValueBulkSkipped> propusnati,
        CancellationToken cancellationToken)
    {
        if (izbrani.Count == 0)
        {
            return 0;
        }

        var idta = izbrani.Select(stoynost => stoynost.Id).ToList();

        var kakoOs = _context.ProductVariantValues
            .AsNoTracking()
            .Where(red => idta.Contains(red.AttributeValueId))
            .Select(red => new { StoynostId = red.AttributeValueId, Os = true });

        var kakoSpecifikaciya = _context.ProductAttributeValues
            .AsNoTracking()
            .Where(red => red.AttributeValueId != null
                && idta.Contains(red.AttributeValueId.Value))
            .Select(red => new { StoynostId = red.AttributeValueId!.Value, Os = false });

        var upotrebi = await kakoOs.Concat(kakoSpecifikaciya).ToListAsync(cancellationToken);

        var poStoynost = upotrebi
            .GroupBy(red => red.StoynostId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => (Osi: grupa.Count(red => red.Os),
                    Specifikacii: grupa.Count(red => !red.Os)));

        var uspeli = 0;

        foreach (var stoynost in izbrani)
        {
            if (poStoynost.TryGetValue(stoynost.Id, out var upotreba))
            {
                // Същото изречение като при единичното изтриване: броят
                // казва колко място ще се счупи, не само че не може.
                propusnati.Add(new AttributeValueBulkSkipped(
                    stoynost.Id,
                    stoynost.Name,
                    $"„{stoynost.Name}“ се ползва от продукти: {upotreba.Osi} варианта и"
                    + $" {upotreba.Specifikacii} спецификации. Махни я от тях или я скрий."));

                continue;
            }

            _context.AttributeValues.Remove(stoynost);
            uspeli++;
        }

        return uspeli;
    }

    /// <summary>Бюджетът на прегледа в колоната „Термини“, в знаци.</summary>
    private const int PregledZnaci = 100;

    /// <summary>
    /// Прегледите на речниците за една страница атрибути, без N+1: ид-тата на
    /// страницата → всичките им стойности с една заявка, после рязане в
    /// паметта. Страницата е до 100 реда, а речник е десетки имена — четенето
    /// е едно и малко.
    /// </summary>
    private async Task<Dictionary<Guid, (string? Tekst, bool ImaOshte)>> PregledNaStoynostiteAsync(
        List<Guid> atributi,
        CancellationToken cancellationToken)
    {
        if (atributi.Count == 0)
        {
            return [];
        }

        var imena = await _context.AttributeValues
            .AsNoTracking()
            .Where(stoynost => atributi.Contains(stoynost.AttributeId))
            .OrderBy(stoynost => stoynost.SortOrder)
            .ThenBy(stoynost => stoynost.Name)
            .Select(stoynost => new { stoynost.AttributeId, stoynost.Name })
            .ToListAsync(cancellationToken);

        return imena
            .GroupBy(red => red.AttributeId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => Pregled(grupa.Select(red => red.Name).ToList()));
    }

    /// <summary>
    /// Първите имена, съединени с „, “, до <see cref="PregledZnaci"/> знака.
    /// Реже се на граница на цяло име: „Черен лак и зл…“ не казва нищо. Име,
    /// което само надхвърля бюджета, все пак се реже грубо — иначе прегледът
    /// на този атрибут би бил празен при наличен речник.
    /// </summary>
    private static (string? Tekst, bool ImaOshte) Pregled(List<string> imena)
    {
        if (imena.Count == 0)
        {
            return (null, false);
        }

        var naniz = new StringBuilder();
        var vzeti = 0;

        foreach (var ime in imena)
        {
            var sledvashto = vzeti == 0 ? ime : ", " + ime;

            if (naniz.Length + sledvashto.Length > PregledZnaci)
            {
                break;
            }

            naniz.Append(sledvashto);
            vzeti++;
        }

        if (vzeti == 0)
        {
            return (imena[0][..PregledZnaci].TrimEnd(), true);
        }

        return (naniz.ToString(), vzeti < imena.Count);
    }

    private async Task<int> SledvashtaPoziciyaAsync(
        Guid? grupa,
        CancellationToken cancellationToken)
    {
        var zapitvane = grupa is null
            ? _context.Attributes.Where(atribut => atribut.AttributeGroupId == null)
            : _context.Attributes.Where(atribut => atribut.AttributeGroupId == grupa);

        var posleden = await zapitvane
            .Select(atribut => (int?)atribut.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    private async Task<int> SledvashtaStoynostAsync(
        Guid attributeId,
        CancellationToken cancellationToken)
    {
        var posleden = await _context.AttributeValues
            .Where(stoynost => stoynost.AttributeId == attributeId)
            .Select(stoynost => (int?)stoynost.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    private Task<bool> SlugEZaetAsync(
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.Attributes.Where(atribut => atribut.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(atribut => atribut.Id != id);
        }

        return zapitvane.AnyAsync(cancellationToken);
    }

    private Task<bool> StoynostZaetaAsync(
        Guid attributeId,
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.AttributeValues
            .Where(stoynost => stoynost.AttributeId == attributeId && stoynost.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(stoynost => stoynost.Id != id);
        }

        return zapitvane.AnyAsync(cancellationToken);
    }

    private async Task<(string Kod, string Greshka)?> ProveriSnimkaAsync(
        Guid? idNaSnimka,
        CancellationToken cancellationToken)
    {
        if (idNaSnimka is not { } id)
        {
            return null;
        }

        // И видът, не само съществуването: в библиотеката има и PDF (Р183).
        var ima = await _context.MediaAssets.AnyAsync(
            red => red.Id == id && red.Kind == MediaKind.Image, cancellationToken);

        return ima ? null : ("media.not_found", "Избраната снимка я няма в библиотеката.");
    }

    private static AttributeDetail Podroben(
        ProductAttribute atribut,
        IReadOnlyList<AttributeValueItem> stoynosti) => new(
        atribut.Id,
        atribut.Name,
        atribut.Slug,
        atribut.InputKind.ToString(),
        atribut.AttributeGroupId,
        atribut.Group?.Name,
        atribut.IsVariantAxis,
        atribut.IsFilterable,
        atribut.HelpText,
        atribut.Unit,
        atribut.SortOrder,
        atribut.IsActive,
        AttributeRules.AllowsValues(atribut.InputKind),
        AttributeRules.CanBeVariantAxis(atribut.InputKind),
        atribut.CreatedAt,
        atribut.UpdatedAt,
        stoynosti);

    private static AttributeValueItem Elemente(AttributeValue stoynost) => new(
        stoynost.Id,
        stoynost.AttributeId,
        stoynost.Name,
        stoynost.ShortLabel,
        stoynost.Slug,
        stoynost.SwatchHex,
        stoynost.SwatchHex2,
        stoynost.SwatchMediaAssetId,
        stoynost.Description,
        stoynost.SortOrder,
        stoynost.IsActive);

    private static string ZaetSaobshtenie(string slug) =>
        $"Адресът „{slug}“ вече е зает от друг атрибут.";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
