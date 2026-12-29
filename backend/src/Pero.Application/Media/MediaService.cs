using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Media;

namespace Pero.Application.Media;

public class MediaService : IMediaService
{
    private readonly IPeroDbContext _context;
    private readonly IMediaStorage _storage;
    private readonly IImageProcessor _procesor;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTime _clock;
    private readonly ILogger<MediaService> _logger;

    public MediaService(
        IPeroDbContext context,
        IMediaStorage storage,
        IImageProcessor procesor,
        ICurrentUser currentUser,
        IDateTime clock,
        ILogger<MediaService> logger)
    {
        _context = context;
        _storage = storage;
        _procesor = procesor;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PagedResult<MediaListItem>> SearchAsync(
        MediaQuery query,
        CancellationToken cancellationToken = default)
    {
        var zapisi = _context.MediaAssets.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            // Like, не Contains — по същата причина като при потребителите:
            // сравнението минава по колацията на базата, която за кирилица
            // не различава регистъра.
            zapisi = zapisi.Where(zapis =>
                EF.Functions.Like(zapis.OriginalFileName, tarsene)
                || EF.Functions.Like(zapis.AltText!, tarsene)
                || EF.Functions.Like(zapis.Title!, tarsene));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind)
            && Enum.TryParse<MediaKind>(query.Kind, out var vid))
        {
            zapisi = zapisi.Where(zapis => zapis.Kind == vid);
        }

        if (query is { Year: { } godina, Month: { } mesec })
        {
            // `CreatedAt` се пази в UTC, затова `Year`/`Month` върху колоната
            // СА месецът по UTC — както папките на хранилището (Д40).
            // Разминаване от час-два на границата на месеца е известно и не се
            // „поправя“ по местно време.
            zapisi = zapisi.Where(zapis =>
                zapis.CreatedAt.Year == godina && zapis.CreatedAt.Month == mesec);
        }

        var obshto = await zapisi.CountAsync(cancellationToken);

        var stranica = await zapisi
            // Последното качено отгоре: човек идва в библиотеката веднага
            // след качване, за да допише алт текста.
            .OrderByDescending(zapis => zapis.CreatedAt)
            .ThenByDescending(zapis => zapis.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(zapis => new
            {
                zapis.Id,
                zapis.Kind,
                zapis.OriginalFileName,
                zapis.ContentType,
                zapis.SizeBytes,
                zapis.Width,
                zapis.Height,
                zapis.AltText,
                zapis.Title,
                zapis.CreatedAt,

                // Само имената на вариантите: пътищата не излизат навън, а
                // адресът се строи от ид-то и варианта.
                Varianti = zapis.Renditions.Select(versiya => versiya.Variant).ToList(),
            })
            .ToListAsync(cancellationToken);

        var redove = stranica
            .Select(zapis => new MediaListItem(
                zapis.Id,
                zapis.Kind.ToString(),
                zapis.OriginalFileName,
                zapis.ContentType,
                zapis.SizeBytes,
                zapis.Width,
                zapis.Height,
                zapis.AltText,
                zapis.Title,
                zapis.CreatedAt,
                Adres(zapis.Id, null),
                zapis.Varianti.Contains(MediaVariants.Thumb)
                    ? Adres(zapis.Id, MediaVariants.Thumb)
                    : null))
            .ToList();

        return new PagedResult<MediaListItem>(redove, query.Page, query.PageSize, obshto);
    }

    public async Task<IReadOnlyList<MediaMonth>> MonthsAsync(
        CancellationToken cancellationToken = default)
    {
        // По `CreatedAt`, който е UTC — като папките на хранилището (Д40).
        // Най-новият месец пръв: менюто на филтъра се чете отгоре надолу.
        var meseci = await _context.MediaAssets
            .AsNoTracking()
            .GroupBy(zapis => new { zapis.CreatedAt.Year, zapis.CreatedAt.Month })
            .Select(grupa => grupa.Key)
            .OrderByDescending(mesec => mesec.Year)
            .ThenByDescending(mesec => mesec.Month)
            .ToListAsync(cancellationToken);

        return meseci
            .Select(mesec => new MediaMonth(mesec.Year, mesec.Month))
            .ToList();
    }

    public async Task<Result<MediaDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var zapis = await NameriAsync(id, cancellationToken);

        return zapis is null
            ? Result<MediaDetail>.Failure("media.not_found", "Няма такъв файл.")
            : Result<MediaDetail>.Success(await DetailAsync(zapis, cancellationToken));
    }

    public async Task<Result<MediaUploadResult>> UploadAsync(
        MediaUpload upload,
        CancellationToken cancellationToken = default)
    {
        if (upload.Length > MediaLimits.MaxFileBytes)
        {
            // Бърз отказ по заявения размер: няма защо да се чете файл, за
            // който още подателят казва, че е прекалено голям.
            return Result<MediaUploadResult>.Failure(
                "media.too_large",
                $"Файлът е {Megabayta(upload.Length)} MB, а таванът е {Megabayta(MediaLimits.MaxFileBytes)} MB.");
        }

        // Целият файл влиза в паметта. Таванът е петнайсет мегабайта, а
        // обработката и без това иска произволен достъп: първо хеш, после
        // заглавие, после пиксели, после пак пиксели за всяка версия. Поток,
        // който се чете само веднъж, би значел или пет прочитания от диска,
        // или пет копия в паметта.
        using var pamet = await ProchetiAsync(
            upload.Content, MediaLimits.MaxFileBytes, cancellationToken);

        if (pamet is null)
        {
            // Заявеният размер е бил в рамките, истинският не е. Проверяват
            // се и двете, защото `Length` идва отвън: тук го пази таванът на
            // multipart, но утре качването може да дойде от фонов внос на
            // каталог, където няма HTTP заявка и никой не го е проверил.
            return Result<MediaUploadResult>.Failure(
                "media.too_large",
                $"Файлът е над тавана от {Megabayta(MediaLimits.MaxFileBytes)} MB.");
        }

        if (pamet.Length == 0)
        {
            // Проверява се тук, а не по `upload.Length`: поток без известна
            // дължина съобщава нула и би бил отказан, преди да е прочетен.
            return Result<MediaUploadResult>.Failure("media.empty", "Файлът е празен.");
        }

        var baytove = pamet.ToArray();

        // Подписът решава дали файлът влиза и по кой път: документът се пази,
        // какъвто е, а снимката минава през прекодиране (Р183).
        var tipNaDokument = DocumentSignatures.DetectContentType(baytove);

        if (tipNaDokument is null && ImageSignatures.DetectContentType(baytove) is null)
        {
            // Критерий 4 от готовността. Дотук се стига и когато `.exe` е
            // преименуван на `.jpg`: разширението и `Content-Type` от
            // браузъра не са проверени, а прочетени от името на файла.
            return Result<MediaUploadResult>.Failure(
                "media.unsupported_type",
                "Файлът не е в приет формат. Приемат се JPEG, PNG, WebP, AVIF, GIF, HEIC, PDF и DOCX.");
        }

        var hesh = Convert.ToHexStringLower(SHA256.HashData(baytove));

        var veche = await NameriPoHeshAsync(hesh, cancellationToken);

        if (veche is not null)
        {
            // Решение Р16.
            return Result<MediaUploadResult>.Success(new MediaUploadResult(
                await DetailAsync(veche, cancellationToken), AlreadyExisted: true));
        }

        if (tipNaDokument is not null)
        {
            return await ZapishiNovAsync(
                upload,
                hesh,
                (zapis, zapisani) => DobaviDokumentaAsync(
                    zapis, baytove, tipNaDokument, upload.Spin, zapisani, cancellationToken),
                cancellationToken);
        }

        ImageInfo info;

        try
        {
            pamet.Position = 0;
            info = _procesor.ReadInfo(pamet);
        }
        catch (Exception izklyuchenie)
        {
            // Подписът е бил верен, но останалото не се чете: отрязан файл
            // или нарочно развален, за да провери декодера.
            _logger.LogWarning(izklyuchenie, "Заглавието на „{Ime}“ не се чете.", upload.FileName);

            return Result<MediaUploadResult>.Failure(
                "media.unsupported_type",
                "Файлът изглежда като изображение, но не може да бъде прочетен.");
        }

        var problem = ProveriRazmerite(info);

        if (problem is not null)
        {
            return Result<MediaUploadResult>.Failure(problem.Value.Kod, problem.Value.Greshka);
        }

        return await ZapishiNovAsync(
            upload,
            hesh,
            (zapis, zapisani) => DobaviSnimkataAsync(
                zapis, pamet, animirana: info.Frames > 1, upload.Spin, zapisani, cancellationToken),
            cancellationToken);
    }

    public async Task<Result<MediaDetail>> UpdateAsync(
        Guid id,
        MediaUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var zapis = await _context.MediaAssets
            .Include(media => media.Renditions)
            .FirstOrDefaultAsync(media => media.Id == id, cancellationToken);

        if (zapis is null)
        {
            return Result<MediaDetail>.Failure("media.not_found", "Няма такъв файл.");
        }

        // Празното поле значи „няма стойност“, не низ от нула знака: иначе в
        // базата остава нещо, което изглежда попълнено.
        zapis.AltText = Prazno(request.AltText);
        zapis.Title = Prazno(request.Title);
        zapis.ShortDescription = Prazno(request.ShortDescription);

        // Описанието е HTML и се чисти тук, а не при показване: иначе всяко ново
        // място, което го показва, трябва да се сети само (Р190).
        zapis.LongDescription = Prazno(
            HtmlSanitizer.CleanFileDescription(request.LongDescription));

        zapis.UpdatedAt = _clock.Now;

        await _context.SaveChangesAsync(cancellationToken);

        return Result<MediaDetail>.Success(await DetailAsync(zapis, cancellationToken));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var zapis = await NameriAsync(id, cancellationToken);

        if (zapis is null)
        {
            return Result<bool>.Failure("media.not_found", "Няма такъв файл.");
        }

        // Р189: отказ с причина. Местата нямат чужд ключ към библиотеката и без
        // тази проверка остават да сочат към нищо (Д28).
        var (mesta, obshto) = await MediaUsageLookup.NameriAsync(
            _context, id, cancellationToken);

        if (obshto > 0)
        {
            return Result<bool>.Failure("media.in_use", MediaUsage.Otkaz(mesta, obshto));
        }

        var patishta = zapis.Renditions
            .Select(versiya => versiya.StoredPath)
            .Append(zapis.StoredPath)
            .ToArray();

        _context.MediaAssets.Remove(zapis);

        await _context.SaveChangesAsync(cancellationToken);

        // Файловете се трият СЛЕД базата. Обратният ред оставя при провал
        // запис, който сочи към нищо — а такъв запис изглежда наред в
        // библиотеката и се чупи само когато някой го отвори.
        foreach (var pat in patishta)
        {
            _storage.Delete(pat);
        }

        return Result<bool>.Success(true);
    }

    public async Task<Result<MediaFile>> OpenAsync(
        Guid id,
        string? variant,
        CancellationToken cancellationToken = default)
    {
        var zapis = await NameriAsync(id, cancellationToken);

        if (zapis is null)
        {
            return Result<MediaFile>.Failure("media.not_found", "Няма такъв файл.");
        }

        var pat = zapis.StoredPath;
        var tip = zapis.ContentType;

        // Хешът е на оригинала и е еднакъв за всички негови версии, затова
        // сам не става за ETag: браузър, който е изтеглил миниатюрата, би
        // решил, че вече има и голямата снимка.
        var etag = $"\"{zapis.Sha256}\"";

        if (!string.IsNullOrEmpty(variant))
        {
            // Документът няма версии, а непознатото име е грешка в адреса.
            if (zapis.Kind != MediaKind.Image
                || !MediaVariants.All.Contains(variant, StringComparer.Ordinal))
            {
                return Result<MediaFile>.Failure("media.not_found", "Няма такава версия.");
            }

            // Познато име, което за тази снимка не е правено, защото тя е
            // малка: дава се последната направена (Р184, Д32). Страницата на
            // продукта, сървърният HTML и JSON-LD искат точно `zoom` или
            // `gallery`, без да знаят колко голяма е била снимката.
            var napraveni = zapis.Renditions.Select(red => red.Variant).ToList();
            var ime = napraveni.Contains(variant, StringComparer.Ordinal)
                ? variant
                : MediaVariants.Fallback(napraveni);

            // Без нито една версия остава оригиналът, с неговия ETag.
            if (ime is not null)
            {
                var versiya = zapis.Renditions.First(red =>
                    string.Equals(red.Variant, ime, StringComparison.Ordinal));

                pat = versiya.StoredPath;
                tip = "image/" + versiya.Format;

                // Името на НАИСТИНА върнатата, не на поисканата.
                etag = $"\"{zapis.Sha256}-{versiya.Variant}\"";
            }
        }

        if (!_storage.Exists(pat))
        {
            // Записът и дискът са се разминали. Това е грешка в данните, не
            // в заявката — затова влиза в лога като грешка, а отговорът пак
            // е 404: за посетителя файлът го няма.
            _logger.LogError("Записът {Id} сочи към липсващ файл „{Pat}“.", id, pat);

            return Result<MediaFile>.Failure("media.not_found", "Файлът липсва от хранилището.");
        }

        return Result<MediaFile>.Success(new MediaFile(
            zapis.Kind,
            _storage.OpenRead(pat),
            tip,
            zapis.OriginalFileName,
            MediaDownloadName.Za(zapis.OriginalFileName, pat),
            etag,
            zapis.UpdatedAt ?? zapis.CreatedAt));
    }

    /// <summary>
    /// Общото за снимка и документ: самоличността на записа, базата и чистенето
    /// при провал.
    /// </summary>
    /// <param name="dobaviFaylovete">
    /// Записва файловете и попълва останалото. Всеки записан път влиза в
    /// списъка, за да се изтрие, ако нещо по-нататък падне.
    /// </param>
    private async Task<Result<MediaUploadResult>> ZapishiNovAsync(
        MediaUpload upload,
        string hesh,
        Func<MediaAsset, List<string>, Task> dobaviFaylovete,
        CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7();
        var zapisani = new List<string>();

        var zapis = new MediaAsset
        {
            Id = id,
            OriginalFileName = BezopasnoIme(upload.FileName),
            Sha256 = hesh,
            UploadedByUserId = _currentUser.UserId,
            CreatedAt = _clock.Now,
        };

        try
        {
            await dobaviFaylovete(zapis, zapisani);

            _context.MediaAssets.Add(zapis);

            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Файловете вече са на диска, а записът не е в базата. Без това
            // чистене всеки провал оставя сираци, които никой няма да намери:
            // в базата ги няма, значи нищо не ги сочи.
            foreach (var pat in zapisani)
            {
                _storage.Delete(pat);
            }

            throw;
        }

        _logger.LogInformation(
            "Качен файл {Id}: {Ime}, {Baytove} байта, {Versii} версии.",
            id,
            zapis.OriginalFileName,
            zapis.SizeBytes,
            zapis.Renditions.Count);

        // Извън `try` нарочно: името се чете с нова заявка, а провал тук би
        // изтрил файловете на вече записан ред.
        return Result<MediaUploadResult>.Success(new MediaUploadResult(
            await DetailAsync(zapis, cancellationToken), AlreadyExisted: false));
    }

    private async Task DobaviSnimkataAsync(
        MediaAsset zapis,
        MemoryStream pamet,
        bool animirana,
        bool spin,
        List<string> zapisani,
        CancellationToken cancellationToken)
    {
        pamet.Position = 0;

        // Оригиналът минава през прекодиране, за да изхвърли EXIF и
        // всичко друго вградено. Размерите се четат от резултата, не от
        // заглавието: AutoOrient може да е разменил страните.
        var original = _procesor.Strip(pamet);

        zapis.Kind = MediaKind.Image;
        zapis.StoredPath = MediaPaths.ForOriginal(
            zapis.Id, zapis.CreatedAt, original.Extension, spin);
        zapis.ContentType = original.ContentType;
        zapis.SizeBytes = original.Bytes.Length;
        zapis.Width = original.Width;
        zapis.Height = original.Height;

        await ZapishiFaylAsync(zapis.StoredPath, original.Bytes, zapisani, cancellationToken);

        foreach (var variant in MediaVariants.For(original.Width, animirana))
        {
            pamet.Position = 0;

            var versiya = _procesor.CreateWebp(
                pamet,
                MediaVariants.ShirochinaPoVariant[variant],
                MediaVariants.IsAnimated(variant));

            var pat = MediaPaths.ForRendition(
                zapis.Id, zapis.CreatedAt, variant, versiya.Extension, spin);

            await ZapishiFaylAsync(pat, versiya.Bytes, zapisani, cancellationToken);

            zapis.Renditions.Add(new MediaRendition
            {
                MediaAssetId = zapis.Id,
                Variant = variant,
                Width = versiya.Width,
                Height = versiya.Height,
                Format = "webp",
                StoredPath = pat,
                SizeBytes = versiya.Bytes.Length,
            });
        }
    }

    /// <summary>
    /// Документът се пази байт по байт (Р183), без версии и с размери нула. Не
    /// минава през библиотеката за снимки: за PDF тя вика външна програма.
    ///
    /// Затова и метаданните му (автор, програма) остават. При снимка те се
    /// махат, защото човекът не знае за тях; тук той качва документ, който сам
    /// е решил да публикува.
    /// </summary>
    private async Task DobaviDokumentaAsync(
        MediaAsset zapis,
        byte[] baytove,
        string tip,
        bool spin,
        List<string> zapisani,
        CancellationToken cancellationToken)
    {
        zapis.Kind = MediaKind.Document;
        zapis.StoredPath = MediaPaths.ForOriginal(
            zapis.Id, zapis.CreatedAt, DocumentSignatures.ExtensionFor(tip)!, spin);
        zapis.ContentType = tip;
        zapis.SizeBytes = baytove.Length;

        await ZapishiFaylAsync(zapis.StoredPath, baytove, zapisani, cancellationToken);
    }

    /// <summary>
    /// Чете потока в паметта, но спира веднага щом надмине тавана, и тогава
    /// връща null. `CopyToAsync` не умее това: той първо прочита всичко и
    /// едва после може да бъде попитан колко е станало.
    /// </summary>
    private static async Task<MemoryStream?> ProchetiAsync(
        Stream iztochnik,
        long tavan,
        CancellationToken cancellationToken)
    {
        var pamet = new MemoryStream();
        var bufer = new byte[81920];

        try
        {
            while (true)
            {
                var broy = await iztochnik.ReadAsync(bufer, cancellationToken);

                if (broy == 0)
                {
                    return pamet;
                }

                if (pamet.Length + broy > tavan)
                {
                    await pamet.DisposeAsync();

                    return null;
                }

                await pamet.WriteAsync(bufer.AsMemory(0, broy), cancellationToken);
            }
        }
        catch
        {
            await pamet.DisposeAsync();

            throw;
        }
    }

    private async Task ZapishiFaylAsync(
        string pat,
        byte[] sadarzhanie,
        List<string> zapisani,
        CancellationToken cancellationToken)
    {
        using var potok = new MemoryStream(sadarzhanie, writable: false);

        await _storage.SaveAsync(pat, potok, cancellationToken);

        zapisani.Add(pat);
    }

    private Task<MediaAsset?> NameriAsync(Guid id, CancellationToken cancellationToken) =>
        _context.MediaAssets
            .Include(media => media.Renditions)
            .FirstOrDefaultAsync(media => media.Id == id, cancellationToken);

    private Task<MediaAsset?> NameriPoHeshAsync(string hesh, CancellationToken cancellationToken) =>
        _context.MediaAssets
            .Include(media => media.Renditions)
            .FirstOrDefaultAsync(media => media.Sha256 == hesh, cancellationToken);

    private static (string Kod, string Greshka)? ProveriRazmerite(ImageInfo info)
    {
        // При анимация размерът е на платното, а кадрите са част от сметката:
        // без броя „повече от тавана“ би звучало невярно за малка картинка.
        var razmer = info.Frames > 1
            ? $"{info.Width}×{info.Height} пиксела × {info.Frames} кадъра"
            : $"{info.Width}×{info.Height} пиксела";

        if (info.Width < MediaLimits.MinDimension || info.Height < MediaLimits.MinDimension)
        {
            return (
                "media.too_small",
                $"Изображението е {razmer}. Под {MediaLimits.MinDimension} обикновено е иконка, качена по погрешка.");
        }

        if (info.Width > MediaLimits.MaxDimension || info.Height > MediaLimits.MaxDimension)
        {
            return (
                "media.too_large_dimensions",
                $"Изображението е {razmer}, а таванът на страна е {MediaLimits.MaxDimension}.");
        }

        // Тук се спира decompression bomb: PNG от два мегабайта може да се
        // разпакова в десетки гигабайта, а таванът в байтове не го вижда.
        // Важи за всички кадри ЗАЕДНО: изравнени, те стоят в паметта наведнъж
        // и всеки заема цялото платно.
        if ((long)info.Width * info.Height * info.Frames > MediaLimits.MaxPixels)
        {
            return (
                "media.too_many_pixels",
                $"Изображението е {razmer} — повече от тавана.");
        }

        return null;
    }

    /// <summary>
    /// Името се пази само за показване и за изтегляне; пътят на диска не се
    /// строи от него. Но дори за показване не бива да носи пътеки и
    /// управляващи знаци.
    /// </summary>
    private static string BezopasnoIme(string ime)
    {
        var samoIme = Path.GetFileName(ime ?? string.Empty);

        var chisto = new string(samoIme.Where(znak => !char.IsControl(znak)).ToArray()).Trim();

        if (chisto.Length == 0)
        {
            return "bez-ime";
        }

        return chisto.Length > 256 ? chisto[..256] : chisto;
    }

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private static string Megabayta(long baytove) =>
        (baytove / (1024.0 * 1024.0)).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    // Адресите стоят в `MediaUrls`: галерията на продукта (Етап 5.5) иска
    // същите, а преписан адрес се разминава при първата промяна.
    private static string Adres(Guid id, string? variant) => MediaUrls.Za(id, variant);

    /// <summary>
    /// Името на качилия, а ако не си го е попълнил, имейлът му. Null, когато
    /// профилът вече го няма: ид-то в записа е без чужд ключ и го преживява.
    /// </summary>
    private async Task<string?> KoyEKachilAsync(
        Guid? potrebitel,
        CancellationToken cancellationToken)
    {
        if (potrebitel is not { } id)
        {
            return null;
        }

        var chovek = await _context.Users
            .AsNoTracking()
            .Where(red => red.Id == id)
            .Select(red => new { red.FirstName, red.LastName, red.Email })
            .FirstOrDefaultAsync(cancellationToken);

        return chovek is null
            ? null
            : Prazno(AppUser.BuildFullName(chovek.FirstName, chovek.LastName)) ?? chovek.Email;
    }

    private async Task<MediaDetail> DetailAsync(
        MediaAsset zapis,
        CancellationToken cancellationToken) =>
        Detail(zapis, await KoyEKachilAsync(zapis.UploadedByUserId, cancellationToken));

    private static MediaDetail Detail(MediaAsset zapis, string? koyEKachil) => new(
        zapis.Id,
        zapis.Kind.ToString(),
        zapis.OriginalFileName,
        zapis.ContentType,
        zapis.SizeBytes,
        zapis.Width,
        zapis.Height,
        zapis.Sha256,
        zapis.AltText,
        zapis.Title,
        zapis.ShortDescription,
        zapis.LongDescription,
        zapis.UploadedByUserId,
        zapis.CreatedAt,
        zapis.UpdatedAt,
        Adres(zapis.Id, null),
        zapis.Renditions
            .OrderBy(versiya => versiya.Width)
            .Select(versiya => new MediaRenditionItem(
                versiya.Variant,
                versiya.Width,
                versiya.Height,
                versiya.Format,
                versiya.SizeBytes,
                Adres(zapis.Id, versiya.Variant)))
            .ToList(),
        koyEKachil,
        MediaUrls.ZaSvalyane(zapis.Id));
}
