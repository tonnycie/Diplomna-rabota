namespace Pero.Domain.Catalog;

/// <summary>
/// Къде се предлага свързаният продукт (Р212). Пази се като низ, както всички
/// изброими стойности.
/// </summary>
public enum ProductLinkKind
{
    /// <summary>„От по-висок клас“: вместо този продукт, на страницата му.</summary>
    Upsell,

    /// <summary>„Допълващи продукти“: заедно с този продукт, в количката.</summary>
    Complement,
}
