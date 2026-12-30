using System.Globalization;
using Pero.Domain.Common;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Pero.Application.Orders;

/// <param name="Nomer">Номерът на поръчката — заглавието на документа.</param>
/// <param name="TovaritelnicaNomer">Номерът от куриера, когато вече е въведен.</param>
/// <param name="NalozhenPlatezh">При „плащане при получаване“ се изписва сумата.</param>
public readonly record struct WaybillFakti(
    string Nomer,
    DateTimeOffset Sazdadena,
    string PodatelIme,
    string PodatelAdres,
    string PodatelImeyl,
    string PodatelTelefon,
    string PoluchatelIme,
    string PoluchatelTelefon,
    string? OfficeLabel,
    string? City,
    string? Street,
    string? PostalCode,
    string ShippingName,
    string? TovaritelnicaNomer,
    bool NalozhenPlatezh,
    decimal Suma);

/// <summary>
/// PDF товарителницата (Р235) — НАШИЯТ документ за печат, не куриерски етикет:
/// интеграция с куриер няма (Р107), а листът върху пакета трябва да казва кой
/// праща, кой получава и какво се събира при предаването.
///
/// QuestPDF с Community лиценза — зададен изрично по-долу, както иска
/// лицензионната политика на библиотеката.
/// </summary>
public static class WaybillDocument
{
    /// <summary>
    /// Шрифт със сигурна кирилица. QuestPDF идва с Lato, чиито начертания не
    /// покриват кирилицата — а товарителница с квадратчета вместо име е
    /// провалена. Arial е на всяка Windows машина, каквато е и средата на
    /// проекта.
    /// </summary>
    private const string Shrift = "Arial";

    static WaybillDocument()
    {
        QuestPDF.Settings.License = LicenseType.Community;

        // От 2026.9 QuestPDF не гледа системните шрифтове по подразбиране, а
        // вграденият Lato няма кирилица. Проектът върви на Windows (виж
        // правилата), където Arial винаги е наличен — затова системните се
        // включват изрично, вместо да се разпространява чужд шрифт с кода.
        QuestPDF.Settings.UseSystemFonts = true;

        // Падай ШУМНО при липсващ глиф или шрифт: иначе буквата тихо става
        // квадратче и грешката я намира клиентът на пакета, не тестът.
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = true;
    }

    public static byte[] Generiray(WaybillFakti fakti)
    {
        return Document.Create(dokument =>
        {
            dokument.Page(stranica =>
            {
                stranica.Size(PageSizes.A4);
                stranica.Margin(42);
                stranica.DefaultTextStyle(stil => stil.FontFamily(Shrift).FontSize(11));

                stranica.Content().Column(kolona =>
                {
                    kolona.Spacing(14);

                    // --- Заглавието -------------------------------------------
                    kolona.Item().Row(red =>
                    {
                        red.RelativeItem().Column(lyavo =>
                        {
                            lyavo.Item().Text("Товарителница").FontSize(20).Bold();
                            lyavo.Item().Text($"Поръчка {fakti.Nomer}").FontSize(13);
                            lyavo.Item()
                                .Text($"от {Den(fakti.Sazdadena)}")
                                .FontSize(10)
                                .FontColor(Colors.Grey.Darken1);
                        });

                        red.ConstantItem(180).AlignRight().Column(dyasno =>
                        {
                            dyasno.Item().Text(fakti.PodatelIme).FontSize(14).Bold();

                            if (fakti.TovaritelnicaNomer is not null)
                            {
                                dyasno.Item()
                                    .Text($"№ {fakti.TovaritelnicaNomer}")
                                    .FontSize(12);
                            }
                        });
                    });

                    kolona.Item().LineHorizontal(1).LineColor(Colors.Grey.Medium);

                    // --- Подател и получател ------------------------------------
                    kolona.Item().Row(red =>
                    {
                        red.Spacing(18);

                        red.RelativeItem().Element(kutiya => Kutiya(kutiya, "Подател", lista =>
                        {
                            lista.Item().Text(fakti.PodatelIme).Bold();
                            Red(lista, fakti.PodatelAdres);
                            Red(lista, fakti.PodatelTelefon);
                            Red(lista, fakti.PodatelImeyl);
                        }));

                        red.RelativeItem().Element(kutiya => Kutiya(kutiya, "Получател", lista =>
                        {
                            lista.Item().Text(fakti.PoluchatelIme).Bold();
                            Red(lista, Kade(fakti));
                            Red(lista, fakti.PoluchatelTelefon);
                        }));
                    });

                    // --- Доставка и плащане -------------------------------------
                    kolona.Item().Element(kutiya => Kutiya(kutiya, "Доставка", lista =>
                    {
                        Red(lista, fakti.ShippingName);

                        if (fakti.NalozhenPlatezh)
                        {
                            lista.Item()
                                .PaddingTop(6)
                                .Text($"Наложен платеж: {Pari(fakti.Suma)}")
                                .FontSize(13)
                                .Bold();
                        }
                    }));

                    kolona.Item()
                        .PaddingTop(6)
                        .Text("Документ за печат на магазин „Перо“. Не е куриерски етикет и не е данъчен документ.")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }

    /// <summary>Рамкирана кутия със заглавие — като клетка от хартиена бланка.</summary>
    private static void Kutiya(
        IContainer kutiya,
        string zaglavie,
        Action<ColumnDescriptor> sadarzhanie)
    {
        kutiya
            .Border(1)
            .BorderColor(Colors.Grey.Medium)
            .Padding(12)
            .Column(lista =>
            {
                lista.Spacing(3);

                lista.Item()
                    .Text(zaglavie.ToUpperInvariant())
                    .FontSize(8.5f)
                    .LetterSpacing(0.08f)
                    .FontColor(Colors.Grey.Darken1);

                sadarzhanie(lista);
            });
    }

    /// <summary>Празните редове не се рисуват: бланка с дупки изглежда счупена.</summary>
    private static void Red(ColumnDescriptor lista, string? tekst)
    {
        if (!string.IsNullOrWhiteSpace(tekst))
        {
            lista.Item().Text(tekst);
        }
    }

    /// <summary>Офисът или адресът — същото правило като в писмото (`OrderEmail.Kade`).</summary>
    private static string Kade(WaybillFakti fakti) =>
        string.IsNullOrWhiteSpace(fakti.OfficeLabel)
            ? string.Join(", ", new[] { fakti.Street, fakti.PostalCode, fakti.City }
                .Where(chast => !string.IsNullOrWhiteSpace(chast)))
            : fakti.OfficeLabel;

    private static string Pari(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " €";

    /// <summary>Денят по Europe/Sofia — както навсякъде в проекта.</summary>
    private static string Den(DateTimeOffset moment) =>
        ShopTime.DateOf(moment).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
