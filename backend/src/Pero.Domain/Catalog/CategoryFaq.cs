using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Ред „въпрос–отговор“ от ЧЗВ блока на категорийната страница. Заглавието на
/// блока е на категорията (<see cref="Category.FaqTitle"/>) — тук са само
/// редовете, в реда, в който се показват.
///
/// Записват се наведнъж, целият списък, в create/update тялото на категорията:
/// списъкът е кратък и панелът винаги го праща цял, затова редовете нямат
/// своя крайна точка и своите ид-та не излизат навън.
/// </summary>
public class CategoryFaq : BaseEntity
{
    public Guid CategoryId { get; set; }

    public Category? Category { get; set; }

    public string Question { get; set; } = string.Empty;

    public string Answer { get; set; } = string.Empty;

    /// <summary>Мястото в списъка. Пресмята се от позицията при записа.</summary>
    public int SortOrder { get; set; }
}
