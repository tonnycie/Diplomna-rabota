using Pero.Domain.Common;

namespace Pero.Domain.Stock;

/// <summary>
/// Доставчик (Р209). Създава се само заедно с доставка, затова е само име:
/// екран за доставчици няма.
///
/// Не е `IAuditable`: доставката, с която се е появил, вече влиза в дневника с
/// името му.
/// </summary>
public class Supplier : BaseEntity
{
    public const int NameMaxLength = 200;

    public string Name { get; set; } = string.Empty;
}
