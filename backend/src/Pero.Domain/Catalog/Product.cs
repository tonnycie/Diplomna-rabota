using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Продукт. Мястото, където се събират четирите оси от Етап 3 и 4: категория
/// (тип), марка и серия (престиж), тагове (намерение) и атрибути (свойство).
///
/// Цената, SKU-то и наличността ги НЯМА тук — те са на варианта, винаги
/// (решение Р40). Продукт без оси получава един вариант при създаването си.
/// Причината е в Етап 10–13: количката, поръчката и складът сочат към един
/// вид ред. Другият избор — цена на продукта и незадължителна на варианта —
/// слага `coalesce` във всяка заявка за цена и прави възможно количка да
/// сочи продукт, а поръчка — вариант.
/// </summary>
public class Product : BaseEntity, IAuditable
{
    public const string AuditType = "product";

    /// <summary>Таванът на краткото описание, във видими знаци, без етикетите (Р198).</summary>
    public const int ShortDescriptionMaxLength = 2000;

    /// <summary>
    /// Поредният номер, който панелът показва като „ID“ (Р177). Ключът остава
    /// `Guid` и адресите са с него; номерът е за човека, защото 36 знака не се
    /// четат и не се диктуват.
    ///
    /// Дава го базата при записа и дотогава е 0. Не се сменя и не се ползва
    /// повторно, затова отвън не може да се зададе; дупки са позволени.
    /// </summary>
    public int Number { get; private set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Уникален в целия магазин. Адресът е `/produkt/<slug>`.
    /// Смяната му прави 301 (Р23), както при категориите и марките.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Петте типа от проучването (Р47). Решава кои секции се показват в Етап 8.</summary>
    public ProductKind Kind { get; set; } = ProductKind.Instrument;

    public ProductStatus Status { get; set; } = ProductStatus.Draft;

    /// <summary>
    /// Основната категория — една (проучване 11.3). От нея идват трохите и
    /// мястото в навигацията. Продукт, който „е и подарък“, носи таг, не
    /// втора категория: точно смесването на тези две оси прави 24 категории
    /// на един продукт у конкурента.
    /// </summary>
    public Guid CategoryId { get; set; }

    public Category? Category { get; set; }

    public Guid BrandId { get; set; }

    public Brand? Brand { get; set; }

    public Guid? ProductSeriesId { get; set; }

    public ProductSeries? ProductSeries { get; set; }

    /// <summary>
    /// Кратко описание — акцентите в зоната на покупката. Отделно от пълното,
    /// защото проучването иска 2–6 акцента ГОРЕ и разгънато описание ДОЛУ, а
    /// не един текст, отрязан на трети ред.
    ///
    /// HTML със същия списък като `Description` (Р198). Сменя се само през
    /// <see cref="SetShortDescription"/>.
    /// </summary>
    public string ShortDescription { get; private set; } = string.Empty;

    /// <summary>
    /// Видимият текст на краткото описание: за търсенето и за `description` в
    /// разметката към Google. Там етикет е дума, която никой не е написал.
    /// </summary>
    public string ShortDescriptionText { get; private set; } = string.Empty;

    /// <summary>
    /// Ограничен HTML, изчистен със `HtmlSanitizer` преди запис (Р46, Р196).
    /// Никога не се пази онова, което браузърът е пратил. „Прочети повече“ е
    /// коментар в самия текст (Р197).
    /// </summary>
    public string Description { get; set; } = string.Empty;

    public string? MetaTitle { get; set; }

    public string? MetaDescription { get; set; }

    // --- Регламент (ЕС) 2023/988 (GPSR), чл. 19 -------------------------
    // В сила от 13.12.2024: данните на производителя, на отговорното лице в
    // ЕС и предупрежденията за безопасност трябва да са видими в ОСНОВНОТО
    // продуктово съдържание. Проучването ги прави полета при създаване и
    // условие за публикуване (Р42) — проверка след публикуване се пропуска,
    // защото каталогът расте.

    public string ManufacturerName { get; set; } = string.Empty;

    public string ManufacturerAddress { get; set; } = string.Empty;

    /// <summary>
    /// Отговорното лице в ЕС. Незадължително, защото е нужно само когато
    /// производителят е извън Съюза — а Parker и Waterman имат европейски
    /// подразделения.
    /// </summary>
    public string? EuResponsibleName { get; set; }

    public string? EuResponsibleAddress { get; set; }

    public string? SafetyWarnings { get; set; }

    // --- Гравиране (Р49) ------------------------------------------------
    // Проучването иска гравирането задължително за всеки продукт, който
    // технически може да бъде гравиран, и видим вход в зоната на покупката.
    // Самата поръчка на гравиране е Етап 10–11; тук са условията.

    public bool EngravingAllowed { get; set; }

    /// <summary>Лимитът на знаците. Макетът го показва до полето, не след грешка.</summary>
    public int? EngravingMaxChars { get; set; }

    public decimal? EngravingPrice { get; set; }

    /// <summary>Удълженият срок за доставка в дни. Казва се ПРЕДИ избора.</summary>
    public int? EngravingExtraDays { get; set; }

    /// <summary>
    /// Кога е публикуван за пръв път. Нула при чернова; не се нулира при
    /// скриване, нито в кошчето: по нея се решава дали адресът е 410 или 404
    /// (Р173).
    /// </summary>
    public DateTimeOffset? PublishedAt { get; set; }

    public int SortOrder { get; set; }

    /// <summary>
    /// Кога да бъде публикуван, при статус „Насрочен“ (Р225). НЕ е в
    /// <see cref="PublishedAt"/>, защото тя е „откога го има“ за 410/404 и за
    /// търсачките и не се пренаписва: насроченият час е намерение, а
    /// `PublishedAt` се слага чак в мига на публикуването. Всяка друга смяна
    /// на статус я чисти, за да не публикува фоновата задача продукт, който
    /// междувременно е върнат в чернова.
    /// </summary>
    public DateTimeOffset? ScheduledFor { get; set; }

    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();

    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();

    /// <summary>Кадрите за 360° изглед, по реда на въртене.</summary>
    public ICollection<ProductSpinImage> SpinImages { get; set; } = new List<ProductSpinImage>();

    public string AuditEntityType => AuditType;

    /// <summary>
    /// Двете стойности се сменят само заедно (Р198): разминат ли се, магазинът
    /// показва едно, а търсенето намира друго.
    /// </summary>
    public void SetShortDescription(string? html)
    {
        ShortDescription = HtmlSanitizer.Clean(html);
        ShortDescriptionText = HtmlText.Plain(ShortDescription);
    }
}
