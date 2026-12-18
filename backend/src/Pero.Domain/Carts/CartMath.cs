namespace Pero.Domain.Carts;

/// <summary>
/// Един ред, сведен до онова, което сметките искат от него.
///
/// <paramref name="Edinichna"/> е цената на БРОЙКА — цената на варианта плюс
/// добавката за гравиране, ако редът го носи. Гравирането е на бройка, а не
/// на ред: две гравирани писалки са две гравирания.
///
/// <paramref name="Dostapen"/> е false за ред, чийто продукт е скрит, свален
/// или изтрит (решение Р104). Такъв ред се ПОКАЗВА, но не участва в сумата.
/// Това е единственото място, където разликата има значение за сметките, и
/// затова е поле тук, а не проверка на три места в услугата.
/// </summary>
public readonly record struct CartLineFacts(int Kolichestvo, decimal Edinichna, bool Dostapen);

/// <summary>
/// Сумите на количката.
///
/// <paramref name="MezhdinnaSuma"/> е сборът на достъпните редове.
/// <paramref name="BroyArtikuli"/> е сборът на количествата — числото върху
/// иконата в хедъра. <paramref name="BroyRedove"/> е броят на редовете.
/// <paramref name="ImaNedostapni"/> казва дали количката носи ред, който не
/// участва в сумата, за да може екранът да го обясни, вместо човекът сам да
/// търси защо сумата не излиза.
/// </summary>
public readonly record struct CartTotals(
    decimal MezhdinnaSuma,
    int BroyArtikuli,
    int BroyRedove,
    bool ImaNedostapni);

/// <summary>
/// Сметките на количката като чиста функция.
///
/// Изнесени от услугата, защото същите числа трябват на три места — страницата,
/// мини количката и лентата за безплатна доставка — и защото точно тук
/// недостъпният ред прави разликата: сума, която включва ред с изчезнал
/// продукт, обещава покупка, която не може да се изпълни.
/// </summary>
public static class CartMath
{
    /// <summary>
    /// Сумите на количката. Броят на АРТИКУЛИТЕ включва и недостъпните: те са
    /// в количката и човекът ги вижда, значи числото върху иконата не бива да
    /// ги мълчи. Сумата — не.
    /// </summary>
    public static CartTotals Sumi(IReadOnlyCollection<CartLineFacts> redove)
    {
        var mezhdinna = 0m;
        var artikuli = 0;
        var nedostapni = false;

        foreach (var red in redove)
        {
            artikuli += red.Kolichestvo;

            if (red.Dostapen)
            {
                mezhdinna += red.Edinichna * red.Kolichestvo;
            }
            else
            {
                nedostapni = true;
            }
        }

        return new CartTotals(
            MezhdinnaSuma: Math.Round(mezhdinna, 2, MidpointRounding.AwayFromZero),
            BroyArtikuli: artikuli,
            BroyRedove: redove.Count,
            ImaNedostapni: nedostapni);
    }

    /// <summary>
    /// Цената на бройка: цената на варианта плюс гравирането, ако го има.
    /// Отделна функция, защото се ползва и при добавяне (за да се запише
    /// <c>PriceAtAdd</c>), и при четене.
    /// </summary>
    public static decimal EdinichnaCena(decimal cenaNaVariant, decimal? cenaNaGravirane) =>
        Math.Round(cenaNaVariant + (cenaNaGravirane ?? 0m), 2, MidpointRounding.AwayFromZero);
}
