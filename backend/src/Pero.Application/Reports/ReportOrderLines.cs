using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>Ред от поръчка след разпределянето на отстъпката, вече във филтъра.</summary>
/// <param name="Moment">Кога е поръчката (UTC).</param>
/// <param name="Ime">Името от поръчката (Р122), не днешното.</param>
/// <param name="Chisto">Чистата стойност на реда (`NetLines`): без ДДС, след отстъпката.</param>
/// <param name="VPerioda">
/// Белезите са два, не „или-или“: „Персонален“ над 365 дни с „Предходна
/// година“ се застъпва с периода, и ред от застъпа е и в двете.
/// </param>
internal sealed record ReportOrderLine(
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
    /// <summary>Ключът на продукта — един за всички справки (<see cref="ReportOrderLines.Klyuch"/>).</summary>
    public string Klyuch => ReportOrderLines.Klyuch(ProductId, Ime, Sku);
}

/// <summary>
/// Кои редове влизат в справката: всички, изброените продукти или продуктите
/// от подзаявка. Празният списък значи „никой“, не „всички“: изборът, от който
/// не е останало нищо, дава празна справка.
/// </summary>
internal sealed class ReportLineFilter
{
    private ReportLineFilter(IReadOnlyCollection<Guid>? idta, IQueryable<Guid>? podzayavka)
    {
        Idta = idta;
        Podzayavka = podzayavka;
    }

    /// <summary>Без филтър: всички редове на поръчките.</summary>
    public static ReportLineFilter Vsichki { get; } = new(null, null);

    /// <summary>Само продуктите с тези ид-та — и изтрити, щом са в поръчките.</summary>
    public static ReportLineFilter Produkti(IReadOnlyCollection<Guid> idta) => new(idta, null);

    /// <summary>
    /// Само продуктите от подзаявката. Подзаявка, не списък — търсене „а“ може
    /// да хване стотици продукта.
    /// </summary>
    public static ReportLineFilter OtPodzayavka(IQueryable<Guid> idta) => new(null, idta);

    public IReadOnlyCollection<Guid>? Idta { get; }

    public IQueryable<Guid>? Podzayavka { get; }
}

/// <summary>
/// Редовете на поръчките с разпределената отстъпка — общото четене на
/// справките в „Анализи“ (задача „Анализи → четири справки“, Етап 1).
///
/// **Първо се разпределя, после се филтрира.** Четат се ВСИЧКИ редове на
/// поръчките, в които има ред от филтъра, отстъпката на всяка поръчка се
/// разпределя по всичките ѝ редове (`NetLines`) и чак тогава редовете извън
/// филтъра се махат. Обратният ред би стоварил отстъпката на цялата поръчка
/// върху единствения прочетен ред. Правилото е тук, а не в справката, за да
/// не може нова справка да го обърне.
///
/// **Една заявка** за периода и сравнението заедно.
/// </summary>
internal static class ReportOrderLines
{
    /// <summary>
    /// Ключът на продукта в справките: ид-то, а ред без продукт — по име и код.
    /// Един за всички справки, за да е един и същ ред навсякъде.
    /// </summary>
    public static string Klyuch(Guid? productId, string ime, string? sku) =>
        productId?.ToString() ?? $"n:{ime}\u001f{sku}";

    /// <summary>
    /// Поръчките, чиито редове се четат: `RevenueOrders.ZaZayavka`, в периода
    /// или в сравнението, с допълнителното условие. Справка, която иска и
    /// полета на самите поръчки, ги чете от същото условие.
    /// </summary>
    public static IQueryable<Order> Porachki(
        IPeroDbContext context,
        Period period,
        Period? sravnenie,
        Expression<Func<Order, bool>>? porachkite)
    {
        var porachki = ReportSelection.VPeriodaIliSravnenieto(
            context.Orders.AsNoTracking().Where(RevenueOrders.ZaZayavka),
            period,
            sravnenie);

        return porachkite is null ? porachki : porachki.Where(porachkite);
    }

    /// <param name="sravnenie">`null`: без сравнение — условието чете само периода.</param>
    /// <param name="porachkite">Още условие за поръчките, освен `RevenueOrders.ZaZayavka`.</param>
    public static async Task<List<ReportOrderLine>> ProchetiAsync(
        IPeroDbContext context,
        Period period,
        Period? sravnenie,
        ReportLineFilter filtar,
        Expression<Func<Order, bool>>? porachkite,
        CancellationToken cancellationToken)
    {
        var imaSravnenie = sravnenie is not null;
        var (ot1, do1) = ReportSelection.UtcBounds(period);
        var (ot2, do2) = sravnenie is { } s ? ReportSelection.UtcBounds(s) : (ot1, do1);

        var porachki = Porachki(context, period, sravnenie, porachkite);

        var idta = filtar.Idta?.ToList();
        var imaPodzayavka = filtar.Podzayavka is not null;

        // Без подзаявка условието в проекцията пак е подзаявка — празна. Така
        // заявката е една и съща по форма, а белегът е просто „не“.
        var podzayavka = filtar.Podzayavka
            ?? context.Products.Where(produkt => false).Select(produkt => produkt.Id);

        if (idta is not null)
        {
            porachki = porachki.Where(porachka => porachka.Items.Any(red =>
                red.ProductId != null && idta.Contains(red.ProductId.Value)));
        }
        else if (imaPodzayavka)
        {
            porachki = porachki.Where(porachka => porachka.Items.Any(red =>
                podzayavka.Any(id => id == red.ProductId)));
        }

        var procheteni = await context.OrderItems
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
                VPodzayavkata = imaPodzayavka && podzayavka.Any(id => id == red.ProductId),
            })
            .ToListAsync(cancellationToken);

        var idtaVPametta = idta?.ToHashSet();
        var izhod = new List<ReportOrderLine>(procheteni.Count);

        foreach (var porachka in procheteni.GroupBy(red => red.OrderId))
        {
            var negovi = porachka.ToList();
            var chisti = NetLines.Smetni(
                    negovi[0].Otstapka,
                    negovi.Select(red => new NetLineInput(red.Id, red.LineTotal, red.VatRate)).ToList())
                .ToDictionary(red => red.Id, red => red.Chisto);

            foreach (var red in negovi)
            {
                var vFiltara = idtaVPametta is not null
                    ? red.ProductId is { } produkt && idtaVPametta.Contains(produkt)
                    : !imaPodzayavka || red.VPodzayavkata;

                if (!vFiltara)
                {
                    continue;
                }

                izhod.Add(new ReportOrderLine(
                    red.Moment,
                    red.OrderId,
                    red.ProductId,
                    red.ProductName,
                    red.Sku,
                    red.ImageMediaAssetId,
                    red.Quantity,
                    chisti[red.Id],
                    red.Moment >= ot1 && red.Moment < do1,
                    imaSravnenie && red.Moment >= ot2 && red.Moment < do2));
            }
        }

        return izhod;
    }
}
