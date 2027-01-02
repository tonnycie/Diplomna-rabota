namespace Pero.Domain.Reports;

/// <param name="Tochna">Незакръглената стойност — процентът се смята от нея.</param>
/// <param name="Pokazana">Закръглената (от нулата навън) — каквото пише на екрана и във файла.</param>
public readonly record struct Sredna(decimal Tochna, decimal Pokazana);

/// <param name="Sega">Показаната стойност за периода.</param>
/// <param name="Predi">Показаната стойност за сравнението.</param>
/// <param name="Trend">Стрелката и процентът — от ТОЧНИТЕ стойности.</param>
public readonly record struct SrednaKarta(decimal Sega, decimal Predi, TrendIzhod Trend);

/// <summary>
/// Средните в „Анализи → Поръчки“ (задача „Анализи → четири справки“, 2.2,
/// решение 3).
///
/// **Общото, делено на броя поръчки**, не средно от дните: ден с една поръчка
/// за 100 € и ден с четири за по 5 € са средно 24 €, а не 52,50 €. Това важи и
/// за всяка точка на графиката — седмицата е сборът ѝ, делен на поръчките ѝ.
///
/// **Процентът е от незакръглените:** 15 бройки в 7 поръчки срещу 3 в 2 е
/// 2,142… срещу 1,5 — ръст +43%, макар на екрана да пише 2,1 срещу 1,5 (от
/// които би излязло +40%). Закръгля се само показаното.
/// </summary>
public static class ReportAverage
{
    /// <summary>Парите — с два знака, като `RevenueOrders.Sredna`.</summary>
    public const int ZnaciZaPari = 2;

    /// <summary>Бройките — с един знак: закръглени до цяло, 1,6 и 2,4 изглеждат еднакво.</summary>
    public const int ZnaciZaBroyki = 1;

    /// <summary>Без поръчки средната е нула: тих ден е редовно състояние, не грешка.</summary>
    public static Sredna Smetni(decimal sbor, int broy, int znaci)
    {
        if (broy <= 0)
        {
            return new Sredna(0m, 0m);
        }

        var tochna = sbor / broy;

        return new Sredna(tochna, Math.Round(tochna, znaci, MidpointRounding.AwayFromZero));
    }

    /// <summary>„Сега срещу преди“: показаните стойности и стрелката от точните.</summary>
    public static SrednaKarta Karta(Sredna sega, Sredna predi) =>
        new(sega.Pokazana, predi.Pokazana, Trend.Smetni(sega.Tochna, predi.Tochna));
}
