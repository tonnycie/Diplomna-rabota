using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Imports;

namespace Pero.Application.Imports;

public class ProductImportService : IProductImportService
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPeroDbContext _context;
    private readonly IImportFileStorage _hranilishte;
    private readonly ImportPlanner _planirovchik;
    private readonly IImportQueue _opashka;
    private readonly ICurrentUser _potrebitel;
    private readonly IDateTime _clock;

    public ProductImportService(
        IPeroDbContext context,
        IImportFileStorage hranilishte,
        ImportPlanner planirovchik,
        IImportQueue opashka,
        ICurrentUser potrebitel,
        IDateTime clock)
    {
        _context = context;
        _hranilishte = hranilishte;
        _planirovchik = planirovchik;
        _opashka = opashka;
        _potrebitel = potrebitel;
        _clock = clock;
    }

    public async Task<Result<ImportUploadResult>> UploadAsync(
        string fileName,
        long length,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (length > ImportLimits.MaxFileBytes)
        {
            return Result<ImportUploadResult>.Failure(
                "import.too_large",
                $"Файлът е {Megabayta(length)} MB, а таванът е {Megabayta(ImportLimits.MaxFileBytes)} MB.");
        }

        var baytove = await ProchetiAsync(content, ImportLimits.MaxFileBytes, cancellationToken);

        if (baytove is null)
        {
            // Заявената дължина е била в рамките, истинската не е — като при
            // медията: дължината идва отвън и не ѝ се вярва.
            return Result<ImportUploadResult>.Failure(
                "import.too_large",
                $"Файлът е над тавана от {Megabayta(ImportLimits.MaxFileBytes)} MB.");
        }

        if (baytove.Length == 0)
        {
            return Result<ImportUploadResult>.Failure("import.empty", "Файлът е празен.");
        }

        var tekst = Encoding.UTF8.GetString(baytove);
        var tablica = CsvReader.Parse(tekst);

        if (tablica.Headers.Count < 2 || tablica.Rows.Count == 0)
        {
            return Result<ImportUploadResult>.Failure(
                "import.not_csv",
                "Файлът не прилича на CSV с продукти: няма заглавен ред с колони и поне един ред данни.");
        }

        var source = ImportFields.Detect(tablica.Headers);

        var koloni = new ImportFileColumn[tablica.Headers.Count];

        for (var i = 0; i < tablica.Headers.Count; i++)
        {
            var indeks = i;

            var primeri = tablica.Rows
                .Select(red => red.Fields[indeks].Trim())
                .Where(stoynost => stoynost.Length > 0)
                .Take(3)
                .Select(stoynost => stoynost.Length > 80 ? stoynost[..80] + "…" : stoynost)
                .ToArray();

            koloni[i] = new ImportFileColumn(
                i,
                tablica.Headers[i],
                ImportFields.Suggest(source, tablica.Headers[i]),
                primeri);
        }

        var predlozhenoMapvane = koloni
            .Select(kolona => new ImportMapEntry(kolona.Index, kolona.SuggestedField))
            .ToArray();

        var run = new ImportRun
        {
            Id = Guid.CreateVersion7(),
            Source = source,
            FileName = ChistoIme(fileName),
            Status = ImportRunStatus.Uploaded,
            TotalRows = tablica.Rows.Count,
            MappingJson = JsonSerializer.Serialize(predlozhenoMapvane, Json),
            StartedByUserId = _potrebitel.UserId,
        };

        run.StoredPath = ImportFilePaths.For(run.Id);

        using (var potok = new MemoryStream(baytove, writable: false))
        {
            await _hranilishte.SaveAsync(run.StoredPath, potok, cancellationToken);
        }

        _context.ImportRuns.Add(run);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Редът не влезе — файлът на диска би останал сирак.
            _hranilishte.Delete(run.StoredPath);

            throw;
        }

        return Result<ImportUploadResult>.Success(new ImportUploadResult(
            run.Id,
            run.FileName,
            source.ToString(),
            tablica.Rows.Count,
            koloni,
            ImportFields.All.ToArray()));
    }

    public async Task<Result<ImportDryRunResult>> DryRunAsync(
        Guid runId,
        ImportSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var run = await _context.ImportRuns
            .FirstOrDefaultAsync(red => red.Id == runId, cancellationToken);

        if (run is null)
        {
            return Result<ImportDryRunResult>.Failure("import.not_found", "Няма такъв импорт.");
        }

        var plan = await PlanAsync(run, request, cancellationToken);

        // Настройките от прегледа се запомнят: пускането после е същото, което
        // човекът е гледал.
        await _context.SaveChangesAsync(cancellationToken);

        var syzdava = plan.Produkti.Where(produkt => produkt.Action == PlanAction.Create).ToList();
        var obnovyava = plan.Produkti.Count(produkt => produkt.Action == PlanAction.Update);
        var propuska = plan.Produkti.Count(produkt => produkt.Action == PlanAction.Skip)
            + plan.Globalni.Count(belezhka => belezhka.Warning);

        var greshki = plan.Globalni.Count(belezhka => !belezhka.Warning)
            + plan.Produkti.Sum(produkt => produkt.Varianti.Sum(variant => variant.Greshki.Count));

        var pregledni = plan.Produkti
            .Take(ImportLimits.PreviewRows)
            .Select(produkt => new ImportRowPreview(
                produkt.RowNumber,
                produkt.Action switch
                {
                    PlanAction.Create => "create",
                    PlanAction.Update => "update",
                    _ => "skip",
                },
                produkt.Ime,
                produkt.Varianti.Select(variant => variant.Sku).FirstOrDefault(sku => sku is not null),
                produkt.SkipPrichina))
            .ToArray();

        var parviteGreshki = plan.Globalni
            .Concat(plan.Produkti.SelectMany(produkt => produkt.Varianti
                .SelectMany(variant => variant.Greshki
                    .Select(greshka => new PlanBelezhka(
                        variant.RowNumber, greshka, Warning: false, variant.Surov)))))
            .OrderBy(belezhka => belezhka.RowNumber)
            .Take(50)
            .Select(belezhka => new ImportErrorDto(
                belezhka.RowNumber, belezhka.Message, belezhka.Warning, belezhka.RawRow))
            .ToArray();

        var (noviKategorii, noviMarki, noviTagove) =
            await NoviteTaksonomiiAsync(plan, cancellationToken);

        return Result<ImportDryRunResult>.Success(new ImportDryRunResult(
            plan.TotalRows,
            plan.Produkti.Count,
            syzdava.Count,
            obnovyava,
            propuska,
            greshki,
            pregledni,
            parviteGreshki,
            noviKategorii,
            noviMarki,
            noviTagove));
    }

    public async Task<Result<ImportRunDto>> StartAsync(
        Guid runId,
        ImportSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var run = await _context.ImportRuns
            .FirstOrDefaultAsync(red => red.Id == runId, cancellationToken);

        if (run is null)
        {
            return Result<ImportRunDto>.Failure("import.not_found", "Няма такъв импорт.");
        }

        if (run.Status != ImportRunStatus.Uploaded)
        {
            return Result<ImportRunDto>.Failure(
                "import.already_started",
                "Този импорт вече е пускан. Качи файла отново за нов пуск.");
        }

        Nastroyki(run, request);

        run.Status = ImportRunStatus.Running;
        run.StartedAt = _clock.Now;
        run.StartedByUserId = _potrebitel.UserId ?? run.StartedByUserId;

        await _context.SaveChangesAsync(cancellationToken);

        _opashka.Pusni(run.Id);

        return Result<ImportRunDto>.Success(Dto(run));
    }

    public async Task<Result<ImportRunDto>> GetAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await _context.ImportRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == runId, cancellationToken);

        return run is null
            ? Result<ImportRunDto>.Failure("import.not_found", "Няма такъв импорт.")
            : Result<ImportRunDto>.Success(Dto(run));
    }

    public async Task<IReadOnlyList<ImportRunListItem>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var redove = await _context.ImportRuns
            .AsNoTracking()
            .OrderByDescending(red => red.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return redove
            .Select(red => new ImportRunListItem(
                red.Id,
                red.Source.ToString(),
                red.FileName,
                red.Status.ToString(),
                red.CreatedAt,
                red.FinishedAt,
                red.TotalProducts,
                red.Created,
                red.Updated,
                red.Skipped,
                red.Errors))
            .ToList();
    }

    public async Task<Result<IReadOnlyList<ImportErrorDto>>> ErrorsAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var ima = await _context.ImportRuns
            .AsNoTracking()
            .AnyAsync(red => red.Id == runId, cancellationToken);

        if (!ima)
        {
            return Result<IReadOnlyList<ImportErrorDto>>.Failure(
                "import.not_found", "Няма такъв импорт.");
        }

        var redove = await _context.ImportRunErrors
            .AsNoTracking()
            .Where(red => red.ImportRunId == runId)
            .OrderBy(red => red.RowNumber)
            .ThenBy(red => red.Id)
            .Select(red => new ImportErrorDto(red.RowNumber, red.Message, red.Warning, red.RawRow))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<ImportErrorDto>>.Success(redove);
    }

    public async Task<Result<ImportRunDto>> CancelAsync(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        var run = await _context.ImportRuns
            .FirstOrDefaultAsync(red => red.Id == runId, cancellationToken);

        if (run is null)
        {
            return Result<ImportRunDto>.Failure("import.not_found", "Няма такъв импорт.");
        }

        if (run.Status != ImportRunStatus.Running)
        {
            return Result<ImportRunDto>.Failure(
                "import.not_running", "Импортът не върви в момента.");
        }

        run.Status = ImportRunStatus.Cancelled;

        await _context.SaveChangesAsync(cancellationToken);

        return Result<ImportRunDto>.Success(Dto(run));
    }

    // --- Общото --------------------------------------------------------------

    /// <summary>Плановете на прегледа и на пускането са една и съща сметка.</summary>
    internal async Task<ImportPlan> PlanAsync(
        ImportRun run,
        ImportSettingsRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is not null)
        {
            Nastroyki(run, request);
        }

        var tekst = await ProchetiFaylaAsync(run, cancellationToken);
        var tablica = CsvReader.Parse(tekst);

        var mapvane = JsonSerializer.Deserialize<ImportMapEntry[]>(run.MappingJson, Json) ?? [];

        return await _planirovchik.PlanirayAsync(
            tablica, run.Source, run.Currency, mapvane, cancellationToken);
    }

    internal async Task<string> ProchetiFaylaAsync(ImportRun run, CancellationToken cancellationToken)
    {
        await using var potok = _hranilishte.OpenRead(run.StoredPath);
        using var chetec = new StreamReader(potok, Encoding.UTF8);

        return await chetec.ReadToEndAsync(cancellationToken);
    }

    private static void Nastroyki(ImportRun run, ImportSettingsRequest request)
    {
        if (!string.IsNullOrEmpty(request.Source)
            && Enum.TryParse<ImportSource>(request.Source, ignoreCase: true, out var source))
        {
            run.Source = source;
        }

        if (!string.IsNullOrEmpty(request.Currency))
        {
            run.Currency = request.Currency.ToUpperInvariant();
        }

        if (request.Mapping is { Length: > 0 })
        {
            run.MappingJson = JsonSerializer.Serialize(request.Mapping, Json);
        }
    }

    /// <summary>
    /// Какво ще се създаде покрай продуктите: категории/марки/тагове, които ги
    /// няма. Прегледът го казва предварително (решение 6).
    /// </summary>
    private async Task<(string[] Kategorii, string[] Marki, string[] Tagove)> NoviteTaksonomiiAsync(
        ImportPlan plan,
        CancellationToken cancellationToken)
    {
        var vsichkiProdukti = plan.Produkti
            .Where(produkt => produkt.Action != PlanAction.Skip)
            .ToList();

        var patishta = vsichkiProdukti
            .SelectMany(produkt => produkt.Kategorii)
            .Select(pat => string.Join(" > ", pat))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var marki = vsichkiProdukti
            .SelectMany(produkt => produkt.Marki)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var tagove = vsichkiProdukti
            .SelectMany(produkt => produkt.Tagove)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Дървото се чете цялото (десетки възли) и пътищата се смятат в
        // паметта — както прави и експортът.
        var kategorii = await _context.Categories
            .AsNoTracking()
            .Select(red => new { red.Id, red.ParentId, red.Name })
            .ToListAsync(cancellationToken);

        var imaPat = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var list in kategorii)
        {
            var zvena = new List<string> { list.Name };
            var roditelId = list.ParentId;

            while (roditelId is not null)
            {
                var roditel = kategorii.FirstOrDefault(red => red.Id == roditelId);

                if (roditel is null)
                {
                    break;
                }

                zvena.Insert(0, roditel.Name);
                roditelId = roditel.ParentId;
            }

            imaPat.Add(string.Join(" > ", zvena));
        }

        var noviPatishta = patishta
            .Where(pat => !imaPat.Contains(pat))
            .OrderBy(pat => pat, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var imaMarki = await _context.Brands
            .AsNoTracking()
            .Where(red => marki.Contains(red.Name))
            .Select(red => red.Name)
            .ToListAsync(cancellationToken);

        var noviMarki = marki
            .Where(ime => !imaMarki.Contains(ime, StringComparer.OrdinalIgnoreCase))
            .OrderBy(ime => ime, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var imaTagove = await _context.Tags
            .AsNoTracking()
            .Where(red => tagove.Contains(red.Name))
            .Select(red => red.Name)
            .ToListAsync(cancellationToken);

        var noviTagove = tagove
            .Where(ime => !imaTagove.Contains(ime, StringComparer.OrdinalIgnoreCase))
            .OrderBy(ime => ime, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return (noviPatishta, noviMarki, noviTagove);
    }

    internal static ImportRunDto Dto(ImportRun run)
    {
        ImportReportDto? otchet = null;

        if (!string.IsNullOrEmpty(run.ReportJson))
        {
            try
            {
                otchet = JsonSerializer.Deserialize<ImportReportDto>(run.ReportJson, Json);
            }
            catch (JsonException)
            {
                otchet = null;
            }
        }

        return new ImportRunDto(
            run.Id,
            run.Source.ToString(),
            run.FileName,
            run.Status.ToString(),
            run.Currency,
            run.CreatedAt,
            run.StartedAt,
            run.FinishedAt,
            run.TotalRows,
            run.TotalProducts,
            run.Created,
            run.Updated,
            run.Skipped,
            run.Errors,
            run.ImagesDownloaded,
            run.ImagesFailed,
            run.Created + run.Updated + run.Skipped + run.Errors,
            otchet);
    }

    private static string ChistoIme(string ime)
    {
        var samoIme = Path.GetFileName(ime ?? string.Empty);
        var chisto = new string(samoIme.Where(znak => !char.IsControl(znak)).ToArray()).Trim();

        if (chisto.Length == 0)
        {
            return "import.csv";
        }

        return chisto.Length > ImportRun.FileNameMaxLength
            ? chisto[..ImportRun.FileNameMaxLength]
            : chisto;
    }

    private static async Task<byte[]?> ProchetiAsync(
        Stream iztochnik,
        long tavan,
        CancellationToken cancellationToken)
    {
        using var pamet = new MemoryStream();
        var bufer = new byte[81920];

        while (true)
        {
            var broy = await iztochnik.ReadAsync(bufer, cancellationToken);

            if (broy == 0)
            {
                return pamet.ToArray();
            }

            if (pamet.Length + broy > tavan)
            {
                return null;
            }

            await pamet.WriteAsync(bufer.AsMemory(0, broy), cancellationToken);
        }
    }

    private static string Megabayta(long baytove) =>
        (baytove / (1024.0 * 1024.0)).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
}
