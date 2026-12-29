using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>Един кадър от 360° галерията, както го връща API-то.</summary>
public sealed record SpinKadarTyalo(
    Guid Id,
    Guid MediaAssetId,
    int SortOrder,
    string Url,
    string? ThumbUrl,
    int Width,
    int Height,
    string FileName);

/// <summary>
/// 360° галерията на продукта: отделно съхранение (`ProductSpinImages` и
/// под-папката `360`), запис наведнъж като галерията и кадрите на витрината.
/// Тестовете повтарят структурата на тези за галерията в
/// <see cref="ProductContentTests"/>.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductSpinImagesTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductSpinImagesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Записът наведнъж ---------------------------------------------------

    [Fact]
    public async Task Kadrite_se_zapisvat_navednazh_i_redat_e_podredbata()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps1");

        var parvi = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 600, 400);
        var vtori = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 600, 400);
        var treti = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 300);

        var kadri = await ZapishiAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = treti.Media.Id },
            new { mediaAssetId = parvi.Media.Id },
            new { mediaAssetId = vtori.Media.Id },
        });

        Assert.Equal(3, kadri.Length);

        // Подредбата се ПРЕСМЯТА от позицията в списъка, не се подава —
        // както при галерията. Тук тя е самото завъртане.
        Assert.Equal([0, 1, 2], kadri.Select(kadar => kadar.SortOrder));
        Assert.Equal(treti.Media.Id, kadri[0].MediaAssetId);
        Assert.Equal(parvi.Media.Id, kadri[1].MediaAssetId);

        // Данните на файловете идват наготово, с една заявка: панелът рисува
        // миниатюрите, без да дърпа всеки запис поотделно.
        Assert.Equal(500, kadri[0].Width);
        Assert.Equal($"/media/{treti.Media.Id}", kadri[0].Url);
        Assert.Equal($"/media/{treti.Media.Id}/thumb", kadri[0].ThumbUrl);

        // Презареждането чете същото: записът е в базата, не в паметта.
        var procheteni = await ProchetiAsync(klient, produkt.Id);

        Assert.Equal(kadri.Select(kadar => kadar.Id), procheteni.Select(kadar => kadar.Id));
    }

    [Fact]
    public async Task Vtoriyat_zapis_pazi_idtata_i_prenarezhda()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps2");

        var parvi = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);
        var vtori = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        var nachalo = await ZapishiAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = parvi.Media.Id },
            new { mediaAssetId = vtori.Media.Id },
        });

        var sled = await ZapishiAsync(klient, produkt.Id, new object[]
        {
            new { id = nachalo[1].Id, mediaAssetId = nachalo[1].MediaAssetId },
            new { id = nachalo[0].Id, mediaAssetId = nachalo[0].MediaAssetId },
        });

        // Редовете са същите, разменени: подаденото ид значи „този ред“, не
        // „нов ред“ — както при галерията.
        Assert.Equal(nachalo[1].Id, sled[0].Id);
        Assert.Equal(nachalo[0].Id, sled[1].Id);
        Assert.Equal([0, 1], sled.Select(kadar => kadar.SortOrder));
    }

    /// <summary>
    /// Повторният идентичен PUT не трие и не създава редове — изискването от
    /// заданието за проверка на базата.
    /// </summary>
    [Fact]
    public async Task Povtoreniyat_identichen_zapis_pazi_redovete()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps3");

        var parvi = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);
        var vtori = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        var nachalo = await ZapishiAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = parvi.Media.Id },
            new { mediaAssetId = vtori.Media.Id },
        });

        var sashtoto = await ZapishiAsync(klient, produkt.Id, new object[]
        {
            new { id = nachalo[0].Id, mediaAssetId = nachalo[0].MediaAssetId },
            new { id = nachalo[1].Id, mediaAssetId = nachalo[1].MediaAssetId },
        });

        Assert.Equal(nachalo.Select(kadar => kadar.Id), sashtoto.Select(kadar => kadar.Id));

        // И в базата са същите редове, последователно номерирани.
        var redove = await _fabrika.VBazataAsync(baza => baza.ProductSpinImages
            .Where(kadar => kadar.ProductId == produkt.Id)
            .OrderBy(kadar => kadar.SortOrder)
            .Select(kadar => new { kadar.Id, kadar.SortOrder })
            .ToListAsync());

        Assert.Equal(nachalo.Select(kadar => kadar.Id), redove.Select(red => red.Id));
        Assert.Equal([0, 1], redove.Select(red => red.SortOrder));
    }

    [Fact]
    public async Task Prazen_spisak_maha_vsichki_kadri()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps4");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        await ZapishiAsync(klient, produkt.Id, [new { mediaAssetId = snimka.Media.Id }]);

        // 360° изгледът е по избор: „никакви кадри“ е законно състояние.
        var prazno = await ZapishiAsync(klient, produkt.Id, []);

        Assert.Empty(prazno);

        var broy = await _fabrika.VBazataAsync(baza => baza.ProductSpinImages
            .CountAsync(kadar => kadar.ProductId == produkt.Id));

        Assert.Equal(0, broy);
    }

    // --- Отказите -----------------------------------------------------------

    [Fact]
    public async Task Edin_kadar_dva_pati_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps5");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        var kod = await OpitayAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = snimka.Media.Id },
            new { mediaAssetId = snimka.Media.Id },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
    }

    [Fact]
    public async Task Kadar_izvan_bibliotekata_se_otkazva()
    {
        var (klient, _) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps6");

        var kod = await OpitayAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = Guid.CreateVersion7() },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("media.not_found", kod.Problem?.Code);
    }

    [Fact]
    public async Task Dokument_ne_mozhe_da_e_kadar()
    {
        var (klient, _) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps13");

        var pdf = await KachiPdfAsync(klient);

        var kod = await OpitayAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = pdf },
        });

        // PDF също е в библиотеката, но не е снимка (Р183) — както при
        // галерията, отказът е по стойност в тялото.
        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("media.not_found", kod.Problem?.Code);
    }

    private static async Task<Guid> KachiPdfAsync(HttpClient klient)
    {
        var fayl = new ByteArrayContent(
            System.Text.Encoding.ASCII.GetBytes($"%PDF-1.4\n% {Guid.NewGuid()}\n%%EOF\n"));

        fayl.Headers.ContentType =
            new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");

        using var forma = new MultipartFormDataContent { { fayl, "file", "kadri.pdf" } };
        using var otgovor = await klient.PostAsync("/api/media", forma);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<KachenoTyalo>())!.Media.Id;
    }

    [Fact]
    public async Task Red_ot_chuzhda_galeriya_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var naviya = await ProduktAsync(klient, "ps7a");
        var naDrugiya = await ProduktAsync(klient, "ps7b");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        var chuzhda = await ZapishiAsync(klient, naDrugiya.Id, new object[]
        {
            new { mediaAssetId = snimka.Media.Id },
        });

        var kod = await OpitayAsync(klient, naviya.Id, new object[]
        {
            new { id = chuzhda[0].Id, mediaAssetId = snimka.Media.Id },
        });

        Assert.Equal(HttpStatusCode.BadRequest, kod.Kod);
        Assert.Equal("product.spin_image_not_found", kod.Problem?.Code);
    }

    // --- Папката 360 ---------------------------------------------------------

    /// <summary>
    /// Критерий 2 от заданието: качените през 360 поп-ъпа отиват в отделната
    /// под-папка, а адресите им (оригинал и версии) се отварят като на всеки
    /// друг файл.
    /// </summary>
    [Fact]
    public async Task Kachenoto_sas_spin_otiva_v_papkata_360_i_se_otvarya()
    {
        var (klient, token) = await AdminAsync();

        var kacheno = await TestoviPomoshtnitsi.KachiSnimkaAsync(
            klient, token, 600, 400, spin: true);

        var patishta = await _fabrika.VBazataAsync(baza => baza.MediaAssets
            .Where(zapis => zapis.Id == kacheno.Media.Id)
            .Select(zapis => new
            {
                zapis.StoredPath,
                Versii = zapis.Renditions.Select(versiya => versiya.StoredPath).ToList(),
            })
            .SingleAsync());

        Assert.StartsWith("360/", patishta.StoredPath);
        Assert.All(patishta.Versii, pat => Assert.StartsWith("360/", pat));
        Assert.NotEmpty(patishta.Versii);

        // Адресите се отварят: сервирането не знае за под-папката нищо
        // особено, то чете пътя от базата.
        using var original = await klient.GetAsync($"/media/{kacheno.Media.Id}");
        using var miniatyura = await klient.GetAsync($"/media/{kacheno.Media.Id}/thumb");

        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        Assert.Equal(HttpStatusCode.OK, miniatyura.StatusCode);
    }

    [Fact]
    public async Task Fayl_polzvan_samo_ot_360_galeriya_ne_se_trie()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps8");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(
            klient, token, 500, 400, spin: true);

        await ZapishiAsync(klient, produkt.Id, [new { mediaAssetId = snimka.Media.Id }]);

        // Без реда в `MediaUsageLookup` файлът би се изтрил „чисто“ и
        // завъртането би останало с празен кадър.
        using var otgovor = await klient.DeleteAsync($"/api/media/{snimka.Media.Id}");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("media.in_use", (await otgovor.ProblemAsync())?.Code);
    }

    // --- Копието и изтриването ----------------------------------------------

    [Fact]
    public async Task Kopieto_prenasya_kadrite()
    {
        var (klient, token) = await AdminAsync();
        var original = await ProduktAsync(klient, "ps9");

        var parvi = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);
        var vtori = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        var kadri = await ZapishiAsync(klient, original.Id, new object[]
        {
            new { mediaAssetId = parvi.Media.Id },
            new { mediaAssetId = vtori.Media.Id },
        });

        var osnova = new ProduktOsnova(original.CategoryId, original.BrandId);

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova,
                "Продукт ps9 копие",
                "ps9-kopie",
                kopieOt: original.Id,
                kratko: "Продукт с кадри за завъртане."));

        var naKopieto = await ProchetiAsync(klient, kopie.Id);

        // Редовете са нови (свои ид-та), файловете — същите, в същия ред:
        // копието не губи завъртането тихо.
        Assert.Equal(
            kadri.Select(kadar => kadar.MediaAssetId),
            naKopieto.Select(kadar => kadar.MediaAssetId));
        Assert.Equal([0, 1], naKopieto.Select(kadar => kadar.SortOrder));
        Assert.Empty(kadri.Select(kadar => kadar.Id).Intersect(naKopieto.Select(kadar => kadar.Id)));
    }

    [Fact]
    public async Task Iztrivaneto_na_produkt_chisti_kadrite_mu()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps10");

        var snimka = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        await ZapishiAsync(klient, produkt.Id, [new { mediaAssetId = snimka.Media.Id }]);

        // Окончателно се трие само от кошчето (Р178).
        await klient.PremestiVKoshchetoAsync(produkt.Id);

        using var otgovor = await klient.DeleteAsync($"/api/products/{produkt.Id}");

        otgovor.EnsureSuccessStatusCode();

        // Каскадата в базата, не услугата, чисти кадрите — както при галерията.
        var broy = await _fabrika.VBazataAsync(baza => baza.ProductSpinImages
            .CountAsync(kadar => kadar.ProductId == produkt.Id));

        Assert.Equal(0, broy);
    }

    // --- Витрината -----------------------------------------------------------

    private sealed record VitrinaSpinTyalo(string[] SpinImageUrls);

    [Fact]
    public async Task Stranicata_v_magazina_nosi_adresite_na_kadrite_po_reda()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps11", sku: "PS11-0001");

        var parvi = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);
        var vtori = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 400);

        await ZapishiAsync(klient, produkt.Id, new object[]
        {
            new { mediaAssetId = vtori.Media.Id },
            new { mediaAssetId = parvi.Media.Id },
        });

        await _fabrika.PublikuvayAsync(klient, produkt.Id);

        using var otgovor = await klient.GetAsync($"/api/catalog/product/{produkt.Slug}");

        otgovor.EnsureSuccessStatusCode();

        var stranica = await otgovor.Content.ReadFromJsonAsync<VitrinaSpinTyalo>();

        // Адресите са по реда на въртене; версията е `gallery` — вижда се,
        // без витрината да пита втори път.
        Assert.Equal(
            new[]
            {
                $"/media/{vtori.Media.Id}/gallery",
                $"/media/{parvi.Media.Id}/gallery",
            },
            stranica!.SpinImageUrls);
    }

    [Fact]
    public async Task Produkt_bez_kadri_nosi_prazen_spisak()
    {
        var (klient, _) = await AdminAsync();
        var produkt = await ProduktAsync(klient, "ps12", sku: "PS12-0001");

        await _fabrika.PublikuvayAsync(klient, produkt.Id);

        using var otgovor = await klient.GetAsync($"/api/catalog/product/{produkt.Slug}");

        otgovor.EnsureSuccessStatusCode();

        var stranica = await otgovor.Content.ReadFromJsonAsync<VitrinaSpinTyalo>();

        Assert.Empty(stranica!.SpinImageUrls);
    }

    // --- Помощници ------------------------------------------------------------

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (klient, klient.DefaultRequestHeaders.Authorization!.Parameter!);
    }

    private static async Task<ProduktDetailTyalo> ProduktAsync(
        HttpClient klient,
        string prefiks,
        string? sku = null)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova,
                $"Продукт {prefiks}",
                $"{prefiks}-produkt",
                sku: sku,
                // Без „Писалка“: базата е обща и тези продукти иначе избутват
                // сцената на търсенето от първата страница (виж бележката в
                // `TyaloNaProdukt`).
                kratko: "Продукт с кадри за завъртане."));
    }

    private static async Task<SpinKadarTyalo[]> ProchetiAsync(HttpClient klient, Guid produkt)
    {
        using var otgovor = await klient.GetAsync($"/api/products/{produkt}/spin-images");

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SpinKadarTyalo[]>() ?? [];
    }

    private static async Task<SpinKadarTyalo[]> ZapishiAsync(
        HttpClient klient,
        Guid produkt,
        object[] kadri)
    {
        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/products/{produkt}/spin-images", new { images = kadri });

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SpinKadarTyalo[]>() ?? [];
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayAsync(
        HttpClient klient,
        Guid produkt,
        object[] kadri)
    {
        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/products/{produkt}/spin-images", new { images = kadri });

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }
}
