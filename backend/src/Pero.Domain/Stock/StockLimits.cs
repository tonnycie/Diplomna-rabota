namespace Pero.Domain.Stock;

/// <summary>
/// Границите за въвеждане в склада и текстовете им, на едно място: „Инвентар“ и
/// „Склад“ отказват еднакво.
/// </summary>
public static class StockLimits
{
    /// <summary>Преброено на рафта. Таванът пази от печатна грешка, не от големи складове.</summary>
    public const int KolichestvoDo = 100_000;

    /// <summary>Една доставка.</summary>
    public const int DostavkaDo = 10_000;

    /// <summary>Причината и бележката: колкото побира колоната в книгата.</summary>
    public const int TekstDo = 500;

    public const string KolichestvoSaobshtenie = "Количеството е от 0 до 100 000.";

    public const string DostavkaSaobshtenie = "Броят е от 1 до 10 000.";

    public const string TekstSaobshtenie = "До 500 знака.";

    public static bool VernoKolichestvo(int broy) => broy is >= 0 and <= KolichestvoDo;
}
