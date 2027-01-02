using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.Domain.Imports;

namespace Pero.Application.Imports;

/// <summary>
/// Изпълнителят на фоновия импорт. Единицата на запис е ЦЯЛ продукт (решение
/// 15): всеки продукт се прилага в собствен scope и собствена транзакция от
/// <see cref="ImportProductWriter"/> — паднал продукт се отчита като грешка и
/// редът продължава; прекъсване никога не оставя половин продукт.
///
/// Вика се от Hangfire задачата; тестовете го викат направо, без Hangfire —
/// моделът на насроченото публикуване.
/// </summary>
public class ImportRunner
{
    private readonly IPeroDbContext _context;
    private readonly ProductImportService _service;
    private readonly IServiceScopeFactory _scopes;
    private readonly IAuditLog _audit;
    private readonly IDateTime _clock;
    private readonly ILogger<ImportRunner> _logger;

    public ImportRunner(
        IPeroDbContext context,
        ProductImportService service,
        IServiceScopeFactory scopes,
        IAuditLog audit,
        IDateTime clock,
        ILogger<ImportRunner> logger)
    {
        _context = context;
        _service = service;
        _scopes = scopes;
        _audit = audit;
        _clock = clock;
        _logger = logger;
    }

    public async Task RunAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var run = await _context.ImportRuns
            .FirstOrDefaultAsync(red => red.Id == runId, cancellationToken);

        if (run is null || run.Status != ImportRunStatus.Running)
        {
            _logger.LogWarning("Импорт {RunId} не е в състояние за изпълнение.", runId);

            return;
        }

        try
        {
            await IzpalniAsync(run, cancellationToken);
        }
        catch (Exception izklyuchenie)
        {
            _logger.LogError(izklyuchenie, "Импорт {RunId} падна.", runId);

            run.Status = ImportRunStatus.Failed;
            run.FinishedAt = _clock.Now;

            DobaviRed(run, new PlanBelezhka(
                0, $"Импортът спря: {izklyuchenie.Message}", Warning: false, string.Empty));

            Odit(run);

            await _context.SaveChangesAsync(CancellationToken.None);
        }
    }

    private async Task IzpalniAsync(ImportRun run, CancellationToken cancellationToken)
    {
        var plan = await _service.PlanAsync(run, request: null, cancellationToken);

        run.TotalRows = plan.TotalRows;
        run.TotalProducts = plan.Produkti.Count;

        // Бележките извън продукт: осиротели вариации са грешки, пропуснатите
        // grouped/external — предупреждения към „пропуснати“ (решение 18).
        foreach (var belezhka in plan.Globalni)
        {
            if (belezhka.Warning)
            {
                run.Skipped++;
            }
            else
            {
                run.Errors++;
            }

            DobaviRed(run, belezhka);
        }

        await _context.SaveChangesAsync(cancellationToken);

        var ctx = new ImportWriteContext(plan.Source, plan.KursDelitel, run.StartedByUserId);

        var otchet = new Otchet();
        var vrazki = new List<ImportWriteResult>();

        foreach (var produkt in plan.Produkti)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Отказът идва отвън (друг екран) — чете се прясно, не от
            // следената инстанция.
            var tekushtStatus = await _context.ImportRuns
                .AsNoTracking()
                .Where(red => red.Id == run.Id)
                .Select(red => red.Status)
                .FirstAsync(cancellationToken);

            if (tekushtStatus == ImportRunStatus.Cancelled)
            {
                run.Status = ImportRunStatus.Cancelled;

                break;
            }

            if (produkt.Action == PlanAction.Skip)
            {
                run.Skipped++;

                DobaviRed(run, new PlanBelezhka(
                    produkt.RowNumber,
                    produkt.SkipPrichina ?? "Пропуснат.",
                    Warning: true,
                    produkt.Surov));

                await _context.SaveChangesAsync(cancellationToken);

                continue;
            }

            // Собствен scope и собствена транзакция за всеки продукт.
            using var scope = _scopes.CreateScope();

            var pisach = scope.ServiceProvider.GetRequiredService<ImportProductWriter>();

            try
            {
                var rezultat = await pisach.ApplyAsync(produkt, ctx, cancellationToken);

                if (rezultat.Created)
                {
                    run.Created++;
                }
                else
                {
                    run.Updated++;
                }

                run.ImagesDownloaded += rezultat.ImagesDownloaded;
                run.ImagesFailed += rezultat.ImagesFailed;

                otchet.Dobavi(rezultat);
                vrazki.Add(rezultat);

                foreach (var belezhka in rezultat.Belezhki)
                {
                    if (!belezhka.Warning)
                    {
                        run.Errors++;
                    }

                    DobaviRed(run, belezhka);
                }
            }
            catch (Exception izklyuchenie)
            {
                // Транзакцията на писача е паднала с него: продуктът не е
                // записан наполовина, а редът отива в отчета.
                run.Errors++;

                DobaviRed(run, new PlanBelezhka(
                    produkt.RowNumber,
                    $"Продуктът не влезе: {Parvoto(izklyuchenie).Message}",
                    Warning: false,
                    produkt.Surov));
            }

            // Прогресът се записва след всеки продукт — панелът пита периодично.
            await _context.SaveChangesAsync(cancellationToken);
        }

        if (run.Status != ImportRunStatus.Cancelled)
        {
            await VrazhiAsync(vrazki, cancellationToken);

            run.Status = ImportRunStatus.Done;
        }

        run.FinishedAt = _clock.Now;
        run.ReportJson = JsonSerializer.Serialize(otchet.Dto(), ProductImportService.Json);

        Odit(run);

        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Вторият пас: „По-скъпи“ и „Кръстосани продажби“ се връзват СЛЕД като
    /// всички продукти са вътре — реф към продукт от края на файла иначе би
    /// увиснал.
    /// </summary>
    private async Task VrazhiAsync(
        List<ImportWriteResult> rezultati,
        CancellationToken cancellationToken)
    {
        var imaRefove = rezultati.Any(red => red.Upsells.Count > 0 || red.CrossSells.Count > 0);

        if (!imaRefove)
        {
            return;
        }

        var poNomerOtFayla = new Dictionary<string, Guid>(StringComparer.Ordinal);

        foreach (var red in rezultati)
        {
            if (red.FileNumber is { } nomer)
            {
                poNomerOtFayla.TryAdd(nomer, red.ProductId);
            }
        }

        foreach (var red in rezultati)
        {
            await VrazhiEdinAsync(red, ProductLinkKind.Upsell, red.Upsells, poNomerOtFayla, cancellationToken);
            await VrazhiEdinAsync(red, ProductLinkKind.Complement, red.CrossSells, poNomerOtFayla, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task VrazhiEdinAsync(
        ImportWriteResult red,
        ProductLinkKind vid,
        List<string> refove,
        Dictionary<string, Guid> poNomerOtFayla,
        CancellationToken cancellationToken)
    {
        if (refove.Count == 0)
        {
            return;
        }

        var nalichni = await _context.ProductLinks
            .Where(vrazka => vrazka.ProductId == red.ProductId && vrazka.Kind == vid)
            .ToListAsync(cancellationToken);

        var podredba = nalichni.Count == 0
            ? 0
            : nalichni.Max(vrazka => vrazka.SortOrder) + 1;

        foreach (var referenciya in refove)
        {
            var celta = await CelAsync(referenciya, poNomerOtFayla, cancellationToken);

            if (celta is null
                || celta == red.ProductId
                || nalichni.Any(vrazka => vrazka.LinkedProductId == celta))
            {
                continue;
            }

            _context.ProductLinks.Add(new ProductLink
            {
                ProductId = red.ProductId,
                LinkedProductId = celta.Value,
                Kind = vid,
                SortOrder = podredba++,
            });
        }
    }

    /// <summary>Реф „id:N“ → редът N от същия файл или наш номер; иначе SKU.</summary>
    private async Task<Guid?> CelAsync(
        string referenciya,
        Dictionary<string, Guid> poNomerOtFayla,
        CancellationToken cancellationToken)
    {
        if (referenciya.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
        {
            var nomer = referenciya[3..].Trim();

            if (poNomerOtFayla.TryGetValue(nomer, out var otFayla))
            {
                return otFayla;
            }

            if (int.TryParse(nomer, out var nash))
            {
                return await _context.Products
                    .AsNoTracking()
                    .Where(produkt => produkt.Number == nash)
                    .Select(produkt => (Guid?)produkt.Id)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            return null;
        }

        return await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.Sku == referenciya)
            .Select(variant => (Guid?)variant.ProductId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private void DobaviRed(ImportRun run, PlanBelezhka belezhka)
    {
        // Отчет, не журнал без край: след тавана редовете спират, броячите
        // продължават.
        if (run.ErrorRows.Count >= ImportLimits.MaxErrorRows)
        {
            return;
        }

        var saobshtenie = belezhka.Message.Length > ImportRunError.MessageMaxLength
            ? belezhka.Message[..ImportRunError.MessageMaxLength]
            : belezhka.Message;

        var surov = belezhka.RawRow.Length > ImportRunError.RawRowMaxLength
            ? belezhka.RawRow[..ImportRunError.RawRowMaxLength]
            : belezhka.RawRow;

        var red = new ImportRunError
        {
            Id = Guid.CreateVersion7(),
            ImportRunId = run.Id,
            RowNumber = belezhka.RowNumber,
            Message = saobshtenie,
            RawRow = surov,
            Warning = belezhka.Warning,
        };

        run.ErrorRows.Add(red);
        _context.ImportRunErrors.Add(red);
    }

    private void Odit(ImportRun run) =>
        _audit.Add(
            AuditActions.ProductsImported,
            entityType: "import",
            entityId: run.Id.ToString(),
            changes: new
            {
                iztochnik = run.Source.ToString(),
                fayl = run.FileName,
                sastoyanie = run.Status.ToString(),
                sazdadeni = run.Created,
                obnoveni = run.Updated,
                propusnati = run.Skipped,
                greshki = run.Errors,
            },
            userId: run.StartedByUserId);

    private static Exception Parvoto(Exception izklyuchenie) =>
        izklyuchenie.InnerException is null ? izklyuchenie : Parvoto(izklyuchenie.InnerException);

    /// <summary>Събира създаденото за ReportJson.</summary>
    private sealed class Otchet
    {
        private readonly SortedSet<string> _kategorii = new(StringComparer.OrdinalIgnoreCase);
        private readonly SortedSet<string> _marki = new(StringComparer.OrdinalIgnoreCase);
        private readonly SortedSet<string> _tagove = new(StringComparer.OrdinalIgnoreCase);
        private readonly SortedSet<string> _serii = new(StringComparer.OrdinalIgnoreCase);

        public void Dobavi(ImportWriteResult rezultat)
        {
            _kategorii.UnionWith(rezultat.NoviKategorii);
            _marki.UnionWith(rezultat.NoviMarki);
            _tagove.UnionWith(rezultat.NoviTagove);
            _serii.UnionWith(rezultat.NoviSerii);
        }

        public ImportReportDto Dto() => new(
            [.. _kategorii],
            [.. _marki],
            [.. _tagove],
            [.. _serii]);
    }
}
