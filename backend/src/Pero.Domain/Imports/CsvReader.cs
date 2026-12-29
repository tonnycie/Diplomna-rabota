using System.Text;

namespace Pero.Domain.Imports;

/// <summary>Прочетен CSV: заглавията, редовете и установеният разделител.</summary>
/// <param name="Headers">Заглавният ред, поле по поле.</param>
/// <param name="Rows">Логическите редове с данни (без заглавния).</param>
/// <param name="Delimiter">Разделителят, който четецът установи.</param>
public sealed record CsvTable(
    IReadOnlyList<string> Headers,
    IReadOnlyList<CsvRow> Rows,
    char Delimiter);

/// <summary>
/// Един логически ред: полетата и физическият ред във файла, на който започва.
/// Физическият номер е за съобщенията за грешки — „ред 13“ трябва да значи
/// реда, който човекът вижда в текстов редактор, а не поредния запис.
/// </summary>
public sealed record CsvRow(IReadOnlyList<string> Fields, int LineNumber);

/// <summary>
/// Истински CSV четец (RFC 4180): многоредови полета в кавички, удвоени
/// кавички, CRLF и LF. Точно капанът „ред 13“ от реалния WooCommerce файл —
/// поле с цяла контактна форма на пет физически реда — е причината split по
/// нов ред да не е четец (`01-woocommerce-csv.md`).
///
/// Разделителят се разпознава от заглавния ред: запетая (WooCommerce,
/// Magento, нашият машинен CSV), точка и запетая (нашият Excel CSV) или
/// табулация (TSV). Броят се само разделители ИЗВЪН кавички.
/// </summary>
public static class CsvReader
{
    private static readonly char[] Kandidati = [',', ';', '\t'];

    public static CsvTable Parse(string text)
    {
        // BOM-ът е знак за кодиране, не първият знак от първото заглавие.
        if (text.StartsWith('\uFEFF'))
        {
            text = text[1..];
        }

        var redove = ProchetiRedove(text);

        if (redove.Count == 0)
        {
            return new CsvTable([], [], ',');
        }

        var razdelitel = Razpoznay(redove[0].Tekst);

        var zaglavki = Poleta(redove[0].Tekst, razdelitel);

        var danni = new List<CsvRow>(redove.Count - 1);

        foreach (var red in redove.Skip(1))
        {
            // Съвсем празен физически ред (често последният) не е запис.
            if (red.Tekst.Length == 0)
            {
                continue;
            }

            var poleta = Poleta(red.Tekst, razdelitel);

            // По-късият ред се допълва: WooCommerce реже празните опашки.
            // По-дългият се реже до заглавията — излишното няма име, под
            // което да се импортира.
            if (poleta.Count < zaglavki.Count)
            {
                while (poleta.Count < zaglavki.Count)
                {
                    poleta.Add(string.Empty);
                }
            }
            else if (poleta.Count > zaglavki.Count)
            {
                poleta.RemoveRange(zaglavki.Count, poleta.Count - zaglavki.Count);
            }

            danni.Add(new CsvRow(poleta, red.Nachalo));
        }

        return new CsvTable(zaglavki, danni, razdelitel);
    }

    /// <summary>
    /// Разделителят с най-много срещания извън кавички в заглавния ред.
    /// При равенство печели запетаята — тя е стандартът.
    /// </summary>
    public static char Razpoznay(string zaglavenRed)
    {
        var broyachi = new Dictionary<char, int> { [','] = 0, [';'] = 0, ['\t'] = 0 };
        var vKavichki = false;

        foreach (var znak in zaglavenRed)
        {
            if (znak == '"')
            {
                vKavichki = !vKavichki;
            }
            else if (!vKavichki && broyachi.ContainsKey(znak))
            {
                broyachi[znak]++;
            }
        }

        var nayDobar = ',';
        var nayMnogo = -1;

        foreach (var kandidat in Kandidati)
        {
            if (broyachi[kandidat] > nayMnogo)
            {
                nayDobar = kandidat;
                nayMnogo = broyachi[kandidat];
            }
        }

        return nayDobar;
    }

    /// <summary>
    /// Логическите редове: нов ред ИЗВЪН кавички дели записите, нов ред в
    /// кавички е част от полето. Пази се и физическият ред на началото.
    /// </summary>
    private static List<(string Tekst, int Nachalo)> ProchetiRedove(string text)
    {
        var redove = new List<(string, int)>();
        var tekusht = new StringBuilder();
        var vKavichki = false;
        var fizicheskiRed = 1;
        var nachaloNaReda = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var znak = text[i];

            if (znak == '"')
            {
                vKavichki = !vKavichki;
                tekusht.Append(znak);
            }
            else if (znak == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                if (vKavichki)
                {
                    tekusht.Append("\r\n");
                }
                else
                {
                    redove.Add((tekusht.ToString(), nachaloNaReda));
                    tekusht.Clear();
                    nachaloNaReda = fizicheskiRed + 1;
                }

                i++;
                fizicheskiRed++;
            }
            else if (znak is '\n' or '\r')
            {
                if (vKavichki)
                {
                    tekusht.Append('\n');
                }
                else
                {
                    redove.Add((tekusht.ToString(), nachaloNaReda));
                    tekusht.Clear();
                    nachaloNaReda = fizicheskiRed + 1;
                }

                fizicheskiRed++;
            }
            else
            {
                tekusht.Append(znak);
            }
        }

        if (tekusht.Length > 0)
        {
            redove.Add((tekusht.ToString(), nachaloNaReda));
        }

        return redove;
    }

    /// <summary>Полетата на един логически ред. Кавичката вътре е удвоена.</summary>
    private static List<string> Poleta(string red, char razdelitel)
    {
        var poleta = new List<string>();
        var pole = new StringBuilder();
        var vKavichki = false;

        for (var i = 0; i < red.Length; i++)
        {
            var znak = red[i];

            if (vKavichki)
            {
                if (znak == '"')
                {
                    if (i + 1 < red.Length && red[i + 1] == '"')
                    {
                        pole.Append('"');
                        i++;
                    }
                    else
                    {
                        vKavichki = false;
                    }
                }
                else
                {
                    pole.Append(znak);
                }
            }
            else if (znak == '"')
            {
                vKavichki = true;
            }
            else if (znak == razdelitel)
            {
                poleta.Add(pole.ToString());
                pole.Clear();
            }
            else
            {
                pole.Append(znak);
            }
        }

        poleta.Add(pole.ToString());

        return poleta;
    }
}
