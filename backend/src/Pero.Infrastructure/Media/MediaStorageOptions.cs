namespace Pero.Infrastructure.Media;

public class MediaStorageOptions
{
    public const string SectionName = "Media";

    /// <summary>
    /// Папка за качените файлове. Относителният път се смята спрямо работната
    /// папка — същото както при `.eml` файлите, за да стоят предвидимо.
    ///
    /// Извън `wwwroot` нарочно (решение Р14): файловете се отдават през
    /// контролер, не статично, и затова папката няма нужда да е в уеб корена.
    /// </summary>
    public string Root { get; set; } = "storage/media";
}
