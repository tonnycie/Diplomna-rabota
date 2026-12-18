namespace Pero.Domain.Carts;

/// <summary>Защо гравирането не е прието.</summary>
public enum EngravingRejection
{
    /// <summary>Прието е.</summary>
    Nyama,

    /// <summary>Продуктът не се гравира, а заявката носи текст.</summary>
    NePozvolyava,

    /// <summary>Текстът е над лимита на знаци за този продукт.</summary>
    TvardeDalag,
}

/// <summary>
/// Гравирането, сведено до факти: приет ли е текстът, какъв е след
/// почистването, колко струва на бройка и колко дни добавя към срока.
/// </summary>
public readonly record struct EngravingFacts(
    bool Prieto,
    EngravingRejection Otkaz,
    string? Tekst,
    decimal? Cena,
    int DopalnitelniDni);

/// <summary>
/// Правилата на гравирането (Етап 5 ги записа, Етап 8 ги показа, Етап 10 ги
/// прилага).
///
/// Четирите полета на продукта — позволено ли е, лимит на знаци, цена,
/// допълнителни дни — досега нямаха потребител: панелът на продуктовата
/// страница беше „видим и обясняващ, но без бутон“, защото конфигураторът пише
/// в количката. Тук е количката.
///
/// Текстът е част от самоличността на реда (решение Р98): една и съща писалка
/// с „За Мария“ и с „За Иван“ са два реда, не количество две. Затова
/// почистването на текста става ТУК, преди сравнението — иначе „За Мария“ и
/// „За Мария “ стават два реда заради един интервал.
/// </summary>
public static class EngravingRules
{
    /// <summary>
    /// Проверява текста срещу продукта.
    ///
    /// Празен текст (или само интервали) при продукт, който позволява
    /// гравиране, е ЛИПСА на гравиране, не грешка: човекът е отворил панела и
    /// е размислил.
    /// </summary>
    public static EngravingFacts Proveri(
        string? tekst,
        bool pozvolenoLi,
        int? limitZnaci,
        decimal? cena,
        int? dopalnitelniDni)
    {
        var pochisten = tekst?.Trim();

        if (string.IsNullOrEmpty(pochisten))
        {
            return new EngravingFacts(
                Prieto: true,
                Otkaz: EngravingRejection.Nyama,
                Tekst: null,
                Cena: null,
                DopalnitelniDni: 0);
        }

        if (!pozvolenoLi)
        {
            return new EngravingFacts(
                Prieto: false,
                Otkaz: EngravingRejection.NePozvolyava,
                Tekst: null,
                Cena: null,
                DopalnitelniDni: 0);
        }

        // Лимит няма само ако търговецът не го е задал. Тогава текстът пак не
        // е безкраен: колоната е с таван и дълъг текст не се гравира физически.
        var limit = limitZnaci is > 0 ? limitZnaci.Value : MaksimumZnaciPoPodrazbirane;

        if (pochisten.Length > limit)
        {
            return new EngravingFacts(
                Prieto: false,
                Otkaz: EngravingRejection.TvardeDalag,
                Tekst: null,
                Cena: null,
                DopalnitelniDni: 0);
        }

        return new EngravingFacts(
            Prieto: true,
            Otkaz: EngravingRejection.Nyama,
            Tekst: pochisten,
            Cena: cena is > 0m ? cena : null,
            DopalnitelniDni: dopalnitelniDni is > 0 ? dopalnitelniDni.Value : 0);
    }

    /// <summary>
    /// Таванът, когато продуктът няма зададен лимит. Не е търговски избор, а
    /// граница на колоната и на самото гравиране: върху клипс на писалка не се
    /// побира повече.
    /// </summary>
    public const int MaksimumZnaciPoPodrazbirane = 60;
}
