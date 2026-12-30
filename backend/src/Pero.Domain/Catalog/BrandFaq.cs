using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Ред „въпрос–отговор“ от ЧЗВ блока на марковата страница — огледало на
/// <see cref="CategoryFaq"/>. Заглавието на блока е на марката
/// (<see cref="Brand.FaqTitle"/>) — тук са само редовете, в реда на показване.
///
/// Записват се наведнъж, целият списък, в create/update тялото на марката:
/// списъкът е кратък и панелът винаги го праща цял, затова редовете нямат
/// своя крайна точка и своите ид-та не излизат навън.
/// </summary>
public class BrandFaq : BaseEntity
{
    public Guid BrandId { get; set; }

    public Brand? Brand { get; set; }

    public string Question { get; set; } = string.Empty;

    public string Answer { get; set; } = string.Empty;

    /// <summary>Мястото в списъка. Пресмята се от позицията при записа.</summary>
    public int SortOrder { get; set; }
}
