using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>
/// „Анализи → Кодове за отстъпка“ (задача „Анализи → четири справки“, 4.3,
/// решения 7 и 8).
///
/// **Същото четене като „Приходи“** (`ReportRevenueOrders`): поръчките по
/// `RevenueOrders.ZaPrihodi` — без отказаните и кошчето, С ВЪРНАТИТЕ —
/// разделени с `RevenueSplit`. „Намаление“ е `RevenueSplit.Coupons`, тоест
/// без ДДС — същото число като „Отстъпки от купони“ в „Приходи“; не
/// `Order.Discount` и не `CouponRedemptions.Amount`, които са с ДДС. „Поръчки“
/// е без върнатите — те са в „Върнати“.
///
/// **По купона, а без него — по текста** (решение 7): преименуваният код е един
/// ред с днешното си име; текстът се сравнява без значение на главни и малки.
///
/// Заявките: поръчките с код, купоните в резултата с броя на всичките им
/// употреби, а при избран текст — има ли поръчки с него.
/// </summary>
public class CouponReportService : ICouponReportService
{
    private static readonly CompareInfo Balgarski = CultureInfo.GetCultureInfo("bg-BG").CompareInfo;

    private readonly IPeroDbContext _context;
    private readonly IDateTime _chasovnik;

    public CouponReportService(IPeroDbContext context, IDateTime chasovnik)
    {
        _context = context;
        _chasovnik = chasovnik;
    }

    public async Task<Result<CouponReportSummary>> SummaryAsync(
        CouponReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var smetka = await SmetkaAsync(query, sasSravnenie: true, cancellationToken);

        if (smetka.Greshka is { } greshka)
        {
            return Result<CouponReportSummary>.Failure(greshka.Code, greshka.Text);
        }

        var period = smetka.Selection.Period;
        var grupa = ReportGroups.Izberi(period.Dni, query.Group);
        var vPerioda = smetka.Porachki.Where(porachka => porachka.VPerioda).ToList();
        var vSravnenieto = smetka.Porachki.Where(porachka => porachka.VSravnenieto).ToList();
        var imaSravnenie = smetka.Selection.Comparison is not null;

        var seriya = smetka.Izbrani.Count is >= 2 and <= ReportLimits.MaksIzbrani
            ? smetka.Izbrani
                .Select(klyuch =>
                {
                    var negovi = vPerioda.Where(porachka => porachka.Klyuch == klyuch).ToList();

                    return new CouponReportSeries(
                        klyuch,
                        smetka.Kod(klyuch),
                        negovi.Sum(porachka => porachka.Red.Red.Sumi.Orders),
                        negovi.Count(porachka => porachka.Red.Varnata),
                        negovi.Sum(porachka => porachka.Red.Red.Sumi.Coupons),
                        Tochki(period, grupa, negovi));
                })
                .ToList()
            : [];

        return Result<CouponReportSummary>.Success(new CouponReportSummary(
            smetka.Selection.Today,
            new ReportRange(period.Ot, period.Do),
            smetka.Selection.Comparison is { } s ? new ReportRange(s.Ot, s.Do) : null,
            grupa,
            ReportGroups.Razresheni(period.Dni),
            new CouponReportCards(
                ReportCard.Of(vPerioda.Sum(porachka => porachka.Red.Red.Sumi.Orders), imaSravnenie ? vSravnenieto.Sum(porachka => porachka.Red.Red.Sumi.Orders) : null),
                ReportCard.Of(vPerioda.Sum(porachka => porachka.Red.Red.Sumi.Coupons), imaSravnenie ? vSravnenieto.Sum(porachka => porachka.Red.Red.Sumi.Coupons) : null)),
            Tochki(period, grupa, vPerioda),
            smetka.Selection.Comparison is { } zaTochki ? Tochki(zaTochki, grupa, vSravnenieto) : [],
            seriya));
    }

    public async Task<Result<CouponReportPage>> ListAsync(
        CouponReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<CouponReportPage>.Failure(greshka.Code, greshka.Text);
        }

        return Result<CouponReportPage>.Success(new CouponReportPage(
            ReportTablePage.Stranica(tablica.Redove, query.Page, query.PageSize),
            tablica.Redove.Count,
            query.Page,
            query.PageSize,
            tablica.Sbor));
    }

    public async Task<Result<CouponReportAll>> AllAsync(
        CouponReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var tablica = await TablicaAsync(query, cancellationToken);

        if (tablica.Greshka is { } greshka)
        {
            return Result<CouponReportAll>.Failure(greshka.Code, greshka.Text);
        }

        return Result<CouponReportAll>.Success(new CouponReportAll(
            new ReportRange(tablica.Smetka.Selection.Period.Ot, tablica.Smetka.Selection.Period.Do),
            tablica.Redove,
            tablica.Sbor,
            tablica.Smetka.Izbrani.Count,
            tablica.Smetka.Tarsene));
    }

    // --- Сметката -----------------------------------------------------------------------

    /// <summary>Поръчка с код и ключът на кода ѝ.</summary>
    private sealed record Porachka(ReportRevenueOrder Red, string Klyuch, string Tekst, bool VPerioda, bool VSravnenieto);

    /// <summary>Купонът, както е днес — за вида, валидността и състоянието.</summary>
    private sealed record Kupon(
        Guid Id,
        string Code,
        string? Name,
        string Kind,
        decimal Value,
        DateTimeOffset? ValidFrom,
        DateTimeOffset? ValidTo,
        bool IsActive,
        int MaxRedemptions,
        int Upotrebi);

    /// <param name="Pokazani">Ключовете на показаните редове, в реда на избора.</param>
    /// <param name="Porachki">Поръчките за картите и точките — на избраните или намерените, в двата периода.</param>
    private sealed record Smetka(
        ReportSelection Selection,
        IReadOnlyList<string> Izbrani,
        string? Tarsene,
        IReadOnlyList<string> Pokazani,
        List<Porachka> Porachki,
        IReadOnlyDictionary<Guid, Kupon> Kuponi,
        Func<string, string> Kod,
        ReportError? Greshka);

    private async Task<Smetka> SmetkaAsync(CouponReportQuery query, bool sasSravnenie, CancellationToken cancellationToken)
    {
        var selection = await ReportSelection.ResolveAsync(
            _context,
            query.Preset,
            query.From,
            query.To,
            query.Compare,
            ShopTime.DateOf(_chasovnik.Now),
            cancellationToken);
        var klyuchove = (query.Keys ?? []).Where(klyuch => !string.IsNullOrWhiteSpace(klyuch)).Distinct(StringComparer.Ordinal).ToList();

        Smetka Otkaz(ReportError greshka) =>
            new(selection, [], null, [], [], new Dictionary<Guid, Kupon>(), klyuch => klyuch, greshka);

        if (selection.Error is { } greshka)
        {
            return Otkaz(greshka);
        }

        if (klyuchove.Count > ReportLimits.MaksIzbrani)
        {
            return Otkaz(new ReportError("report.too_many_coupons", $"Сравняват се до {ReportLimits.MaksIzbrani} кода."));
        }

        var prochetenite = await ReportRevenueOrders.ProchetiAsync(
            _context,
            selection.Period,
            sasSravnenie ? selection.Comparison : null,
            CouponReport.SKod,
            cancellationToken);

        var porachki = prochetenite
            .Select(porachka =>
            {
                // `CouponReport.SKod` в заявката пуска само поръчки, които имат ключ.
                var tekst = CouponReport.Tekst(porachka.CouponCode) ?? string.Empty;
                var klyuch = CouponReport.Klyuch(porachka.CouponId, porachka.CouponCode)!;

                return new Porachka(porachka, klyuch, tekst, porachka.VPerioda, porachka.VSravnenieto);
            })
            .ToList();

        // Избраните купони (и с нули) плюс тези с поръчки: днешният им запис и
        // броят на ВСИЧКИ употреби — „Изчерпан“ не гледа само периода.
        var izbraniKuponi = klyuchove
            .Where(klyuch => klyuch.StartsWith(CouponReport.PredstavkaKupon, StringComparison.Ordinal))
            .Select(klyuch => Guid.TryParse(klyuch[CouponReport.PredstavkaKupon.Length..], out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .ToList();
        var kuponiIdta = porachki
            .Select(porachka => porachka.Red.CouponId)
            .OfType<Guid>()
            .Concat(izbraniKuponi)
            .Distinct()
            .ToList();

        // Заявката тръгва и без купони: броят заявки не зависи от данните.
        var kuponi = await _context.Coupons
            .AsNoTracking()
            .Where(kupon => kuponiIdta.Contains(kupon.Id))
            .Select(kupon => new Kupon(
                kupon.Id,
                kupon.Code,
                kupon.Name,
                kupon.Kind,
                kupon.Value,
                kupon.ValidFrom,
                kupon.ValidTo,
                kupon.IsActive,
                kupon.MaxRedemptions,
                _context.CouponRedemptions.Count(upotreba => upotreba.CouponId == kupon.Id)))
            .ToDictionaryAsync(kupon => kupon.Id, cancellationToken);

        // Избран текст съществува, щом има поръчка с него (по правилото на „Приходи“).
        var izbraniTekstove = klyuchove
            .Where(klyuch => klyuch.StartsWith(CouponReport.PredstavkaTekst, StringComparison.Ordinal))
            .Select(klyuch => klyuch[CouponReport.PredstavkaTekst.Length..])
            .ToList();
        var sashtestvuvashtiTekstove = new HashSet<string>(StringComparer.Ordinal);

        if (izbraniTekstove.Count > 0)
        {
            var namereni = await _context.Orders
                .AsNoTracking()
                .Where(RevenueOrders.ZaPrihodi)
                .Where(porachka => porachka.CouponId == null && porachka.CouponCode != null && izbraniTekstove.Contains(porachka.CouponCode))
                .Select(porachka => porachka.CouponCode!)
                .Distinct()
                .ToListAsync(cancellationToken);

            sashtestvuvashtiTekstove.UnionWith(namereni.Select(kod => CouponReport.Klyuch(null, kod)).OfType<string>());
        }

        // Кодът на реда: днешният на купона; без запис — текстът от последната поръчка.
        var tekstove = porachki
            .GroupBy(porachka => porachka.Klyuch, StringComparer.Ordinal)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa.OrderByDescending(porachka => porachka.Red.Red.Moment).First().Tekst,
                StringComparer.Ordinal);

        string Kod(string klyuch)
        {
            if (klyuch.StartsWith(CouponReport.PredstavkaKupon, StringComparison.Ordinal)
                && Guid.TryParse(klyuch[CouponReport.PredstavkaKupon.Length..], out var id)
                && kuponi.TryGetValue(id, out var kupon))
            {
                return kupon.Code;
            }

            return tekstove.TryGetValue(klyuch, out var tekst) ? tekst : klyuch[CouponReport.PredstavkaTekst.Length..];
        }

        // Показаните редове: избраните, които съществуват; иначе намерените по
        // кода и вътрешното име с поръчки в периода; иначе всички с поръчки в
        // периода. Картите и точките са за същия избор в двата периода: без
        // филтър — всички кодове (и SPR5 само от сравнението), с филтър —
        // избраните или всички намерени.
        var sPorachki = porachki.Where(porachka => porachka.VPerioda).Select(porachka => porachka.Klyuch).Distinct(StringComparer.Ordinal).ToList();
        var vsichkiKlyuchove = porachki.Select(porachka => porachka.Klyuch).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<string> pokazani;
        Func<string, bool> vKartite;
        string? tarsene = null;

        bool EKupon(string klyuch, out Guid id) =>
            Guid.TryParse(klyuch.StartsWith(CouponReport.PredstavkaKupon, StringComparison.Ordinal) ? klyuch[CouponReport.PredstavkaKupon.Length..] : string.Empty, out id);

        if (klyuchove.Count > 0)
        {
            pokazani = klyuchove
                .Where(klyuch => vsichkiKlyuchove.Contains(klyuch)
                    || (EKupon(klyuch, out var id) && kuponi.ContainsKey(id))
                    || sashtestvuvashtiTekstove.Contains(klyuch))
                .ToList();
            var izbrani = pokazani.ToHashSet(StringComparer.Ordinal);
            vKartite = izbrani.Contains;
        }
        else if (!string.IsNullOrWhiteSpace(query.Q))
        {
            tarsene = query.Q.Trim();
            var duma = tarsene;

            bool Nameren(string klyuch) =>
                Balgarski.IndexOf(Kod(klyuch), duma, CompareOptions.IgnoreCase) >= 0
                || (EKupon(klyuch, out var id)
                    && kuponi.TryGetValue(id, out var kupon)
                    && kupon.Name is { } ime
                    && Balgarski.IndexOf(ime, duma, CompareOptions.IgnoreCase) >= 0);

            pokazani = sPorachki.Where(Nameren).ToList();
            var namereni = vsichkiKlyuchove.Where(Nameren).ToHashSet(StringComparer.Ordinal);
            vKartite = namereni.Contains;
        }
        else
        {
            pokazani = sPorachki;
            vKartite = _ => true;
        }

        return new Smetka(
            selection,
            klyuchove.Count > 0 ? pokazani : [],
            tarsene,
            pokazani,
            porachki.Where(porachka => vKartite(porachka.Klyuch)).ToList(),
            kuponi,
            Kod,
            null);
    }

    private static List<CouponReportPointDto> Tochki(Period period, string grupa, IEnumerable<Porachka> porachki) =>
        ReportPoints.Kofi(
                period,
                grupa,
                porachki,
                porachka => porachka.Red.Red.Moment,
                (ot, doKoga, chas, vKofata) => new CouponReportPointDto(
                    ot,
                    doKoga,
                    chas,
                    vKofata.Sum(porachka => porachka.Red.Red.Sumi.Orders),
                    vKofata.Count(porachka => porachka.Red.Varnata),
                    vKofata.Sum(porachka => porachka.Red.Red.Sumi.Coupons)))
            .ToList();

    // --- Таблицата ---------------------------------------------------------------------

    private sealed record Tablica(Smetka Smetka, List<CouponReportRow> Redove, CouponReportTotals Sbor, ReportError? Greshka);

    private async Task<Tablica> TablicaAsync(CouponReportQuery query, CancellationToken cancellationToken)
    {
        var (pole, nepoznato) = ReportTablePage.Pole(query.Sort, CouponReportSortFields.Orders, CouponReportSortFields.Vsichki);
        var smetka = await SmetkaAsync(query, sasSravnenie: false, cancellationToken);
        var prazno = new CouponReportTotals(0, 0, 0, 0m);

        if (smetka.Greshka is { } greshka)
        {
            return new Tablica(smetka, [], prazno, greshka);
        }

        if (nepoznato is not null)
        {
            return new Tablica(smetka, [], prazno, nepoznato);
        }

        var dnes = ShopTime.DateOf(_chasovnik.Now);
        var redove = smetka.Pokazani
            .Select(klyuch =>
            {
                var negovi = smetka.Porachki.Where(porachka => porachka.Klyuch == klyuch).ToList();
                var kupon = klyuch.StartsWith(CouponReport.PredstavkaKupon, StringComparison.Ordinal)
                    && Guid.TryParse(klyuch[CouponReport.PredstavkaKupon.Length..], out var id)
                    && smetka.Kuponi.TryGetValue(id, out var nameren)
                        ? nameren
                        : null;

                return new CouponReportRow(
                    klyuch,
                    smetka.Kod(klyuch),
                    kupon?.Name,
                    negovi.Sum(porachka => porachka.Red.Red.Sumi.Orders),
                    negovi.Count(porachka => porachka.Red.Varnata),
                    negovi.Sum(porachka => porachka.Red.Red.Sumi.Coupons),
                    kupon?.Kind,
                    kupon?.Value,
                    kupon?.ValidFrom,
                    kupon?.ValidTo,
                    kupon is null
                        ? null
                        : CouponReport.Sastoyanie(kupon.IsActive, kupon.ValidFrom, kupon.ValidTo, kupon.MaxRedemptions, kupon.Upotrebi, dnes));
            })
            .ToList();

        redove = Podredi(redove, pole, query.Desc);

        return new Tablica(
            smetka,
            redove,
            new CouponReportTotals(
                redove.Count,
                smetka.Porachki.Sum(porachka => porachka.Red.Red.Sumi.Orders),
                smetka.Porachki.Count(porachka => porachka.Red.Varnata),
                smetka.Porachki.Sum(porachka => porachka.Red.Red.Sumi.Coupons)),
            null);
    }

    /// <summary>При равенство — по кода, после по ключа.</summary>
    private static List<CouponReportRow> Podredi(List<CouponReportRow> redove, string pole, bool nizhodyashto)
    {
        static int PoKod(CouponReportRow a, CouponReportRow b)
        {
            var kod = Balgarski.Compare(a.Code, b.Code, CompareOptions.IgnoreCase);

            return kod != 0 ? kod : string.CompareOrdinal(a.Key, b.Key);
        }

        int Posoka(int rezultat) => nizhodyashto ? -rezultat : rezultat;

        Comparison<CouponReportRow> sravnenie = pole switch
        {
            CouponReportSortFields.Returned => (a, b) => Posoka(a.Returned.CompareTo(b.Returned)) is var r and not 0 ? r : PoKod(a, b),
            CouponReportSortFields.Amount => (a, b) => Posoka(a.Amount.CompareTo(b.Amount)) is var r and not 0 ? r : PoKod(a, b),
            CouponReportSortFields.Code => (a, b) => Posoka(PoKod(a, b)),
            _ => (a, b) => Posoka(a.Orders.CompareTo(b.Orders)) is var r and not 0 ? r : PoKod(a, b),
        };

        var podredeni = redove.ToList();

        podredeni.Sort(sravnenie);

        return podredeni;
    }
}
