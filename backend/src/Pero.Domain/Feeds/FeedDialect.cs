namespace Pero.Domain.Feeds;

/// <summary>
/// Диалектните разлики между платформите (`02/03/04-*.md`): Meta пише
/// availability С ИНТЕРВАЛ (`in stock`, не `in_stock`); TikTok нарича
/// идентификатора `sku_id`. Всичко останало е един и същи базов модел.
///
/// Имената на TikTok полетата са по публичната част на документацията им
/// (пълната таблица иска вход с акаунт — отбелязано в 04 като проверка при
/// внедряване с акаунт).
/// </summary>
public sealed class FeedDialect
{
    public static readonly FeedDialect Google = new(
        idPole: "id",
        vNalichnost: "in_stock",
        izcherpan: "out_of_stock");

    public static readonly FeedDialect Meta = new(
        idPole: "id",
        vNalichnost: "in stock",
        izcherpan: "out of stock");

    public static readonly FeedDialect TikTok = new(
        idPole: "sku_id",
        vNalichnost: "in stock",
        izcherpan: "out of stock");

    /// <summary>Общият XML: диалектът на Google — най-строгият и най-четеният.</summary>
    public static readonly FeedDialect Generic = Google;

    private FeedDialect(string idPole, string vNalichnost, string izcherpan)
    {
        IdPole = idPole;
        VNalichnost = vNalichnost;
        Izcherpan = izcherpan;
    }

    /// <summary>Името на колоната/елемента на идентификатора.</summary>
    public string IdPole { get; }

    public string VNalichnost { get; }

    public string Izcherpan { get; }

    public string Availability(bool inStock) => inStock ? VNalichnost : Izcherpan;

    public static FeedDialect Za(FeedKind kind) => kind switch
    {
        FeedKind.Meta => Meta,
        FeedKind.TikTok => TikTok,
        _ => Google,
    };
}
