using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Категории“ (задача „Анализи → четири справки“, 4.2, решения 5
/// и 6).
///
/// Редовете са тези на „Продукти“ (`ReportOrderLines`), а сметката по дървото
/// е в Domain (`CategorySales`): всяка продажба — във всяка категория на
/// продукта и в родителите им, във всяка по веднъж. Картите, точките и сборът
/// са за ОБЕДИНЕНИЕТО на показаните категории, всяка продажба веднъж — затова
/// без филтър са числата на „Продукти“, а сборът на редовете е по-голям.
/// Категориите и връзките на продуктите се четат към днес.
///
/// Заявките: редовете, категориите на продуктите в тях и дървото.
/// </summary>
public class CategoryReportService : ICategoryReportService
{
    public const string BezKategoriya = "Без категория";

    private static readonly CompareInfo Balgarski = CultureInfo.GetCultureInfo("bg-BG").CompareInfo;

    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public CategoryReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<CategoryReportSummary>> SummaryAsync(
        CategoryReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var smetka = await SmetkaAsync(query, sasSravnenie: true, cancellationToken);

        if (smetka.Greshka is { } greshka)
        {
            return Result<CategoryReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var period = smetka.Selection.Period;
        var grupa = ReportGroups.Izberi(period.Dni, query.Group);
        var vPerioda = smetka.Obedinenie.Where(red => red.VPerioda).ToList();
        var vSravnenieto = smetka.Obedinenie.Where(red => red.VSravnenieto).ToList();

        var seriya = smetka.Izbrani.Count is >= 2 and <= ReportLimits.MaksIzbrani
            ? smetka.Izbrani
                .Select(id =>
                {
                    var negovi = vPerioda.Where(red => smetka.VKategoriyata(red, id)).ToList();

                    return new ReportSeries(
                        id.ToString(),
                        string.Join(" › ", smetka.Pat(id)),
                        negovi.Sum(red => red.Broyki),
                        negovi.Sum(red => red.Chisto),
                        negovi.Select(red => red.OrderId).Distinct().Count(),
                        ProductSalesTable.Tochki(period, grupa, negovi));
                })
                .ToList()
            : [];

        return Result<CategoryReportSummary>.Success(new CategoryReportSummary(
            smetka.Selection.Today,
            new ReportRange(period.Ot, period.Do),
            smetka.Selection.Comparison is { } s ? new ReportRange(s.Ot, s.Do) : null,
            grupa,
            ReportGroups.Razresheni(period.Dni),
            ProductSalesTable.Karti(vPerioda, smetka.Selection.Comparison is null ? null : vSravnenieto),
            ProductSalesTable.Tochki(period, grupa, vPerioda),
            smetka.Selection.Comparison is { } zaTochki ? ProductSalesTable.Tochki(zaTochki, grupa, vSravnenieto) : [],
            seriya));
    }

    public async Task<Result<CategoryReportPage>> ListAsync(
        CategoryReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<CategoryReportPage>.Failure(greshka.Code, greshka.Text);
        }

        return Result<CategoryReportPage>.Success(new CategoryReportPage(
            ReportTablePage.Stranica(tablica.Redove, query.Page, query.PageSize),
            tablica.Redove.Count,
            query.Page,
            query.PageSize,
            tablica.Sbor));
    }

    public async Task<Result<CategoryReportAll>> AllAsync(
        CategoryReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<CategoryReportAll>.Failure(greshka.Code, greshka.Text);
        }

        return Result<CategoryReportAll>.Success(new CategoryReportAll(
            new ReportRange(tablica.Smetka.Selection.Period.Ot, tablica.Smetka.Selection.Period.Do),
            tablica.Redove,
            tablica.Sbor,
            tablica.Smetka.Izbrani.Count,
            tablica.Smetka.Tarsene));
    }

    // --- Сметката -----------------------------------------------------------------------

    /// <summary>Прочетеното и сметнатото за един избор.</summary>
    /// <param name="Pokazani">Показаните категории — избраните, намерените или всички с продажби.</param>
    /// <param name="SBezKategoriya">Редът „Без категория“ се показва (само без филтър).</param>
    /// <param name="Obedinenie">Редовете в поне една показана категория — всеки веднъж.</param>
    private sealed record Smetka(
        ReportSelection Selection,
        IReadOnlyList<Guid> Izbrani,
        string? Tarsene,
        IReadOnlyList<Guid> Pokazani,
        bool SBezKategoriya,
        CategorySalesResult Rezultat,
        List<ReportOrderLine> Obedinenie,
        Func<Guid, IReadOnlyList<string>> Pat,
        Func<ReportOrderLine, Guid, bool> VKategoriyata,
        ReportError? Greshka);

    private async Task<Smetka> SmetkaAsync(CategoryReportQuery query, bool sasSravnenie, CancellationToken cancellationToken)
    {
        var selection = await ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);
        var idta = (query.CategoryIds ?? []).Distinct().ToList();

        Smetka Otkaz(ReportError greshka) =>
            new(selection, [], null, [], false, new CategorySalesResult(new Dictionary<Guid, CategorySums>(), default), [], _ => [], (_, _) => false, greshka);

        if (selection.Error is { } greshka)
        {
            return Otkaz(greshka);
        }

        if (idta.Count > ReportLimits.MaksIzbrani)
        {
            return Otkaz(new ReportError("report.too_many_categories", $"Сравняват се до {ReportLimits.MaksIzbrani} категории."));
        }

        var redove = await ReportOrderLines.ProchetiAsync(
            _context,
            selection.Period,
            sasSravnenie ? selection.Comparison : null,
            ReportLineFilter.Vsichki,
            porachkite: null,
            cancellationToken);

        // Категориите на продуктите в редовете: основната и връзките (Р229).
        var produktiIdta = redove.Select(red => red.ProductId).OfType<Guid>().Distinct().ToList();
        var naProduktite = await _context.Products
            .AsNoTracking()
            .Where(produkt => produktiIdta.Contains(produkt.Id))
            .Select(produkt => new
            {
                produkt.Id,
                produkt.CategoryId,
                Vrazki = _context.ProductCategories
                    .Where(vrazka => vrazka.ProductId == produkt.Id)
                    .Select(vrazka => vrazka.CategoryId)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var darvo = await _context.Categories
            .AsNoTracking()
            .Select(kategoriya => new { kategoriya.Id, kategoriya.Name, kategoriya.Path })
            .ToDictionaryAsync(kategoriya => kategoriya.Id, cancellationToken);

        // Категория с празен път е стар запис без път: тогава е свой корен.
        var patishta = darvo.ToDictionary(
            par => par.Key,
            par => string.IsNullOrEmpty(par.Value.Path) ? CategoryTree.BuildPath(null, par.Key) : par.Value.Path);

        var kategoriiNaProdukta = naProduktite.ToDictionary(
            produkt => produkt.Id.ToString(),
            produkt => (IReadOnlyCollection<Guid>)produkt.Vrazki.Append(produkt.CategoryId).Distinct().ToList());

        var sRoditelite = kategoriiNaProdukta.ToDictionary(
            par => par.Key,
            par => CategorySales.SRoditelite(par.Value, patishta));

        IReadOnlyList<string> Pat(Guid id) =>
            patishta.TryGetValue(id, out var pat)
                ? CategoryTree.IdsInPath(pat)
                    .Select(vazel => darvo.TryGetValue(vazel, out var negov) ? negov.Name : null)
                    .OfType<string>()
                    .ToList()
                : [];

        bool VKategoriyata(ReportOrderLine red, Guid kategoriya) =>
            sRoditelite.TryGetValue(red.Klyuch, out var negovi) && negovi.Contains(kategoriya);

        // Редовете на таблицата са за периода; сравнението влиза само в картите
        // и точките — за същите показани категории.
        var rezultat = CategorySales.Smetni(
            redove.Where(red => red.VPerioda).Select(red => new CategorySaleLine(red.Klyuch, red.OrderId, red.Broyki, red.Chisto)),
            kategoriiNaProdukta,
            patishta);

        // Показаните: избраните (несъществуващите се пропускат), иначе
        // намерените по собственото име с продажби, иначе всички с продажби.
        IReadOnlyList<Guid> pokazani;
        string? tarsene = null;
        var bezFiltar = false;

        if (idta.Count > 0)
        {
            pokazani = idta.Where(darvo.ContainsKey).ToList();
        }
        else if (!string.IsNullOrWhiteSpace(query.Q))
        {
            tarsene = query.Q.Trim();
            var duma = tarsene;

            pokazani = rezultat.PoKategoriya.Keys
                .Where(id => Balgarski.IndexOf(darvo[id].Name, duma, CompareOptions.IgnoreCase) >= 0)
                .ToList();
        }
        else
        {
            pokazani = rezultat.PoKategoriya.Keys.ToList();
            bezFiltar = true;
        }

        // Обединението за картите и точките: при търсене — всички категории с
        // това име, и в сравнението; иначе показаните.
        var zaKartite = tarsene is { } tarsenaDuma
            ? darvo.Values.Where(kategoriya => Balgarski.IndexOf(kategoriya.Name, tarsenaDuma, CompareOptions.IgnoreCase) >= 0).Select(kategoriya => kategoriya.Id).ToHashSet()
            : pokazani.ToHashSet();
        var obedinenie = bezFiltar
            ? redove
            : redove.Where(red => sRoditelite.TryGetValue(red.Klyuch, out var negovi) && negovi.Overlaps(zaKartite)).ToList();

        return new Smetka(
            selection,
            idta.Count > 0 ? pokazani : [],
            tarsene,
            pokazani,
            bezFiltar && rezultat.BezKategoriya.Porachki > 0,
            rezultat,
            obedinenie,
            Pat,
            VKategoriyata,
            null);
    }

    // --- Таблицата ---------------------------------------------------------------------

    private sealed record Tablica(Smetka Smetka, List<CategoryReportRow> Redove, CategoryReportTotals Sbor, ReportError? Greshka);

    private async Task<Tablica> TablicaAsync(CategoryReportQuery query, CancellationToken cancellationToken)
    {
        var (pole, nepoznato) = ReportTablePage.Pole(query.Sort, CategoryReportSortFields.Items, CategoryReportSortFields.Vsichki);
        var smetka = await SmetkaAsync(query, sasSravnenie: false, cancellationToken);
        var prazno = new CategoryReportTotals(0, 0, 0m, 0, 0);

        if (smetka.Greshka is { } greshka)
        {
            return new Tablica(smetka, [], prazno, greshka);
        }

        if (nepoznato is not null)
        {
            return new Tablica(smetka, [], prazno, nepoznato);
        }

        var redove = smetka.Pokazani
            .Select(id =>
            {
                var sumi = smetka.Rezultat.PoKategoriya.GetValueOrDefault(id);

                return new CategoryReportRow(id, smetka.Pat(id), sumi.Broyki, sumi.Chisto, sumi.Produkti, sumi.Porachki);
            })
            .ToList();

        redove = Podredi(redove, pole, query.Desc);

        // „Без категория“ е винаги последна и я има само без филтър.
        if (smetka.SBezKategoriya)
        {
            var bez = smetka.Rezultat.BezKategoriya;

            redove.Add(new CategoryReportRow(null, [BezKategoriya], bez.Broyki, bez.Chisto, bez.Produkti, bez.Porachki));
        }

        var obshto = CategorySales.Sbor(smetka.Obedinenie
            .Where(red => red.VPerioda)
            .Select(red => new CategorySaleLine(red.Klyuch, red.OrderId, red.Broyki, red.Chisto)));

        return new Tablica(
            smetka,
            redove,
            new CategoryReportTotals(smetka.Pokazani.Count, obshto.Broyki, obshto.Chisto, obshto.Produkti, obshto.Porachki),
            null);
    }

    /// <summary>При равенство — по пълния път, после по ид: една и съща подредба между две страници.</summary>
    private static List<CategoryReportRow> Podredi(List<CategoryReportRow> redove, string pole, bool nizhodyashto)
    {
        static int PoPat(CategoryReportRow a, CategoryReportRow b)
        {
            var pat = Balgarski.Compare(string.Join(" › ", a.Path), string.Join(" › ", b.Path), CompareOptions.IgnoreCase);

            return pat != 0 ? pat : Nullable.Compare(a.CategoryId, b.CategoryId);
        }

        int Posoka(int rezultat) => nizhodyashto ? -rezultat : rezultat;

        Comparison<CategoryReportRow> sravnenie = pole switch
        {
            CategoryReportSortFields.Net => (a, b) => Posoka(a.Net.CompareTo(b.Net)) is var r and not 0 ? r : PoPat(a, b),
            CategoryReportSortFields.Products => (a, b) => Posoka(a.Products.CompareTo(b.Products)) is var r and not 0 ? r : PoPat(a, b),
            CategoryReportSortFields.Orders => (a, b) => Posoka(a.Orders.CompareTo(b.Orders)) is var r and not 0 ? r : PoPat(a, b),
            CategoryReportSortFields.Name => (a, b) => Posoka(PoPat(a, b)),
            _ => (a, b) => Posoka(a.Items.CompareTo(b.Items)) is var r and not 0 ? r : PoPat(a, b),
        };

        var podredeni = redove.ToList();

        podredeni.Sort(sravnenie);

        return podredeni;
    }
}
