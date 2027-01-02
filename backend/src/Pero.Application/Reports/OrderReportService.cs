using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Поръчки“ (задача „Анализи → четири справки“, Етап 3).
///
/// **Същите редове като в „Продукти“** (`ReportOrderLines`): чистото на
/// поръчката е сборът на чистото на редовете ѝ, затова „Поръчки“ и „Чисти
/// продажби“ са едно и също число на двете страници. Тук редовете само се
/// групират по поръчка.
///
/// **Тип на клиента към деня на поръчката** (решение 1): коя поред е поръчката
/// за имейла си сред поръчките по правилото на Р234 (без отказаните и
/// кошчето, с върнатите). Историята е и преди периода, и преди сравнението —
/// отделна заявка само с ид, имейл и момент, не поръчка по поръчка.
///
/// **Броят SQL заявки е постоянен:** редовете на поръчките, номерата и кодовете
/// им и историята на клиентите им — три, при „От началото“ и първата поръчка.
/// Името, имейлът и телефонът не излизат от услугата (решение 9).
/// </summary>
public class OrderReportService : IOrderReportService
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public OrderReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<OrderReportSummary>> SummaryAsync(
        OrderReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var izbor = await IzborAsync(query, cancellationToken);

        if (izbor.Greshka is { } greshka)
        {
            return Result<OrderReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var porachki = await PorachkiAsync(izbor, sasSravnenie: true, cancellationToken);
        var period = izbor.Selection.Period;
        var grupa = ReportGroups.Izberi(period.Dni, query.Group);
        var sega = porachki.Where(porachka => porachka.VPerioda).ToList();
        var predi = izbor.Selection.Comparison is not null
            ? porachki.Where(porachka => porachka.VSravnenieto).ToList()
            : null;

        var kartaSega = Saberi(sega);
        var kartaPredi = predi is null ? (Sumi?)null : Saberi(predi);

        ReportCard Sredna(Func<Sumi, Sredna> smetka) =>
            kartaPredi is { } p
                ? Karta(ReportAverage.Karta(smetka(kartaSega), smetka(p)))
                : ReportCard.BezSravnenie(smetka(kartaSega).Pokazana);

        return Result<OrderReportSummary>.Success(new OrderReportSummary(
            izbor.Selection.Today,
            new ReportRange(period.Ot, period.Do),
            izbor.Selection.Comparison is { } s ? new ReportRange(s.Ot, s.Do) : null,
            grupa,
            ReportGroups.Razresheni(period.Dni),
            new OrderReportCards(
                ReportCard.Of(kartaSega.Porachki, kartaPredi?.Porachki),
                ReportCard.Of(kartaSega.Chisto, kartaPredi?.Chisto),
                Sredna(sbor => sbor.SrednaStoynost),
                Sredna(sbor => sbor.SrednoBroyki)),
            Tochki(period, grupa, sega),
            izbor.Selection.Comparison is { } zaTochki && predi is not null ? Tochki(zaTochki, grupa, predi) : []));
    }

    public async Task<Result<OrderReportPage>> ListAsync(
        OrderReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<OrderReportPage>.Failure(greshka.Code, greshka.Text);
        }

        return Result<OrderReportPage>.Success(new OrderReportPage(
            ReportTablePage.Stranica(tablica.Redove, query.Page, query.PageSize),
            tablica.Redove.Count,
            query.Page,
            query.PageSize,
            tablica.Sbor));
    }

    public async Task<Result<OrderReportAll>> AllAsync(
        OrderReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<OrderReportAll>.Failure(greshka.Code, greshka.Text);
        }

        return Result<OrderReportAll>.Success(new OrderReportAll(
            new ReportRange(tablica.Period.Ot, tablica.Period.Do),
            tablica.Redove,
            tablica.Sbor,
            tablica.Pokazvane));
    }

    // --- Изборът ---------------------------------------------------------------------

    private sealed record Izbor(ReportSelection Selection, string Pokazvane, ReportError? Greshka);

    /// <summary>Периодът и сравнението са общите (`ReportSelection`); тук е само „Показване“.</summary>
    private async Task<Izbor> IzborAsync(OrderReportQuery query, CancellationToken cancellationToken)
    {
        var izbor = await ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);
        var pokazvane = string.IsNullOrWhiteSpace(query.Show) ? OrderReportShow.All : query.Show;

        if (izbor.Error is { } greshka)
        {
            return new Izbor(izbor, pokazvane, greshka);
        }

        if (!OrderReportShow.Vsichki.Contains(pokazvane, StringComparer.Ordinal))
        {
            return new Izbor(izbor, pokazvane, new ReportError(
                "report.unknown_show",
                "Непознат филтър. Възможните са: „all“ (всички поръчки), „coupon“ (с код за отстъпка), " +
                "„new“ (нови клиенти), „returning“ (връщащи се клиенти), „regular“ (редовни клиенти)."));
        }

        return new Izbor(izbor, pokazvane, null);
    }

    // --- Поръчките ---------------------------------------------------------------------

    /// <summary>Поръчка, вече сметната от редовете си и с типа на клиента.</summary>
    /// <param name="Klient">Имейлът — само за броя различни клиенти; не излиза.</param>
    /// <param name="KlyuchNaKoda">Купонът, а без него — текстът, с главни (решение 7); `null` без код.</param>
    private sealed record Porachka(
        Guid OrderId,
        DateTimeOffset Moment,
        string Number,
        string Tip,
        string Klient,
        string? CouponCode,
        string? KlyuchNaKoda,
        int Broyki,
        decimal Chisto,
        IReadOnlyList<ReportOrderLine> Redove,
        bool VPerioda,
        bool VSravnenieto);

    /// <summary>
    /// Трите заявки: редовете (с разпределената отстъпка), номерата и кодовете
    /// на поръчките, историята на клиентите им. Типът се смята в паметта, после
    /// се филтрира по „Показване“.
    /// </summary>
    private async Task<List<Porachka>> PorachkiAsync(Izbor izbor, bool sasSravnenie, CancellationToken cancellationToken)
    {
        var period = izbor.Selection.Period;
        var sravnenie = sasSravnenie ? izbor.Selection.Comparison : null;
        var uslovie = izbor.Pokazvane == OrderReportShow.Coupon ? CouponReport.SKod : null;

        var redove = await ReportOrderLines.ProchetiAsync(
            _context,
            period,
            sravnenie,
            ReportLineFilter.Vsichki,
            uslovie,
            cancellationToken);

        var vIzbora = ReportOrderLines.Porachki(_context, period, sravnenie, uslovie);

        var glavi = await vIzbora
            .Select(porachka => new { porachka.Id, porachka.Number, porachka.CouponId, porachka.CouponCode })
            .ToDictionaryAsync(porachka => porachka.Id, cancellationToken);

        // Историята: всички поръчки на тези клиенти преди края на периода и на
        // сравнението, по правилото на Р234. Имейлът се сравнява в базата по
        // нейната сортировка (без значение на главни и малки), а в паметта —
        // от `CustomerOrderRank`.
        var kray = ReportSelection.UtcBounds(period).To;

        if (sravnenie is { } s && ReportSelection.UtcBounds(s).To > kray)
        {
            kray = ReportSelection.UtcBounds(s).To;
        }

        var istoriya = await _context.Orders
            .AsNoTracking()
            .Where(RevenueOrders.ZaPrihodi)
            .Where(porachka => porachka.CreatedAt < kray && vIzbora.Any(nasha => nasha.Email == porachka.Email))
            .Select(porachka => new { porachka.Id, porachka.Email, porachka.CreatedAt })
            .ToListAsync(cancellationToken);

        var nomera = CustomerOrderRank.Poredni(
            istoriya.Select(porachka => new CustomerOrder(porachka.Id, porachka.Email, porachka.CreatedAt)));
        var imeyli = istoriya.ToDictionary(porachka => porachka.Id, porachka => porachka.Email.Trim());

        var porachki = new List<Porachka>();

        foreach (var negovi in redove.GroupBy(red => red.OrderId))
        {
            if (!glavi.TryGetValue(negovi.Key, out var glava))
            {
                continue;
            }

            var spisak = negovi.ToList();
            var parvi = spisak[0];

            porachki.Add(new Porachka(
                negovi.Key,
                parvi.Moment,
                glava.Number,
                CustomerOrderRank.Vid(nomera.GetValueOrDefault(negovi.Key, 1)),
                imeyli.GetValueOrDefault(negovi.Key, string.Empty),
                CouponReport.Tekst(glava.CouponCode),
                CouponReport.Klyuch(glava.CouponId, glava.CouponCode),
                spisak.Sum(red => red.Broyki),
                spisak.Sum(red => red.Chisto),
                spisak,
                parvi.VPerioda,
                parvi.VSravnenieto));
        }

        var tip = izbor.Pokazvane switch
        {
            OrderReportShow.New => CustomerCategory.New,
            OrderReportShow.Returning => CustomerCategory.Returning,
            OrderReportShow.Regular => CustomerCategory.Regular,
            _ => null,
        };

        return tip is null ? porachki : porachki.Where(porachka => porachka.Tip == tip).ToList();
    }

    // --- Картите и точките -------------------------------------------------------------

    /// <summary>Сборът на поръчки — и за картата, и за всяка точка.</summary>
    private readonly record struct Sumi(int Porachki, int Broyki, decimal Chisto)
    {
        public Sredna SrednaStoynost => ReportAverage.Smetni(Chisto, Porachki, ReportAverage.ZnaciZaPari);

        public Sredna SrednoBroyki => ReportAverage.Smetni(Broyki, Porachki, ReportAverage.ZnaciZaBroyki);
    }

    private static Sumi Saberi(IReadOnlyCollection<Porachka> porachki) =>
        new(porachki.Count, porachki.Sum(porachka => porachka.Broyki), porachki.Sum(porachka => porachka.Chisto));

    private static ReportCard Karta(SrednaKarta karta) =>
        new(karta.Sega, karta.Predi, karta.Trend.Vid, karta.Trend.Procent);

    /// <summary>
    /// Точките — общото обхождане на кофите (`ReportPoints.Kofi`). Средните са на
    /// самата кофа: сборът ѝ, делен на поръчките ѝ, не средно от дните.
    /// </summary>
    private static List<OrderReportPointDto> Tochki(Period period, string grupa, IEnumerable<Porachka> porachki) =>
        ReportPoints.Kofi(
                period,
                grupa,
                porachki,
                porachka => porachka.Moment,
                (ot, doKoga, chas, vKofata) =>
                {
                    var sbor = Saberi(vKofata);

                    return new OrderReportPointDto(
                        ot,
                        doKoga,
                        chas,
                        sbor.Porachki,
                        sbor.Broyki,
                        sbor.Chisto,
                        sbor.SrednaStoynost.Pokazana,
                        sbor.SrednoBroyki.Pokazana);
                })
            .ToList();

    // --- Таблицата ---------------------------------------------------------------------

    private sealed record Tablica(
        Period Period,
        List<OrderReportRow> Redove,
        OrderReportTotals Sbor,
        string Pokazvane,
        ReportError? Greshka);

    private async Task<Tablica> TablicaAsync(OrderReportQuery query, CancellationToken cancellationToken)
    {
        var izbor = await IzborAsync(query, cancellationToken);
        var prazno = new OrderReportTotals(0, 0, 0, 0, 0, 0m);

        if (izbor.Greshka is { } greshka)
        {
            return new Tablica(default, [], prazno, izbor.Pokazvane, greshka);
        }

        var (pole, nepoznato) = ReportTablePage.Pole(query.Sort, OrderReportSortFields.Date, OrderReportSortFields.Vsichki);

        if (nepoznato is not null)
        {
            return new Tablica(default, [], prazno, izbor.Pokazvane, nepoznato);
        }

        var porachki = await PorachkiAsync(izbor, sasSravnenie: false, cancellationToken);
        var redove = Podredi(porachki, pole, query.Desc)
            .Select(porachka => new OrderReportRow(
                porachka.OrderId,
                ShopTime.DateOf(porachka.Moment),
                porachka.Number,
                porachka.Tip,
                OrderProducts.Saberi(porachka.Redove.Select(red => new OrderProductLine(red.Klyuch, red.Ime, red.Broyki, red.Chisto)))
                    .Select(produkt => new OrderReportProduct(produkt.Ime, produkt.Broyki))
                    .ToList(),
                porachka.Broyki,
                porachka.CouponCode,
                porachka.Chisto))
            .ToList();

        var sbor = new OrderReportTotals(
            porachki.Count,
            porachki.Select(porachka => porachka.Klient).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            porachki.SelectMany(porachka => porachka.Redove).Select(red => red.Klyuch).Distinct(StringComparer.Ordinal).Count(),
            porachki.Sum(porachka => porachka.Broyki),
            porachki.Select(porachka => porachka.KlyuchNaKoda).OfType<string>().Distinct(StringComparer.Ordinal).Count(),
            porachki.Sum(porachka => porachka.Chisto));

        return new Tablica(izbor.Selection.Period, redove, sbor, izbor.Pokazvane, null);
    }

    /// <summary>
    /// Подредбата. „Дата“ е българският ден; при равенство по-новата поръчка е
    /// първа, после по-големият номер — в двете посоки, за да е една и съща
    /// между две страници и два файла.
    /// </summary>
    private static List<Porachka> Podredi(List<Porachka> porachki, string pole, bool nizhodyashto)
    {
        static int PoNovost(Porachka a, Porachka b)
        {
            var moment = b.Moment.CompareTo(a.Moment);

            return moment != 0 ? moment : string.CompareOrdinal(b.Number, a.Number);
        }

        int Posoka(int rezultat) => nizhodyashto ? -rezultat : rezultat;

        Comparison<Porachka> sravnenie = pole switch
        {
            OrderReportSortFields.Items => (a, b) => Posoka(a.Broyki.CompareTo(b.Broyki)) is var r and not 0 ? r : PoNovost(a, b),
            OrderReportSortFields.Net => (a, b) => Posoka(a.Chisto.CompareTo(b.Chisto)) is var r and not 0 ? r : PoNovost(a, b),
            _ => (a, b) => Posoka(ShopTime.DateOf(a.Moment).CompareTo(ShopTime.DateOf(b.Moment))) is var r and not 0
                ? r
                : PoNovost(a, b),
        };

        var podredeni = porachki.ToList();

        podredeni.Sort(sravnenie);

        return podredeni;
    }
}
