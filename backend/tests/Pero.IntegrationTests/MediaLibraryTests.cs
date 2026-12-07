using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ImageMagick;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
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
        byte[] baytove)
    {
        using var otgovor = await KachiOtgovorAsync(klient, token, baytove);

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
