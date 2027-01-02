using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Reports;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Taxes;

namespace Pero.Application.Taxes;

/// <summary>ДДС: регистрацията и записаната ставка (десетична дроб, Р324).</summary>
public record TaxVatView(bool Registered, decimal Rate);

/// <summary>Една данъчна година; `IsDefault` — без свой запис (Р323).</summary>
public record TaxYearView(int Year, string LegalForm, decimal ProfitRate, decimal DividendRate, bool IsDefault);

/// <summary>„От 1 000,00 € печалба“ по правилата на годината — сметнато на сървъра.</summary>
public record TaxExampleView(int Year, decimal Profit, decimal ProfitTax, decimal DividendTax, decimal Left);

public record TaxSettingsView(TaxVatView Vat, IReadOnlyList<TaxYearView> Years, TaxExampleView Example);

/// <param name="Rate">`null` не пипа записаната ставка — само регистрацията се сменя.</param>
public record TaxVatRequest(bool Registered, decimal? Rate);

/// <param name="ProfitRate">Липсващата е грешка, не нула (както Р239).</param>
/// <param name="DividendRate">При ЕТ не се пита — пази се 0; при фирма липсващата е грешка.</param>
public record TaxYearRequest(string? LegalForm, decimal? ProfitRate, decimal? DividendRate);

public interface ITaxService
{
    Task<TaxSettingsView> SettingsAsync(CancellationToken cancellationToken = default);

    Task<Result<TaxSettingsView>> SetVatAsync(TaxVatRequest request, CancellationToken cancellationToken = default);

    Task<Result<TaxSettingsView>> SetYearAsync(int year, TaxYearRequest request, CancellationToken cancellationToken = default);

    Task<Result<TaxSettingsView>> DeleteYearAsync(int year, CancellationToken cancellationToken = default);
}

/// <summary>
/// „Данъци“ (Р321–Р324): регистрацията по ДДС и данъчните години.
///
/// Логиката е тук, не в контролера: отказите носят кода и полето си до екрана, а
/// всяка промяна оставя ред в дневника с предишната и новата стойност.
/// </summary>
public class TaxService : ITaxService
{
    /// <summary>Сумата на примера на страницата.</summary>
    public const decimal PechalbaZaPrimera = 1000.00m;

    private readonly IPeroDbContext _context;
    private readonly IAuditLog _dnevnik;
    private readonly ICurrentUser _tekusht;
    private readonly IDateTime _chasovnik;

    public TaxService(IPeroDbContext context, IAuditLog dnevnik, ICurrentUser tekusht, IDateTime chasovnik)
    {
        _context = context;
        _dnevnik = dnevnik;
        _tekusht = tekusht;
        _chasovnik = chasovnik;
    }

    public async Task<TaxSettingsView> SettingsAsync(CancellationToken cancellationToken = default)
    {
        var nastroyki = await NastroykiAsync(cancellationToken);
        var zapisi = await _context.TaxYears
            .AsNoTracking()
            .OrderBy(red => red.Year)
            .Select(red => new TaxYearRates(red.Year, red.LegalForm, red.ProfitRate, red.DividendRate, false))
            .ToListAsync(cancellationToken);

        // Годините със запис и текущата: тя е онази, за която собственикът пита,
        // дори още да няма свой ред — тогава с белег „подразбиране“.
        var dnes = ShopTime.DateOf(_chasovnik.Now).Year;
        var godini = zapisi.Select(red => red.Year).Append(dnes).Distinct().Order()
            .Select(godina => TaxYearRules.Za(zapisi, godina))
            .Select(red => new TaxYearView(red.Year, red.LegalForm, red.ProfitRate, red.DividendRate, red.IsDefault))
            .ToList();

        var primer = ProfitTax.ZaGodina(PechalbaZaPrimera, TaxYearRules.Za(zapisi, dnes));

        return new TaxSettingsView(
            new TaxVatView(
                VatBreakdown.Registrirana(nastroyki.GetValueOrDefault(ShopSettingKeys.DdsRegistracia)),
                VatBreakdown.OtNastroyka(nastroyki.GetValueOrDefault(ShopSettingKeys.StavkaDDS))),
            godini,
            new TaxExampleView(
                dnes,
                PechalbaZaPrimera,
                primer.ProfitTax,
                primer.DividendTax,
                PechalbaZaPrimera - primer.ProfitTax - primer.DividendTax));
    }

    public async Task<Result<TaxSettingsView>> SetVatAsync(TaxVatRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Rate is { } nova && !TaxYearRules.ValidnaStavka(nova))
        {
            return Result<TaxSettingsView>.Failure(
                "tax.invalid_rate",
                "Ставката е от 0 до 99,99 %, с до две цифри след запетаята.");
        }

        var nastroyki = await NastroykiAsync(cancellationToken);
        var prediRegistrirana = VatBreakdown.Registrirana(nastroyki.GetValueOrDefault(ShopSettingKeys.DdsRegistracia));
        var prediStavka = VatBreakdown.OtNastroyka(nastroyki.GetValueOrDefault(ShopSettingKeys.StavkaDDS));
        var stavka = request.Rate ?? prediStavka;

        // Регистрираната фирма начислява ДДС: нула при регистрация е грешка, не избор.
        if (request.Registered && stavka <= 0m)
        {
            return Result<TaxSettingsView>.Failure(
                "tax.vat_rate_required",
                "Фирмата е регистрирана по ДДС: въведи ставката, например 20%.");
        }

        var sega = _chasovnik.Now;

        await ZapishiAsync(ShopSettingKeys.DdsRegistracia, VatBreakdown.ZaNastroyka(request.Registered), sega, cancellationToken);
        await ZapishiAsync(ShopSettingKeys.StavkaDDS, stavka.ToString(CultureInfo.InvariantCulture), sega, cancellationToken);

        if (prediRegistrirana != request.Registered || prediStavka != stavka)
        {
            _dnevnik.Add(
                AuditActions.TaxVatChanged,
                "tax",
                "vat",
                new
                {
                    Registered = new { predi = prediRegistrirana, sled = request.Registered },
                    Rate = new { predi = prediStavka, sled = stavka },
                },
                _tekusht.UserId,
                _tekusht.Email);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<TaxSettingsView>.Success(await SettingsAsync(cancellationToken));
    }

    public async Task<Result<TaxSettingsView>> SetYearAsync(
        int year,
        TaxYearRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!TaxYearRules.ValidnaGodina(year))
        {
            return Result<TaxSettingsView>.Failure("tax.invalid_year", "Годината е от 2000 до 2100.");
        }

        if (!LegalForms.Poznat(request.LegalForm))
        {
            return Result<TaxSettingsView>.Failure(
                "tax.unknown_legal_form",
                "Избери вида на фирмата: фирма (ЕООД, ООД, АД) или едноличен търговец (ЕТ).");
        }

        var et = request.LegalForm == LegalForms.Et;

        if (request.ProfitRate is not { } pechalba
            || !TaxYearRules.ValidnaStavka(pechalba)
            || (!et && (request.DividendRate is not { } dividend || !TaxYearRules.ValidnaStavka(dividend)))
            || (et && request.DividendRate is { } dividendEt && !TaxYearRules.ValidnaStavka(dividendEt)))
        {
            return Result<TaxSettingsView>.Failure(
                "tax.invalid_rate",
                "Ставките са от 0 до 99,99%, с до две цифри след запетаята.");
        }

        var zapis = await _context.TaxYears.FirstOrDefaultAsync(red => red.Year == year, cancellationToken);
        var predi = zapis is null ? null : new { zapis.LegalForm, zapis.ProfitRate, zapis.DividendRate };

        if (zapis is null)
        {
            zapis = new TaxYear { Year = year };
            _context.TaxYears.Add(zapis);
        }

        zapis.LegalForm = request.LegalForm!;
        zapis.ProfitRate = pechalba;

        // При ЕТ дивидент няма (Р322): ставката не се пази, за да не изглежда,
        // че се смята.
        zapis.DividendRate = et ? 0m : request.DividendRate!.Value;

        _dnevnik.Add(
            AuditActions.TaxYearChanged,
            "tax_year",
            year.ToString(CultureInfo.InvariantCulture),
            new { predi, sled = new { zapis.LegalForm, zapis.ProfitRate, zapis.DividendRate } },
            _tekusht.UserId,
            _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<TaxSettingsView>.Success(await SettingsAsync(cancellationToken));
    }

    public async Task<Result<TaxSettingsView>> DeleteYearAsync(int year, CancellationToken cancellationToken = default)
    {
        if (!TaxYearRules.ValidnaGodina(year))
        {
            return Result<TaxSettingsView>.Failure("tax.invalid_year", "Годината е от 2000 до 2100.");
        }

        var zapis = await _context.TaxYears.FirstOrDefaultAsync(red => red.Year == year, cancellationToken);

        // Липсващата година вече е „изтрита“: повторното натискане не е грешка.
        if (zapis is not null)
        {
            _context.TaxYears.Remove(zapis);

            _dnevnik.Add(
                AuditActions.TaxYearDeleted,
                "tax_year",
                year.ToString(CultureInfo.InvariantCulture),
                new { predi = new { zapis.LegalForm, zapis.ProfitRate, zapis.DividendRate } },
                _tekusht.UserId,
                _tekusht.Email);

            await _context.SaveChangesAsync(cancellationToken);
        }

        return Result<TaxSettingsView>.Success(await SettingsAsync(cancellationToken));
    }

    private async Task<Dictionary<string, string?>> NastroykiAsync(CancellationToken cancellationToken)
    {
        string[] klyuchove = [ShopSettingKeys.DdsRegistracia, ShopSettingKeys.StavkaDDS];

        return await _context.SiteSettings
            .AsNoTracking()
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);
    }

    private async Task ZapishiAsync(string klyuch, string stoynost, DateTimeOffset sega, CancellationToken cancellationToken)
    {
        var red = await _context.SiteSettings.FirstOrDefaultAsync(nastroyka => nastroyka.Key == klyuch, cancellationToken);

        if (red is null)
        {
            _context.SiteSettings.Add(new SiteSetting { Key = klyuch, Value = stoynost, UpdatedAt = sega });
        }
        else if (red.Value != stoynost)
        {
            red.Value = stoynost;
            red.UpdatedAt = sega;
        }
    }
}
