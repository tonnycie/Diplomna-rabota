using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;
using Pero.Domain.Common;
using Pero.Domain.Seo;

namespace Pero.Application.Catalog;

/// <summary>
/// Строежът на продуктовите карти — едно място за всички списъци.
///
/// Картата се появява на шест места: категорийната страница, резултатите от
/// търсене, началната, съвместимите консумативи, алтернативите и празният
/// резултат. Докато кодът ѝ живееше в `CatalogService`, тя беше достъпна само
/// за първите три; четвъртото място щеше да я препише.
///
/// Затова тук е отделен клас, а не частен метод: **картата е един обект с
/// едно правило за всяко свое поле**, а два преписа се разминават при първото
/// ново поле — и тогава едната страница показва мостри, а другата не.
///
/// Четири заявки на списък: продукти, снимки, мостри, спецификации. По една
/// заявка на карта биха били 48 по четири.
/// </summary>
public class CatalogCards
{
    private readonly IPeroDbContext _context;
    private readonly ICategoryService _kategorii;

    public CatalogCards(IPeroDbContext context, ICategoryService kategorii)
    {
        _context = context;
        _kategorii = kategorii;
    }

    // --- Картите -----------------------------------------------------------

    /// <summary>
    /// Картите за подадените ид-та, **в реда на ид-тата**. Редът идва от
    /// подредбата и не бива да се губи тук: `Contains` в SQL не пази ред, а
    /// решетка, подредена по цена, която всъщност е по ид, е най-тихата
    /// възможна грешка.
    ///
    /// Четири заявки на страница: продукти, снимки, мостри, спецификации.
    /// Повече не стават, защото всяка е по целия списък от ид-та — а по една
    /// заявка на карта биха били 48 по четири.
    /// </summary>
    public async Task<IReadOnlyList<CatalogCard>> KartiAsync(
        IReadOnlyList<Guid> idta,
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        if (idta.Count == 0)
        {
            return [];
        }

        var redove = await _context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.Id))
            .Select(produkt => new
            {
                produkt.Id,
                produkt.Name,
                produkt.Slug,
                produkt.Kind,
                BrandName = produkt.Brand == null ? string.Empty : produkt.Brand.Name,
                SeriesName = produkt.ProductSeries == null ? null : produkt.ProductSeries.Name,
                MinCena = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
                MaxCena = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Max(variant => (decimal?)variant.Price),
                Nalichen = produkt.Variants.AsQueryable()
                    .Where(variant => variant.IsActive)
                    .Any(StockAvailability.ZaProdazhba),
            })
            .ToListAsync(cancellationToken);

        var snimki = await _context.ProductImages
            .AsNoTracking()
            .Where(snimka => idta.Contains(snimka.ProductId))
            .Select(snimka => new
            {
                snimka.ProductId,
                snimka.MediaAssetId,
                snimka.AltText,
                OtBibliotekata = _context.MediaAssets
                    .Where(fayl => fayl.Id == snimka.MediaAssetId)
                    .Select(fayl => fayl.AltText)
                    .FirstOrDefault(),
                Glavna = snimka.Role == ProductImageRole.Main,
                snimka.SortOrder,
            })
            .ToListAsync(cancellationToken);

        var poProdukt = snimki
            .GroupBy(snimka => snimka.ProductId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .OrderByDescending(snimka => snimka.Glavna)
                    .ThenBy(snimka => snimka.SortOrder)
                    .Take(2)
                    .ToList());

        var mostri = await MostriAsync(idta, cancellationToken);
        var svoystva = await SvoystvaVKartataAsync(idta, categoryId, cancellationToken);
        var poId = redove.ToDictionary(red => red.Id);
        var karti = new List<CatalogCard>(idta.Count);

        foreach (var id in idta)
        {
            if (!poId.TryGetValue(id, out var red))
            {
                continue;
            }

            var negovite = poProdukt.GetValueOrDefault(id) ?? [];
            var vsichkiMostri = mostri.GetValueOrDefault(id) ?? [];

            karti.Add(new CatalogCard(
                red.Id,
                red.Name,
                red.Slug,
                PublicPaths.Product(red.Slug),
                red.Kind.ToString(),
                red.BrandName,
                red.SeriesName,
                negovite.Count > 0 ? negovite[0].MediaAssetId : null,
                negovite.Count > 0
                    ? ImageAltText.Za(negovite[0].AltText, negovite[0].OtBibliotekata)
                    : null,
                negovite.Count > 1 ? negovite[1].MediaAssetId : null,
                red.MinCena,
                red.MaxCena,
                Money.Leva(red.MinCena),
                Money.Leva(red.MaxCena),
                red.MinCena is not null && red.MaxCena is not null && red.MinCena != red.MaxCena,
                red.Nalichen,
                vsichkiMostri.Take(CatalogLimits.MostriVKartata).ToList(),
                Math.Max(0, vsichkiMostri.Count - CatalogLimits.MostriVKartata),
                svoystva.GetValueOrDefault(id) ?? []));
        }

        return karti;
    }

    /// <summary>
    /// Мострите в картата (Р68): цветовете на продукта, от оста, която е
    /// `Swatch`. Един цвят влиза ВЕДНЪЖ, дори да го носят три варианта, а
    /// наличността му е „поне един вариант с този цвят има наличност“ — така
    /// изчерпаният цвят се вижда като изчерпан, вместо да изчезне.
    /// </summary>
    private async Task<Dictionary<Guid, List<CatalogSwatch>>> MostriAsync(
        IReadOnlyList<Guid> idta,
        CancellationToken cancellationToken)
    {
        var redove = await _context.ProductVariantValues
            .AsNoTracking()
            .Where(os =>
                os.ProductVariant != null
                && idta.Contains(os.ProductVariant.ProductId)
                && os.ProductVariant.IsActive
                && os.Attribute != null
                && os.Attribute.InputKind == AttributeInputKind.Swatch
                && os.AttributeValue != null
                && os.AttributeValue.IsActive)
            .Select(os => new
            {
                ProductId = os.ProductVariant!.ProductId,
                os.AttributeValueId,
                Ime = os.AttributeValue!.Name,
                os.AttributeValue.SwatchHex,
                os.AttributeValue.SwatchHex2,
                os.AttributeValue.SwatchMediaAssetId,
                os.AttributeValue.SortOrder,
                Nalichen = _context.ProductVariants
                    .Where(StockAvailability.ZaProdazhba)
                    .Any(variant => variant.Id == os.ProductVariantId),
            })
            .ToListAsync(cancellationToken);

        return redove
            .GroupBy(red => red.ProductId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .GroupBy(red => red.AttributeValueId)
                    .Select(poStoynost => new
                    {
                        Prva = poStoynost.First(),
                        Nalichen = poStoynost.Any(red => red.Nalichen),
                    })
                    .OrderBy(red => red.Prva.SortOrder)
                    .ThenBy(red => red.Prva.Ime)
                    .Select(red => new CatalogSwatch(
                        red.Prva.AttributeValueId,
                        red.Prva.Ime,
                        red.Prva.SwatchHex,
                        red.Prva.SwatchHex2,
                        red.Prva.SwatchMediaAssetId,
                        red.Nalichen))
                    .ToList());
    }

    /// <summary>
    /// Редовете „свойство“ в картата: първите най-много три от НАБОРА НА
    /// КАТЕГОРИЯТА (Р37), които продуктът действително носи.
    ///
    /// Наборът решава кои, не картата: за писалка важното е перото, за
    /// патронче — броят в опаковка. Карта, която избира сама (например „първите
    /// три по азбука“), показва „Гаранция“ там, където трябва да пише „Перо F“.
    ///
    /// При търсене няма категория, значи няма набор — картите остават без
    /// свойства. Това е честно: търсенето връща продукти от различни
    /// категории и общ набор за тях не съществува.
    /// </summary>
    private async Task<Dictionary<Guid, List<CatalogCardSpec>>> SvoystvaVKartataAsync(
        IReadOnlyList<Guid> idta,
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        if (categoryId is not { } kategoriya)
        {
            return [];
        }

        var nabor = await _kategorii.GetAttributesAsync(kategoriya, cancellationToken);
        var redNaAtributite = (nabor.Value?.Attributes ?? [])
            .Select(red => red.AttributeId)
            .ToList();

        if (redNaAtributite.Count == 0)
        {
            return [];
        }

        var stoynosti = await _context.ProductAttributeValues
            .AsNoTracking()
            .Where(svoystvo =>
                idta.Contains(svoystvo.ProductId)
                && redNaAtributite.Contains(svoystvo.AttributeId))
            .Select(svoystvo => new
            {
                svoystvo.ProductId,
                svoystvo.AttributeId,
                Etiket = svoystvo.Attribute!.Name,
                Edinica = svoystvo.Attribute.Unit,
                Rechnikova = svoystvo.AttributeValue == null ? null : svoystvo.AttributeValue.Name,
                svoystvo.RawValue,
            })
            .ToListAsync(cancellationToken);

        return stoynosti
            .GroupBy(red => red.ProductId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa
                    .GroupBy(red => red.AttributeId)
                    .OrderBy(poAtribut => redNaAtributite.IndexOf(poAtribut.Key))
                    .Take(CatalogLimits.SpecifikaciiVKartata)
                    .Select(poAtribut => new CatalogCardSpec(
                        poAtribut.First().Etiket,
                        string.Join(
                            ", ",
                            poAtribut.Select(red => Stoynost(red.Rechnikova, red.RawValue, red.Edinica)))))
                    .ToList());
    }

    /// <summary>
    /// Текстът на една стойност: от речника, или суровата с единицата.
    /// Единицата се слепва ТУК, защото спецификацията пази „139“, а не
    /// „139 мм“ (Р36) — числото трябва да се сортира и филтрира.
    /// </summary>
    private static string Stoynost(string? rechnikova, string? surova, string? edinica)
    {
        if (!string.IsNullOrWhiteSpace(rechnikova))
        {
            return rechnikova;
        }

        var tekst = (surova ?? string.Empty).Trim();

        return string.IsNullOrEmpty(edinica) ? tekst : $"{tekst} {edinica}";
    }
}
