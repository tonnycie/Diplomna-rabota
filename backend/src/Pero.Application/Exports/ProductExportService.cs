using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Exports;
using Pero.Domain.Reports;
using Pero.Domain.Stock;

namespace Pero.Application.Exports;

/// <summary>
/// Стандартният експорт: настройки → редове → файл.
///
/// Редовете следват схемата на WooCommerce (`01-woocommerce-csv.md`): продукт
/// с един вариант е един ред; продукт с няколко е ред-родител плюс ред за
/// всеки вариант с колоната „Родителски“. Кое поле как се казва и как се
/// чете стои в регистъра (<see cref="ExportColumns"/>) — тук е само
/// събирането на данните и писането на файла.
/// </summary>
public class ProductExportService : IProductExportService
{
    private readonly IPeroDbContext _context;
    private readonly IAppUrls _urls;
    private readonly IAuditLog _audit;
    private readonly IDateTime _clock;

    public ProductExportService(
        IPeroDbContext context,
        IAppUrls urls,
        IAuditLog audit,
        IDateTime clock)
    {
        _context = context;
        _urls = urls;
        _audit = audit;
        _clock = clock;
    }

    public IReadOnlyList<ExportColumnInfo> Columns(ExportTemplate template) =>
        ExportColumns.ZaShablon(template)
            .Select(kolona => new ExportColumnInfo(
                kolona.Klyuch,
                ExportColumns.ImeZaShablon(kolona, template),
                kolona.Meta,
                kolona.Dinamichna))
            .ToList();

    public async Task<Result<ExportFileResult>> GenerateAsync(
        ExportRequest request,
        CancellationToken cancellationToken = default)
    {
        var nastroyki = await RazreshiAsync(request, cancellationToken);

        if (!nastroyki.Succeeded)
        {
            return Result<ExportFileResult>.Failure(nastroyki.Code!, nastroyki.Error!);
        }

        var (shablon, format, koloni, filtri, sMeta) = nastroyki.Value!;

        var redove = await SglobiRedoveAsync(filtri, cancellationToken);

        var fayl = Zapishi(shablon, format, koloni, sMeta, redove);

        // Редът в дневника: експортът не променя нито един запис, затова
        // автоматичният запис не го вижда, а кой какво е изнесъл е точно
        // въпросът, който одитът после получава.
        _audit.Add(
            AuditActions.ProductsExported,
            entityType: "export",
            changes: new
            {
                shablon = shablon.ToString(),
                format = format.ToString(),
                redove = fayl.Rows,
                produkti = fayl.Products,
                fayl = fayl.FileName,
            });

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ExportFileResult>.Success(fayl);
    }

    // --- Настройките ------------------------------------------------------

    private sealed record Nastroyki(
        ExportTemplate Shablon,
        ExportFileFormat Format,
        IReadOnlyList<ExportColumnChoice> Koloni,
        ExportFilters Filtri,
        bool SMeta);

    /// <summary>
    /// Събира настройките: профилът дава основата, подаденото в заявката
    /// печели — прозорецът праща каквото човекът е донагласил СЛЕД
    /// зареждането на профила.
    /// </summary>
    private async Task<Result<Nastroyki>> RazreshiAsync(
        ExportRequest request,
        CancellationToken cancellationToken)
    {
        string? shablonTekst = request.Template;
        string? formatTekst = request.Format;
        IReadOnlyList<ExportColumnChoice>? koloni = request.Columns;
        var filtri = request.Filters;
        var sMeta = request.IncludeMeta;

        if (request.ProfileId is { } profilId)
        {
            var profil = await _context.ExportProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(red => red.Id == profilId, cancellationToken);

            if (profil is null)
            {
                return Result<Nastroyki>.Failure("export_profile.not_found", "Няма такъв профил.");
            }

            shablonTekst ??= profil.Template.ToString();
            formatTekst ??= profil.Format.ToString();
            koloni ??= ExportProfileService.Koloni(profil.ColumnsJson);
            filtri ??= ExportProfileService.Filtri(profil.FiltersJson);
            sMeta ??= profil.IncludeMeta;
        }

        // Валидаторът на заявката е проверил каквото е било подадено; тук
        // остава само подразбирането за непопълненото.
        var shablon = shablonTekst is null
            ? ExportTemplate.Nash
            : Enum.Parse<ExportTemplate>(shablonTekst, ignoreCase: true);

        var format = formatTekst is null
            ? ExportFileFormat.ExcelBg
            : Enum.Parse<ExportFileFormat>(formatTekst, ignoreCase: true);

        return Result<Nastroyki>.Success(new Nastroyki(
            shablon,
            format,
            koloni ?? PodrazbiraniKoloni(shablon),
            filtri ?? new ExportFilters(),
            sMeta ?? false));
    }

    private static List<ExportColumnChoice> PodrazbiraniKoloni(ExportTemplate shablon) =>
        ExportColumns.ZaShablon(shablon)
            .Select(kolona => new ExportColumnChoice(
                kolona.Klyuch,
                ExportColumns.ImeZaShablon(kolona, shablon),
                Included: true))
            .ToList();

    // --- Събирането на редовете --------------------------------------------

    private async Task<List<ExportRow>> SglobiRedoveAsync(
        ExportFilters filtri,
        CancellationToken cancellationToken)
    {
        var zayavka = _context.Products.AsNoTracking();

        // Кошчето не излиза никога: изтритото не е каталог. (Валидаторът е
        // отказал „Trashed“ като изричен статус още на входа.)
        if (filtri.Status is null or "all")
        {
            zayavka = zayavka.Where(produkt => produkt.Status != ProductStatus.Trashed);
        }
        else if (string.Equals(filtri.Status, "published", StringComparison.OrdinalIgnoreCase))
        {
            zayavka = zayavka.Where(produkt => produkt.Status == ProductStatus.Published);
        }
        else
        {
            var status = Enum.Parse<ProductStatus>(filtri.Status, ignoreCase: true);

            zayavka = zayavka.Where(produkt => produkt.Status == status);
        }

        if (filtri.Kinds is { Length: > 0 })
        {
            var vidove = filtri.Kinds
                .Select(vid => Enum.Parse<ProductKind>(vid, ignoreCase: true))
                .ToList();

            zayavka = zayavka.Where(produkt => vidove.Contains(produkt.Kind));
        }

        // Всички категории се четат веднъж: пътищата за показване се строят
        // от тях, а филтърът „с подкатегориите“ е списък от ид-та в паметта —
        // дървото е десетки възли, не хиляди.
        var kategorii = await _context.Categories
            .AsNoTracking()
            .Select(red => new { red.Id, red.Name, red.Path })
            .ToListAsync(cancellationToken);

        var imePoKategoriya = kategorii.ToDictionary(red => red.Id, red => red.Name);
        var patPoKategoriya = kategorii.ToDictionary(red => red.Id, red => red.Path);

        if (filtri.CategoryIds is { Length: > 0 })
        {
            var patishta = filtri.CategoryIds
                .Select(id => patPoKategoriya.GetValueOrDefault(id))
                .Where(pat => !string.IsNullOrEmpty(pat))
                .ToList();

            var vObhvata = kategorii
                .Where(red => patishta.Any(pat =>
                    red.Path.StartsWith(pat!, StringComparison.Ordinal)))
                .Select(red => red.Id)
                .ToList();

            zayavka = zayavka.Where(produkt => _context.ProductCategories.Any(vrazka =>
                vrazka.ProductId == produkt.Id && vObhvata.Contains(vrazka.CategoryId)));
        }

        var produkti = await zayavka
            .Include(produkt => produkt.Brand)
            .Include(produkt => produkt.ProductSeries)
            .Include(produkt => produkt.Images)
            .Include(produkt => produkt.Variants)
                .ThenInclude(variant => variant.Values)
                    .ThenInclude(stoynost => stoynost.Attribute)
            .Include(produkt => produkt.Variants)
                .ThenInclude(variant => variant.Values)
                    .ThenInclude(stoynost => stoynost.AttributeValue)
            .OrderBy(produkt => produkt.Number)
            .ToListAsync(cancellationToken);

        var produktIds = produkti.Select(produkt => produkt.Id).ToList();

        // Съседните таблици — по една заявка за всички продукти, не по една
        // на продукт.
        var kategoriiNaProdukt = await _context.ProductCategories
            .AsNoTracking()
            .Where(vrazka => produktIds.Contains(vrazka.ProductId))
            .Select(vrazka => new { vrazka.ProductId, vrazka.CategoryId })
            .ToListAsync(cancellationToken);

        var markiNaProdukt = await _context.ProductBrands
            .AsNoTracking()
            .Where(vrazka => produktIds.Contains(vrazka.ProductId))
            .Select(vrazka => new
            {
                vrazka.ProductId,
                vrazka.BrandId,
                Ime = vrazka.Brand!.Name,
            })
            .ToListAsync(cancellationToken);

        var tagoveNaProdukt = await _context.ProductTags
            .AsNoTracking()
            .Where(vrazka => produktIds.Contains(vrazka.ProductId))
            .OrderBy(vrazka => vrazka.Tag!.SortOrder)
            .ThenBy(vrazka => vrazka.Tag!.Name)
            .Select(vrazka => new { vrazka.ProductId, Ime = vrazka.Tag!.Name })
            .ToListAsync(cancellationToken);

        var svoystvaNaProdukt = await _context.ProductAttributeValues
            .AsNoTracking()
            .Where(red => produktIds.Contains(red.ProductId))
            .OrderBy(red => red.Attribute!.SortOrder)
            .ThenBy(red => red.Attribute!.Name)
            .ThenBy(red => red.AttributeValue != null ? red.AttributeValue.SortOrder : 0)
            .Select(red => new
            {
                red.ProductId,
                Atribut = red.Attribute!.Name,
                Stoynost = red.AttributeValue != null ? red.AttributeValue.Name : red.RawValue,
            })
            .ToListAsync(cancellationToken);

        // Връзките: кодът на свързания е първото SKU на вариант в употреба, а
        // без код — `id:N`, както „Родителски“.
        var vrazkiNaProdukt = await _context.ProductLinks
            .AsNoTracking()
            .Where(vrazka => produktIds.Contains(vrazka.ProductId))
            .OrderBy(vrazka => vrazka.SortOrder)
            .Select(vrazka => new
            {
                vrazka.ProductId,
                vrazka.Kind,
                Sku = vrazka.LinkedProduct!.Variants.AsQueryable()
                    .Where(VariantsInUse.VUpotreba)
                    .Where(variant => variant.Sku != null)
                    .OrderBy(variant => variant.SortOrder)
                    .ThenBy(variant => variant.Id)
                    .Select(variant => variant.Sku)
                    .FirstOrDefault(),
                Nomer = vrazka.LinkedProduct!.Number,
            })
            .ToListAsync(cancellationToken);

        var redove = new List<ExportRow>();

        foreach (var produkt in produkti)
        {
            // Пътищата на категориите, основната първа.
            var kategoriiIds = kategoriiNaProdukt
                .Where(vrazka => vrazka.ProductId == produkt.Id)
                .Select(vrazka => vrazka.CategoryId)
                .OrderByDescending(id => id == produkt.CategoryId)
                .ToList();

            var patishta = kategoriiIds
                .Select(id => ChetimPat(id, patPoKategoriya, imePoKategoriya))
                .Where(pat => pat.Length > 0)
                .ToList();

            var marki = markiNaProdukt
                .Where(vrazka => vrazka.ProductId == produkt.Id)
                .OrderByDescending(vrazka => vrazka.BrandId == produkt.BrandId)
                .Select(vrazka => vrazka.Ime)
                .ToList();

            var tagove = tagoveNaProdukt
                .Where(vrazka => vrazka.ProductId == produkt.Id)
                .Select(vrazka => vrazka.Ime)
                .ToList();

            var svoystva = svoystvaNaProdukt
                .Where(red => red.ProductId == produkt.Id && !string.IsNullOrEmpty(red.Stoynost))
                .GroupBy(red => red.Atribut)
                .Select(grupa => new ExportAxisValue(
                    grupa.Key,
                    string.Join(" | ", grupa.Select(red => red.Stoynost))))
                .ToList();

            var poSkapi = vrazkiNaProdukt
                .Where(vrazka => vrazka.ProductId == produkt.Id
                    && vrazka.Kind == ProductLinkKind.Upsell)
                .Select(vrazka => vrazka.Sku ?? ExportColumns.Roditelski(vrazka.Nomer))
                .ToList();

            var krastosani = vrazkiNaProdukt
                .Where(vrazka => vrazka.ProductId == produkt.Id
                    && vrazka.Kind == ProductLinkKind.Complement)
                .Select(vrazka => vrazka.Sku ?? ExportColumns.Roditelski(vrazka.Nomer))
                .ToList();

            // Снимките: главната първа, после по реда на галерията.
            var galeriya = produkt.Images
                .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
                .ThenBy(snimka => snimka.SortOrder)
                .ThenBy(snimka => snimka.Id)
                .ToList();

            var adresiNaGaleriyata = galeriya
                .Select(snimka => _urls.MediaFile(snimka.MediaAssetId))
                .ToList();

            // Вариантите в употреба (Р211): включените, а при продукт с
            // всички изключени — всичките, за да не изчезне той от преноса.
            var varianti = produkt.Variants.Any(variant => variant.IsActive)
                ? produkt.Variants.Where(variant => variant.IsActive)
                : produkt.Variants;

            var naRed = varianti
                .OrderBy(variant => variant.SortOrder)
                .ThenBy(variant => variant.Id)
                .ToList();

            if (!filtri.IncludeOutOfStock)
            {
                naRed = naRed
                    .Where(variant => StockAvailability.MozheDaSeKupi(StockFacts.Of(variant)))
                    .ToList();

                // Продукт без нито един купуваем вариант отпада целият.
                if (naRed.Count == 0)
                {
                    continue;
                }
            }

            ExportRow Red(ExportRowKind vid, ProductVariant? variant) => new()
            {
                Kind = vid,
                Product = produkt,
                Variant = variant,
                CategoryPaths = patishta,
                BrandNames = marki,
                SeriesName = produkt.ProductSeries?.Name,
                TagNames = tagove,
                ImageUrls = vid == ExportRowKind.Variaciya
                    ? SnimkaNaVarianta(variant!, galeriya)
                    : adresiNaGaleriyata,
                Axes = Osi(vid, variant, naRed),
                Specs = vid == ExportRowKind.Variaciya ? [] : svoystva,
                Upsells = poSkapi,
                CrossSells = krastosani,
                MozheDaSeKupi = variant is not null
                    && StockAvailability.MozheDaSeKupi(StockFacts.Of(variant)),
            };

            if (naRed.Count == 1)
            {
                redove.Add(Red(ExportRowKind.Prost, naRed[0]));
            }
            else
            {
                redove.Add(Red(ExportRowKind.Roditel, null));
                redove.AddRange(naRed.Select(variant => Red(ExportRowKind.Variaciya, variant)));
            }
        }

        return redove;
    }

    /// <summary>
    /// Четимият път „Родител &gt; Дете“ от материализирания път с ид-та.
    /// Възел с липсващо име (несъгласувани данни) просто изпада от веригата.
    /// </summary>
    private static string ChetimPat(
        Guid kategoriyaId,
        IReadOnlyDictionary<Guid, string> patPoKategoriya,
        IReadOnlyDictionary<Guid, string> imePoKategoriya)
    {
        var pat = patPoKategoriya.GetValueOrDefault(kategoriyaId);

        if (string.IsNullOrEmpty(pat))
        {
            return string.Empty;
        }

        var imena = CategoryTree.IdsInPath(pat)
            .Select(id => imePoKategoriya.GetValueOrDefault(id))
            .Where(ime => !string.IsNullOrEmpty(ime));

        return string.Join(" > ", imena);
    }

    /// <summary>Снимката на вариацията: редът от галерията, който вариантът сочи.</summary>
    private List<string> SnimkaNaVarianta(ProductVariant variant, List<ProductImage> galeriya)
    {
        var snimka = variant.ProductImageId is { } id
            ? galeriya.FirstOrDefault(red => red.Id == id)
            : null;

        return snimka is null ? [] : [_urls.MediaFile(snimka.MediaAssetId)];
    }

    /// <summary>
    /// Осите на реда: вариацията носи стойностите си; родителят — всяка ос с
    /// ВСИЧКИ стойности от вариантите, със „ | “ между тях (както WooCommerce).
    /// </summary>
    private static List<ExportAxisValue> Osi(
        ExportRowKind vid,
        ProductVariant? variant,
        IReadOnlyList<ProductVariant> vsichki)
    {
        if (vid == ExportRowKind.Prost || vid == ExportRowKind.Variaciya)
        {
            return variant!.Values
                .OrderBy(stoynost => stoynost.Attribute?.SortOrder ?? 0)
                .ThenBy(stoynost => stoynost.Attribute?.Name, StringComparer.Ordinal)
                .Select(stoynost => new ExportAxisValue(
                    stoynost.Attribute?.Name ?? string.Empty,
                    stoynost.AttributeValue?.Name ?? string.Empty))
                .Where(os => os.AttributeName.Length > 0)
                .ToList();
        }

        return vsichki
            .SelectMany(red => red.Values)
            .Where(stoynost => stoynost.Attribute is not null)
            .GroupBy(stoynost => stoynost.Attribute!.Name)
            .OrderBy(grupa => grupa.First().Attribute!.SortOrder)
            .ThenBy(grupa => grupa.Key, StringComparer.Ordinal)
            .Select(grupa => new ExportAxisValue(
                grupa.Key,
                string.Join(" | ", grupa
                    .Select(stoynost => stoynost.AttributeValue?.Name)
                    .Where(ime => !string.IsNullOrEmpty(ime))
                    .Distinct())))
            .ToList();
    }

    // --- Писането на файла ---------------------------------------------------

    private ExportFileResult Zapishi(
        ExportTemplate shablon,
        ExportFileFormat format,
        IReadOnlyList<ExportColumnChoice> izbor,
        bool sMeta,
        List<ExportRow> redove)
    {
        // Включените колони, по реда на избора. Непознат ключ (профил от
        // стара версия) се пропуска тихо — колона, която никой не знае как
        // да прочете, не е колона. Мета колоните влизат само при „мета: да“,
        // както чекбоксът на WooCommerce.
        var koloni = izbor
            .Where(red => red.Included)
            .Select(red => (Izbor: red, Kolona: ExportColumns.Po(red.Key)))
            .Where(red => red.Kolona is not null && (sMeta || !red.Kolona.Meta))
            .Select(red => (red.Izbor, Kolona: red.Kolona!))
            .ToList();

        var fiksirani = koloni.Where(red => !red.Kolona.Dinamichna).ToList();
        var sAtributi = koloni.Any(red => red.Kolona.Dinamichna);

        // Атрибутните колони са позиционни, както при WooCommerce: броят им е
        // най-големият брой атрибути на ред в ЦЕЛИЯ файл.
        var broyAtributi = sAtributi
            ? redove.Select(red => AtributiNaReda(red).Count).DefaultIfEmpty(0).Max()
            : 0;

        var zaglavki = new List<string>(fiksirani.Select(red => red.Izbor.FileName));

        for (var i = 1; i <= broyAtributi; i++)
        {
            zaglavki.Add($"Име на атрибута {i}");
            zaglavki.Add($"Стойност(и) на атрибута {i}");
            zaglavki.Add($"Атрибутът {i} е видим");
            zaglavki.Add($"Глобален ли е атрибутът {i}");
        }

        var stoynosti = redove
            .Select(red =>
            {
                var kletki = new List<object?>(fiksirani.Select(kolona => kolona.Kolona.Stoynost(red)));

                if (sAtributi)
                {
                    var atributi = AtributiNaReda(red);

                    for (var i = 0; i < broyAtributi; i++)
                    {
                        if (i < atributi.Count)
                        {
                            kletki.Add(atributi[i].AttributeName);
                            kletki.Add(atributi[i].ValueName);

                            // Видим и глобален: нашите атрибути са от общия
                            // речник и се показват на страницата.
                            kletki.Add(1);
                            kletki.Add(1);
                        }
                        else
                        {
                            kletki.Add(null);
                            kletki.Add(null);
                            kletki.Add(null);
                            kletki.Add(null);
                        }
                    }
                }

                return kletki;
            })
            .ToList();

        var denes = ShopTime.DateOf(_clock.Now);
        var osnova = shablon == ExportTemplate.WooCommerce
            ? $"produkti-woocommerce-{denes:yyyy-MM-dd}"
            : $"produkti-{denes:yyyy-MM-dd}";

        var broyProdukti = redove.Count(red => red.Kind != ExportRowKind.Variaciya);

        if (format == ExportFileFormat.Xlsx)
        {
            return new ExportFileResult(
                $"{osnova}.{XlsxWriter.Razshirenie}",
                XlsxWriter.ContentType,
                XlsxWriter.Sglobi(zaglavki, stoynosti.Select(ZaXlsx).ToList()),
                redove.Count,
                broyProdukti);
        }

        var dialekt = format switch
        {
            ExportFileFormat.StandardCsv => CsvDialect.Mashinen,
            ExportFileFormat.Tsv => CsvDialect.Tsv,
            _ => CsvDialect.ExcelBg,
        };

        var tekst = dialekt.Sglobi(
            zaglavki,
            stoynosti.Select(red => (IReadOnlyList<string>)red
                .Select(kletka => Tekst(kletka, dialekt))
                .ToList()));

        return new ExportFileResult(
            $"{osnova}.{dialekt.Razshirenie}",
            dialekt.ContentType,
            Encoding.UTF8.GetBytes(tekst),
            redove.Count,
            broyProdukti);
    }

    /// <summary>Атрибутите на реда: осите, после спецификациите без имената на осите.</summary>
    private static List<ExportAxisValue> AtributiNaReda(ExportRow red)
    {
        if (red.Specs.Count == 0)
        {
            return red.Axes.ToList();
        }

        var imenaNaOsi = red.Axes
            .Select(os => os.AttributeName)
            .ToHashSet(StringComparer.Ordinal);

        return red.Axes
            .Concat(red.Specs.Where(svoystvo => !imenaNaOsi.Contains(svoystvo.AttributeName)))
            .ToList();
    }

    /// <summary>Една клетка като текст, по правилата на диалекта.</summary>
    private static string Tekst(object? kletka, CsvDialect dialekt) => kletka switch
    {
        null => string.Empty,
        string tekst => tekst,
        int chislo => chislo.ToString(CultureInfo.InvariantCulture),
        decimal pari => dialekt.Pari(pari),
        ExportChislo chislo => dialekt.Chislo(chislo.Stoynost),
        DateOnly den => dialekt.Data(den),
        DateTimeOffset koga => dialekt.Data(koga),
        _ => kletka.ToString() ?? string.Empty,
    };

    /// <summary>
    /// Клетките за XLSX: числата остават числа (целта на формата), датите
    /// стават ISO текст — като в CSV диалектите.
    /// </summary>
    private static IReadOnlyList<object?> ZaXlsx(List<object?> red) =>
        red.Select(object? (kletka) => kletka switch
        {
            ExportChislo chislo => chislo.Stoynost,
            DateOnly den => den.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset koga => koga.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            _ => kletka,
        }).ToList();
}
