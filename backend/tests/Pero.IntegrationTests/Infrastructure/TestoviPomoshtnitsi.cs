using System.Net.Http.Headers;
using System.Net.Http.Json;
using ImageMagick;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

public sealed record PotrebitelTyalo(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string[] Roles);

public sealed record VhodTyalo(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    PotrebitelTyalo User);

public sealed record ProblemTyalo(
    string? Title,
    int? Status,
    string? Code,
    string? TraceId,
    Dictionary<string, string[]>? Errors);

public sealed record Sesiya(string AccessToken, string RefreshCookie, PotrebitelTyalo Potrebitel);

/// <summary>Отговорът на /api/auth/permissions.</summary>
public sealed record PermissionsTyalo(string[] Policies);

/// <summary>Ред от /api/audit.</summary>
public sealed record AuditRedTyalo(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid? UserId,
    string UserEmail,
    string Action,
    string? EntityType,
    string? EntityId,
    string? Changes,
    string? Ip);

/// <summary>Страница от /api/audit — формата на PagedResult&lt;T&gt;.</summary>
public sealed record AuditStranicaTyalo(
    AuditRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Ред от /api/users.</summary>
public sealed record PotrebitelRedTyalo(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public sealed record PotrebitelStranicaTyalo(
    PotrebitelRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Отговорът на /api/users/{id} — редът плюс сесии и история.</summary>
public sealed record PotrebitelDetailTyalo(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    int ActiveSessions,
    AuditRedTyalo[] RecentActivity);

/// <summary>Версия в отговора на библиотеката.</summary>
public sealed record MediaVersiyaTyalo(
    string Variant,
    int Width,
    int Height,
    string Format,
    long SizeBytes,
    string Url);

/// <summary>Отговорът на /api/media/{id} — целият запис със версиите.</summary>
public sealed record MediaDetailTyalo(
    Guid Id,
    string Kind,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int Width,
    int Height,
    string Sha256,
    string? AltText,
    string? Title,
    string? ShortDescription,
    string? LongDescription,
    Guid? UploadedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    string Url,
    MediaVersiyaTyalo[] Renditions,
    string? UploadedByName,
    string DownloadUrl);

/// <summary>
/// Отговорът на качване. `AlreadyExisted` различава новия запис от върнатия
/// стар при дедупликация по хеш.
/// </summary>
public sealed record KachenoTyalo(MediaDetailTyalo Media, bool AlreadyExisted);

/// <summary>Ред от /api/media.</summary>
public sealed record MediaRedTyalo(
    Guid Id,
    string Kind,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int Width,
    int Height,
    string? AltText,
    string? Title,
    DateTimeOffset CreatedAt,
    string Url,
    string? ThumbUrl);

public sealed record MediaStranicaTyalo(
    MediaRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Възел от дървото в отговора на /api/categories.</summary>
public sealed record KategoriyaVazelTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    int SortOrder,
    bool IsActive,
    bool ShowInMenu,
    Guid? ImageMediaAssetId,
    KategoriyaVazelTyalo[] Children);

/// <summary>Звено от трохите.</summary>
public sealed record TrohaTyalo(Guid Id, string Name, string Slug);

/// <summary>Ред от таблицата с марки.</summary>
public sealed record MarkaRedTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    string? ShortDescription,
    Guid? LogoMediaAssetId,
    int SortOrder,
    bool IsActive,
    int SeriesCount,
    int ProductCount,
    DateTimeOffset CreatedAt);

public sealed record MarkaStranicaTyalo(
    MarkaRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Пропуснат ред от масово действие върху марки.</summary>
public sealed record PropusnataMarkaTyalo(Guid Id, string Name, string Reason);

/// <summary>Отговорът на /api/brands/bulk.</summary>
public sealed record MarkiMasovoTyalo(int Succeeded, PropusnataMarkaTyalo[] Skipped);

/// <summary>Ред от списъка със серии.</summary>
public sealed record SeriyaRedTyalo(
    Guid Id,
    Guid BrandId,
    string Name,
    string Slug,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt);

/// <summary>Отговорът на /api/brands/{id}.</summary>
public sealed record MarkaDetailTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? LogoMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    SeriyaRedTyalo[] Series,
    string? BottomDescription,
    string? FaqTitle,
    Guid? BannerMediaAssetId,
    ChzvTyalo[] Faqs);

/// <summary>Отговорът на /api/series/{id}.</summary>
public sealed record SeriyaDetailTyalo(
    Guid Id,
    Guid BrandId,
    string BrandName,
    string BrandSlug,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>Ред от таблицата с тагове.</summary>
public sealed record TagRedTyalo(
    Guid Id,
    string Kind,
    string Name,
    string Slug,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record TagStranicaTyalo(
    TagRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Отговорът на /api/tags/{id}. `Url` е null за свободните етикети.</summary>
public sealed record TagDetailTyalo(
    Guid Id,
    string Kind,
    string Name,
    string Slug,
    string? Url,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>Група за спецификациите.</summary>
public sealed record GrupaTyalo(Guid Id, string Name, int SortOrder, int AttributeCount);

/// <summary>Стойност от речника на атрибут.</summary>
public sealed record StoynostTyalo(
    Guid Id,
    Guid AttributeId,
    string Name,
    string? ShortLabel,
    string Slug,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string? Description,
    int SortOrder,
    bool IsActive);

/// <summary>Ред от таблицата с атрибути.</summary>
public sealed record AtributRedTyalo(
    Guid Id,
    string Name,
    string Slug,
    string InputKind,
    Guid? AttributeGroupId,
    string? GroupName,
    bool IsVariantAxis,
    bool IsFilterable,
    string? Unit,
    int ValueCount,
    string? ValuesPreview,
    bool ValuesPreviewMore,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt);

/// <summary>Ред от таблицата „Конфигуриране на термини“.</summary>
public sealed record TerminRedTyalo(
    Guid Id,
    Guid AttributeId,
    string Name,
    string? ShortLabel,
    string Slug,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string? Description,
    int SortOrder,
    bool IsActive,
    int ProductCount);

public sealed record TerminiStranicaTyalo(
    TerminRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Пропуснат ред от масово действие върху термини.</summary>
public sealed record PropusnatTerminTyalo(Guid Id, string Name, string Reason);

/// <summary>Отговорът на /api/attribute-values/bulk.</summary>
public sealed record TerminiMasovoTyalo(int Succeeded, PropusnatTerminTyalo[] Skipped);

public sealed record AtributStranicaTyalo(
    AtributRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Отговорът на /api/attributes/{id}.</summary>
public sealed record AtributDetailTyalo(
    Guid Id,
    string Name,
    string Slug,
    string InputKind,
    Guid? AttributeGroupId,
    string? GroupName,
    bool IsVariantAxis,
    bool IsFilterable,
    string? HelpText,
    string? Unit,
    int SortOrder,
    bool IsActive,
    bool AllowsValues,
    bool CanBeVariantAxis,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    StoynostTyalo[] Values);

/// <summary>Ред от UrlRedirects, прочетен направо от базата.</summary>
public sealed record PrenasochvaneRed(string FromPath, string ToPath, int StatusCode);

/// <summary>Ред „въпрос–отговор“ от ЧЗВ на категория.</summary>
public sealed record ChzvTyalo(string Question, string Answer);

/// <summary>Отговорът на /api/categories/{id}.</summary>
public sealed record KategoriyaDetailTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    string Path,
    int Depth,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    bool ShowInMenu,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    TrohaTyalo[] Breadcrumbs,
    KategoriyaVazelTyalo[] Children,
    string? BottomDescription,
    string? FaqTitle,
    Guid? BannerMediaAssetId,
    string? DefaultSort,
    ChzvTyalo[] Faqs);

/// <summary>Ред от таблицата на категориите (/api/categories/table).</summary>
public sealed record KategoriyaRedTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    string? ShortDescription,
    Guid? ImageMediaAssetId,
    bool IsActive,
    bool ShowInMenu,
    int ProductCount);

public sealed record KategoriyaStranicaTyalo(
    KategoriyaRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Пропуснат ред от масово действие върху категории.</summary>
public sealed record PropusnataKategoriyaTyalo(Guid Id, string Name, string Reason);

/// <summary>Отговорът на /api/categories/bulk.</summary>
public sealed record KategoriiMasovoTyalo(int Succeeded, PropusnataKategoriyaTyalo[] Skipped);

/// <summary>Един филтър в категория.</summary>
public sealed record KategoriyaFiltarTyalo(
    Guid AttributeId,
    string Name,
    string Slug,
    string InputKind,
    string? HelpText,
    string? Unit,
    bool IsVariantAxis,
    int ValueCount,
    int SortOrder,
    bool IsCollapsed,
    bool IsActive,
    bool IsFilterable,
    bool IsPromoted);

/// <summary>Отговорът на /api/categories/{id}/attributes.</summary>
public sealed record KategoriyaFiltriTyalo(
    Guid CategoryId,
    Guid? InheritedFromCategoryId,
    string? InheritedFromName,
    KategoriyaFiltarTyalo[] Attributes);

/// <summary>Една липса за публикуване.</summary>
public sealed record ProduktLipsaTyalo(string Field, string Message);

/// <summary>Ред от списъка с продукти.</summary>
public sealed record ProduktRedTyalo(
    Guid Id,
    string Name,
    string Slug,
    string Kind,
    string Status,
    Guid CategoryId,
    string CategoryName,
    Guid BrandId,
    string BrandName,
    string? SeriesName,
    Guid? MainImageMediaAssetId,
    int VariantCount,
    decimal? MinPrice,
    decimal? MaxPrice,
    int TotalStock,
    bool BelowThreshold,
    DateTimeOffset CreatedAt,
    string? MetaTitle,
    string? MetaDescription,
    string? FirstSku,
    int SkuCount,
    string[] TagNames,
    int Number);

public sealed record ProduktStranicaTyalo(
    ProduktRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

public sealed record ProduktDetailTyalo(
    Guid Id,
    string Name,
    string Slug,
    string Kind,
    string Status,
    Guid CategoryId,
    string CategoryName,
    Guid BrandId,
    string BrandName,
    Guid? ProductSeriesId,
    string? SeriesName,
    string ShortDescription,
    string Description,
    string? MetaTitle,
    string? MetaDescription,
    string ManufacturerName,
    string ManufacturerAddress,
    string? EuResponsibleName,
    string? EuResponsibleAddress,
    string? SafetyWarnings,
    bool EngravingAllowed,
    int? EngravingMaxChars,
    decimal? EngravingPrice,
    int? EngravingExtraDays,
    Guid[] TagIds,
    DateTimeOffset? PublishedAt,
    int SortOrder,
    ProduktLipsaTyalo[] PublishGaps,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,

    // Една за целия продукт (Р204).
    ProduktCenaTyalo? Pricing,
    DateTimeOffset ServerNow,

    // Има ли продуктът група вариации (Р223). Със стойност по подразбиране,
    // за да не пипа старите тестове: тялото тук е съкратено и полетата
    // между ServerNow и това не се четат.
    bool HasVariations = false,

    // Кога е насрочен да излезе (Р225). Пак със стойност по подразбиране.
    DateTimeOffset? ScheduledFor = null,

    // Наборите категории и марки (Р229). Пак със стойност по подразбиране.
    Guid[]? CategoryIds = null,
    Guid[]? BrandIds = null);

/// <summary>Цената на продукта: датите за човека, моментите за броенето.</summary>
public sealed record ProduktCenaTyalo(
    decimal Price,
    decimal? SalePrice,
    DateOnly? SaleFrom,
    DateOnly? SaleTo,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,

    // Вариантите сега са с различни цени: записът ще ги изравни.
    bool PriceVaries);

/// <summary>Стойността на вариант по една ос.</summary>
public sealed record VariantOsTyalo(
    Guid AttributeId,
    string AttributeName,
    Guid AttributeValueId,
    string ValueName,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2);

/// <summary>Един вариант — редът, който клиентът слага в количката.</summary>
public sealed record VariantTyalo(
    Guid Id,
    Guid ProductId,
    string? Sku,
    string AxisKey,
    decimal Price,
    decimal? SalePrice,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,
    int Stock,
    int? LowStockThreshold,
    Guid? ProductImageId,
    int? PackSize,
    bool IsActive,
    int SortOrder,
    VariantOsTyalo[] Axes);

/// <summary>
/// Отговорът на матрицата. Числата са част от договора: редакторът трябва да
/// види колко реда са станали и колко са прескочени.
/// </summary>
public sealed record MatricaTyalo(
    int Created,
    int Skipped,
    int RemovedEmpty,
    VariantTyalo[] Variants);

/// <summary>Ред от историята на цените.</summary>
public sealed record IstoriyaTyalo(
    DateTimeOffset ChangedAt,
    decimal Price,
    decimal? SalePrice,
    Guid? ChangedByUserId,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt);

/// <summary>Един ред от галерията на продукта.</summary>
public sealed record SnimkaTyalo(
    Guid Id,
    Guid MediaAssetId,
    int SortOrder,
    string? Role,
    string? AltText,
    string? LibraryAltText,
    string Url,
    string? ThumbUrl,
    int Width,
    int Height,
    Guid[] VariantIds);

/// <summary>Една стойност на спецификация: от речника или сурова.</summary>
public sealed record SvoystvoStoynostTyalo(
    Guid? AttributeValueId,
    string? ValueName,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2,
    string? RawValue);

/// <summary>Един атрибут със стойностите му за този продукт.</summary>
public sealed record ProduktSvoystvoTyalo(
    Guid AttributeId,
    string Name,
    string Slug,
    string InputKind,
    string? Unit,
    Guid? AttributeGroupId,
    string? GroupName,
    int GroupSortOrder,
    int SortOrder,
    bool InCategorySet,
    bool IsHighlight,
    SvoystvoStoynostTyalo[] Values);

public sealed record SvoystvaTyalo(
    Guid ProductId,
    Guid CategoryId,
    Guid? InheritedFromCategoryId,
    string? InheritedFromName,
    ProduktSvoystvoTyalo[] Specs);

/// <summary>Другият продукт в двойка по съвместимост.</summary>
public sealed record SavmestimTyalo(
    Guid Id,
    string Name,
    string Slug,
    string Kind,
    string Status,
    string? BrandName,
    Guid? MainImageMediaAssetId,
    string? ThumbUrl,
    decimal? MinPrice,
    int SortOrder);

/// <summary>Двете посоки на четене от една таблица (Р44).</summary>
public sealed record SavmestimostTyalo(
    SavmestimTyalo[] FitsOn,
    SavmestimTyalo[] Consumables);

/// <summary>„От по-висок клас“ и „Допълващи продукти“ (Р212).</summary>
public sealed record VrazkiTyalo(
    SavmestimTyalo[] Upsells,
    SavmestimTyalo[] Complements);

/// <summary>Членовете на групата вариации, включително самия продукт (Р221).</summary>
public sealed record VariaciiTyalo(SavmestimTyalo[] Members);

public static class TestoviPomoshtnitsi
{
    /// <summary>Влиза и връща токена заедно с refresh бисквитката.</summary>
    public static async Task<Sesiya> VlezAsync(
        this HttpClient klient,
        string imeyl,
        string parola = PeroApiFactory.Parola)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = imeyl, password = parola });

        otgovor.EnsureSuccessStatusCode();

        var tyalo = await otgovor.Content.ReadFromJsonAsync<VhodTyalo>()
            ?? throw new InvalidOperationException("Входът не върна тяло.");

        var biskvitka = otgovor.RefreshCookie()
            ?? throw new InvalidOperationException("Входът не върна refresh бисквитка.");

        return new Sesiya(tyalo.AccessToken, biskvitka, tyalo.User);
    }

    /// <summary>
    /// Стойността на refresh бисквитката от Set-Cookie. При изход и при отказан
    /// refresh сървърът праща същата бисквитка с празна стойност, за да я
    /// изтрие — затова празното се връща като null, а не като празен низ.
    /// </summary>
    public static string? RefreshCookie(this HttpResponseMessage otgovor)
    {
        if (!otgovor.Headers.TryGetValues("Set-Cookie", out var stoynosti))
        {
            return null;
        }

        var nachalo = PeroApiFactory.RefreshCookieIme + "=";

        var red = stoynosti.FirstOrDefault(
            stoynost => stoynost.StartsWith(nachalo, StringComparison.Ordinal));

        if (red is null)
        {
            return null;
        }

        var stoynostNaBiskvitkata = red.Split(';')[0][nachalo.Length..];

        return stoynostNaBiskvitkata.Length == 0 ? null : stoynostNaBiskvitkata;
    }

    public static async Task<ProblemTyalo?> ProblemAsync(this HttpResponseMessage otgovor) =>
        await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

    /// <summary>
    /// Качва снимка в библиотеката и връща записа. Тук, а не в един тестов
    /// файл: галерията на продукта (Етап 5.5) иска истински записи, а
    /// преписан помощник се разминава при първата промяна на крайната точка.
    ///
    /// Цветът е различен при всяко извикване нарочно: базата се чисти веднъж
    /// на пускане, а дедупликацията по хеш би върнала чужд запис на всеки
    /// следващ тест със същата снимка.
    /// </summary>
    public static async Task<KachenoTyalo> KachiSnimkaAsync(
        HttpClient klient,
        string token,
        int shirochina,
        int visochina,
        bool spin = false,
        string imeNaFayla = "snimka.jpg")
    {
        var sluchayni = Guid.NewGuid().ToByteArray();

        using var snimka = new MagickImage(
            new MagickColor(sluchayni[0], sluchayni[1], sluchayni[2]),
            (uint)shirochina,
            (uint)visochina);

        snimka.Format = MagickFormat.Jpeg;

        var forma = new MultipartFormDataContent();
        var fayl = new ByteArrayContent(snimka.ToByteArray());

        fayl.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        forma.Add(fayl, "file", imeNaFayla);

        using var zayavka = Zayavka(
            HttpMethod.Post,
            spin ? "/api/media?spin=true" : "/api/media",
            accessToken: token);

        zayavka.Content = forma;

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KachenoTyalo>()
            ?? throw new InvalidOperationException("Качването не върна тяло.");
    }

    /// <summary>Заявка с токен и тяло в JSON.</summary>
    public static HttpRequestMessage ZayavkaSTyalo(
        HttpMethod metod,
        string pat,
        object tyalo,
        string token)
    {
        var zayavka = Zayavka(metod, pat, accessToken: token);

        zayavka.Content = JsonContent.Create(tyalo);

        return zayavka;
    }

    /// <summary>
    /// Пренасочванията с даден начален адрес, направо от базата: четенето им
    /// по HTTP идва с витрината в Етап 7, а таблицата се пълни от сега.
    /// </summary>
    public static Task<List<PrenasochvaneRed>> PrenasochvaniyaAsync(
        this PeroApiFactory fabrika,
        string nachalo) =>
        fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.UrlRedirects
                .AsNoTracking()
                .Where(red => red.FromPath.StartsWith(nachalo))
                .Select(red => new PrenasochvaneRed(red.FromPath, red.ToPath, red.StatusCode))
                .ToListAsync();
        });

    /// <summary>Заявка с подадена refresh бисквитка и/или access токен.</summary>
    public static HttpRequestMessage Zayavka(
        HttpMethod metod,
        string pat,
        string? refreshCookie = null,
        string? accessToken = null)
    {
        var zayavka = new HttpRequestMessage(metod, pat);

        if (refreshCookie is not null)
        {
            zayavka.Headers.Add("Cookie", $"{PeroApiFactory.RefreshCookieIme}={refreshCookie}");
        }

        if (accessToken is not null)
        {
            zayavka.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return zayavka;
    }
}
