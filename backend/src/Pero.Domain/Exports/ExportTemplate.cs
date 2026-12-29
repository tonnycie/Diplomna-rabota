namespace Pero.Domain.Exports;

/// <summary>
/// Шаблонът на експорта: кой речник от колони и какви имена по подразбиране
/// зарежда прозорецът. Шаблонът НЕ е файловият формат — той казва КАКВО пише
/// в колоните, а <see cref="ExportFileFormat"/> казва КАК се записва файлът.
/// Разделени са, защото WooCommerce шаблон може да се поиска и като TSV, и
/// като Excel CSV — и обратно.
///
/// Пази се като низ в базата, както всички изброими (виж ProductKind):
/// числото прави дневника нечетим.
/// </summary>
public enum ExportTemplate
{
    /// <summary>
    /// Нашият формат: всички наши полета, с български имена. Това е форматът
    /// за пълен пренос — каквото излезе оттук, нашият импорт връща без загуба
    /// (кръговият тест от плана за тестове).
    /// </summary>
    Nash,

    /// <summary>
    /// WooCommerce CSV: колоните и имената от реалния експорт
    /// (`01-woocommerce-csv.md`) — ред `variable` + редове `variation` с
    /// колоната „Родителски“.
    /// </summary>
    WooCommerce,
}

/// <summary>Файловият формат на експорта — решение 4 от обсъждането.</summary>
public enum ExportFileFormat
{
    /// <summary>CSV за Excel на BG локал: `;`, BOM, десетична запетая.</summary>
    ExcelBg,

    /// <summary>Машинен CSV (WooCommerce/стандарт): `,`, точка, без BOM.</summary>
    StandardCsv,

    /// <summary>TSV — предпочитаният формат на Google.</summary>
    Tsv,

    /// <summary>XLSX — само за човешкия експорт.</summary>
    Xlsx,
}
