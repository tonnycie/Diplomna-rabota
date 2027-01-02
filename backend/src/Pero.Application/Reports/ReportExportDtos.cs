using FluentValidation;

namespace Pero.Application.Reports;

/// <summary>Форматите на изтеглянето (4.2).</summary>
public static class ReportExportFormats
{
    public const string Xlsx = "xlsx";
    public const string Csv = "csv";
    public const string Pdf = "pdf";

    public static readonly string[] Vsichki = [Xlsx, Csv, Pdf];
}

/// <summary>
/// Тялото на `POST /api/reports/revenue/export`: параметрите на справката,
/// подредбата, форматът и колоните. POST, защото изтеглянето оставя ред в
/// дневника (както `POST /api/products/export`).
/// </summary>
public class RevenueExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public string? Group { get; init; }

    /// <summary>`date` (по подразбиране) или някоя от осемте колони.</summary>
    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    /// <summary>`xlsx`, `csv` или `pdf`.</summary>
    public string? Format { get; init; }

    /// <summary>Ключовете на колоните. Без тях — всички; първата е винаги вътре.</summary>
    public List<string>? Columns { get; init; }
}

/// <summary>Тялото на `POST /api/reports/products/export`: като таблицата на „Продукти“ плюс формат и колони.</summary>
public class ProductReportExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public List<Guid>? ProductIds { get; init; }

    public string? Q { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public string? Format { get; init; }

    public List<string>? Columns { get; init; }
}

/// <summary>Дължината на търсенето — като в `ProductReportQueryValidator`.</summary>
public class ProductReportExportRequestValidator : AbstractValidator<ProductReportExportRequest>
{
    public ProductReportExportRequestValidator()
    {
        RuleFor(zayavka => zayavka.Q)
            .MaximumLength(ProductReportLimits.MaksTarsene)
            .WithMessage($"Търсенето е до {ProductReportLimits.MaksTarsene} знака.");
    }
}

/// <summary>Готовият файл и колко реда носи (без заглавния и „Общо“).</summary>
public record ReportFile(byte[] Content, string ContentType, string FileName, int Rows);

/// <summary>Тялото на `POST /api/reports/profit/export` — като „Приходи“ (Етап 8).</summary>
public class ProfitExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public string? Group { get; init; }

    /// <summary>`date` (по подразбиране) или някоя от колоните.</summary>
    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    /// <summary>`xlsx`, `csv` или `pdf`.</summary>
    public string? Format { get; init; }

    /// <summary>Ключовете на колоните. Без тях — всички; първата е винаги вътре.</summary>
    public List<string>? Columns { get; init; }
}

/// <summary>Полетата за подредба на „Печалба“ — същото правило като на „Приходи“.</summary>
public static class ProfitReportSortFields
{
    public const string Date = "date";

    public static readonly string[] Vsichki =
        [Date, "orders", "net", "netWithoutCost", "shipping", "cost", "courier", "profit"];

    public static List<ProfitPointDto> Podredi(IEnumerable<ProfitPointDto> tochki, string pole, bool nizhodyashto)
    {
        static int PoData(ProfitPointDto a, ProfitPointDto b)
        {
            var den = a.Start.CompareTo(b.Start);

            return den != 0 ? den : (a.Hour ?? 0).CompareTo(b.Hour ?? 0);
        }

        static decimal Stoynost(ProfitPointDto tochka, string pole) => pole switch
        {
            "orders" => tochka.Orders,
            "net" => tochka.Net,
            "netWithoutCost" => tochka.NetWithoutCost,
            "shipping" => tochka.Shipping,
            "cost" => tochka.Cost,
            "courier" => tochka.Courier,
            _ => tochka.Profit,
        };

        var podredeni = tochki.ToList();

        podredeni.Sort((a, b) =>
        {
            if (pole == Date)
            {
                return nizhodyashto ? -PoData(a, b) : PoData(a, b);
            }

            var chislo = Stoynost(a, pole).CompareTo(Stoynost(b, pole));

            return chislo != 0 ? (nizhodyashto ? -chislo : chislo) : -PoData(a, b);
        });

        return podredeni;
    }
}

/// <summary>Полетата, по които се подрежда таблицата на „Приходи“.</summary>
public static class RevenueReportSortFields
{
    public const string Date = "date";

    public static readonly string[] Vsichki =
        [Date, "orders", "gross", "returns", "coupons", "net", "vat", "shipping", "total"];

    /// <summary>
    /// Подредбата на редовете — на сървъра за файла; в браузъра е същото правило
    /// (`podredbaNaPrihodite.ts`). При равенство по-новата дата е първа, в
    /// двете посоки: така две подредби с еднакви числа не разменят редовете.
    /// </summary>
    public static List<RevenuePointDto> Podredi(IEnumerable<RevenuePointDto> tochki, string pole, bool nizhodyashto)
    {
        static int PoData(RevenuePointDto a, RevenuePointDto b)
        {
            var den = a.Start.CompareTo(b.Start);

            return den != 0 ? den : (a.Hour ?? 0).CompareTo(b.Hour ?? 0);
        }

        static decimal Stoynost(RevenuePointDto tochka, string pole) => pole switch
        {
            "orders" => tochka.Orders,
            "gross" => tochka.Gross,
            "returns" => tochka.Returns,
            "coupons" => tochka.Coupons,
            "net" => tochka.Net,
            "vat" => tochka.Vat,
            "shipping" => tochka.Shipping,
            _ => tochka.Total,
        };

        var podredeni = tochki.ToList();

        podredeni.Sort((a, b) =>
        {
            if (pole == Date)
            {
                return nizhodyashto ? -PoData(a, b) : PoData(a, b);
            }

            var chislo = Stoynost(a, pole).CompareTo(Stoynost(b, pole));

            if (chislo != 0)
            {
                return nizhodyashto ? -chislo : chislo;
            }

            return -PoData(a, b);
        });

        return podredeni;
    }
}
