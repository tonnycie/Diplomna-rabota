namespace Pero.Api.Navigation;

/// <summary>
/// Временната структура на менюто, пренесена от макета „Хедър – десктоп“.
/// Редът е по Luxapen (проверено 14.11.2026), с нашите решения: „За мъж“ и
/// „За жена“ са оси в панела на „Подаръци“, а не отделни входове; „Бележници“
/// и „Пълнители“ са обединени в „Аксесоари“; „Гравиране“ отпада (магазинът не
/// предлага гравиране). В Етап 3 това се заменя с истинските категории от
/// базата — крайната точка и формата на данните остават същите.
/// </summary>
public static class TemporaryMenu
{
    public static IReadOnlyList<MenuEntry> Items { get; } =
    [
        new MenuEntry(
            Id: "podaraci",
            Label: "Подаръци",
            IsCurrent: false,
            IsMarked: false,
            Columns:
            [
                new MenuColumn("За кого",
                    ["За мъже", "За жени", "За студенти", "За лекар", "За адвокат", "За предприемач", "За учител"]),
                new MenuColumn("За повод",
                    ["Рожден ден", "Годишнина", "Сватба", "Завършване", "Коледа", "Ден на бащата", "Нова работа"]),
                new MenuColumn("По бюджет",
                    ["До 25 €", "25 – 75 €", "75 – 150 €", "Над 150 €"]),
            ],
            Quick: ["Подаръчна карта", "Подаръчна опаковка"],
            Cards: [],
            Spot: new MenuSpot(
                Tag: "Най-избираният подарък",
                Badge: "−15%",
                Name: "Комплект Монограм: писалка, мастило и кутия",
                Price: "95,20 €",
                OldPrice: "112,00 €",
                Cta: "Виж подаръка"),
            Promo: null,
            AllLabel: "Виж всички подаръци"),

        new MenuEntry(
            Id: "kolekcii",
            Label: "Колекции",
            IsCurrent: false,
            IsMarked: false,
            Columns: [],
            Quick: [],
            Cards: [new MenuCard("Jotter"), new MenuCard("IM"), new MenuCard("Sonnet"), new MenuCard("Duofold")],
            Spot: null,
            Promo: null,
            AllLabel: "Виж всички колекции"),

        new MenuEntry(
            Id: "premium",
            Label: "Премиум модели",
            IsCurrent: false,
            IsMarked: false,
            Columns:
            [
                new MenuColumn("По клас", ["Лимитирани серии", "Ръчна изработка", "Юбилейни издания"]),
                new MenuColumn("По покритие", ["Златно покритие", "Сребро", "Лак „уруши“"]),
                new MenuColumn("По бюджет", ["150 – 300 €", "300 – 600 €", "Над 600 €"]),
            ],
            Quick: [],
            Cards: [],
            Spot: null,
            Promo: new MenuPromo("Премиум селекция", "Разгледай"),
            AllLabel: null),

        Flat("komplekti", "Комплекти"),
        Flat("pisalki", "Писалки", isCurrent: true),
        Flat("himikalki", "Химикалки"),
        Flat("roleri", "Ролери"),
        Flat("aksesoari", "Аксесоари"),
        Flat("promocii", "Промоции", isMarked: true),
    ];

    private static MenuEntry Flat(string id, string label, bool isCurrent = false, bool isMarked = false) =>
        new(id, label, isCurrent, isMarked, [], [], [], null, null, null);
}