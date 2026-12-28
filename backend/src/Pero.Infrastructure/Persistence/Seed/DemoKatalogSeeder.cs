using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Stock;
using Pero.Domain.Catalog;

namespace Pero.Infrastructure.Persistence.Seed;

/// <summary>
/// Демонстрационен каталог за РАЗРАБОТКА и за защитата.
///
/// Защо го има: демото на Етап 7 иска „категория с петдесетина продукта“ —
/// филтри с броячи, подредба по цена, „Зареди още“. Същото е нужно и при
/// работа по витрината: страница без данни не показва нито едно от нещата,
/// които проучването мери.
///
/// Защо е ТУК, а не в скрипт: скриптовете в `tools/` влизат по HTTP и искат
/// парола от човек, а сеедът върви в същия процес като API-то и има база.
///
/// Два предпазителя: вика се само в Development (`Program.cs`) и само когато
/// `Seed:DemoCatalog` е включено. Освен това е ИДЕМПОТЕНТЕН — ако коренната
/// категория вече я има, не прави нищо. Инак всяко пускане на API-то би
/// добавяло петдесет продукта.
/// </summary>
public static class DemoKatalogSeeder
{
    private const string KorenSlug = "pishtashti-sredstva";

    public static async Task SeedAsync(
        PeroDbContext context,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        if (await context.Categories.AnyAsync(red => red.Slug == KorenSlug, cancellationToken))
        {
            return;
        }

        var koren = Kategoriya(context, "Писащи средства", KorenSlug, null, null, 0);

        koren.Description =
            "Писалки с перо, ролери и химикалки за ежедневно писане и за подарък. "
            + "При избора помагаме и по телефона. "
            + "Три неща решават усещането при писане: размерът на перото, материалът му и "
            + "начинът на пълнене. Перото M е най-универсално и прощава най-много; F е за "
            + "дребен почерк и тънка хартия; B и стъб перата се избират, когато почеркът "
            + "трябва да се види.";

        var pisalki = Kategoriya(
            context, "Писалки с перо", "pisalki-s-pero", koren, koren.Path, 0);

        pisalki.Description =
            "Писалки с перо от стомана, позлата и 14К злато — за първа писалка, за ежедневно "
            + "писане и за подарък. Всяка е с 2 години гаранция. "
            + "Стоманеното перо е по-твърдо и по-издръжливо: правилният избор за първа "
            + "писалка. Златното (14К) е по-меко и се приспособява към натиска.";

        var roleri = Kategoriya(context, "Ролери", "roleri", koren, koren.Path, 1);
        var himikalki = Kategoriya(context, "Химикалки", "himikalki", koren, koren.Path, 2);

        var marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = "Перо",
            Slug = "pero",
            Description = "Собствената марка на магазина.",
            IsActive = true,
        };

        context.Brands.Add(marka);

        var serii = new[] { "Монограм", "Атлас", "Полунощ", "Юбилей 25" }
            .Select((ime, nomer) => Seriya(context, marka, ime, nomer))
            .ToList();

        await context.SaveChangesAsync(cancellationToken);

        var pero = Atribut(context, "Размер на перото", "pero", AttributeInputKind.Select, true, 0,
            "EF е най-тънкото, B — най-широкото. Стъб перото пише широко надолу и тънко "
            + "настрани — за калиграфия.");

        var cvyat = Atribut(context, "Цвят на корпуса", "cvyat", AttributeInputKind.Swatch, true, 1,
            "Цветът на корпуса, не на мастилото.");

        var material = Atribut(context, "Материал на перото", "material",
            AttributeInputKind.Select, false, 2,
            "Стоманата е по-твърда и по-издръжлива; златото е по-меко и се приспособява "
            + "към натиска.");

        var mehanizam = Atribut(context, "Пълначен механизъм", "mehanizam",
            AttributeInputKind.Select, false, 3,
            "Патрон — сменяш пълна ампула. Конвертор — пълниш от шишенце мастило. "
            + "Помпа — мастилото се тегли направо в корпуса.");

        var pera = new[]
        {
            Stoynost(context, pero, "EF — извънтънко", "ef", null, null, 0, "EF"),
            Stoynost(context, pero, "F — тънко", "f", null, null, 1, "F"),
            Stoynost(context, pero, "M — средно", "m", null, null, 2, "M"),
            Stoynost(context, pero, "B — широко", "b", null, null, 3, "B"),
            Stoynost(context, pero, "Стъб — калиграфско", "stab", null, null, 4, "Стъб"),
        };

        var cvetove = new[]
        {
            Stoynost(context, cvyat, "Черен", "cheren", "#141413", null, 0, null),
            Stoynost(context, cvyat, "Тъмносин", "tamnosin", "#2F4B6B", null, 1, null),
            Stoynost(context, cvyat, "Бордо", "bordo", "#6B2F38", null, 2, null),
            Stoynost(context, cvyat, "Сребрист", "srebrist", "#A3A09A", null, 3, null),
            Stoynost(context, cvyat, "Златист", "zlatist", "#9C7A33", "#7A5F26", 4, null),
            Stoynost(context, cvyat, "Зелен", "zelen", "#2F6B4F", null, 5, null),
        };

        var materiali = new[]
        {
            Stoynost(context, material, "Неръждаема стомана", "stomana", null, null, 0, null),
            Stoynost(context, material, "Позлатено", "pozlateno", null, null, 1, null),
            Stoynost(context, material, "14К злато", "zlato-14k", null, null, 2, null),
        };

        var mehanizmi = new[]
        {
            Stoynost(context, mehanizam, "Патрон", "patron", null, null, 0, null),
            Stoynost(context, mehanizam, "Конвертор", "konvertor", null, null, 1, null),
            Stoynost(context, mehanizam, "Помпа", "pompa", null, null, 2, null),
        };

        // Наборът е на КОРЕНА: трите подкатегории го наследяват (Р37).
        // Промотирани са два — перото и цветът (Р66, предупреждението в
        // панела е над четири).
        Vrazka(context, koren, cvyat, 0, promotiran: true, svit: false);
        Vrazka(context, koren, pero, 1, promotiran: true, svit: false);
        Vrazka(context, koren, material, 2, promotiran: false, svit: true);
        Vrazka(context, koren, mehanizam, 3, promotiran: false, svit: true);

        await context.SaveChangesAsync(cancellationToken);

        Produkti(context, pisalki, roleri, himikalki, marka, serii,
            pero, cvyat, material, mehanizam, pera, cvetove, materiali, mehanizmi);

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Демонстрационният каталог е създаден: {Broy} продукта.",
            await context.Products.CountAsync(cancellationToken));
    }

    /// <summary>
    /// Продуктите. Имената и цените са от макета и от проучването: диапазонът
    /// 16–3230 € е истинският диапазон на прегледания конкурент, затова
    /// ценовите прагове имат какво да покажат.
    /// </summary>
    private static void Produkti(
        PeroDbContext context,
        Category pisalki,
        Category roleri,
        Category himikalki,
        Brand marka,
        List<ProductSeries> serii,
        ProductAttribute pero,
        ProductAttribute cvyat,
        ProductAttribute material,
        ProductAttribute mehanizam,
        AttributeValue[] pera,
        AttributeValue[] cvetove,
        AttributeValue[] materiali,
        AttributeValue[] mehanizmi)
    {
        var imena = new[]
        {
            "Монограм Класик", "Монограм Ретро", "Монограм Сити", "Монограм Демонстратор",
            "Атлас Голд", "Атлас Джобна", "Атлас Стомана", "Атлас Лимитед",
            "Полунощ Старт", "Полунощ Демонстратор", "Полунощ Нокс", "Полунощ Мат",
            "Юбилей 25", "Юбилей 25 Злато",
        };

        var nomer = 0;

        // Петдесет и два продукта: 26 писалки, 14 ролера, 12 химикалки.
        // Числата не са кръгли нарочно — страницирането трябва да покаже
        // непълна втора страница, както ще е и в истинския магазин.
        for (var i = 0; i < 26; i++)
        {
            var ime = $"Писалка {imena[i % imena.Length]}";
            var cena = 23.80m + (i * 17.40m);

            var produkt = Produkt(context, pisalki, marka, serii[i % serii.Count],
                ime, Slug(ime, ++nomer), ProductKind.Instrument, nomer, cena);

            // Един цвят на продукт: магазинът засега е без избор на вариант (Р211).
            Variant(context, produkt, cena, 3 + (i % 3),
                [(cvyat, cvetove[i % cvetove.Length]), (pero, pera[i % pera.Length])],
                $"PER-{nomer:D3}");

            Svoystvo(context, produkt, material, materiali[i % materiali.Length]);
            Svoystvo(context, produkt, mehanizam, mehanizmi[i % mehanizmi.Length]);
            Svoystvo(context, produkt, pero, pera[i % pera.Length]);
        }

        for (var i = 0; i < 14; i++)
        {
            var ime = $"Ролер {imena[i % imena.Length]}";
            var cena = 31m + (i * 12.50m);

            var produkt = Produkt(context, roleri, marka, serii[i % serii.Count],
                ime, Slug(ime, ++nomer), ProductKind.InstrumentSimple, nomer, cena);

            Variant(context, produkt, cena, 2 + i,
                [(cvyat, cvetove[i % cvetove.Length])], $"ROL-{nomer:D3}");

            Svoystvo(context, produkt, material, materiali[i % materiali.Length]);
        }

        for (var i = 0; i < 12; i++)
        {
            var ime = $"Химикалка {imena[i % imena.Length]}";
            var cena = 16m + (i * 9.30m);

            var produkt = Produkt(context, himikalki, marka, serii[i % serii.Count],
                ime, Slug(ime, ++nomer), ProductKind.InstrumentSimple, nomer, cena);

            Variant(context, produkt, cena, i % 4,
                [(cvyat, cvetove[(i + 2) % cvetove.Length])], $"HIM-{nomer:D3}");

            Svoystvo(context, produkt, material, materiali[i % materiali.Length]);
        }

        // Един скъп продукт, за да има какво да хване горният ценови интервал
        // („над 750 €“) — инак праговете свършват твърде ниско.
        var skap = Produkt(context, pisalki, marka, serii[3],
            "Писалка Юбилей 25, номерирана", Slug("Писалка Юбилей 25 номерирана", ++nomer),
            ProductKind.Instrument, nomer, 1420m);

        Variant(context, skap, 1420m, 1,
            [(cvyat, cvetove[4]), (pero, pera[2])], $"PER-{nomer:D3}-1");

        Svoystvo(context, skap, material, materiali[2]);
    }

    // --- Малките строители ------------------------------------------------

    /// <summary>
    /// Адресът минава през `Slug.Create` — същата транслитерация, която
    /// ползва и панелът (Р22). Номерът накрая пази уникалността: имената се
    /// повтарят нарочно, за да изглежда каталогът като истински.
    /// </summary>
    private static string Slug(string ime, int nomer) =>
        $"{Domain.Common.Slug.Create(ime)}-{nomer:D2}";

    private static Category Kategoriya(
        PeroDbContext context,
        string ime,
        string slug,
        Category? roditel,
        string? patNaRoditelya,
        int podredba)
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
            ShowInMenu = true,
        };

        kategoriya.Depth = CategoryTree.DepthOf(kategoriya.Path);

        context.Categories.Add(kategoriya);

        return kategoriya;
    }

    private static ProductSeries Seriya(
        PeroDbContext context,
        Brand marka,
        string ime,
        int podredba)
    {
        var seriya = new ProductSeries
        {
            Id = Guid.CreateVersion7(),
            BrandId = marka.Id,
            Name = ime,
            Slug = Domain.Common.Slug.Create(ime),
            SortOrder = podredba,
            IsActive = true,
        };

        context.ProductSeries.Add(seriya);

        return seriya;
    }

    private static ProductAttribute Atribut(
        PeroDbContext context,
        string ime,
        string slug,
        AttributeInputKind vid,
        bool os,
        int podredba,
        string pomosht)
    {
        var atribut = new ProductAttribute
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            InputKind = vid,
            IsVariantAxis = os,
            IsFilterable = true,
            HelpText = pomosht,
            SortOrder = podredba,
            IsActive = true,
        };

        context.Attributes.Add(atribut);

        return atribut;
    }

    private static AttributeValue Stoynost(
        PeroDbContext context,
        ProductAttribute atribut,
        string ime,
        string slug,
        string? hex,
        string? hex2,
        int podredba,
        string? kratko)
    {
        var stoynost = new AttributeValue
        {
            Id = Guid.CreateVersion7(),
            AttributeId = atribut.Id,
            Name = ime,
            Slug = slug,
            ShortLabel = kratko,
            SwatchHex = hex,
            SwatchHex2 = hex2,
            SortOrder = podredba,
            IsActive = true,
        };

        context.AttributeValues.Add(stoynost);

        return stoynost;
    }

    private static void Vrazka(
        PeroDbContext context,
        Category kategoriya,
        ProductAttribute atribut,
        int podredba,
        bool promotiran,
        bool svit) =>
        context.CategoryAttributes.Add(new CategoryAttribute
        {
            CategoryId = kategoriya.Id,
            AttributeId = atribut.Id,
            SortOrder = podredba,
            IsCollapsed = svit,
            IsPromoted = promotiran,
        });

    private static Product Produkt(
        PeroDbContext context,
        Category kategoriya,
        Brand marka,
        ProductSeries seriya,
        string ime,
        string slug,
        ProductKind tip,
        int nomer,
        decimal cena)
    {
        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = slug,
            Kind = tip,
            Status = ProductStatus.Published,
            CategoryId = kategoriya.Id,
            BrandId = marka.Id,
            ProductSeriesId = seriya.Id,
            Description =
                $"<p>{ime} е част от серия „{seriya.Name}“. Корпусът е балансиран за "
                + "дълго писане, а перото се сменя без инструменти.</p>",
            ManufacturerName = "Перо ЕООД",
            ManufacturerAddress = "гр. София, ул. Първа 1",

            // Датата расте с номера: „Най-нови“ има какво да подреди, а
            // разреждането по тип (Р64) има какво да разреди.
            PublishedAt = DateTimeOffset.UtcNow.AddDays(-120 + nomer),
            SortOrder = nomer,
        };

        produkt.SetShortDescription(
            $"<p>{ime} — за ежедневно писане и за подарък. Два години гаранция.</p>");

        context.Products.Add(produkt);

        // Връзките (Р229, И12): сийднат продукт без ред в `ProductCategories`
        // и `ProductBrands` чупи инварианта „основната е сред връзките“ още
        // преди първия тест.
        context.ProductCategories.Add(new ProductCategory
        {
            ProductId = produkt.Id,
            CategoryId = kategoriya.Id,
        });

        context.ProductBrands.Add(new ProductBrand
        {
            ProductId = produkt.Id,
            BrandId = marka.Id,
        });

        return produkt;
    }

    private static void Variant(
        PeroDbContext context,
        Product produkt,
        decimal cena,
        int nalichnost,
        (ProductAttribute Os, AttributeValue Stoynost)[] osi,
        string sku)
    {
        var variant = new ProductVariant
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            Sku = sku,
            Price = cena,
            Stock = nalichnost,
            IsActive = true,
            AxisKey = VariantAxisKey.Build(
                osi.Select(os => (os.Os.Id, os.Stoynost.Id))),
        };

        context.ProductVariants.Add(variant);
        StockLedger.DobaviNachalo(context, variant, DateTimeOffset.UtcNow);

        // Първият ред в историята, както при продукт от панела (Р203): без него
        // намаление на демо продукт излиза без зачертана цена.
        context.ProductPriceHistory.Add(
            ProductPriceHistory.Of(variant, DateTimeOffset.UtcNow, changedByUserId: null));

        foreach (var (os, stoynost) in osi)
        {
            context.ProductVariantValues.Add(new ProductVariantValue
            {
                ProductVariantId = variant.Id,
                AttributeId = os.Id,
                AttributeValueId = stoynost.Id,
            });
        }
    }

    private static void Svoystvo(
        PeroDbContext context,
        Product produkt,
        ProductAttribute atribut,
        AttributeValue stoynost) =>
        context.ProductAttributeValues.Add(new ProductAttributeValue
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt.Id,
            AttributeId = atribut.Id,
            AttributeValueId = stoynost.Id,
        });
}
