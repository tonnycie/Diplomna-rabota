using System.Text;

namespace Pero.Domain.Identity;

/// <summary>
/// Правилата за потребителското име: малки латински букви, цифри и `._-`,
/// от 3 до 30 знака, без `@` (за да не се бърка с имейл — входът различава
/// двете точно по този знак).
///
/// Чисти функции тук, а не разпръснати проверки: същото правило важи за
/// регистрацията, за смяната от профила, за извеждането от имейл при покана
/// и за миграцията на заварените профили. Две копия на правилото рано или
/// късно се разминават.
/// </summary>
public static class Usernames
{
    public const int MinDalzhina = 3;

    public const int MaxDalzhina = 30;

    /// <summary>Знаците, които Identity приема за потребителско име.</summary>
    public const string PozvoleniZnatsi = "abcdefghijklmnopqrstuvwxyz0123456789._-";

    public static bool EValidno(string? username)
    {
        if (username is null
            || username.Length < MinDalzhina
            || username.Length > MaxDalzhina)
        {
            return false;
        }

        foreach (var znak in username)
        {
            if (!EPozvolen(znak))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Извежда потребителско име от имейл: частта преди `@`, малки букви,
    /// непозволен знак става `-`. По-късо от 3 се допълва с `0`, по-дълго от
    /// 30 се реже — така резултатът ВИНАГИ е валиден. Уникалността не е тук:
    /// тя иска базата, а сблъсъкът се решава от извикващия с
    /// <see cref="SNastavka"/>.
    /// </summary>
    public static string OtImeyl(string email)
    {
        var kraj = email.IndexOf('@');
        var mestna = (kraj < 0 ? email : email[..kraj]).ToLowerInvariant();

        var sglobeno = new StringBuilder(mestna.Length);

        foreach (var znak in mestna)
        {
            sglobeno.Append(EPozvolen(znak) ? znak : '-');
        }

        // Празна местна част („@pero.bg“) няма от какво да изведе име.
        if (sglobeno.Length == 0)
        {
            sglobeno.Append("potrebitel");
        }

        while (sglobeno.Length < MinDalzhina)
        {
            sglobeno.Append('0');
        }

        if (sglobeno.Length > MaxDalzhina)
        {
            sglobeno.Length = MaxDalzhina;
        }

        return sglobeno.ToString();
    }

    /// <summary>
    /// Името с поредна наставка при сблъсък: „ana“ → „ana2“, „ana3“…
    /// Основата се реже, за да не надхвърли цялото тавана от 30 знака.
    /// </summary>
    public static string SNastavka(string osnova, int nomer)
    {
        var nastavka = nomer.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var myasto = MaxDalzhina - nastavka.Length;

        var ryazana = osnova.Length > myasto ? osnova[..myasto] : osnova;

        return ryazana + nastavka;
    }

    private static bool EPozvolen(char znak) =>
        znak is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_' or '-';
}
