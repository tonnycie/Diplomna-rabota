using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Reports;
using Pero.Domain.Stock;

namespace Pero.Application.Reports;

/// <summary>Ред на продукт и статусът му — „Вариации“ показва и статуса.</summary>
/// <param name="Sastoyanie">Едно от `StockState` по `StockAvailability.SastoyanieNaProdukta`.</param>
/// <param name="EChlen">Член на група вариации (Р221).</param>
internal sealed record ProductSalesRow(ProductReportRow Red, string Sastoyanie, bool EChlen);

/// <summary>Линия на избран продукт при „Сравнение“.</summary>
internal sealed record ProductSalesSeries(
    Guid ProductId,
    string Name,
    int Items,
    decimal Net,
    int Orders,
    IReadOnlyList<ReportPointDto> Points);

/// <summary>
/// Сметката на „Продукти“ над вече прочетени редове — една за „Продукти“ и
/// „Вариации“ (задача „Анализи → четири справки“, 4.1): картите, точките,
/// линиите при „Сравнение“, редовете с данните на продукта, подредбата и
/// сборът. Справките дават само кои редове и кои продукти влизат.
///
/// Заявките са две: данните на продуктите в резултата и дървото на
/// категориите (и при линиите — имената на избраните).
/// </summary>
internal static class ProductSalesTable
{
    private static readonly CompareInfo Balgarski = CultureInfo.GetCultureInfo("bg-BG").CompareInfo;

    /// <summary>Трите карти. Без сравнение („От началото“) са без процент.</summary>
    public static ReportCards Karti(List<ReportOrderLine> vPerioda, List<ReportOrderLine>? vSravnenieto)
    {
        decimal? Predi(Func<List<ReportOrderLine>, decimal> smetka) =>
            vSravnenieto is null ? null : smetka(vSravnenieto);

        return new ReportCards(
            ReportCard.Of(vPerioda.Sum(red => red.Broyki), Predi(nyakoi => nyakoi.Sum(red => red.Broyki))),
            ReportCard.Of(vPerioda.Sum(red => red.Chisto), Predi(nyakoi => nyakoi.Sum(red => red.Chisto))),
            ReportCard.Of(
                vPerioda.Select(red => red.OrderId).Distinct().Count(),
                Predi(nyakoi => nyakoi.Select(red => red.OrderId).Distinct().Count())));
    }

    public static List<ReportPointDto> Tochki(Period period, string grupa, IEnumerable<ReportOrderLine> redove) =>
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

    /// <summary>
    /// Линия за всеки избран продукт, в реда на избора. Името е днешното, а на
    /// изтрит продукт — от последната му поръчка. Една заявка за имената.
    /// </summary>
    public static async Task<List<ProductSalesSeries>> SeriiAsync(
        IPeroDbContext context,
        Period period,
        string grupa,
        IReadOnlyList<Guid> idta,
        List<ReportOrderLine> vPerioda,
        CancellationToken cancellationToken)
    {
        var imena = await context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.Id))
            .Select(produkt => new { produkt.Id, produkt.Name })
            .ToDictionaryAsync(produkt => produkt.Id, produkt => produkt.Name, cancellationToken);

        var seriya = new List<ProductSalesSeries>();

        foreach (var id in idta)
        {
            var negovi = vPerioda.Where(red => red.ProductId == id).ToList();
            var ime = imena.GetValueOrDefault(id)
                ?? negovi.OrderByDescending(red => red.Moment).Select(red => red.Ime).FirstOrDefault()
                ?? "—";

            seriya.Add(new ProductSalesSeries(
                id,
                ime,
                negovi.Sum(red => red.Broyki),
                negovi.Sum(red => red.Chisto),
                negovi.Select(red => red.OrderId).Distinct().Count(),
                Tochki(period, grupa, negovi)));
        }

        return seriya;
    }

    /// <summary>
    /// Редовете на таблицата: по един за всеки продукт с продажби и за всеки
    /// изрично избран (и с нули). Данните са сегашните — снимка, код, наличност,
    /// категории, групата; на изтрит продукт — името и кодът от последната поръчка.
    /// </summary>
    public static async Task<List<ProductSalesRow>> RedoveAsync(
        IPeroDbContext context,
        List<ReportOrderLine> redove,
        IReadOnlyCollection<Guid> izrichni,
        CancellationToken cancellationToken)
    {
        var grupi = redove
            .GroupBy(red => red.Klyuch)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.ToList());

        // Изрично избраните излизат винаги, и с нули.
        var produktiIdta = grupi.Values
            .Select(grupa => grupa[0].ProductId)
            .OfType<Guid>()
            .Concat(izrichni)
            .Distinct()
            .ToList();

        var danni = await ProduktiAsync(context, produktiIdta, cancellationToken);
        var kategorii = await context.Categories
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

        var tablica = new List<ProductSalesRow>();

        foreach (var (_, grupa) in grupi)
        {
            var posleden = grupa.MaxBy(red => red.Moment)!;
            var produkt = posleden.ProductId is { } id ? danni.GetValueOrDefault(id) : null;

            tablica.Add(NovRed(posleden, produkt, grupa));
        }

        foreach (var id in izrichni.Where(id => !grupi.ContainsKey(id.ToString())))
        {
            if (danni.GetValueOrDefault(id) is { } produkt)
            {
                tablica.Add(NovRed(null, produkt, []));
            }
        }

        ProductSalesRow NovRed(ReportOrderLine? posleden, ProduktDanni? produkt, List<ReportOrderLine> grupa)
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

            var red = new ProductReportRow(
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

            return new ProductSalesRow(
                red,
                StockAvailability.SastoyanieNaProdukta(produkt?.Fakti ?? []),
                produkt?.EChlen ?? false);
        }

        return tablica;
    }

    /// <summary>Сборът: „Поръчки“ са РАЗЛИЧНИ поръчки, не сборът по редовете.</summary>
    public static ProductReportTotals Sbor(int broyRedove, List<ReportOrderLine> redove) =>
        new(
            broyRedove,
            redove.Sum(red => red.Broyki),
            redove.Sum(red => red.Chisto),
            redove.Select(red => red.OrderId).Distinct().Count());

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
        bool Sledi,
        bool EChlen,
        IReadOnlyList<StockFacts> Fakti);

    /// <summary>
    /// Сегашните данни на продуктите в резултата — снимка, код и наличност,
    /// сметнати както в `ProductService.SearchAsync`. Една заявка.
    /// </summary>
    private static async Task<Dictionary<Guid, ProduktDanni>> ProduktiAsync(
        IPeroDbContext context,
        List<Guid> idta,
        CancellationToken cancellationToken)
    {
        if (idta.Count == 0)
        {
            return [];
        }

        var redove = await context.Products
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
                Kategorii = context.ProductCategories
                    .Where(vrazka => vrazka.ProductId == produkt.Id)
                    .Select(vrazka => vrazka.CategoryId)
                    .ToList(),

                // Колко ДРУГИ продукта има в групата му (Р221), без кошчето.
                Variacii = context.VariantGroupMembers.Count(drug =>
                    drug.ProductId != produkt.Id
                    && drug.Product!.Status != ProductStatus.Trashed
                    && context.VariantGroupMembers.Any(negov =>
                        negov.ProductId == produkt.Id && negov.VariantGroupId == drug.VariantGroupId)),
                EChlen = context.VariantGroupMembers.Any(chlen => chlen.ProductId == produkt.Id),

                // Наличността на вариантите в употреба — за статуса и бройката,
                // както кутията „Наличност“ на продукта (`ProductService.InventarAsync`).
                Varianti = produkt.Variants.AsQueryable()
                    .Where(VariantsInUse.VUpotreba)
                    .Select(variant => new
                    {
                        variant.IsActive,
                        variant.TrackStock,
                        variant.Stock,
                        variant.LowStockThreshold,
                        variant.StockStatus,
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return redove.ToDictionary(
            red => red.Id,
            red =>
            {
                var fakti = StockAvailability.Broeni(red.Varianti, variant => variant.IsActive)
                    .Select(variant => new StockFacts(variant.TrackStock, variant.Stock, variant.LowStockThreshold, variant.StockStatus))
                    .ToList();
                var (sledi, broy) = StockAvailability.BroykaNaProdukta(fakti);

                return new ProduktDanni(
                    red.Id,
                    red.Name,
                    red.Sku,
                    red.Snimka,
                    red.Status == ProductStatus.Trashed,
                    red.CategoryId,
                    red.Kategorii,
                    red.Variacii,
                    broy,
                    sledi,
                    red.EChlen,
                    fakti);
            });
    }

    /// <summary>
    /// Подредбата. При равенство — по име, после по ключ, за да е една и съща
    /// между две страници. Празен код и „Не се следи“ са винаги последни, в
    /// двете посоки: те не са най-малкото, а липса.
    /// </summary>
    public static List<ProductSalesRow> Podredi(List<ProductSalesRow> redove, string pole, bool nizhodyashto)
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

        podredeni.Sort((a, b) => sravnenie(a.Red, b.Red));

        return podredeni;
    }
}
