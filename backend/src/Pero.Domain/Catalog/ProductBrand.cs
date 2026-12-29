namespace Pero.Domain.Catalog;

/// <summary>
/// Връзка продукт–марка (Р229): продуктът може да носи няколко марки, по
/// образеца на връзката с категориите. Марките у нас са плоски — без родител.
///
/// Основната марка ОСТАВА в <see cref="Product.BrandId"/>: трохите, марковата
/// страница в JSON-LD и серията (тя виси на основната марка) четат нея.
/// Инвариантът „основната е сред връзките“ го пази синхронизацията в
/// ProductService — единственото място, което пише тук.
///
/// Изтриването на марка с продукти по връзка се отказва с 409 (Restrict),
/// както по колоната: марката е структурен родител, не етикет като тага
/// (вж. коментара в ProductTagConfiguration).
/// </summary>
public class ProductBrand
{
    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    public Guid BrandId { get; set; }

    public Brand? Brand { get; set; }
}
