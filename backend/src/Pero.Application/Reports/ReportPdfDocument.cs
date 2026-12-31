using System.Globalization;
using Pero.Application.Common.Pdf;
using Pero.Domain.Common;
using Pero.Domain.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Pero.Application.Reports;

/// <summary>
/// PDF на справка от „Анализи“ (задача „Анализи → Приходи“, 4.5): за печат и
/// изпращане. Получава само общата таблица и не знае коя е справката.
///
/// А4 легнал, Arial. Горе — името, периодът, филтърът и „Изготвено на …“ по
/// българско време (екранът и файлът са от различен момент: между двете може
/// да влезе поръчка), после редът с общите числа и таблицата. Заглавният ред
/// на таблицата се повтаря на всяка страница, ред не се реже между две
/// страници, „Общо“ е удебелен, долу е „1 от 3“. Числата са вдясно, парите —
/// както на екрана („2682,10 €“).
///
/// Свободният текст минава през <see cref="PdfZnaci.Ochisti"/>: знак, който
/// Arial няма (емоджи), иначе би спрял документа, защото шумното падане при
/// липсващ знак остава включено.
/// </summary>
public static class ReportPdfDocument
{
    private const float Pole = 28;

    public static byte[] Generiray(ReportTable tablica, DateTimeOffset izgotveno) =>
        Dokument(tablica, izgotveno).GeneratePdf();

    /// <summary>Самият документ — и за изображенията, с които се гледа на око.</summary>
    public static IDocument Dokument(ReportTable tablica, DateTimeOffset izgotveno)
    {
        PdfLibrary.Configure();

        var mestno = ShopTime.LocalOf(izgotveno);
        var shirini = Shirini(tablica);

        return Document.Create(dokument =>
        {
            dokument.Page(stranica =>
            {
                stranica.Size(PageSizes.A4.Landscape());
                stranica.Margin(Pole);
                stranica.DefaultTextStyle(stil => stil.FontFamily(PdfLibrary.Shrift).FontSize(8.5f).FontColor(Colors.Black));

                stranica.Content().Column(kolona =>
                {
                    kolona.Spacing(4);

                    kolona.Item().Text(PdfZnaci.Ochisti(tablica.Zaglavie)).FontSize(16).Bold();
                    kolona.Item().Text($"Период: {PdfZnaci.Ochisti(tablica.Period)}").FontSize(10);

                    foreach (var belezhka in tablica.Belezhki)
                    {
                        kolona.Item().Text(PdfZnaci.Ochisti(belezhka)).FontSize(10);
                    }

                    kolona.Item()
                        .Text($"Изготвено на {mestno.ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture)}")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Darken2);

                    kolona.Item().PaddingTop(4).Text(PdfZnaci.Ochisti(tablica.Sbor)).FontSize(9.5f).SemiBold();

                    kolona.Item().PaddingTop(6).Table(tabl =>
                    {
                        tabl.ColumnsDefinition(definicii =>
                        {
                            foreach (var shirina in shirini)
                            {
                                definicii.RelativeColumn(shirina);
                            }
                        });

                        tabl.Header(glava =>
                        {
                            foreach (var kolonaNaTablicata in tablica.Koloni)
                            {
                                Podravni(
                                        glava.Cell()
                                            .Background(Colors.Grey.Lighten3)
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Medium)
                                            .PaddingVertical(4)
                                            .PaddingHorizontal(4),
                                        kolonaNaTablicata.Vid)
                                    .Text(kolonaNaTablicata.Zaglavie)
                                    .Bold();
                            }
                        });

                        foreach (var red in tablica.Redove)
                        {
                            Red(tabl, tablica.Koloni, red, obshto: false);
                        }

                        Red(tabl, tablica.Koloni, tablica.Obshto, obshto: true);
                    });
                });

                stranica.Footer().AlignCenter().Text(tekst =>
                {
                    tekst.DefaultTextStyle(stil => stil.FontSize(8.5f).FontColor(Colors.Grey.Darken2));
                    tekst.CurrentPageNumber();
                    tekst.Span(" от ");
                    tekst.TotalPages();
                });
            });
        });
    }

    private static void Red(TableDescriptor tabl, IReadOnlyList<ReportTableColumn> koloni, IReadOnlyList<object?> red, bool obshto)
    {
        for (var i = 0; i < koloni.Count; i++)
        {
            var kletka = tabl.Cell().ShowEntire();

            kletka = obshto
                ? kletka.BorderTop(1).BorderColor(Colors.Grey.Darken1)
                : kletka.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);

            // Дума, по-широка от колоната (дълъг код), библиотеката сама я
            // разделя; обикновеният текст се пренася по думи.
            var tekst = Podravni(kletka.PaddingVertical(3).PaddingHorizontal(4), koloni[i].Vid)
                .Text(Kletka(i < red.Count ? red[i] : null, obshto));

            if (obshto)
            {
                tekst.Bold();
            }
        }
    }

    private static IContainer Podravni(IContainer kletka, ReportColumnKind vid) =>
        vid is ReportColumnKind.Money or ReportColumnKind.Integer ? kletka.AlignRight() : kletka.AlignLeft();

    /// <summary>
    /// Клетката като текст — както на екрана. Празната клетка в ред е „—“
    /// (изтрит продукт, липсващ код); в „Общо“ остава празна.
    /// </summary>
    private static string Kletka(object? stoynost, bool obshto) => stoynost switch
    {
        decimal pari => ReportText.Pari(pari),
        int chislo => ReportText.Chislo(chislo),
        long chislo => ReportText.Chislo(chislo),
        DateOnly den => ReportText.Den(den),
        string tekst when obshto && string.IsNullOrWhiteSpace(tekst) => string.Empty,
        null when obshto => string.Empty,
        _ => PdfZnaci.Ochisti(stoynost?.ToString()),
    };

    /// <summary>
    /// Относителните ширини: според най-дългия текст в колоната (редовете и
    /// най-дългата дума от заглавието), между 6 и 36 знака. Така деветте колони
    /// на „Приходи“ и осемте на „Продукти“ се побират без застъпване, а
    /// дългият текст се пренася.
    /// </summary>
    private static float[] Shirini(ReportTable tablica)
    {
        var shirini = new float[tablica.Koloni.Count];

        for (var i = 0; i < shirini.Length; i++)
        {
            var naiDalgaDuma = tablica.Koloni[i].Zaglavie
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(duma => duma.Length)
                .DefaultIfEmpty(4)
                .Max();
            var naiDalag = tablica.Redove
                .Append(tablica.Obshto)
                .Select(red => i < red.Count ? Kletka(red[i], obshto: false).Length : 0)
                .DefaultIfEmpty(0)
                .Max();

            shirini[i] = Math.Clamp(Math.Max(naiDalag, naiDalgaDuma), 6, 36);
        }

        return shirini;
    }
}
