using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Един кадър от 360° галерията на продукта.
///
/// По-прост от <see cref="ProductImage"/> нарочно: кадрите са една снимка,
/// разбита на стъпки от завъртането. Роля нямат — редът им Е смисълът — а
/// alt текст поотделно не им трябва: екранен четец не чете 24 кадъра един по
/// един, той чете бутона „360° изглед“.
/// </summary>
public class ProductSpinImage : BaseEntity
{
    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    /// <summary>
    /// Кадърът от медийната библиотека. Без чужд ключ, както при галерията:
    /// услугата проверява, че файлът го има, а библиотеката е обща и
    /// преживява продуктите, които я ползват.
    /// </summary>
    public Guid MediaAssetId { get; set; }

    /// <summary>
    /// Редът на кадъра. Тук той не е украса, а самото завъртане: кадри в
    /// грешен ред въртят предмета напред-назад като развален филм.
    /// </summary>
    public int SortOrder { get; set; }
}
