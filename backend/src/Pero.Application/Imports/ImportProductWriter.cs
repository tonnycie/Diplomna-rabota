using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Media;
using Pero.Application.Stock;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Imports;
using Pero.Domain.Stock;

namespace Pero.Application.Imports;

/// <summary>Контекстът на записването — еднакъв за всички продукти от пуска.</summary>
public sealed record ImportWriteContext(
    ImportSource Source,
    decimal KursDelitel,
    Guid? UserId);

/// <summary>Какво стана с един продукт.</summary>
public sealed class ImportWriteResult
{
    public bool Created { get; set; }

    public Guid ProductId { get; set; }

    /// <summary>„ID“-то на реда във файла — по него се връзват „По-скъпи“ след всички.</summary>
    public string? FileNumber { get; set; }

    public List<PlanBelezhka> Belezhki { get; } = [];

    public int ImagesDownloaded { get; set; }

    public int ImagesFailed { get; set; }

    public List<string> NoviKategorii { get; } = [];

    public List<string> NoviMarki { get; } = [];

    public List<string> NoviTagove { get; } = [];

    public List<string> NoviSerii { get; } = [];

    /// <summary>Суровите референции за втория пас (SKU или `id:N`).</summary>
    public List<string> Upsells { get; } = [];

    public List<string> CrossSells { get; } = [];
}

/// <summary>
/// Записва ЕДИН продукт от плана — в своя транзакция, затова прекъснат импорт
/// никога не оставя половин продукт (решение 15). Извиква се в собствен scope
/// за всеки продукт: паднал продукт не замърсява ChangeTracker-а на следващия.
///
/// Правилата: празна клетка не трие (решение 8); описанията минават през
/// чистене на Gutenberg коментарите и HtmlSanitizer (решение 20, Р46);
/// липсваща категория/марка/таг се създава СКРИТА (решение 6); цените се
/// превалутират по фиксирания курс (решение 9); наличността върви по пътя на
/// склада — книгата, не голата колона (Р206).
/// </summary>
public class ImportProductWriter
{
    private readonly IPeroDbContext _context;
    private readonly StockLedger _kniga;
    private readonly IMediaService _media;
    private readonly IImportImageDownloader _teglich;
    private readonly IDateTime _clock;

    public ImportProductWriter(
        IPeroDbContext context,
        StockLedger kniga,
        IMediaService media,
        IImportImageDownloader teglich,
        IDateTime clock)
    {
        _context = context;
        _kniga = kniga;
        _media = media;
        _teglich = teglich;
        _clock = clock;
    }

    public async Task<ImportWriteResult> ApplyAsync(
        PlanProdukt plan,
        ImportWriteContext ctx,
        CancellationToken cancellationToken = default)
    {
        var rezultat = new ImportWriteResult
        {
            FileNumber = plan.Poleta.GetValueOrDefault("product_number"),
        };

        rezultat.Upsells.AddRange(plan.Upsells);
        rezultat.CrossSells.AddRange(plan.CrossSells);

        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        var produkt = await ZarediIliSazdayAsync(plan, ctx, rezultat, cancellationToken);

        PopalniProdukta(plan, ctx, produkt);

        await TaksonomiiAsync(plan, produkt, rezultat, cancellationToken);

        await VariantiAsync(plan, ctx, produkt, rezultat, cancellationToken);

        // След вариантите: осите може да са вдигнали IsVariantAxis на атрибут.
        await SpecifikaciiAsync(plan, produkt, cancellationToken);

        await SnimkiAsync(plan, produkt, rezultat, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        rezultat.ProductId = produkt.Id;

        return rezultat;
    }

    // --- Продуктът -------------------------------------------------------------

    private async Task<Product> ZarediIliSazdayAsync(
        PlanProdukt plan,
        ImportWriteContext ctx,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        if (plan.MatchProductId is { } id)
        {
            var nameren = await _context.Products
                .Include(red => red.Variants)
                    .ThenInclude(variant => variant.Values)
                .Include(red => red.Images)
                .FirstOrDefaultAsync(red => red.Id == id, cancellationToken)
                ?? throw new InvalidOperationException("Продуктът от мачването изчезна по пътя.");

            return nameren;
        }

        rezultat.Created = true;

        var produkt = new Product
        {
            Id = Guid.CreateVersion7(),

            // Импортът никога не публикува (решение 5): новото е чернова,
            // каквото и да твърди файлът.
            Status = ProductStatus.Draft,
            Kind = ProductKind.Instrument,
            Slug = await UnikalenAdresAsync(plan, cancellationToken),
        };

        _context.Products.Add(produkt);

        return produkt;
    }

    private async Task<string> UnikalenAdresAsync(PlanProdukt plan, CancellationToken cancellationToken)
    {
        var osnova = plan.Poleta.GetValueOrDefault("slug");

        if (string.IsNullOrEmpty(osnova))
        {
            osnova = Slug.Create(plan.Ime);
        }

        if (osnova.Length == 0)
        {
            osnova = "produkt";
        }

        return await SvobodenAsync(
            osnova,
            kandidat => _context.Products.AnyAsync(red => red.Slug == kandidat, cancellationToken));
    }

    /// <summary>Първият свободен от „основа“, „основа-2“, „основа-3“…</summary>
    private static async Task<string> SvobodenAsync(string osnova, Func<string, Task<bool>> zaet)
    {
        var kandidat = osnova;

        for (var broy = 2; await zaet(kandidat); broy++)
        {
            kandidat = $"{osnova}-{broy}";
        }

        return kandidat;
    }

    private static void PopalniProdukta(PlanProdukt plan, ImportWriteContext ctx, Product produkt)
    {
        var poleta = plan.Poleta;

        if (poleta.TryGetValue("name", out var ime))
        {
            produkt.Name = ime;
        }

        if (poleta.TryGetValue("product_kind", out var vid)
            && Enum.TryParse<ProductKind>(vid, ignoreCase: true, out var tip))
        {
            produkt.Kind = tip;
        }

        // Описанията: Gutenberg коментарите се махат изцяло (решение 20), а
        // HTML-ът минава през същото чистене, както от панела (Р46).
        if (poleta.TryGetValue("short_description", out var kratko))
        {
            produkt.SetShortDescription(GutenbergText.Clean(kratko));
        }

        if (poleta.TryGetValue("description", out var opisanie))
        {
            produkt.Description = HtmlSanitizer.Clean(GutenbergText.Clean(opisanie));
        }

        if (poleta.TryGetValue("meta_title", out var metaZaglavie))
        {
            produkt.MetaTitle = metaZaglavie;
        }

        if (poleta.TryGetValue("meta_description", out var metaOpisanie))
        {
            produkt.MetaDescription = metaOpisanie;
        }

        if (poleta.TryGetValue("manufacturer_name", out var proizvoditel))
        {
            produkt.ManufacturerName = proizvoditel;
        }

        if (poleta.TryGetValue("manufacturer_address", out var adresNaProizvoditelya))
        {
            produkt.ManufacturerAddress = adresNaProizvoditelya;
        }

        if (poleta.TryGetValue("eu_responsible_name", out var otgovornik))
        {
            produkt.EuResponsibleName = otgovornik;
        }

        if (poleta.TryGetValue("eu_responsible_address", out var adresNaOtgovornika))
        {
            produkt.EuResponsibleAddress = adresNaOtgovornika;
        }

        if (poleta.TryGetValue("safety_warnings", out var preduprezhdeniya))
        {
            produkt.SafetyWarnings = preduprezhdeniya;
        }

        if (ImportPlanner.Stoynosti.DaNe(poleta.GetValueOrDefault("engraving_allowed")) is { } gravirane)
        {
            produkt.EngravingAllowed = gravirane;
        }

        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("engraving_max_chars")) is { } znaci)
        {
            produkt.EngravingMaxChars = znaci;
        }

        if (ImportPlanner.Stoynosti.Chislo(poleta.GetValueOrDefault("engraving_price")) is { } cenaGravirane)
        {
            produkt.EngravingPrice = Prevalutirana(cenaGravirane, ctx.KursDelitel);
        }

        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("engraving_extra_days")) is { } dni)
        {
            produkt.EngravingExtraDays = dni;
        }

        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("sort_order")) is { } podredba)
        {
            produkt.SortOrder = podredba;
        }
    }

    private static decimal Prevalutirana(decimal suma, decimal kursDelitel) =>
        kursDelitel == 1m
            ? suma
            : Math.Round(suma / kursDelitel, 2, MidpointRounding.AwayFromZero);

    // --- Таксономиите (решение 6: създават се скрити) -----------------------------

    private async Task TaksonomiiAsync(
        PlanProdukt plan,
        Product produkt,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        // Категориите: пътищата от файла, основната първа.
        var listaNaKategorii = new List<Category>();

        foreach (var pat in plan.Kategorii)
        {
            var list = await KategoriyaPoPatAsync(pat, rezultat, cancellationToken);

            if (list is not null && listaNaKategorii.All(red => red.Id != list.Id))
            {
                listaNaKategorii.Add(list);
            }
        }

        if (listaNaKategorii.Count == 0 && produkt.CategoryId == Guid.Empty)
        {
            // Продукт без категория не съществува в модела ни — новите без
            // колона „Категории“ отиват в скритата „Импортирани“.
            listaNaKategorii.Add(await SluzhebnaKategoriyaAsync(rezultat, cancellationToken));
        }

        if (listaNaKategorii.Count > 0)
        {
            produkt.CategoryId = listaNaKategorii[0].Id;

            var nalichni = await _context.ProductCategories
                .Where(vrazka => vrazka.ProductId == produkt.Id)
                .Select(vrazka => vrazka.CategoryId)
                .ToListAsync(cancellationToken);

            foreach (var kategoriya in listaNaKategorii)
            {
                if (!nalichni.Contains(kategoriya.Id))
                {
                    _context.ProductCategories.Add(new ProductCategory
                    {
                        ProductId = produkt.Id,
                        CategoryId = kategoriya.Id,
                    });
                }
            }
        }

        // Марките.
        var marki = new List<Brand>();

        foreach (var ime in plan.Marki)
        {
            var marka = await MarkaAsync(ime, rezultat, cancellationToken);

            if (marki.All(red => red.Id != marka.Id))
            {
                marki.Add(marka);
            }
        }

        if (marki.Count == 0 && produkt.BrandId == Guid.Empty)
        {
            marki.Add(await SluzhebnaMarkaAsync(rezultat, cancellationToken));
        }

        if (marki.Count > 0)
        {
            produkt.BrandId = marki[0].Id;

            var nalichni = await _context.ProductBrands
                .Where(vrazka => vrazka.ProductId == produkt.Id)
                .Select(vrazka => vrazka.BrandId)
                .ToListAsync(cancellationToken);

            foreach (var marka in marki)
            {
                if (!nalichni.Contains(marka.Id))
                {
                    _context.ProductBrands.Add(new ProductBrand
                    {
                        ProductId = produkt.Id,
                        BrandId = marka.Id,
                    });
                }
            }
        }

        // Таговете: добавят се липсващите; нищо не се маха.
        if (plan.Tagove.Count > 0)
        {
            var nalichni = await _context.ProductTags
                .Where(vrazka => vrazka.ProductId == produkt.Id)
                .Select(vrazka => vrazka.Tag!.Name)
                .ToListAsync(cancellationToken);

            foreach (var ime in plan.Tagove)
            {
                if (nalichni.Contains(ime, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                var tag = await TagAsync(ime, rezultat, cancellationToken);

                _context.ProductTags.Add(new ProductTag
                {
                    ProductId = produkt.Id,
                    TagId = tag.Id,
                });
            }
        }

        // Серията — под първата марка; без марка няма къде да застане.
        if (!string.IsNullOrEmpty(plan.Seriya))
        {
            if (produkt.BrandId == Guid.Empty)
            {
                rezultat.Belezhki.Add(new PlanBelezhka(
                    plan.RowNumber,
                    $"Серията „{plan.Seriya}“ е пропусната: редът няма марка, а серията живее под марка.",
                    Warning: true,
                    plan.Surov));
            }
            else
            {
                var seriya = await SeriyaAsync(plan.Seriya, produkt.BrandId, rezultat, cancellationToken);

                produkt.ProductSeriesId = seriya.Id;
            }
        }
    }

    private async Task<Category?> KategoriyaPoPatAsync(
        string[] pat,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        Category? roditel = null;
        var izvarveni = new List<string>();

        foreach (var ime in pat)
        {
            izvarveni.Add(ime);

            var roditelId = roditel?.Id;

            var tekushta = Lokalna(_context.Categories.Local, kategoriya =>
                    kategoriya.ParentId == roditelId
                    && string.Equals(kategoriya.Name, ime, StringComparison.OrdinalIgnoreCase))
                ?? await _context.Categories.FirstOrDefaultAsync(
                    kategoriya => kategoriya.ParentId == roditelId && kategoriya.Name == ime,
                    cancellationToken);

            if (tekushta is null)
            {
                tekushta = new Category
                {
                    Id = Guid.CreateVersion7(),
                    ParentId = roditelId,
                    Name = ime,
                    Slug = await SvobodenAdresNaKategoriyaAsync(ime, cancellationToken),

                    // Скрита, докато собственикът не я прегледа (решение 6).
                    IsActive = false,
                    ShowInMenu = false,
                };

                tekushta.Path = CategoryTree.BuildPath(roditel?.Path, tekushta.Id);
                tekushta.Depth = CategoryTree.DepthOf(tekushta.Path);

                _context.Categories.Add(tekushta);
                rezultat.NoviKategorii.Add(string.Join(" > ", izvarveni));
            }

            roditel = tekushta;
        }

        return roditel;
    }

    private Task<string> SvobodenAdresNaKategoriyaAsync(string ime, CancellationToken cancellationToken)
    {
        var osnova = Osnova(ime);

        return SvobodenAsync(osnova, async kandidat =>
            Lokalna(_context.Categories.Local, kategoriya =>
                string.Equals(kategoriya.Slug, kandidat, StringComparison.Ordinal)) is not null
            || await _context.Categories.AnyAsync(red => red.Slug == kandidat, cancellationToken));
    }

    private async Task<Category> SluzhebnaKategoriyaAsync(
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        var kategoriya = await KategoriyaPoPatAsync(
            ["Импортирани"], rezultat, cancellationToken);

        return kategoriya!;
    }

    private async Task<Brand> MarkaAsync(
        string ime,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        var marka = Lokalna(_context.Brands.Local, red =>
                string.Equals(red.Name, ime, StringComparison.OrdinalIgnoreCase))
            ?? await _context.Brands.FirstOrDefaultAsync(red => red.Name == ime, cancellationToken);

        if (marka is not null)
        {
            return marka;
        }

        marka = new Brand
        {
            Id = Guid.CreateVersion7(),
            Name = ime,
            Slug = await SvobodenAsync(Osnova(ime), async kandidat =>
                Lokalna(_context.Brands.Local, red =>
                    string.Equals(red.Slug, kandidat, StringComparison.Ordinal)) is not null
                || await _context.Brands.AnyAsync(red => red.Slug == kandidat, cancellationToken)),
            IsActive = false,
        };

        _context.Brands.Add(marka);
        rezultat.NoviMarki.Add(ime);

        return marka;
    }

    private Task<Brand> SluzhebnaMarkaAsync(
        ImportWriteResult rezultat,
        CancellationToken cancellationToken) =>
        MarkaAsync("Импортирани", rezultat, cancellationToken);

    private async Task<Tag> TagAsync(
        string ime,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        var tag = Lokalna(_context.Tags.Local, red =>
                string.Equals(red.Name, ime, StringComparison.OrdinalIgnoreCase))
            ?? await _context.Tags.FirstOrDefaultAsync(red => red.Name == ime, cancellationToken);

        if (tag is not null)
        {
            return tag;
        }

        tag = new Tag
        {
            Id = Guid.CreateVersion7(),

            // Свободен етикет: безопасният вид — няма публична страница,
            // докато собственикът не реши друго.
            Kind = TagKind.Free,
            Name = ime,
            Slug = await SvobodenAsync(Osnova(ime), async kandidat =>
                Lokalna(_context.Tags.Local, red =>
                    red.Kind == TagKind.Free
                    && string.Equals(red.Slug, kandidat, StringComparison.Ordinal)) is not null
                || await _context.Tags.AnyAsync(
                    red => red.Kind == TagKind.Free && red.Slug == kandidat, cancellationToken)),
            IsActive = false,
        };

        _context.Tags.Add(tag);
        rezultat.NoviTagove.Add(ime);

        return tag;
    }

    private async Task<ProductSeries> SeriyaAsync(
        string ime,
        Guid brandId,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        var seriya = Lokalna(_context.ProductSeries.Local, red =>
                red.BrandId == brandId
                && string.Equals(red.Name, ime, StringComparison.OrdinalIgnoreCase))
            ?? await _context.ProductSeries.FirstOrDefaultAsync(
                red => red.BrandId == brandId && red.Name == ime, cancellationToken);

        if (seriya is not null)
        {
            return seriya;
        }

        seriya = new ProductSeries
        {
            Id = Guid.CreateVersion7(),
            BrandId = brandId,
            Name = ime,
            Slug = await SvobodenAsync(Osnova(ime), async kandidat =>
                Lokalna(_context.ProductSeries.Local, red =>
                    string.Equals(red.Slug, kandidat, StringComparison.Ordinal)) is not null
                || await _context.ProductSeries.AnyAsync(red => red.Slug == kandidat, cancellationToken)),
            IsActive = false,
        };

        _context.ProductSeries.Add(seriya);
        rezultat.NoviSerii.Add(ime);

        return seriya;
    }

    private static T? Lokalna<T>(IEnumerable<T> lokalni, Func<T, bool> uslovie)
        where T : class =>
        lokalni.FirstOrDefault(uslovie);

    private static string Osnova(string ime)
    {
        var osnova = Slug.Create(ime);

        return osnova.Length == 0 ? "import" : osnova;
    }

    // --- Вариантите ---------------------------------------------------------------

    private async Task VariantiAsync(
        PlanProdukt plan,
        ImportWriteContext ctx,
        Product produkt,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        var zapisani = 0;

        foreach (var variant in plan.Varianti)
        {
            if (variant.Greshki.Count > 0)
            {
                foreach (var greshka in variant.Greshki)
                {
                    rezultat.Belezhki.Add(new PlanBelezhka(
                        variant.RowNumber, greshka, Warning: false, variant.Surov));
                }

                continue;
            }

            await EdinVariantAsync(plan, ctx, produkt, variant, rezultat, cancellationToken);
            zapisani++;
        }

        if (rezultat.Created && zapisani == 0)
        {
            // Продукт без нито един вариант не може да съществува (Р40) — ако
            // всички редове на вариантите са паднали, пада целият продукт.
            throw new InvalidOperationException(
                "Нито един вариант на продукта не влезе — продуктът не се създава.");
        }
    }

    private async Task EdinVariantAsync(
        PlanProdukt plan,
        ImportWriteContext ctx,
        Product produkt,
        PlanVariant planiran,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        // Осите се разрешават първи: подписът на съчетанието е и резервният
        // ключ за мачване в рамките на продукта.
        var osi = new List<(Guid AttributeId, Guid ValueId)>();

        foreach (var (imeNaAtribut, stoynost) in planiran.Osi)
        {
            var atribut = await AtributAsync(imeNaAtribut, os: true, cancellationToken);
            var red = await StoynostNaAtributAsync(atribut, stoynost, cancellationToken);

            osi.Add((atribut.Id, red.Id));
        }

        var podpis = osi.Count == 0 ? string.Empty : VariantAxisKey.Build(osi);

        var variant = planiran.MatchVariantId is { } id
            ? produkt.Variants.FirstOrDefault(red => red.Id == id)
            : produkt.Variants.FirstOrDefault(red => red.AxisKey == podpis);

        var nov = variant is null;

        if (variant is null)
        {
            variant = new ProductVariant
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt.Id,
                AxisKey = podpis,
                SortOrder = produkt.Variants.Count,
            };

            produkt.Variants.Add(variant);
            _context.ProductVariants.Add(variant);

            foreach (var (attributeId, valueId) in osi)
            {
                _context.ProductVariantValues.Add(new ProductVariantValue
                {
                    ProductVariantId = variant.Id,
                    AttributeId = attributeId,
                    AttributeValueId = valueId,
                });
            }
        }

        var poleta = planiran.Poleta;

        if (planiran.Sku is { } sku)
        {
            variant.Sku = sku;
        }

        if (planiran.Gtin is { } gtin)
        {
            variant.Gtin = gtin;
        }

        if (poleta.TryGetValue("mpn", out var mpn))
        {
            variant.Mpn = mpn;
        }

        // Цената: новото с подразбиране от старото — празна клетка не трие.
        var cena = Pari(poleta.GetValueOrDefault("price"), ctx.KursDelitel) ?? variant.Price;
        var promo = Pari(poleta.GetValueOrDefault("sale_price"), ctx.KursDelitel) ?? variant.SalePrice;

        var otDen = ImportPlanner.Stoynosti.Data(poleta.GetValueOrDefault("sale_from"));
        var doDen = ImportPlanner.Stoynosti.Data(poleta.GetValueOrDefault("sale_to"));

        var period = new SalePeriod(
            otDen is { } ot ? ShopTime.StartOfDay(ot) : variant.SaleStartsAt,
            doDen is { } do_ ? ShopTime.EndOfDay(do_) : variant.SaleEndsAt);

        var smenena = variant.SetPricing(cena, promo, period);

        if (nov || smenena)
        {
            // Редът в историята на цените (Р45) — като при панела.
            _context.ProductPriceHistory.Add(
                ProductPriceHistory.Of(variant, _clock.Now, ctx.UserId));
        }

        // Размери и опаковка.
        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("weight_grams")) is { } gramove)
        {
            variant.WeightGrams = gramove;
        }
        else if (ImportPlanner.Stoynosti.Chislo(poleta.GetValueOrDefault("wc_weight_kg")) is { } kilogrami)
        {
            variant.WeightGrams = (int)Math.Round(kilogrami * 1000m, MidpointRounding.AwayFromZero);
        }

        if (ImportPlanner.Stoynosti.Chislo(poleta.GetValueOrDefault("length_cm")) is { } dalzhina)
        {
            variant.LengthCm = dalzhina;
        }

        if (ImportPlanner.Stoynosti.Chislo(poleta.GetValueOrDefault("width_cm")) is { } shirochina)
        {
            variant.WidthCm = shirochina;
        }

        if (ImportPlanner.Stoynosti.Chislo(poleta.GetValueOrDefault("height_cm")) is { } visochina)
        {
            variant.HeightCm = visochina;
        }

        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("pack_size")) is { } vOpakovka)
        {
            variant.PackSize = vOpakovka;
        }

        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("low_stock")) is { } prag)
        {
            variant.LowStockThreshold = prag;
        }

        if (ImportPlanner.Stoynosti.Data(poleta.GetValueOrDefault("expected_on")) is { } ochakvan)
        {
            variant.ExpectedOn = ochakvan;
        }

        if (ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("sort_order")) is { } podredba
            && plan.Varianti.Count > 1)
        {
            variant.SortOrder = podredba;
        }

        // Активността: изричната колона печели; „Публикувано“ на вариация от
        // WooCommerce казва същото (1 включена, 0/-1 изключена).
        var aktiven = ImportPlanner.Stoynosti.DaNe(poleta.GetValueOrDefault("variant_active"))
            ?? (plan.Varianti.Count > 1
                ? ImportPlanner.Stoynosti.DaNe(poleta.GetValueOrDefault(ImportFields.WcPublished))
                : null);

        if (aktiven is { } vklyuchen)
        {
            variant.IsActive = vklyuchen;
        }

        await NalichnostAsync(poleta, ctx, variant, nov, cancellationToken);
    }

    /// <summary>
    /// Наличността по правилата на склада: ново число при следен вариант минава
    /// през книгата (Р206), а не през голата колона. Числото включва следенето;
    /// само „В наличност? 1/0“ без число значи неследен статус.
    /// </summary>
    private async Task NalichnostAsync(
        Dictionary<string, string> poleta,
        ImportWriteContext ctx,
        ProductVariant variant,
        bool nov,
        CancellationToken cancellationToken)
    {
        var broy = ImportPlanner.Stoynosti.Cyalo(poleta.GetValueOrDefault("stock"));
        var sledene = ImportPlanner.Stoynosti.DaNe(poleta.GetValueOrDefault("track_stock"));
        var vNalichnost = ImportPlanner.Stoynosti.DaNe(poleta.GetValueOrDefault("in_stock"));

        var statusOtFayla = Enum.TryParse<StockStatus>(
            poleta.GetValueOrDefault("stock_status"), ignoreCase: true, out var izrichen)
            ? izrichen
            : (StockStatus?)null;

        if (nov)
        {
            if (broy is { } nachalo && sledene != false)
            {
                variant.TrackStock = true;
                variant.Stock = nachalo;

                // Началният ред в книгата, както при създаване от панела.
                StockLedger.DobaviNachalo(_context, variant, _clock.Now, ctx.UserId);
            }
            else
            {
                variant.TrackStock = false;
                variant.StockStatus = statusOtFayla
                    ?? (vNalichnost == false ? StockStatus.OutOfStock : StockStatus.InStock);
            }

            return;
        }

        // Съществуващ вариант.
        if (sledene == false)
        {
            variant.TrackStock = false;

            if (statusOtFayla is { } status)
            {
                variant.StockStatus = status;
            }
            else if (vNalichnost is { } ima)
            {
                variant.StockStatus = ima ? StockStatus.InStock : StockStatus.OutOfStock;
            }

            return;
        }

        if (broy is { } novoChislo)
        {
            var nivo = await _kniga.ZaklyuchiAsync(variant.Id, cancellationToken)
                ?? throw new InvalidOperationException("Вариантът изчезна при заключване.");

            if (nivo.TrackStock)
            {
                await _kniga.ZadayZaProdazhbaAsync(nivo, novoChislo, cancellationToken);

                // Книгата писа през ExecuteUpdate — закачената инстанция да не
                // презапише новото число със старото при SaveChanges.
                variant.Stock = novoChislo;
            }
            else
            {
                variant.TrackStock = true;

                var rezultat = await _kniga.ZapochniSledeneAsync(
                    nivo, novoChislo, "Импорт на продукти", cancellationToken);

                if (rezultat.Succeeded)
                {
                    variant.Stock = rezultat.Value!.Stock;
                }
            }
        }
        else if (vNalichnost is { } imaBroy && !variant.TrackStock)
        {
            variant.StockStatus = statusOtFayla
                ?? (imaBroy ? StockStatus.InStock : StockStatus.OutOfStock);
        }
    }

    private static decimal? Pari(string? tekst, decimal kursDelitel)
    {
        var chislo = ImportPlanner.Stoynosti.Chislo(tekst);

        return chislo is { } suma ? Prevalutirana(suma, kursDelitel) : null;
    }

    // --- Атрибутите и спецификациите ------------------------------------------------

    private async Task<ProductAttribute> AtributAsync(
        string ime,
        bool os,
        CancellationToken cancellationToken)
    {
        var atribut = Lokalna(_context.Attributes.Local, red =>
                string.Equals(red.Name, ime, StringComparison.OrdinalIgnoreCase))
            ?? await _context.Attributes.FirstOrDefaultAsync(
                red => red.Name == ime, cancellationToken);

        if (atribut is null)
        {
            atribut = new ProductAttribute
            {
                Id = Guid.CreateVersion7(),
                Name = ime,
                Slug = await SvobodenAsync(Osnova(ime), async kandidat =>
                    Lokalna(_context.Attributes.Local, red =>
                        string.Equals(red.Slug, kandidat, StringComparison.Ordinal)) is not null
                    || await _context.Attributes.AnyAsync(red => red.Slug == kandidat, cancellationToken)),
                InputKind = AttributeInputKind.Select,
                IsVariantAxis = os,
                IsFilterable = false,
                HelpText = "Импортиран атрибут — попълни помощния текст.",
                IsActive = true,
            };

            _context.Attributes.Add(atribut);
        }
        else if (os && !atribut.IsVariantAxis)
        {
            // Вариация по атрибут, който не е бил ос: вдига се флагът, защото
            // редът на варианта (ProductVariantValue) е валиден само за ос.
            atribut.IsVariantAxis = true;
        }

        return atribut;
    }

    private async Task<AttributeValue> StoynostNaAtributAsync(
        ProductAttribute atribut,
        string ime,
        CancellationToken cancellationToken)
    {
        var stoynost = Lokalna(_context.AttributeValues.Local, red =>
                red.AttributeId == atribut.Id
                && string.Equals(red.Name, ime, StringComparison.OrdinalIgnoreCase))
            ?? await _context.AttributeValues.FirstOrDefaultAsync(
                red => red.AttributeId == atribut.Id && red.Name == ime, cancellationToken);

        if (stoynost is not null)
        {
            return stoynost;
        }

        stoynost = new AttributeValue
        {
            Id = Guid.CreateVersion7(),
            AttributeId = atribut.Id,
            Name = ime,
            Slug = await SvobodenAsync(Osnova(ime), async kandidat =>
                Lokalna(_context.AttributeValues.Local, red =>
                    red.AttributeId == atribut.Id
                    && string.Equals(red.Slug, kandidat, StringComparison.Ordinal)) is not null
                || await _context.AttributeValues.AnyAsync(
                    red => red.AttributeId == atribut.Id && red.Slug == kandidat,
                    cancellationToken)),
            IsActive = true,
        };

        _context.AttributeValues.Add(stoynost);

        return stoynost;
    }

    /// <summary>Спецификациите: добавят се липсващите стойности; нищо не се трие.</summary>
    private async Task SpecifikaciiAsync(
        PlanProdukt plan,
        Product produkt,
        CancellationToken cancellationToken)
    {
        if (plan.Specs.Count == 0)
        {
            return;
        }

        var nalichni = await _context.ProductAttributeValues
            .Include(red => red.AttributeValue)
            .Where(red => red.ProductId == produkt.Id)
            .ToListAsync(cancellationToken);

        foreach (var (imeNaAtribut, stoynosti) in plan.Specs)
        {
            var atribut = await AtributAsync(imeNaAtribut, os: false, cancellationToken);

            // Текст/число/да-не пазят суров низ; речниковите видове — редове от
            // речника. „А | Б“ са няколко стойности.
            if (atribut.InputKind is AttributeInputKind.Text
                or AttributeInputKind.Number
                or AttributeInputKind.Boolean)
            {
                var sashtestvuvasht = nalichni.FirstOrDefault(red => red.AttributeId == atribut.Id);

                if (sashtestvuvasht is null)
                {
                    _context.ProductAttributeValues.Add(new ProductAttributeValue
                    {
                        Id = Guid.CreateVersion7(),
                        ProductId = produkt.Id,
                        AttributeId = atribut.Id,
                        RawValue = stoynosti,
                    });
                }
                else
                {
                    sashtestvuvasht.RawValue = stoynosti;
                }

                continue;
            }

            foreach (var ime in stoynosti.Split('|')
                .Select(chast => chast.Trim())
                .Where(chast => chast.Length > 0))
            {
                var stoynost = await StoynostNaAtributAsync(atribut, ime, cancellationToken);

                var imaVeche = nalichni.Any(red =>
                    red.AttributeId == atribut.Id && red.AttributeValueId == stoynost.Id);

                if (!imaVeche)
                {
                    _context.ProductAttributeValues.Add(new ProductAttributeValue
                    {
                        Id = Guid.CreateVersion7(),
                        ProductId = produkt.Id,
                        AttributeId = atribut.Id,
                        AttributeValueId = stoynost.Id,
                    });
                }
            }
        }
    }

    // --- Снимките (решение 7) --------------------------------------------------------

    private async Task SnimkiAsync(
        PlanProdukt plan,
        Product produkt,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        if (plan.Snimki.Count == 0)
        {
            return;
        }

        foreach (var adres in plan.Snimki)
        {
            var mediaId = await IzlechenaAsync(adres, plan, rezultat, cancellationToken);

            if (mediaId is null)
            {
                continue;
            }

            var imaVeche = produkt.Images.Any(red => red.MediaAssetId == mediaId);

            if (imaVeche)
            {
                continue;
            }

            var snimka = new ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt.Id,
                MediaAssetId = mediaId.Value,
                SortOrder = produkt.Images.Count,

                // Главната е първата, но само ако продуктът няма главна.
                Role = produkt.Images.Any(red => red.Role == ProductImageRole.Main)
                    ? null
                    : ProductImageRole.Main,
            };

            produkt.Images.Add(snimka);
            _context.ProductImages.Add(snimka);
        }
    }

    /// <summary>
    /// Тегли адреса и го качва през СЪЩИЯ поток като панела (MediaService):
    /// проверка на подписа, дедупликация по хеш, версии. Провалът е
    /// предупреждение, не край на реда (решение 7).
    /// </summary>
    private async Task<Guid?> IzlechenaAsync(
        string adres,
        PlanProdukt plan,
        ImportWriteResult rezultat,
        CancellationToken cancellationToken)
    {
        var izteglen = await _teglich.DownloadAsync(adres, cancellationToken);

        if (!izteglen.Succeeded)
        {
            rezultat.ImagesFailed++;
            rezultat.Belezhki.Add(new PlanBelezhka(
                plan.RowNumber,
                $"Снимката „{adres}“ не беше изтеглена: {izteglen.Error}",
                Warning: true,
                plan.Surov));

            return null;
        }

        var fayl = izteglen.Value!;

        using var potok = new MemoryStream(fayl.Bytes, writable: false);

        var kachen = await _media.UploadAsync(
            new MediaUpload(fayl.FileName, fayl.Bytes.Length, potok),
            cancellationToken);

        if (!kachen.Succeeded)
        {
            rezultat.ImagesFailed++;
            rezultat.Belezhki.Add(new PlanBelezhka(
                plan.RowNumber,
                $"Снимката „{adres}“ не беше приета: {kachen.Error}",
                Warning: true,
                plan.Surov));

            return null;
        }

        if (!kachen.Value!.AlreadyExisted)
        {
            rezultat.ImagesDownloaded++;
        }

        return kachen.Value.Media.Id;
    }
}
