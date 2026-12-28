using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Сцената за тестовете на каталога: дърво, марка, три атрибута, продукти с
/// варианти, снимки и спецификации.
///
/// Строи се ДИРЕКТНО в базата, не през API-то, по две причини. Първата е
/// обем: тестът на страницирането иска шейсет продукта, а шейсет пъти
/// „създай продукт, създай вариант, сложи цена, публикувай“ са над двеста
/// заявки по HTTP за един тест. Втората е предмет: Етап 7 проверява ЧЕТЕНЕ —
/// писането вече има свои тестове от Етап 3, 4 и 5, и ако те паднат, падат
/// там, където е причината.
///
/// Цената на този избор е честна и се казва: сцената не минава през
/// правилата на услугите, значи може да опише състояние, което панелът не
/// позволява. Затова всичко в нея е законно състояние — публикуван продукт с
/// категория, марка, вариант с цена и наличност.
/// </summary>
public sealed record KatalogScena(
    Guid KoreniyaId,
    string KoreniyaSlug,
    Guid PeroderzhkiId,
    string PeroderzhkiSlug,
    Guid RoleriId,
    string RoleriSlug,
    string SkritaSlug,
    string PraznaSlug,
    Guid CvyatId,
    Guid MaterialId,
    Guid TegloId,
    Guid CherenId,
    Guid SinId,
    Guid ZelenId,
    Guid MesingId,
    Guid SmolaId,
    Guid PisalkaAId,
    Guid PisalkaBId,
    Guid PisalkaCId,
    Guid PatroncheId,
    string PatroncheSku);

public static class KatalogScenata
{
    public const string Prefiks = "k7";

    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static KatalogScena? _scena;

    /// <summary>
    /// Сцената, построена най-много веднъж за целия пуск. Всички тестове на
    /// каталога четат от нея — четенето не я променя, значи няма за какво да
    /// се строи наново за всеки тест.
    /// </summary>
    public static async Task<KatalogScena> Vzemi(PeroApiFactory fabrika)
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

    private static async Task<KatalogScena> Postroi(PeroDbContext baza)
    {
        var koren = Kategoriya(baza, "Писалки k7", $"{Prefiks}-pisalki", null, null, 0);
        var peroderzhki = Kategoriya(
            baza, "Перодръжки k7", $"{Prefiks}-peroderzhki", koren, koren.Path, 0);
        var roleri = Kategoriya(baza, "Ролери k7", $"{Prefiks}-roleri", koren, koren.Path, 1);
        var skrita = Kategoriya(
            baza, "Скрита k7", $"{Prefiks}-skrita", koren, koren.Path, 2, showInMenu: false);

        // Категория без нито един продукт: празният резултат там не идва от
        // филтрите, значи няма какво да се предложи.
        var prazna = Kategoriya(baza, "Празна k7", $"{Prefiks}-prazna", koren, koren.Path, 3);

        koren.Description =
            "Класически писалки с перо. Втора част от въведението. "
            + "Трета, която трябва да падне под списъка. И четвърта.";

        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = "Марка k7",
            Slug = $"{Prefiks}-marka",
            IsActive = true,
        };

        baza.Brands.Add(marka);

        var cvyat = Atribut(
            baza, "Цвят k7", $"{Prefiks}-cvyat", AttributeInputKind.Swatch, true, 0);
        var material = Atribut(
            baza, "Материал k7", $"{Prefiks}-material", AttributeInputKind.Select, false, 1);

        // Числов атрибут, отметнат като филтър. НЕ бива да стане фасет:
        // стойността му е суров текст, значи няма slug за адреса.
        var teglo = Atribut(
            baza, "Тегло k7", $"{Prefiks}-teglo", AttributeInputKind.Number, false, 2);

        teglo.Unit = "г";

        var cheren = Stoynost(baza, cvyat, "Черен", "cheren", "#141413", 0);
        var sin = Stoynost(baza, cvyat, "Син", "sin", "#2F4B6B", 1);
        var zelen = Stoynost(baza, cvyat, "Зелен", "zelen", "#2F6B4F", 2);
        var mesing = Stoynost(baza, material, "Месинг", "mesing", null, 0);
        var smola = Stoynost(baza, material, "Смола", "smola", null, 1);

        // Наборът е на КОРЕНА: подкатегориите го наследяват (Р37). Точно това
        // проверява и тестът за фасетите на „Перодръжки“.
        Vrazka(baza, koren, cvyat, 0, promotiran: true);
        Vrazka(baza, koren, material, 1, promotiran: false);
        Vrazka(baza, koren, teglo, 2, promotiran: false);

        await baza.SaveChangesAsync();

        return await Produkti(baza, koren, peroderzhki, roleri, skrita, prazna, marka,
            cvyat, material, teglo, cheren, sin, zelen, mesing, smola);
    }

    private static async Task<KatalogScena> Produkti(
        PeroDbContext baza,
        Category koren,
        Category peroderzhki,
        Category roleri,
        Category skrita,
        Category prazna,
        Brand marka,
        ProductAttribute cvyat,
        ProductAttribute material,
        ProductAttribute teglo,
        AttributeValue cheren,
        AttributeValue sin,
        AttributeValue zelen,
        AttributeValue mesing,
        AttributeValue smola)
    {
        // Писалка A: два варианта по цвят с РАЗЛИЧНИ цени (40 и 60) — картата
        // трябва да покаже диапазон. Синият е изчерпан, значи мострата му е
        // изчерпана, но продуктът е наличен.
        var a = Produkt(baza, peroderzhki, marka, "Писалка A k7", $"{Prefiks}-pisalka-a",
            ProductKind.Instrument, dni: 1);
        Variant(baza, a, 40m, 3, cvyat, cheren, $"{Prefiks}-a-cheren");
        Variant(baza, a, 60m, 0, cvyat, sin, $"{Prefiks}-a-sin");
        Svoystvo(baza, a, material, mesing);
        Svoystvo(baza, a, teglo, "31");
        Snimka(baza, a, 0, "Писалка A отпред");
        Snimka(baza, a, 1, "Писалка A отзад");

        // Писалка B: един вариант, точна цена, смола.
        var b = Produkt(baza, peroderzhki, marka, "Писалка B k7", $"{Prefiks}-pisalka-b",
            ProductKind.Instrument, dni: 2);
        Variant(baza, b, 120m, 5, cvyat, cheren, $"{Prefiks}-b-cheren");
        Svoystvo(baza, b, material, smola);

        // Писалка C: скъпа и напълно изчерпана — „Изчерпан“ в картата и
        // последна при „Препоръчани“.
        var c = Produkt(baza, peroderzhki, marka, "Писалка C k7", $"{Prefiks}-pisalka-c",
            ProductKind.Instrument, dni: 3);
        Variant(baza, c, 900m, 0, cvyat, zelen, $"{Prefiks}-c-zelen");
        Svoystvo(baza, c, material, mesing);

        // Патронче: друг ТИП, за да има какво да разреди „Препоръчани“.
        // Артикулният му номер е целта на теста за търсене по номер.
        var patronche = Produkt(baza, peroderzhki, marka, "Патронче D k7",
            $"{Prefiks}-patronche-d", ProductKind.Consumable, dni: 4);
        var patroncheSku = $"{Prefiks}-SKU-777";
        Variant(baza, patronche, 5m, 10, null, null, patroncheSku);

        // Чернова и скрит: нито един от двата не бива да се появи в каталога.
        var chernova = Produkt(baza, peroderzhki, marka, "Чернова k7", $"{Prefiks}-chernova",
            ProductKind.Instrument, dni: 5, sastoyanie: ProductStatus.Draft);
        Variant(baza, chernova, 70m, 2, cvyat, cheren, null);

        var skrit = Produkt(baza, peroderzhki, marka, "Скрит k7", $"{Prefiks}-skrit",
            ProductKind.Instrument, dni: 6, sastoyanie: ProductStatus.Hidden);
        Variant(baza, skrit, 80m, 2, cvyat, sin, $"{Prefiks}-skrit-sin");

        // Продукт в скритата подкатегория: страницата на корена го включва
        // (той е публикуван), но плочка за категорията му няма.
        var vSkrita = Produkt(baza, skrita, marka, "В скрита k7", $"{Prefiks}-v-skrita",
            ProductKind.Accessory, dni: 7);
        Variant(baza, vSkrita, 15m, 1, null, null, $"{Prefiks}-v-skrita-sku");

        // Шейсет продукта за страницирането: 48 на първата страница, 12 на
        // втората (критерий 1).
        for (var nomer = 1; nomer <= 60; nomer++)
        {
            var mnogo = Produkt(baza, roleri, marka, $"Ролер {nomer:D2} k7",
                $"{Prefiks}-roler-{nomer:D2}", ProductKind.Instrument, dni: 10 + nomer);

            Variant(baza, mnogo, 10m + nomer, nomer % 3, null, null,
                $"{Prefiks}-roler-{nomer:D2}-sku");
        }

        await baza.SaveChangesAsync();

        return new KatalogScena(
            koren.Id, koren.Slug,
            peroderzhki.Id, peroderzhki.Slug,
            roleri.Id, roleri.Slug,
            skrita.Slug,
            prazna.Slug,
            cvyat.Id, material.Id, teglo.Id,
            cheren.Id, sin.Id, zelen.Id, mesing.Id, smola.Id,
            a.Id, b.Id, c.Id, patronche.Id, patroncheSku);
    }

    private static Category Kategoriya(
        PeroDbContext baza,
        string ime,
        string slug,
        Category? roditel,
        string? patNaRoditelya,
        int podredba,
        bool showInMenu = true)
    {
        var id = Guid.CreateVersion7();

        var kategoriya = new Category
        {
            Id = id,
            ParentId = roditel?.Id,
            Path = CategoryTree.BuildPath(patNaRoditelya, id),
            Name = ime,
            Slug = slug,
            SortOrder = podredba,
            IsActive = true,
            ShowInMenu = showInMenu,
        };

        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);

        baza.Categories.Add(kategoriya);

        return kategoriya;
    }

    private static ProductAttribute Atribut(
        PeroDbContext baza,
        string ime,
        string slug,
        AttributeInputKind vid,
        bool os,
        int podredba)
    {
        var atribut = new ProductAttribute
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            InputKind = vid,
            IsVariantAxis = os,
            IsFilterable = true,

            // Помощният текст е задължителен за ос и за филтър (Р31). Сцената
            // го носи, защото инак описва състояние, което услугата отказва.
            HelpText = $"Какво значи „{ime}“.",
            SortOrder = podredba,
            IsActive = true,
        };

        baza.Attributes.Add(atribut);

        return atribut;
    }

    private static AttributeValue Stoynost(
        PeroDbContext baza,
        ProductAttribute atribut,
        string ime,
        string slug,
        string? hex,
        int podredba)
    {
        var stoynost = new AttributeValue
        {
            Id = Guid.CreateVersion7(),
            AttributeId = atribut.Id,
            Name = ime,
            Slug = slug,
            SwatchHex = hex,
            SortOrder = podredba,
            IsActive = true,
        };

        baza.AttributeValues.Add(stoynost);

        return stoynost;
    }

    private static void Vrazka(
        PeroDbContext baza,
        Category kategoriya,
        ProductAttribute atribut,
        int podredba,
        bool promotiran)
    {
        baza.CategoryAttributes.Add(new CategoryAttribute
        {
            CategoryId = kategoriya.Id,
            AttributeId = atribut.Id,
            SortOrder = podredba,
            IsCollapsed = podredba >= 2,
            IsPromoted = promotiran,
        });
    }

    private static Product Produkt(
        PeroDbContext baza,
        Category kategoriya,
        Brand marka,
        string ime,
        string slug,
        ProductKind tip,
        int dni,
        ProductStatus sastoyanie = ProductStatus.Published)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = tip,
            Status = sastoyanie,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            Description = $"<p>Описание на {ime}.</p>",
            ManufacturerName = "Производител k7",
            ManufacturerAddress = "гр. София, ул. Първа 1",

            // Датата расте с номера: „Най-нови“ и разреждането по тип се
            // мерят по нея, значи тя трябва да е различна за всеки продукт.
            PublishedAt = sastoyanie == ProductStatus.Draft
                ? null
                : new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(dni),
        };

        produkt.SetShortDescription($"Кратко описание на {ime}.");

        baza.Products.Add(produkt);

        // Връзките (Р229): продукт без ред в тях чупи инварианта „основната е
        // сред връзките“, а каталогът чете именно връзките.
        baza.ProductCategories.Add(new ProductCategory
        {
            ProductId = produkt.Id,
            CategoryId = kategoriya.Id,
        });

        baza.ProductBrands.Add(new ProductBrand
        {
            ProductId = produkt.Id,
            BrandId = marka.Id,
        });

        return produkt;
    }

    private static void Variant(
        PeroDbContext baza,
        Product produkt,
        decimal cena,
        int nalichnost,
        ProductAttribute? os,
        AttributeValue? stoynost,
        string? sku)
    {
        var variant = new ProductVariant
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            Sku = sku,
            Price = cena,
            Stock = nalichnost,
            IsActive = true,
            AxisKey = os is not null && stoynost is not null
                ? VariantAxisKey.Build([(os.Id, stoynost.Id)])
                : string.Empty,
        };

        baza.ProductVariants.Add(variant);

        if (os is null || stoynost is null)
        {
            return;
        }

        baza.ProductVariantValues.Add(new ProductVariantValue
        {
            ProductVariantId = variant.Id,
            AttributeId = os.Id,
            AttributeValueId = stoynost.Id,
        });
    }

    private static void Svoystvo(
        PeroDbContext baza,
        Product produkt,
        ProductAttribute atribut,
        AttributeValue stoynost) =>
        baza.ProductAttributeValues.Add(new ProductAttributeValue
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            AttributeId = atribut.Id,
            AttributeValueId = stoynost.Id,
        });

    private static void Svoystvo(
        PeroDbContext baza,
        Product produkt,
        ProductAttribute atribut,
        string surova) =>
        baza.ProductAttributeValues.Add(new ProductAttributeValue
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            AttributeId = atribut.Id,
            RawValue = surova,
        });

    /// <summary>
    /// Снимка в галерията. `MediaAssetId` е произволно ид: картата връща само
    /// него, а отдаването на файла си има свои тестове от Етап 2.
    /// </summary>
    private static void Snimka(PeroDbContext baza, Product produkt, int podredba, string alt) =>
        baza.ProductImages.Add(new ProductImage
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            MediaAssetId = Guid.CreateVersion7(),
            SortOrder = podredba,
            Role = podredba == 0 ? ProductImageRole.Main : null,
            AltText = alt,
        });
}
