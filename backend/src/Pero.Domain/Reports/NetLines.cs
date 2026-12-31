using Pero.Domain.Shipping;

namespace Pero.Domain.Reports;

/// <summary>Ред от поръчка за разпределянето на отстъпката.</summary>
/// <param name="Id">Ид-то на реда — решава равния остатък.</param>
/// <param name="LineTotal">Стойността на реда с ДДС, с гравирането.</param>
/// <param name="VatRate">Ставката на реда.</param>
public readonly record struct NetLineInput(Guid Id, decimal LineTotal, decimal VatRate);

/// <param name="Id">Ид-то на реда.</param>
/// <param name="Otstapka">Частта от отстъпката на поръчката, която пада на реда.</param>
/// <param name="Chisto">Стойността на реда без ДДС, след отстъпката.</param>
public readonly record struct NetLine(Guid Id, decimal Otstapka, decimal Chisto);

/// <summary>
/// Чистата стойност на всеки ред (задача „Анализи“, 1.4, решения 1 и 7).
///
/// Отстъпката от купон се пази само за цялата поръчка. Тук тя се разпределя
/// по РЕДОВЕТЕ пропорционално на стойността им, в цели стотинки, по метода
/// на най-големия остатък — така сборът на частите е ТОЧНО отстъпката, без
/// изгубена или добавена стотинка.
///
/// Всяко число в „Анализи“ е сбор от тези закръглени редове: картата,
/// графиката, таблицата и файлът съвпадат по построение. Данъчната основа на
/// фактурата се смята върху общата сума (Р112) и може да се различава с
/// няколко стотинки — това е очаквано.
/// </summary>
public static class NetLines
{
    public static IReadOnlyList<NetLine> Smetni(decimal otstapka, IReadOnlyList<NetLineInput> redove)
    {
        var chasti = Razpredeli(otstapka, redove);

        return redove
            .Select((red, index) => new NetLine(
                red.Id,
                chasti[index],
                VatBreakdown.Ot(red.LineTotal - chasti[index], red.VatRate).SBezDanak))
            .ToList();
    }

    /// <summary>
    /// Частите на отстъпката, в реда на редовете. Отстъпка над сбора се свива
    /// до него; сбор нула дава нули.
    ///
    /// При равен остатък печели редът с по-малък `Id`, сравнен В ПАМЕТТА:
    /// SQL Server подрежда `uniqueidentifier` по друг начин, и ако редът
    /// идваше от базата, същата поръчка би дала различни стотинки в две
    /// заявки с различна подредба.
    /// </summary>
    public static decimal[] Razpredeli(decimal otstapka, IReadOnlyList<NetLineInput> redove)
    {
        var chasti = new decimal[redove.Count];
        var stoynosti = redove.Select(red => Math.Max(red.LineTotal, 0m)).ToArray();
        var sbor = stoynosti.Sum();

        if (sbor <= 0m || otstapka <= 0m)
        {
            return chasti;
        }

        var stotinki = (long)Math.Round(Math.Min(otstapka, sbor) * 100m, MidpointRounding.AwayFromZero);
        var ostatatsi = new (int Index, decimal Ostatak)[redove.Count];
        long razdadeni = 0;

        for (var i = 0; i < redove.Count; i++)
        {
            var tochno = stotinki * stoynosti[i] / sbor;
            var cyalo = (long)Math.Floor(tochno);

            chasti[i] = cyalo;
            razdadeni += cyalo;
            ostatatsi[i] = (i, tochno - cyalo);
        }

        var poredni = ostatatsi
            .OrderByDescending(red => red.Ostatak)
            .ThenBy(red => redove[red.Index].Id)
            .ToList();

        for (var i = 0; i < stotinki - razdadeni; i++)
        {
            chasti[poredni[i].Index] += 1;
        }

        for (var i = 0; i < chasti.Length; i++)
        {
            chasti[i] /= 100m;
        }

        return chasti;
    }
}
