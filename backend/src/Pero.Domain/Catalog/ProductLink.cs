namespace Pero.Domain.Catalog;

/// <summary>
/// Предложение от един продукт към друг, избрано на ръка (Р212).
///
/// Таблицата е една, с вид, а не две: двата списъка се пишат, подреждат, копират
/// и трият по едно и също правило, а разликата е само къде се показват.
///
/// Един продукт може да е и в двата списъка на един и същ продукт. Това не е
/// противоречие като при <see cref="ProductCompatibility"/>: там посоката носи
/// смисъла („пълнителят пасва на писалката“, не обратното), а тук видът казва
/// само мястото. Затова и връзката не се чете наопаки: че А предлага Б, не
/// значи, че Б предлага А.
/// </summary>
public class ProductLink
{
    /// <summary>Продуктът, който предлага.</summary>
    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    /// <summary>Предложеният.</summary>
    public Guid LinkedProductId { get; set; }

    public Product? LinkedProduct { get; set; }

    public ProductLinkKind Kind { get; set; }

    /// <summary>Мястото в своя списък. Двата вида се броят отделно.</summary>
    public int SortOrder { get; set; }
}
