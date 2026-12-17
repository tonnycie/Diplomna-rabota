using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Сцената за тестовете на продуктовата страница. Строи се директно в базата,
/// по същите причини като <see cref="KatalogScena"/>: предметът тук е ЧЕТЕНЕ.
///
/// Своя сцена, а не разширение на каталожната, защото продуктовата страница
/// иска неща, които каталожната нарочно няма: две оси на един продукт с
/// ЛИПСВАЩО съчетание, история на цените, галерия с роли, акценти, група
/// спецификации, съвместимост в двете посоки и свален от продажба продукт.
/// Напъхани в общата сцена, те биха променили броячите на Етап 7 — а тест,
/// който пада, защото друг тест е добавил продукт, е най-скъпият вид тест.
/// </summary>
public sealed record ProduktScena(
    Guid KategoriyaId,
    string KategoriyaSlug,
    string MarkaSlug,
    string SeriyaSlug,

    // Писалката: две оси, три варианта, едно невъзможно съчетание.
    Guid PisalkaId,
    string PisalkaSlug,
    string SkuCherenEF,
    string SkuCherenM,
    string SkuSinEF,

    Guid CvyatId,
    Guid PeroId,
    Guid CherenId,
    Guid SinId,
    Guid EfId,
    Guid MId,

    // Консумативът: другата посока на съвместимостта.
    string PatroncheSlug,

    // Свален от продажба: 410.
    string SvalenSlug,

    // Чернова: страница с `noindex`, не отказ.
    string ChernovaSlug,

    // Най-слабият случай: аксесоар без оси, без гравиране, без акценти.
    string AksesoarSlug,

    // Втори инструмент в същата категория — за алтернативите.
    string DrugaPisalkaSlug);

public static partial class ProduktScenata
{
    public const string Prefiks = "k8";

    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static ProduktScena? _scena;

    public static async Task<ProduktScena> Vzemi(PeroApiFactory fabrika)
    {
        if (_scena is not null)
        {
            return _scena;
        }

        await Vrata.WaitAsync();

        try
        {
            if (_scena is not null)
            {
                return _scena;
            }

            _scena = await fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                return await Postroi(baza);
            });

            return _scena;
        }
        finally
        {
            Vrata.Release();
        }
    }

    private static async Task<ProduktScena> Postroi(PeroDbContext baza)
    {
        var kategoriya = new Category
        {
            Id = Guid.CreateVersion7(),
            Name = "Писалки k8",
            Slug = $"{Prefiks}-pisalki",
            IsActive = true,
            ShowInMenu = true,
        };

        kategoriya.Path = CategoryTree.BuildPath(null, kategoriya.Id);
        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);
        baza.Categories.Add(kategoriya);

        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = "Марка k8",
            Slug = $"{Prefiks}-marka",
            IsActive = true,
        };

        baza.Brands.Add(marka);

        var seriya = new ProductSeries
        {
            Id = Guid.CreateVersion7(),
            BrandId = marka.Id,
            Name = "Серия k8",
            Slug = $"{Prefiks}-seriya",
            IsActive = true,
        };

        baza.ProductSeries.Add(seriya);

        // Група за спецификациите: ред без група отива в „Общи“, значи и
        // двата случая трябва да ги има в сцената.
        var grupa = new AttributeGroup
        {
            Id = Guid.CreateVersion7(),
            Name = "Перо k8",
            SortOrder = 0,
        };

        baza.AttributeGroups.Add(grupa);

        var cvyat = Atribut(baza, "Цвят k8", $"{Prefiks}-cvyat", AttributeInputKind.Swatch, true, 0, null);
        var pero = Atribut(baza, "Перо k8", $"{Prefiks}-pero", AttributeInputKind.Select, true, 1, grupa);
        var material = Atribut(baza, "Материал k8", $"{Prefiks}-material", AttributeInputKind.Select, false, 2, grupa);
        var dalzhina = Atribut(baza, "Дължина k8", $"{Prefiks}-dalzhina", AttributeInputKind.Number, false, 3, null);

        dalzhina.Unit = "мм";

        var cheren = Stoynost(baza, cvyat, "Черен", "cheren", "#141413", 0);
        var sin = Stoynost(baza, cvyat, "Син", "sin", "#2F4B6B", 1);
        var ef = Stoynost(baza, pero, "EF", "ef", null, 0);
        var m = Stoynost(baza, pero, "M", "m", null, 1);
        var zlato = Stoynost(baza, material, "14K злато", "zlato", null, 0);

        // --- Писалката -------------------------------------------------
        var pisalka = Produkt(baza, kategoriya, marka, seriya, "Писалка k8", $"{Prefiks}-pisalka",
            ProductKind.Instrument, 10);

        pisalka.EngravingAllowed = true;
        pisalka.EngravingMaxChars = 26;
        pisalka.EngravingPrice = 12m;
        pisalka.EngravingExtraDays = 2;
        pisalka.SafetyWarnings = "Не е играчка.";

        // Черен + EF (наличен), черен + M (изчерпан), син + EF (наличен).
        // „Син + M“ НЯМА — това е невъзможното съчетание, различно от
        // изчерпаното, и точно него проверява критерий 3.
        var cherenEf = Variant(baza, pisalka, 100m, 5, $"{Prefiks}-CH-EF",
            [(cvyat, cheren), (pero, ef)]);

        Variant(baza, pisalka, 120m, 0, $"{Prefiks}-CH-M", [(cvyat, cheren), (pero, m)]);
        Variant(baza, pisalka, 110m, 3, $"{Prefiks}-SI-EF", [(cvyat, sin), (pero, ef)]);

        // История на цените за правилото от 30 дни (Р78): цената е била 140
        // преди 40 дни и 130 преди 10. Най-ниската от прозореца е 130, значи
        // зачертаното при текуща цена 100 е 130, а НЕ 140.
        Istoriya(baza, cherenEf, 140m, dni: 40);
        Istoriya(baza, cherenEf, 130m, dni: 10);

        Snimka(baza, pisalka, 2, ProductImageRole.Main, "Главна");
        Snimka(baza, pisalka, 0, ProductImageRole.Scale, "До монета");
        Snimka(baza, pisalka, 1, null, "Детайл");

        // Две свойства в група, едното акцент; едно сурово без група.
        Svoystvo(baza, pisalka, material, zlato, akcent: true);
        Svoystvo(baza, pisalka, pero, ef, akcent: false);
        SurovoSvoystvo(baza, pisalka, dalzhina, "139", akcent: true);

        // --- Консумативът ----------------------------------------------
        var patronche = Produkt(baza, kategoriya, marka, null, "Патронче k8", $"{Prefiks}-patronche",
            ProductKind.Consumable, 5);

        patronche.EngravingAllowed = true; // Нарочно: типът пак отрязва секцията.

        Variant(baza, patronche, 6m, 50, $"{Prefiks}-PA", []);
        Snimka(baza, patronche, 0, ProductImageRole.Main, "Патронче");

        // Посоката е една и домейнът я казва: `ProductId` е КОНСУМАТИВЪТ,
        // `CompatibleWithProductId` — инструментът, на който пасва. Сцената
        // дълго го пишеше наопаки и се съгласуваше с еднакво обърнатата
        // услуга, затова двата теста минаваха, а витрината показваше празно.
        baza.ProductCompatibility.Add(new ProductCompatibility
        {
            ProductId = patronche.Id,
            CompatibleWithProductId = pisalka.Id,
            SortOrder = 0,
        });

        // --- Останалите --------------------------------------------------
        var svalen = Produkt(baza, kategoriya, marka, null, "Свален k8", $"{Prefiks}-svalen",
            ProductKind.Instrument, 1, ProductStatus.Hidden);

        Variant(baza, svalen, 90m, 0, $"{Prefiks}-SV", []);

        var chernova = Produkt(baza, kategoriya, marka, null, "Чернова k8", $"{Prefiks}-chernova",
            ProductKind.Instrument, 2, ProductStatus.Draft);

        Variant(baza, chernova, 80m, 1, $"{Prefiks}-CN", []);

        var aksesoar = Produkt(baza, kategoriya, marka, null, "Аксесоар k8", $"{Prefiks}-aksesoar",
            ProductKind.Accessory, 3);

        Variant(baza, aksesoar, 20m, 2, $"{Prefiks}-AK", []);
        Snimka(baza, aksesoar, 0, ProductImageRole.Main, "Аксесоар");

        var druga = Produkt(baza, kategoriya, marka, null, "Друга писалка k8",
            $"{Prefiks}-druga-pisalka", ProductKind.Instrument, 4);

        Variant(baza, druga, 105m, 4, $"{Prefiks}-DR", []);
        Snimka(baza, druga, 0, ProductImageRole.Main, "Друга");

        await baza.SaveChangesAsync();

        return new ProduktScena(
            kategoriya.Id,
            kategoriya.Slug,
            marka.Slug,
            seriya.Slug,
            pisalka.Id,
            pisalka.Slug,
            $"{Prefiks}-CH-EF",
            $"{Prefiks}-CH-M",
            $"{Prefiks}-SI-EF",
            cvyat.Id,
            pero.Id,
            cheren.Id,
            sin.Id,
            ef.Id,
            m.Id,
            patronche.Slug,
            svalen.Slug,
            chernova.Slug,
            aksesoar.Slug,
            druga.Slug);
    }
}
