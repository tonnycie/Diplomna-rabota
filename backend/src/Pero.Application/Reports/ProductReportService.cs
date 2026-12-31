using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Продукти“ (задача „Анализи“, Етап 2).
///
/// **Всяко число е сбор от закръглени редове.** Редовете на поръчките се
/// четат наведнъж, отстъпката на всяка поръчка се разпределя по ВСИЧКИТЕ ѝ
/// редове (`NetLines`) и чак после се филтрира по продукт. Обратният ред би
/// стоварил отстъпката на цялата поръчка върху единствения прочетен ред.
/// Картата, графиката, таблицата, сборният ред и файлът събират същите
/// редове и затова съвпадат до стотинка.
///
/// **Броят SQL заявки е постоянен:** редовете на поръчките (едно четене за
/// периода и сравнението), данните за продуктите в резултата и дървото на
/// категориите. Разпределянето, кофите и подредбата са в паметта.
/// </summary>
public class ProductReportService : IProductReportService
{
    private const string NeSeSledi = "Не се следи";

    private static readonly CompareInfo Balgarski = CultureInfo.GetCultureInfo("bg-BG").CompareInfo;

    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public ProductReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<ProductReportSummary>> SummaryAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = Razreshi(query);

        if (izbor.Greshka is { } greshka)
        {
            return Result<ProductReportSummary>.Failure(greshka.Kod, greshka.Tekst);
        }

        var redove = await RedoveAsync(izbor, sasSravnenie: true, cancellationToken);
        var vPerioda = redove.Where(red => red.VPerioda).ToList();
        var vSravnenieto = redove.Where(red => red.VSravnenieto).ToList();

        var dni = izbor.Period.Dni;
        var grupa = ReportGroups.Izberi(dni, query.Group);

        var seriya = new List<ProductSeries>();

        if (izbor.ProduktiIdta.Count is >= 2 and <= ProductReportLimits.MaksProdukti)
        {
            var imena = await _context.Products
                .AsNoTracking()
                .Where(produkt => izbor.ProduktiIdta.Contains(produkt.Id))
                .Select(produkt => new { produkt.Id, produkt.Name })
                .ToDictionaryAsync(produkt => produkt.Id, produkt => produkt.Name, cancellationToken);

            foreach (var id in izbor.ProduktiIdta)
            {
                var negovi = vPerioda.Where(red => red.ProductId == id).ToList();
                var ime = imena.GetValueOrDefault(id)
                    ?? negovi.OrderByDescending(red => red.Moment).Select(red => red.Ime).FirstOrDefault()
                    ?? "—";

                seriya.Add(new ProductSeries(
                    id,
                    ime,
                    negovi.Sum(red => red.Broyki),
                    negovi.Sum(red => red.Chisto),
                    negovi.Select(red => red.OrderId).Distinct().Count(),
                    Tochki(izbor.Period, grupa, negovi)));
            }
        }

        return Result<ProductReportSummary>.Success(new ProductReportSummary(
            izbor.Dnes,
            new ReportRange(izbor.Period.Ot, izbor.Period.Do),
            new ReportRange(izbor.Sravnenie.Ot, izbor.Sravnenie.Do),
            grupa,
            ReportGroups.Razresheni(dni),
            new ReportCards(
                Karta(vPerioda.Sum(red => red.Broyki), vSravnenieto.Sum(red => red.Broyki)),
                Karta(vPerioda.Sum(red => red.Chisto), vSravnenieto.Sum(red => red.Chisto)),
                Karta(
                    vPerioda.Select(red => red.OrderId).Distinct().Count(),
                    vSravnenieto.Select(red => red.OrderId).Distinct().Count())),
            Tochki(izbor.Period, grupa, vPerioda),
            Tochki(izbor.Sravnenie, grupa, vSravnenieto),
            seriya));
    }

    public async Task<Result<ProductReportPage>> ListAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<ProductReportPage>.Failure(greshka.Kod, greshka.Tekst);
        }

        var stranica = tablica.Redove
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return Result<ProductReportPage>.Success(new ProductReportPage(
            stranica,
            tablica.Redove.Count,
            query.Page,
            query.PageSize,
            tablica.Sbor));
    }

    public async Task<Result<ProductReportFile>> CsvAsync(
        ProductReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<ProductReportFile>.Failure(greshka.Kod, greshka.Tekst);
        }

        string[] zaglavki =
        [
            "Код",
            "Заглавие на продукта",
            "Разпродадени продукти",
            "Чисти продажби (без ДДС)",
            "Поръчки",
            "Категории",
            "Вариации",
            "Наличност",
        ];

        var redove = tablica.Redove
            .Select(red => (IReadOnlyList<string>)
            [
                red.Sku ?? string.Empty,
                red.Name,
                Chislo(red.Items),
                CsvWriter.Pari(red.Net),
                Chislo(red.Orders),
                string.Join(" | ", red.Categories.Select(kategoriya => string.Join(" › ", kategoriya.Path))),
                red.Exists ? Chislo(red.Variations) : string.Empty,
                !red.Exists ? string.Empty : red.TracksStock ? Chislo(red.Stock) : NeSeSledi,
            ])
            .Append(
            [
                "Общо",
                $"{tablica.Sbor.Products} {(tablica.Sbor.Products == 1 ? "продукт" : "продукта")}",
                Chislo(tablica.Sbor.Items),
                CsvWriter.Pari(tablica.Sbor.Net),
                Chislo(tablica.Sbor.Orders),
                string.Empty,
                string.Empty,
                string.Empty,
            ]);

        var tekst = CsvWriter.Sglobi(zaglavki, redove);

        return Result<ProductReportFile>.Success(new ProductReportFile(
            Encoding.UTF8.GetBytes(tekst),
            CsvDialect.ExcelBg.ContentType,
            $"analizi-produkti-{CsvWriter.Data(tablica.Period.Ot)}-{CsvWriter.Data(tablica.Period.Do)}.csv"));
    }

    // --- Изборът ---------------------------------------------------------------

    private sealed record Greshka(string Kod, string Tekst);

    private sealed record Izbor(
        DateOnly Dnes,
        string Preset,
        Period Period,
        Period Sravnenie,
        IReadOnlyList<Guid> ProduktiIdta,
        string? Tarsene,
        Greshka? Greshka);

    /// <summary>
    /// Параметрите към периоди и филтър. Отказите са тук, а не във валидатор:
    /// кодът `report.…` трябва да стигне до екрана.
    /// </summary>
    private Izbor Razreshi(ProductReportQuery query)
    {
        var dnes = ShopTime.DateOf(_chasovnik.Now);
        var preset = string.IsNullOrWhiteSpace(query.Preset) ? ReportPreset.PoPodrazbirane : query.Preset;
        var sravnenie = string.IsNullOrWhiteSpace(query.Compare) ? ReportComparison.PoPodrazbirane : query.Compare;
        var idta = (query.ProductIds ?? []).Distinct().ToList();
        var tarsene = idta.Count == 0 && !string.IsNullOrWhiteSpace(query.Q) ? query.Q.Trim() : null;

        Izbor Otkaz(string kod, string tekst) =>
            new(dnes, preset, default, default, idta, tarsene, new Greshka(kod, tekst));

        if (!ReportPreset.Poznat(preset))
        {
            return Otkaz("report.invalid_period", "Непознат период.");
        }

        Period period;

        if (preset == ReportPreset.Personalen)
        {
            if (query.From is not { } ot || query.To is not { } doKoga)
            {
                return Otkaz("report.invalid_period", "Избери начална и крайна дата.");
            }

            if (ot > doKoga)
            {
                return Otkaz("report.invalid_period", "Началната дата е след крайната.");
            }

            if (doKoga > dnes)
            {
                return Otkaz("report.invalid_period", "Периодът не може да завършва след днешния ден.");
            }

            period = new Period(ot, doKoga);
        }
        else
        {
            period = ReportPreset.Obhvat(preset, dnes)!.Value;
        }

        if (period.Dni > ReportPeriod.MaksimalniDni)
        {
            return Otkaz("report.period_too_long", $"Избери период до {ReportPeriod.MaksimalniDni} дни.");
        }

        if (!ReportComparison.Poznato(sravnenie))
        {
            return Otkaz(
                "report.unknown_comparison",
                "Непознато сравнение. Възможните са „period“ (предходен период) и „year“ (предходна година).");
        }

        if (idta.Count > ProductReportLimits.MaksProdukti)
        {
            return Otkaz("report.too_many_products", $"Сравняват се до {ProductReportLimits.MaksProdukti} продукта.");
        }

        return new Izbor(
            dnes,
            preset,
            period,
            ReportPreset.Sravnenie(preset, period, sravnenie),
            idta,
            tarsene,
            null);
    }

    // --- Редовете на поръчките ------------------------------------------------

    /// <summary>Ред от поръчка след разпределянето на отстъпката, вече във филтъра.</summary>
    private sealed record Red(
        DateTimeOffset Moment,
        Guid OrderId,
        Guid? ProductId,
        string Ime,
        string? Sku,
        Guid? Snimka,
        int Broyki,
        decimal Chisto,
        bool VPerioda,
        bool VSravnenieto)
    {
        /// <summary>Ред без продукт се групира по име и код.</summary>
        public string Klyuch => ProductId?.ToString() ?? $"n:{Ime}\u001f{Sku}";
    }

    /// <summary>
    /// ЕДНА заявка: всички редове на броимите поръчки в периода (и в
    /// сравнението), в които има поне един продукт от филтъра. Четат се и
    /// редовете извън филтъра — отстъпката се разпределя по тях, преди да
    /// бъдат махнати.
    /// </summary>
    private async Task<List<Red>> RedoveAsync(
        Izbor izbor,
        bool sasSravnenie,
        CancellationToken cancellationToken)
    {
        var (ot1, do1) = Granici(izbor.Period);
        var (ot2, do2) = sasSravnenie ? Granici(izbor.Sravnenie) : (ot1, do1);

        var porachki = _context.Orders
            .AsNoTracking()
            .Where(RevenueOrders.ZaZayavka)
            .Where(porachka =>
                (porachka.CreatedAt >= ot1 && porachka.CreatedAt < do1)
                || (porachka.CreatedAt >= ot2 && porachka.CreatedAt < do2));

        var idta = izbor.ProduktiIdta.ToList();
        var tarseni = Tarseni(izbor.Tarsene);

        if (idta.Count > 0)
        {
            porachki = porachki.Where(porachka => porachka.Items.Any(red =>
                red.ProductId != null && idta.Contains(red.ProductId.Value)));
        }
        else if (izbor.Tarsene is not null)
        {
            porachki = porachki.Where(porachka => porachka.Items.Any(red =>
                tarseni.Any(id => id == red.ProductId)));
        }

        var procheteni = await _context.OrderItems
            .AsNoTracking()
            .Where(red => porachki.Any(porachka => porachka.Id == red.OrderId))
            .Select(red => new
            {
                red.Id,
                red.OrderId,
                Moment = red.Order!.CreatedAt,
                Otstapka = red.Order.Discount,
                red.ProductId,
                red.ProductName,
                red.Sku,
                red.ImageMediaAssetId,
                red.Quantity,
                red.LineTotal,
                red.VatRate,
                VTarseneto = izbor.Tarsene != null && tarseni.Any(id => id == red.ProductId),
            })
            .ToListAsync(cancellationToken);

        var idtaVPametta = idta.ToHashSet();
        var izhod = new List<Red>(procheteni.Count);

        foreach (var porachka in procheteni.GroupBy(red => red.OrderId))
        {
            var negovi = porachka.ToList();
            var chisti = NetLines.Smetni(
                    negovi[0].Otstapka,
                    negovi.Select(red => new NetLineInput(red.Id, red.LineTotal, red.VatRate)).ToList())
                .ToDictionary(red => red.Id, red => red.Chisto);

            foreach (var red in negovi)
            {
                var vFiltara = idtaVPametta.Count > 0
                    ? red.ProductId is { } produkt && idtaVPametta.Contains(produkt)
                    : izbor.Tarsene is null || red.VTarseneto;

                if (!vFiltara)
                {
                    continue;
                }

                izhod.Add(new Red(
                    red.Moment,
                    red.OrderId,
                    red.ProductId,
                    red.ProductName,
                    red.Sku,
                    red.ImageMediaAssetId,
                    red.Quantity,
                    chisti[red.Id],
                    red.Moment >= ot1 && red.Moment < do1,
                    sasSravnenie && red.Moment >= ot2 && red.Moment < do2));
            }
        }

        return izhod;
    }

    /// <summary>
    /// Продуктите, които намира попъпът: име, адрес или код, без кошчето.
    /// Подзаявка, не списък с ид-та — търсене „а“ може да хване стотици.
    /// </summary>
    private IQueryable<Guid> Tarseni(string? tarsene)
    {
        if (tarsene is null)
        {
            return _context.Products.Where(produkt => false).Select(produkt => produkt.Id);
        }

        var shablon = $"%{tarsene}%";

        return _context.Products
            .Where(produkt => produkt.Status != ProductStatus.Trashed)
            .Where(produkt =>
                EF.Functions.Like(produkt.Name, shablon)
                || EF.Functions.Like(produkt.Slug, shablon)
                || produkt.Variants.Any(variant =>
                    variant.Sku != null && EF.Functions.Like(variant.Sku, shablon)))
            .Select(produkt => produkt.Id);
    }

    /// <summary>От полунощ на първия ден до полунощ след последния, по българско време.</summary>
    private static (DateTimeOffset Ot, DateTimeOffset Do) Granici(Period period) =>
        (ShopTime.StartOfDay(period.Ot), ShopTime.StartOfDay(period.Do.AddDays(1)));

    // --- Таблицата -------------------------------------------------------------

    private sealed record Tablica(
        Period Period,
        List<ProductReportRow> Redove,
        ProductReportTotals Sbor,
        Greshka? Greshka);

    private async Task<Tablica> TablicaAsync(ProductReportQuery query, CancellationToken cancellationToken)
    {
        var izbor = Razreshi(query);
        var prazno = new ProductReportTotals(0, 0, 0m, 0);

        if (izbor.Greshka is { } greshka)
        {
            return new Tablica(default, [], prazno, greshka);
        }

        var pole = string.IsNullOrWhiteSpace(query.Sort) ? ProductReportSortFields.Items : query.Sort;

        if (!ProductReportSortFields.Vsichki.Contains(pole, StringComparer.Ordinal))
        {
            return new Tablica(default, [], prazno, new Greshka(
                "report.unknown_sort",
                "По това поле не се подрежда: " + string.Join(" · ", ProductReportSortFields.Vsichki)));
        }

        var redove = await RedoveAsync(izbor, sasSravnenie: false, cancellationToken);
        var grupi = redove
            .GroupBy(red => red.Klyuch)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.ToList());

        // Изрично избраните излизат винаги, и с нули.
        var produktiIdta = grupi.Values
            .Select(grupa => grupa[0].ProductId)
            .OfType<Guid>()
            .Concat(izbor.ProduktiIdta)
            .Distinct()
            .ToList();

        var danni = await ProduktiAsync(produktiIdta, cancellationToken);
        var kategorii = await _context.Categories
            .AsNoTracking()
            .Select(kategoriya => new { kategoriya.Id, kategoriya.Name, kategoriya.Path })
            .ToDictionaryAsync(kategoriya => kategoriya.Id, cancellationToken);

        IReadOnlyList<string> Pat(Guid id)
        {
            if (!kategorii.TryGetValue(id, out var kategoriya))
            {
                return [];
            }

            var veriga = string.IsNullOrEmpty(kategoriya.Path)
                ? [id]
                : CategoryTree.IdsInPath(kategoriya.Path);

            return veriga
                .Select(vazel => kategorii.TryGetValue(vazel, out var negov) ? negov.Name : null)
                .OfType<string>()
                .ToList();
        }

        var tablica = new List<ProductReportRow>();

        foreach (var (_, grupa) in grupi)
        {
            var posleden = grupa.MaxBy(red => red.Moment)!;
            var produkt = posleden.ProductId is { } id ? danni.GetValueOrDefault(id) : null;

            tablica.Add(NovRed(posleden, produkt, grupa));
        }

        foreach (var id in izbor.ProduktiIdta.Where(id => !grupi.ContainsKey(id.ToString())))
        {
            if (danni.GetValueOrDefault(id) is { } produkt)
            {
                tablica.Add(NovRed(null, produkt, []));
            }
        }

        ProductReportRow NovRed(Red? posleden, ProduktDanni? produkt, List<Red> grupa)
        {
            var nashiKategorii = produkt is null
                ? []
                : new[] { produkt.CategoryId }
                    .Concat(produkt.Kategorii
                        .Where(id => id != produkt.CategoryId)
                        .Distinct()
                        .OrderBy(id => string.Join(" › ", Pat(id)), StringComparer.Create(CultureInfo.GetCultureInfo("bg-BG"), true)))
                    .Where(kategorii.ContainsKey)
                    .Select(id => new ReportCategory(id, Pat(id)))
                    .ToList();

            return new ProductReportRow(
                produkt?.Id ?? posleden?.ProductId,
                produkt?.Name ?? posleden!.Ime,
                produkt is null ? posleden!.Sku : produkt.Sku,
                produkt is null ? posleden!.Snimka : produkt.Snimka,
                produkt is not null,
                produkt?.VKoshcheto ?? false,
                grupa.Sum(red => red.Broyki),
                grupa.Sum(red => red.Chisto),
                grupa.Select(red => red.OrderId).Distinct().Count(),
                nashiKategorii,
                produkt?.Variacii ?? 0,
                produkt?.Nalichnost ?? 0,
                produkt?.Sledi ?? false);
        }

        var podredeni = Podredi(tablica, pole, query.Desc);
        var sbor = new ProductReportTotals(
            podredeni.Count,
            redove.Sum(red => red.Broyki),
            redove.Sum(red => red.Chisto),
            redove.Select(red => red.OrderId).Distinct().Count());

        return new Tablica(izbor.Period, podredeni, sbor, null);
    }

    private sealed record ProduktDanni(
        Guid Id,
        string Name,
        string? Sku,
        Guid? Snimka,
        bool VKoshcheto,
        Guid CategoryId,
        List<Guid> Kategorii,
        int Variacii,
        int Nalichnost,
        bool Sledi);

    /// <summary>
    /// Сегашните данни на продуктите в резултата — снимка, код и наличност,
    /// сметнати както в `ProductService.SearchAsync`. Една заявка.
    /// </summary>
    private async Task<Dictionary<Guid, ProduktDanni>> ProduktiAsync(
        List<Guid> idta,
        CancellationToken cancellationToken)
    {
        if (idta.Count == 0)
        {
            return [];
        }

        var redove = await _context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.Id))
            .Select(produkt => new
            {
                produkt.Id,
                produkt.Name,
                produkt.Status,
                produkt.CategoryId,
                Snimka = produkt.Images
                    .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
                    .ThenBy(snimka => snimka.SortOrder)
                    .Select(snimka => (Guid?)snimka.MediaAssetId)
                    .FirstOrDefault(),
                Sku = produkt.Variants.AsQueryable()
                    .Where(VariantsInUse.VUpotreba)
                    .Where(variant => variant.Sku != null)
                    .OrderBy(variant => variant.SortOrder)
                    .ThenBy(variant => variant.Id)
                    .Select(variant => variant.Sku)
                    .FirstOrDefault(),
                Nalichnost = produkt.Variants
                    .Where(variant => variant.IsActive && variant.TrackStock)
                    .Sum(variant => variant.Stock),
                Sledi = produkt.Variants.Any(variant => variant.IsActive && variant.TrackStock)
                    || !produkt.Variants.Any(variant => variant.IsActive),
                Kategorii = _context.ProductCategories
                    .Where(vrazka => vrazka.ProductId == produkt.Id)
                    .Select(vrazka => vrazka.CategoryId)
                    .ToList(),

                // Колко ДРУГИ продукта има в групата му (Р221), без кошчето.
                Variacii = _context.VariantGroupMembers.Count(drug =>
                    drug.ProductId != produkt.Id
                    && drug.Product!.Status != ProductStatus.Trashed
                    && _context.VariantGroupMembers.Any(negov =>
                        negov.ProductId == produkt.Id && negov.VariantGroupId == drug.VariantGroupId)),
            })
            .ToListAsync(cancellationToken);

        return redove.ToDictionary(
            red => red.Id,
            red => new ProduktDanni(
                red.Id,
                red.Name,
                red.Sku,
                red.Snimka,
                red.Status == ProductStatus.Trashed,
                red.CategoryId,
                red.Kategorii,
                red.Variacii,
                red.Nalichnost,
                red.Sledi));
    }

    /// <summary>
    /// Подредбата. При равенство — по име, после по ключ, за да е една и съща
    /// между две страници. Празен код и „Не се следи“ са винаги последни, в
    /// двете посоки: те не са най-малкото, а липса.
    /// </summary>
    private static List<ProductReportRow> Podredi(List<ProductReportRow> redove, string pole, bool nizhodyashto)
    {
        int PoIme(ProductReportRow a, ProductReportRow b)
        {
            var ime = Balgarski.Compare(a.Name, b.Name, CompareOptions.IgnoreCase);

            return ime != 0
                ? ime
                : string.CompareOrdinal(a.ProductId?.ToString() ?? a.Name, b.ProductId?.ToString() ?? b.Name);
        }

        int Posoka(int rezultat) => nizhodyashto ? -rezultat : rezultat;

        Comparison<ProductReportRow> sravnenie = pole switch
        {
            ProductReportSortFields.Net => (a, b) => Posoka(a.Net.CompareTo(b.Net)) is var r and not 0 ? r : PoIme(a, b),
            ProductReportSortFields.Orders => (a, b) => Posoka(a.Orders.CompareTo(b.Orders)) is var r and not 0 ? r : PoIme(a, b),
            ProductReportSortFields.Name => (a, b) => Posoka(PoIme(a, b)),
            ProductReportSortFields.Sku => (a, b) =>
            {
                var praznoA = string.IsNullOrEmpty(a.Sku);
                var praznoB = string.IsNullOrEmpty(b.Sku);

                if (praznoA != praznoB)
                {
                    return praznoA ? 1 : -1;
                }

                var kod = praznoA ? 0 : Posoka(Balgarski.Compare(a.Sku, b.Sku, CompareOptions.IgnoreCase));

                return kod != 0 ? kod : PoIme(a, b);
            },
            ProductReportSortFields.Stock => (a, b) =>
            {
                var sledenA = a.Exists && a.TracksStock;
                var sledenB = b.Exists && b.TracksStock;

                if (sledenA != sledenB)
                {
                    return sledenA ? -1 : 1;
                }

                var broy = sledenA ? Posoka(a.Stock.CompareTo(b.Stock)) : 0;

                return broy != 0 ? broy : PoIme(a, b);
            },
            _ => (a, b) => Posoka(a.Items.CompareTo(b.Items)) is var r and not 0 ? r : PoIme(a, b),
        };

        var podredeni = redove.ToList();

        podredeni.Sort(sravnenie);

        return podredeni;
    }

    // --- Помощни ----------------------------------------------------------------

    private static ReportCard Karta(decimal sega, decimal predi)
    {
        var trend = Trend.Smetni(sega, predi);

        return new ReportCard(sega, predi, trend.Vid, trend.Procent);
    }

    private static List<ReportPointDto> Tochki(Period period, string grupa, IEnumerable<Red> redove) =>
        ReportPoints.Postroy(
                period,
                grupa,
                redove.Select(red => new ReportLine(red.Moment, red.OrderId, red.Broyki, red.Chisto)))
            .Select(tochka => new ReportPointDto(
                tochka.Nachalo,
                tochka.Kray,
                tochka.Chas,
                tochka.Broyki,
                tochka.Chisto,
                tochka.Porachki))
            .ToList();

    private static string Chislo(int chislo) => chislo.ToString(CultureInfo.InvariantCulture);
}
