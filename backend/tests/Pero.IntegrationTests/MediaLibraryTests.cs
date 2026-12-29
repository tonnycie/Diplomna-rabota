using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ImageMagick;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;
using Pero.Domain.Media;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Крайните точки на медийната библиотека: качване, дедупликация, отдаване,
/// права. Обработката сама по себе си е проверена в `MediaProcessingTests` —
/// тук се проверява пътят през HTTP, базата и хранилището.
/// </summary>
[Collection(ApiCollection.Ime)]
public class MediaLibraryTests
{
    private readonly PeroApiFactory _fabrika;

    public MediaLibraryTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Bez_token_bibliotekata_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/media");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_vijda_bibliotekata()
    {
        // Политиката е „медия“ — обединението на „каталог“ и „съдържание“.
        // Редакторът пише блог статии и те искат снимки.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/media", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_kachva_no_ne_iztriva()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(400, 300));

        Assert.False(kachena.AlreadyExisted);

        // Изтриването иска „каталог“: файлът се маха за всички, включително
        // от продуктови страници, които редакторът не вижда.
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete,
            $"/api/media/{kachena.Media.Id}",
            accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);

        // И записът още е там: 403 значи „не стана“, не „стана наполовина“.
        var ima = await _fabrika.SObhvatAsync(dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return baza.MediaAssets.AnyAsync(zapis => zapis.Id == kachena.Media.Id);
        });

        Assert.True(ima);
    }

    [Fact]
    public async Task Kachvaneto_pravi_zapis_i_chetirite_versii()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(1200, 800));

        Assert.False(kachena.AlreadyExisted);
        Assert.Equal(1200, kachena.Media.Width);
        Assert.Equal(800, kachena.Media.Height);
        Assert.Equal("image/jpeg", kachena.Media.ContentType);

        // Четирите варианта, подредени по големина. Zoom е 1200, не 1600:
        // обработката намалява, но никога не увеличава.
        Assert.Equal(
            new[] { "thumb", "card", "gallery", "zoom" },
            kachena.Media.Renditions.Select(versiya => versiya.Variant).ToArray());

        Assert.Equal(new[] { 160, 400, 800, 1200 },
            kachena.Media.Renditions.Select(versiya => versiya.Width).ToArray());

        Assert.All(
            kachena.Media.Renditions,
            versiya => Assert.Equal("webp", versiya.Format));
    }

    [Fact]
    public async Task Malka_snimka_pravi_samo_nuzhnite_versii()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        // Триста пиксела: thumb (160) е по-малък, card (400) вече покрива
        // целия оригинал и обхождането спира там. Gallery и zoom биха били
        // същият файл под друго име.
        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(300, 200));

        Assert.Equal(
            new[] { "thumb", "card" },
            kachena.Media.Renditions.Select(versiya => versiya.Variant).ToArray());

        Assert.Equal(new[] { 160, 300 },
            kachena.Media.Renditions.Select(versiya => versiya.Width).ToArray());
    }

    [Fact]
    public async Task Vtoroto_kachvane_na_sashtiya_fayl_vrashta_sashtiya_zapis()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var baytove = Snimka(400, 300);

        var parvo = await KachiAsync(klient, sesiya.AccessToken, baytove);

        using var vtoro = await KachiOtgovorAsync(klient, sesiya.AccessToken, baytove);

        // 200, не 201: нищо не е създадено. Решение Р16 — файлът се познава
        // по SHA-256 и се връща същият запис.
        Assert.Equal(HttpStatusCode.OK, vtoro.StatusCode);

        var tyalo = await vtoro.Content.ReadFromJsonAsync<KachenoTyalo>();

        Assert.NotNull(tyalo);
        Assert.True(tyalo.AlreadyExisted);
        Assert.Equal(parvo.Media.Id, tyalo.Media.Id);

        // И в базата има един ред, не два. Без тази проверка тестът минава и
        // когато услугата върне стария запис, но все пак запише нов.
        var broy = await _fabrika.SObhvatAsync(dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return baza.MediaAssets.CountAsync(zapis => zapis.Sha256 == parvo.Media.Sha256);
        });

        Assert.Equal(1, broy);
    }

    [Fact]
    public async Task Fayl_koyto_ne_e_snimka_se_otkazva()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        // Име `.jpg`, обявен тип `image/jpeg`, съдържание — текст. Нищо от
        // това, което клиентът казва, не се вярва: решава подписът на файла.
        var baytove = System.Text.Encoding.UTF8.GetBytes("Това не е снимка, а текст.");

        using var otgovor = await KachiOtgovorAsync(
            klient, sesiya.AccessToken, baytove, ime: "izmama.jpg", tip: "image/jpeg");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("media.unsupported_type", problem?.Code);
    }

    [Fact]
    public async Task Prekaleno_malka_snimka_se_otkazva()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        using var otgovor = await KachiOtgovorAsync(
            klient, sesiya.AccessToken, Snimka(16, 16));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("media.too_small", problem?.Code);
    }

    [Fact]
    public async Task Originalat_i_versiite_se_otdavat()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(900, 600));

        // Отдаването е публично: снимките на витрината трябва да се виждат
        // от всеки, без вход.
        using var original = await klient.GetAsync($"/media/{kachena.Media.Id}");

        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        Assert.Equal("image/jpeg", original.Content.Headers.ContentType?.MediaType);
        Assert.True(original.Headers.CacheControl?.Public);
        Assert.Equal(
            TimeSpan.FromSeconds(MediaCache.MaxAgeSeconds),
            original.Headers.CacheControl?.MaxAge);

        using var miniatyura = await klient.GetAsync($"/media/{kachena.Media.Id}/thumb");

        Assert.Equal(HttpStatusCode.OK, miniatyura.StatusCode);
        Assert.Equal("image/webp", miniatyura.Content.Headers.ContentType?.MediaType);

        var baytove = await miniatyura.Content.ReadAsByteArrayAsync();

        using var prochetena = new MagickImage(baytove);

        Assert.Equal(160u, prochetena.Width);
    }

    [Fact]
    public async Task Vtoroto_iskane_s_etag_vrashta_304()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(500, 500));

        using var parvo = await klient.GetAsync($"/media/{kachena.Media.Id}/card");

        var etag = parvo.Headers.ETag;

        Assert.NotNull(etag);

        using var zayavka = new HttpRequestMessage(
            HttpMethod.Get, $"/media/{kachena.Media.Id}/card");

        zayavka.Headers.IfNoneMatch.Add(etag);

        using var vtoro = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NotModified, vtoro.StatusCode);
    }

    [Fact]
    public async Task Dvete_versii_na_edin_zapis_imat_razlichni_etag()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(1000, 700));

        using var miniatyura = await klient.GetAsync($"/media/{kachena.Media.Id}/thumb");
        using var golyama = await klient.GetAsync($"/media/{kachena.Media.Id}/gallery");

        // Хешът е на оригинала и е еднакъв за всички негови версии. Ако той
        // отиде направо в ETag, браузър с изтеглена миниатюра получава 304 за
        // голямата снимка и показва миниатюрата увеличена.
        Assert.NotEqual(miniatyura.Headers.ETag?.Tag, golyama.Headers.ETag?.Tag);
    }

    [Fact]
    public async Task Nepoznata_versiya_i_nepoznato_id_vrashtat_404()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(600, 400));

        // Непознатото име се отбива от рутера: ограничението на маршрута
        // изброява четирите варианта.
        using var versiya = await klient.GetAsync($"/media/{kachena.Media.Id}/ogromna");

        Assert.Equal(HttpStatusCode.NotFound, versiya.StatusCode);

        using var zapis = await klient.GetAsync($"/media/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, zapis.StatusCode);
    }

    [Fact]
    public async Task Seo_poletata_se_zapazvat()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(500, 400));

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Put, $"/api/media/{kachena.Media.Id}", accessToken: sesiya.AccessToken);

        zayavka.Content = JsonContent.Create(new
        {
            altText = "Писалка Pero Classic на тъмен фон",
            title = "Pero Classic",

            // Празното поле трябва да стане null, не низ от нула знака:
            // иначе в базата остава нещо, което изглежда попълнено.
            shortDescription = "   ",
            longDescription = (string?)null,
        });

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<MediaDetailTyalo>();

        Assert.Equal("Писалка Pero Classic на тъмен фон", tyalo?.AltText);
        Assert.Equal("Pero Classic", tyalo?.Title);
        Assert.Null(tyalo?.ShortDescription);
        Assert.Null(tyalo?.LongDescription);

        // И търсенето ги намира: алт текстът е едно от трите полета, в които
        // се търси.
        using var tarsene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            "/api/media?search=Pero%20Classic%20на%20тъмен",
            accessToken: sesiya.AccessToken);

        using var namereni = await klient.SendAsync(tarsene);

        var stranica = await namereni.Content.ReadFromJsonAsync<MediaStranicaTyalo>();

        Assert.Contains(stranica!.Items, red => red.Id == kachena.Media.Id);
    }

    [Fact]
    public async Task Iztrivaneto_mahva_i_reda_i_faylovete()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(klient, sesiya.AccessToken, Snimka(700, 500));

        var patishta = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var zapis = await baza.MediaAssets
                .Include(media => media.Renditions)
                .FirstAsync(media => media.Id == kachena.Media.Id);

            return zapis.Renditions
                .Select(versiya => versiya.StoredPath)
                .Append(zapis.StoredPath)
                .ToArray();
        });

        await _fabrika.SObhvatAsync(dostavchik =>
        {
            var hranilishte = dostavchik.GetRequiredService<IMediaStorage>();

            Assert.All(patishta, pat => Assert.True(hranilishte.Exists(pat)));

            return Task.CompletedTask;
        });

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/media/{kachena.Media.Id}", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);

        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var hranilishte = dostavchik.GetRequiredService<IMediaStorage>();

            Assert.False(await baza.MediaAssets.AnyAsync(media => media.Id == kachena.Media.Id));

            // Каскадата трябва да е махнала и версиите.
            Assert.False(await baza.MediaRenditions
                .AnyAsync(versiya => versiya.MediaAssetId == kachena.Media.Id));

            Assert.All(patishta, pat => Assert.False(hranilishte.Exists(pat)));
        });

        using var sled = await klient.GetAsync($"/media/{kachena.Media.Id}");

        Assert.Equal(HttpStatusCode.NotFound, sled.StatusCode);
    }

    // --- Липсващата версия (Д32) -------------------------------------------------

    [Theory]
    [InlineData(600, 400, "zoom", "gallery", 600)]
    [InlineData(300, 200, "zoom", "card", 300)]
    [InlineData(300, 200, "gallery", "card", 300)]
    public async Task Nepravena_versiya_dava_poslednata_napravena(
        int shirochina, int visochina, string iskana, string varnata, int poluchena)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(
            klient, sesiya.AccessToken, Snimka(shirochina, visochina));

        // Страницата на продукта иска точно `/zoom`, без да знае колко голяма
        // е била снимката.
        using var otgovor = await klient.GetAsync($"/media/{kachena.Media.Id}/{iskana}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("image/webp", otgovor.Content.Headers.ContentType?.MediaType);

        using var prochetena = new MagickImage(await otgovor.Content.ReadAsByteArrayAsync());

        Assert.Equal((uint)poluchena, prochetena.Width);

        // `ETag` е на НАИСТИНА върнатата версия, иначе двата адреса биха
        // твърдели, че са различни файлове.
        using var istinskata = await klient.GetAsync($"/media/{kachena.Media.Id}/{varnata}");

        Assert.Equal(istinskata.Headers.ETag, otgovor.Headers.ETag);
        Assert.Contains($"-{varnata}", otgovor.Headers.ETag?.Tag);

        using var nepoznata = await klient.GetAsync($"/media/{kachena.Media.Id}/ogromna");

        Assert.Equal(HttpStatusCode.NotFound, nepoznata.StatusCode);
    }

    // --- Анимацията по HTTP (Д29) -----------------------------------------------

    [Fact]
    public async Task Animiran_gif_ostava_animiran_v_golemite_versii()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var kachena = await KachiAsync(
            klient,
            sesiya.AccessToken,
            TestoviSnimki.Animatsiya(300, 200, MagickFormat.Gif, ton: 61),
            "dvizhenie.gif",
            "image/gif");

        // `card` вече покрива ширината, но `gallery` се прави пак: иначе малък
        // GIF няма нито една анимирана версия (Р184).
        Assert.Equal(
            new[] { "thumb", "card", "gallery" },
            kachena.Media.Renditions
                .Select(versiya => versiya.Variant)
                .OrderBy(ime => Array.IndexOf(MediaVariants.All, ime))
                .ToArray());

        Assert.Equal((300, 200), (kachena.Media.Width, kachena.Media.Height));

        Assert.Equal(3, await KadriAsync(klient, $"/media/{kachena.Media.Id}"));
        Assert.Equal(1, await KadriAsync(klient, $"/media/{kachena.Media.Id}/thumb"));
        Assert.Equal(1, await KadriAsync(klient, $"/media/{kachena.Media.Id}/card"));
        Assert.Equal(3, await KadriAsync(klient, $"/media/{kachena.Media.Id}/gallery"));

        // `zoom` не е правена. Връща се последната по РЕД, а не най-широката:
        // `card` и `gallery` са еднакво широки, а движи се само втората.
        Assert.Equal(3, await KadriAsync(klient, $"/media/{kachena.Media.Id}/zoom"));
    }

    [Fact]
    public async Task Animatsiya_nad_tavana_se_otkazva()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        // Таванът е за всички кадри заедно: 4500 × 4000 × 3 = 54 милиона, а
        // един кадър сам би минал.
        var golyama = TestoviSnimki.SPlatno(
            TestoviSnimki.Animatsiya(300, 200, MagickFormat.Gif, ton: 62), 4500, 4000);

        // Малък файл с огромно платно: изравнен, всеки кадър би го заел цялото.
        var platno = TestoviSnimki.SPlatno(
            TestoviSnimki.Animatsiya(300, 200, MagickFormat.Gif, ton: 63), 9000, 9000);

        foreach (var (fayl, razmer) in new[] { (golyama, "4500×4000"), (platno, "9000×9000") })
        {
            using var otgovor = await KachiOtgovorAsync(
                klient, sesiya.AccessToken, fayl, "golyama.gif", "image/gif");

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

            var problem = await otgovor.ProblemAsync();

            Assert.Equal("media.too_many_pixels", problem?.Code);
            Assert.Contains(razmer, problem?.Title);
            Assert.Contains("3 кадъра", problem?.Title);
        }
    }

    [Fact]
    public async Task Animatsiya_s_prekaleno_shiroko_platno_se_otkazva()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var fayl = TestoviSnimki.SPlatno(
            TestoviSnimki.Animatsiya(300, 200, MagickFormat.Gif, ton: 64), 12_000, 200);

        using var otgovor = await KachiOtgovorAsync(
            klient, sesiya.AccessToken, fayl, "shiroka.gif", "image/gif");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("media.too_large_dimensions", problem?.Code);
        Assert.Contains("3 кадъра", problem?.Title);
    }

    // --- HEIC (Р183) ----------------------------------------------------------------

    [Fact]
    public async Task Heic_se_pazi_kato_jpeg()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        // Образецът се качва само тук. Втори тест със същите байтове би
        // получил стария запис (Р16).
        using var otgovor = await KachiOtgovorAsync(
            klient,
            sesiya.AccessToken,
            Convert.FromBase64String(MediaProcessingTests.SnimkaHeicBase64),
            "IMG_4821.HEIC",
            // Празен тип: на Windows браузърът често не познава HEIC.
            "application/octet-stream");

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var kachena = await otgovor.Content.ReadFromJsonAsync<KachenoTyalo>();

        Assert.Equal("image/jpeg", kachena!.Media.ContentType);
        Assert.Equal("IMG_4821.HEIC", kachena.Media.OriginalFileName);
        Assert.Equal("Image", kachena.Media.Kind);
        Assert.Equal((48, 64), (kachena.Media.Width, kachena.Media.Height));

        using var original = await klient.GetAsync($"/media/{kachena.Media.Id}");

        Assert.Equal("image/jpeg", original.Content.Headers.ContentType?.MediaType);

        var baytove = await original.Content.ReadAsByteArrayAsync();

        using var snimka = new MagickImage(baytove);

        Assert.Equal(MagickFormat.Jpeg, snimka.Format);

        // Сваля се с разширението на записания файл: „IMG_4821.HEIC“ с JPEG
        // вътре не се отваря.
        using var svalen = await klient.GetAsync(kachena.Media.DownloadUrl);

        Assert.Equal("attachment", svalen.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("IMG_4821.jpg", svalen.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal(baytove, await svalen.Content.ReadAsByteArrayAsync());

        await ProveriZapisaAsync(kachena.Media.Id, ".jpg", versii: 1);
    }

    // --- PDF (Р183) -------------------------------------------------------------------

    [Fact]
    public async Task Pdf_se_pazi_kakavto_e()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var baytove = Pdf();

        using var parvo = await KachiOtgovorAsync(
            klient, sesiya.AccessToken, baytove, "Гаранция Перо.pdf", "application/pdf");

        Assert.Equal(HttpStatusCode.Created, parvo.StatusCode);

        var kachen = await parvo.Content.ReadFromJsonAsync<KachenoTyalo>();

        Assert.Equal("Document", kachen!.Media.Kind);
        Assert.Equal("application/pdf", kachen.Media.ContentType);
        Assert.Equal("Гаранция Перо.pdf", kachen.Media.OriginalFileName);
        Assert.Equal((0, 0), (kachen.Media.Width, kachen.Media.Height));
        Assert.Equal(baytove.Length, kachen.Media.SizeBytes);
        Assert.Empty(kachen.Media.Renditions);

        using var otvoren = await klient.GetAsync($"/media/{kachen.Media.Id}");

        Assert.Equal(HttpStatusCode.OK, otvoren.StatusCode);
        Assert.Equal(baytove, await otvoren.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", otvoren.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", otvoren.Headers.GetValues("X-Content-Type-Options").Single());

        // `inline`: отваря се в раздела, а не се сваля. Името се вижда при
        // запазване и минава с кирилица през `filename*`.
        var razpolozhenie = otvoren.Content.Headers.ContentDisposition;

        Assert.Equal("inline", razpolozhenie?.DispositionType);
        Assert.Equal("Гаранция Перо.pdf", razpolozhenie?.FileNameStar);

        // Документът няма версии, а резервна също не бива да има.
        foreach (var variant in MediaVariants.All.Append("ogromna"))
        {
            using var versiya = await klient.GetAsync($"/media/{kachen.Media.Id}/{variant}");

            Assert.Equal(HttpStatusCode.NotFound, versiya.StatusCode);
        }

        // Второто качване връща същия запис (Р16).
        using var vtoro = await KachiOtgovorAsync(
            klient, sesiya.AccessToken, baytove, "drugo-ime.pdf", "application/pdf");

        Assert.Equal(HttpStatusCode.OK, vtoro.StatusCode);

        var povtoren = await vtoro.Content.ReadFromJsonAsync<KachenoTyalo>();

        Assert.True(povtoren!.AlreadyExisted);
        Assert.Equal(kachen.Media.Id, povtoren.Media.Id);

        // Изтриването маха и файла от диска.
        var pat = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().MediaAssets
                .Where(zapis => zapis.Id == kachen.Media.Id)
                .Select(zapis => zapis.StoredPath)
                .SingleAsync());

        Assert.EndsWith(".pdf", pat);
        Assert.True(await ImaFaylAsync(pat));

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/media/{kachen.Media.Id}", accessToken: sesiya.AccessToken);

        using var iztrit = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);
        Assert.False(await ImaFaylAsync(pat));
    }

    [Fact]
    public async Task Filtarat_po_vid_razdelya_snimkite_ot_dokumentite()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        // Общ белег в името, за да не пречат файловете на другите тестове.
        var beleg = Guid.NewGuid().ToString("N");

        var snimka = await KachiAsync(
            klient, sesiya.AccessToken, Snimka(300, 200), $"{beleg}.jpg");
        var pdf = await KachiAsync(
            klient, sesiya.AccessToken, Pdf(), $"{beleg}.pdf", "application/pdf");

        Assert.Equal([snimka.Media.Id], await TarsiAsync("Image"));
        Assert.Equal([pdf.Media.Id], await TarsiAsync("Document"));

        async Task<Guid[]> TarsiAsync(string vid)
        {
            using var zayavka = TestoviPomoshtnitsi.Zayavka(
                HttpMethod.Get,
                $"/api/media?kind={vid}&search={beleg}",
                accessToken: sesiya.AccessToken);

            using var otgovor = await klient.SendAsync(zayavka);

            var stranica = await otgovor.Content.ReadFromJsonAsync<MediaStranicaTyalo>();

            return [.. stranica!.Items.Select(red => red.Id)];
        }
    }

    // --- Кой е качил файла (Р188) -------------------------------------------------

    [Fact]
    public async Task Imeto_e_na_parviya_koyto_e_kachil_fayla()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync(Roles.Manager);
        var parvi = await _fabrika.KatoAsync(imeyl);
        var vtori = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        var baytove = Snimka(400, 300);

        // Без име в профила остава имейлът: празно би изглеждало като „изтрит“.
        var kachena = await KachiAsync(parvi, Token(parvi), baytove);

        Assert.Equal(imeyl, kachena.Media.UploadedByName);

        await _fabrika.VBazataAsync(baza => baza.Users
            .Where(red => red.Email == imeyl)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.FirstName, "Анна")
                .SetProperty(x => x.LastName, "Петрова")));

        // Същият файл от друг човек не е ново качване (Р16).
        var povtorena = await KachiAsync(vtori, Token(vtori), baytove);

        Assert.True(povtorena.AlreadyExisted);
        Assert.Equal("Анна Петрова", povtorena.Media.UploadedByName);

        var adres = $"/api/media/{kachena.Media.Id}";
        var procheten = await vtori.GetFromJsonAsync<MediaDetailTyalo>(adres);
        var zapisan = await vtori.ZapishiAsync<MediaDetailTyalo>(adres, Tekstove("Перо"));

        Assert.Equal("Анна Петрова", procheten!.UploadedByName);
        Assert.Equal("Анна Петрова", zapisan.UploadedByName);

        // Човекът го няма, файлът остава: ид-то е без чужд ключ нарочно.
        await _fabrika.VBazataAsync(baza =>
            baza.Users.Where(red => red.Email == imeyl).ExecuteDeleteAsync());

        var sled = await vtori.GetFromJsonAsync<MediaDetailTyalo>(adres);

        Assert.Null(sled!.UploadedByName);
        Assert.NotNull(sled.UploadedByUserId);
    }

    // --- Свалянето (Р188) -----------------------------------------------------------

    [Fact]
    public async Task Svalyaneto_dava_originala_kato_prikachen_fayl()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var kachena = await KachiAsync(
            klient, Token(klient), Snimka(900, 600), "Писалка Монограм.jpeg");

        Assert.Equal($"/media/{kachena.Media.Id}/download", kachena.Media.DownloadUrl);

        // Публично, както е и оригиналът.
        var bezVhod = await _fabrika.KlientAsync();

        using var original = await bezVhod.GetAsync(kachena.Media.Url);
        using var svalen = await bezVhod.GetAsync(kachena.Media.DownloadUrl);

        // „download“ е пред `{variant}`: иначе щеше да е непозната версия и 404.
        Assert.Equal(HttpStatusCode.OK, svalen.StatusCode);

        var razpolozhenie = svalen.Content.Headers.ContentDisposition;

        Assert.Equal("attachment", razpolozhenie?.DispositionType);
        Assert.Equal("Писалка Монограм.jpeg", razpolozhenie?.FileNameStar);

        Assert.Equal(
            await original.Content.ReadAsByteArrayAsync(),
            await svalen.Content.ReadAsByteArrayAsync());

        Assert.Equal(original.Content.Headers.ContentType, svalen.Content.Headers.ContentType);
        Assert.Equal(original.Headers.CacheControl, svalen.Headers.CacheControl);
        Assert.Equal(original.Headers.ETag, svalen.Headers.ETag);
        Assert.Equal("nosniff", svalen.Headers.GetValues("X-Content-Type-Options").Single());

        // А самият оригинал пак се отваря в раздела.
        Assert.Null(original.Content.Headers.ContentDisposition);

        using var nyama = await bezVhod.GetAsync($"/media/{Guid.CreateVersion7()}/download");

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
    }

    [Fact]
    public async Task I_dokumentat_se_svalya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var baytove = Pdf();
        var kachen = await KachiAsync(
            klient, Token(klient), baytove, "Гаранция.pdf", "application/pdf");

        using var svalen = await klient.GetAsync(kachen.Media.DownloadUrl);

        Assert.Equal("attachment", svalen.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("Гаранция.pdf", svalen.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal(baytove, await svalen.Content.ReadAsByteArrayAsync());
    }

    // --- Описанието (Р190) -----------------------------------------------------------

    [Fact]
    public async Task Opisanieto_se_pochistva_a_nadpisat_e_obiknoven_tekst()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var kachena = await KachiAsync(klient, Token(klient), Snimka(400, 300));

        var zapisan = await klient.ZapishiAsync<MediaDetailTyalo>(
            $"/api/media/{kachena.Media.Id}",
            new
            {
                altText = "Перо",
                title = "Перо",
                shortDescription = "Писец 14К, <2 mm>",
                longDescription =
                    "<blockquote onclick=\"alert(1)\">Цитат</blockquote><script>alert(1)</script><ins>ново",
            });

        Assert.Equal("<blockquote>Цитат</blockquote><ins>ново</ins>", zapisan.LongDescription);
        Assert.Equal("Писец 14К, <2 mm>", zapisan.ShortDescription);

        // Останалото след почистването може да е нищо: тогава няма описание.
        var prazen = await klient.ZapishiAsync<MediaDetailTyalo>(
            $"/api/media/{kachena.Media.Id}",
            new { longDescription = "<script>alert(1)</script>" });

        Assert.Null(prazen.LongDescription);
    }

    // --- Записът и папките (И9) ---------------------------------------------------

    [Fact]
    public async Task Snimkata_e_v_bazata_i_v_papkata_na_mesetsa_si()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var kachena = await KachiAsync(klient, Token(klient), Snimka(1200, 800));

        var predi = await ProveriZapisaAsync(kachena.Media.Id, ".jpg", versii: 4);

        await klient.ZapishiAsync<MediaDetailTyalo>(
            $"/api/media/{kachena.Media.Id}", Tekstove("Черна писалка"));

        // Записът на текстовете не пипа файловете.
        Assert.Equal(predi, await ProveriZapisaAsync(kachena.Media.Id, ".jpg", versii: 4));

        var zapis = await _fabrika.VBazataAsync(baza =>
            baza.MediaAssets.AsNoTracking().SingleAsync(media => media.Id == kachena.Media.Id));

        Assert.Equal("Черна писалка, заглавие", zapis.Title);
        Assert.Equal("Черна писалка, алт", zapis.AltText);
        Assert.Equal("Черна писалка, надпис", zapis.ShortDescription);
        Assert.Equal("<p>Черна писалка, описание</p>", zapis.LongDescription);
        Assert.NotNull(zapis.UpdatedAt);
    }

    [Fact]
    public async Task Dokumentat_e_v_bazata_i_v_papkata_na_mesetsa_si()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var kachen = await KachiAsync(
            klient, Token(klient), Pdf(), "garantsiya.pdf", "application/pdf");

        await ProveriZapisaAsync(kachen.Media.Id, ".pdf", versii: 0);
    }

    /// <summary>
    /// Редът в базата, редовете на версиите и файловете на диска казват едно и
    /// също. Връща пътищата и размерите, за сравнение след промяна.
    /// </summary>
    private Task<(string Pat, long Razmer)[]> ProveriZapisaAsync(
        Guid id, string razshirenie, int versii) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var hranilishte = dostavchik.GetRequiredService<IMediaStorage>();

            var zapis = await baza.MediaAssets
                .AsNoTracking()
                .Include(media => media.Renditions)
                .SingleAsync(media => media.Id == id);

            var papka = $"{zapis.CreatedAt:yyyy}/{zapis.CreatedAt:MM}";

            Assert.Equal(versii, zapis.Renditions.Count);
            Assert.Equal($"{papka}/{id:N}{razshirenie}", zapis.StoredPath);
            Assert.All(zapis.Renditions, versiya => Assert.Equal(
                $"{papka}/{id:N}-{versiya.Variant}.webp", versiya.StoredPath));

            var faylove = zapis.Renditions
                .Select(versiya => (Pat: versiya.StoredPath, Razmer: versiya.SizeBytes))
                .Append((Pat: zapis.StoredPath, Razmer: zapis.SizeBytes))
                .OrderBy(fayl => fayl.Pat, StringComparer.Ordinal)
                .ToArray();

            foreach (var fayl in faylove)
            {
                Assert.True(hranilishte.Exists(fayl.Pat), $"Няма го {fayl.Pat}.");

                await using var potok = hranilishte.OpenRead(fayl.Pat);

                Assert.Equal(fayl.Razmer, potok.Length);
            }

            return faylove;
        });

    private static object Tekstove(string osnova) => new
    {
        title = $"{osnova}, заглавие",
        altText = $"{osnova}, алт",
        shortDescription = $"{osnova}, надпис",
        longDescription = $"<p>{osnova}, описание</p>",
    };

    private static string Token(HttpClient klient) =>
        klient.DefaultRequestHeaders.Authorization!.Parameter!;

    [Theory]
    [MemberData(nameof(NeprietiFaylove))]
    public async Task Drugite_formati_se_otkazvat(string ime, string tip, byte[] baytove)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        using var otgovor = await KachiOtgovorAsync(
            klient, sesiya.AccessToken, baytove, ime, tip);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("media.unsupported_type", problem?.Code);
        Assert.Equal(
            "Файлът не е в приет формат. Приемат се JPEG, PNG, WebP, AVIF, GIF, HEIC, PDF и DOCX.",
            problem?.Title);
    }

    public static TheoryData<string, string, byte[]> NeprietiFaylove
    {
        get
        {
            byte[] zip = [0x50, 0x4B, 0x03, 0x04, 0x14, 0, 0x06, 0, 0x08, 0, 0, 0, 0x21, 0];

            using var snimka = new MagickImage(MagickColors.Red, 64, 64);

            // BMP и TIFF са истински, не само подписи: библиотеката ги чете без
            // проблем и отказът трябва да дойде преди нея.
            return new()
            {
                { "logo.svg", "image/svg+xml", "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray() },
                { "video.mp4", "video/mp4", [0, 0, 0, 0x18, .. "ftypmp42"u8, 0, 0, 0, 0, .. "mp42isom"u8] },
                { "video.webm", "video/webm", [0x1A, 0x45, 0xDF, 0xA3, 0x01, 0, 0, 0, 0, 0, 0, 0x1F] },
                { "model.glb", "model/gltf-binary", [.. "glTF"u8, 2, 0, 0, 0, 0, 1, 0, 0] },
                { "snimka.bmp", "image/bmp", snimka.ToByteArray(MagickFormat.Bmp) },
                { "snimka.tiff", "image/tiff", snimka.ToByteArray(MagickFormat.Tiff) },
                // Само началото на ZIP, без годен архив: истинският DOCX вече
                // се приема (Р226), а отрязаният си остава неприет.
                { "dogovor.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", zip },
                { "ceni.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", zip },
            };
        }
    }

    /// <summary>
    /// Най-малкото, което минава за PDF, с различно съдържание при всяко
    /// извикване: еднакъв файл би върнал записа на друг тест (Р16).
    /// </summary>
    private static byte[] Pdf() =>
        System.Text.Encoding.UTF8.GetBytes(
            $"%PDF-1.4\n% {Guid.NewGuid()} проба\n1 0 obj<</Type/Catalog>>endobj\n"
            + "trailer<</Root 1 0 R>>\n%%EOF\n");

    private Task<bool> ImaFaylAsync(string pat) =>
        _fabrika.SObhvatAsync(dostavchik => Task.FromResult(
            dostavchik.GetRequiredService<IMediaStorage>().Exists(pat)));

    private static async Task<int> KadriAsync(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        otgovor.EnsureSuccessStatusCode();

        using var kadri = new MagickImageCollection(
            await otgovor.Content.ReadAsByteArrayAsync());

        return kadri.Count;
    }

    /// <summary>
    /// JPEG с еднороден цвят, различен при всяко извикване. Различен е
    /// нарочно: базата се чисти веднъж на пускане, а дедупликацията по хеш
    /// би върнала чужд запис на всеки следващ тест със същата снимка.
    /// </summary>
    private static byte[] Snimka(int shirochina, int visochina)
    {
        var sluchayni = Guid.NewGuid().ToByteArray();

        using var snimka = new MagickImage(
            new MagickColor(sluchayni[0], sluchayni[1], sluchayni[2]),
            (uint)shirochina,
            (uint)visochina);

        snimka.Format = MagickFormat.Jpeg;

        return snimka.ToByteArray();
    }

    private static async Task<KachenoTyalo> KachiAsync(
        HttpClient klient,
        string token,
        byte[] baytove,
        string ime = "snimka.jpg",
        string tip = "image/jpeg")
    {
        using var otgovor = await KachiOtgovorAsync(klient, token, baytove, ime, tip);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KachenoTyalo>()
            ?? throw new InvalidOperationException("Качването не върна тяло.");
    }

    private static async Task<HttpResponseMessage> KachiOtgovorAsync(
        HttpClient klient,
        string token,
        byte[] baytove,
        string ime = "snimka.jpg",
        string tip = "image/jpeg")
    {
        var forma = new MultipartFormDataContent();

        var fayl = new ByteArrayContent(baytove);
        fayl.Headers.ContentType = new MediaTypeHeaderValue(tip);

        forma.Add(fayl, "file", ime);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/media", accessToken: token);

        zayavka.Content = forma;

        return await klient.SendAsync(zayavka);
    }
}
