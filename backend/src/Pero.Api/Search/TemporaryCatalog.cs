namespace Pero.Api.Search;

public record SuggestItem(string Name, string Kind, string Price, string Icon, string Url);

public record SuggestResponse(IReadOnlyList<SuggestItem> Items, int Total);

/// <summary>
/// Временният каталог за живото търсене, пренесен от макета „Хедър – десктоп“.
/// В Етап 7 се заменя с истинско търсене в базата — крайната точка и формата
/// на отговора остават същите, затова компонентът няма да се пипа.
/// </summary>
public static class TemporaryCatalog
{
    public static IReadOnlyList<SuggestItem> Items { get; } =
    [
        new("Писалка Монограм Класик, черна", "Писалки", "86,00 €", "pen", "/produkt/monogram-klasik"),
        new("Писалка Монограм Ретро, бордо", "Писалки", "142,00 €", "pen", "/produkt/monogram-retro"),
        new("Комплект Монограм: писалка, мастило и кутия", "Комплекти", "112,00 €", "set", "/produkt/monogram-komplekt"),
        new("Писалка Атлас Голд, 14К перо", "Писалки", "348,00 €", "pen", "/produkt/atlas-gold"),
        new("Писалка Атлас Джобна, компактна", "Писалки", "64,00 €", "pen", "/produkt/atlas-dzhobna"),
        new("Писалка Полунощ Старт, за начинаещи", "Писалки", "23,80 €", "pen", "/produkt/polunosht-start"),
        new("Писалка Юбилей 25, номерирана", "Писалки", "420,00 €", "pen", "/produkt/yubiley-25"),
        new("Писалка Aurelia Nocturne, перо F", "Писалки", "352,79 €", "pen", "/produkt/aurelia-nocturne"),
        new("Ролер Монограм Сити, черен", "Ролери", "98,00 €", "pen", "/produkt/monogram-siti"),
        new("Мастило Aurelia Nocturne Blue-Black, 50 ml", "Мастила", "19,43 €", "ink", "/produkt/aurelia-mastilo"),
        new("Патрончета Aurelia, къси, 10 броя", "Консумативи", "7,16 €", "cart", "/produkt/aurelia-patronceta"),
        new("Кожен калъф Aurelia за една писалка", "Аксесоари", "29,66 €", "case", "/produkt/aurelia-kalaf"),
    ];
}