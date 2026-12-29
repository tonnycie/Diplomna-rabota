using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// DOCX в библиотеката и филтърът по дата (Р226): новото от прозореца за
/// файлове. Префиксът е `dx`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class MediaDocxAndMonthsTests
{
    private readonly PeroApiFactory _fabrika;

    public MediaDocxAndMonthsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- DOCX ----------------------------------------------------------------

    [Fact]
    public async Task Istinski_docx_se_priema_i_e_dokument()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var otgovor = await KachiAsync(klient, MinimalenDocx(), "instrukciya dx1.docx");

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        var kacheno = (await otgovor.Content.ReadFromJsonAsync<KachenoTyalo>())!;

        Assert.Equal("Document", kacheno.Media.Kind);

        // Пази се, какъвто е: без версии и с размери нула (Р183).
        Assert.Equal(0, kacheno.Media.Width);
        Assert.Equal(0, kacheno.Media.Height);
    }

    [Fact]
    public async Task Zip_bez_word_document_se_otkazva_i_otkazat_izbroyava_docx()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var otgovor = await KachiAsync(klient, Zip("tekst.txt"), "arhiv dx2.docx");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, otgovor.StatusCode);

        var otkaz = await otgovor.ProblemAsync();

        Assert.Equal("media.unsupported_type", otkaz?.Code);
        Assert.Equal(
            "Файлът не е в приет формат. Приемат се JPEG, PNG, WebP, AVIF, GIF, HEIC, PDF и DOCX.",
            otkaz?.Title);
    }

    [Fact]
    public async Task Star_dvoichen_doc_se_otkazva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        // OLE подписът на стария Word; съдържанието е без значение.
        var ole = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0x00, 0x00 };

        using var otgovor = await KachiAsync(klient, ole, "star dx3.doc");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, otgovor.StatusCode);
    }

    [Fact]
    public async Task Docx_ne_vliza_v_galeriyata_na_produkt()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var kachvane = await KachiAsync(klient, MinimalenDocx(), "galeriya dx4.docx");

        Assert.Equal(HttpStatusCode.Created, kachvane.StatusCode);

        var docx = (await kachvane.Content.ReadFromJsonAsync<KachenoTyalo>())!.Media.Id;
        var osnova = await klient.OsnovaAsync("dx4");
        var produkt = await klient.ProduktAsync(osnova, "Писалка dx4", "dx4-pisalka");

        // Р183 остава: документ не е снимка, все едно в кой формат е.
        using var otkaz = await klient.PutAsJsonAsync($"/api/products/{produkt.Id}/images", new
        {
            images = new[] { new { mediaAssetId = docx } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
        Assert.Equal("media.not_found", (await otkaz.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Docx_se_svalya_sas_istinskoto_si_ime()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var kachvane = await KachiAsync(klient, MinimalenDocx(), "Договор dx5.docx");

        Assert.Equal(HttpStatusCode.Created, kachvane.StatusCode);

        var docx = (await kachvane.Content.ReadFromJsonAsync<KachenoTyalo>())!.Media.Id;

        // Свалянето е публично (Р182): документите на библиотеката се отварят
        // без вход, като снимките.
        var posetitel = await _fabrika.KlientAsync();

        using var svalyane = await posetitel.GetAsync($"/media/{docx}/download");

        Assert.Equal(HttpStatusCode.OK, svalyane.StatusCode);
        Assert.Equal(
            "Договор dx5.docx",
            svalyane.Content.Headers.ContentDisposition?.FileNameStar
                ?? svalyane.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
    }

    // --- Филтърът по дата ------------------------------------------------------

    [Fact]
    public async Task Mesecite_idvat_nay_noviyat_parvi_i_filtarat_deli_po_tyah()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        // Два файла в два различни месеца: единият сега, другият преместен
        // назад направо в базата (датата на качване не се задава през API).
        var segashen = await KachiSnimkaAsync(klient);
        var star = await KachiSnimkaAsync(klient);

        var minalMesec = DateTimeOffset.UtcNow.AddMonths(-2);

        await _fabrika.VBazataAsync(baza => baza.MediaAssets
            .Where(zapis => zapis.Id == star)
            .ExecuteUpdateAsync(red => red.SetProperty(zapis => zapis.CreatedAt, minalMesec)));

        var meseci = (await klient.GetFromJsonAsync<MesecTyalo[]>("/api/media/months"))!;

        // Най-новият пръв и двата месеца са вътре.
        Assert.Contains(new MesecTyalo(minalMesec.Year, minalMesec.Month), meseci);
        Assert.Equal(
            meseci.OrderByDescending(red => red.Year).ThenByDescending(red => red.Month),
            meseci);

        // Филтърът: старият е само в своя месец.
        var vMinaliya = await klient.GetFromJsonAsync<MediaStranicaTyalo>(
            $"/api/media?year={minalMesec.Year}&month={minalMesec.Month}&pageSize=100");

        Assert.Contains(vMinaliya!.Items, red => red.Id == star);
        Assert.DoesNotContain(vMinaliya.Items, red => red.Id == segashen);
    }

    [Fact]
    public async Task Polovin_dvoyka_i_greshen_mesec_davat_400()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using var samoGodina = await klient.GetAsync("/api/media?year=2026");
        using var samoMesec = await klient.GetAsync("/api/media?month=12");
        using var greshenMesec = await klient.GetAsync("/api/media?year=2026&month=13");

        Assert.Equal(HttpStatusCode.BadRequest, samoGodina.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, samoMesec.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, greshenMesec.StatusCode);

        var otkaz = await samoGodina.ProblemAsync();

        Assert.Contains(
            "Месецът върви с годината.",
            otkaz!.Errors!.SelectMany(dvoyka => dvoyka.Value));
    }

    // --- Помощници -------------------------------------------------------------

    private sealed record MesecTyalo(int Year, int Month);

    /// <summary>Истински минимален DOCX: ZIP с `word/document.xml` вътре.</summary>
    private static byte[] MinimalenDocx() => Zip(
        "word/document.xml", $"<?xml version=\"1.0\"?><w:document>{Guid.NewGuid():N}</w:document>");

    private static byte[] Zip(string imeNaZapisa, string? sadarzhanie = null)
    {
        using var pamet = new MemoryStream();

        using (var arhiv = new ZipArchive(pamet, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var zapis = new StreamWriter(
                arhiv.CreateEntry(imeNaZapisa).Open(), Encoding.UTF8);

            // Различно съдържание при всяко извикване: дедупликацията по хеш
            // (Р16) иначе връща записа на предишния тест.
            zapis.Write(sadarzhanie ?? $"съдържание {Guid.NewGuid():N}");
        }

        return pamet.ToArray();
    }

    private static Task<HttpResponseMessage> KachiAsync(
        HttpClient klient,
        byte[] baytove,
        string ime)
    {
        var fayl = new ByteArrayContent(baytove);

        fayl.Headers.ContentType = new MediaTypeHeaderValue(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document");

        var forma = new MultipartFormDataContent { { fayl, "file", ime } };

        return klient.PostAsync("/api/media", forma);
    }

    private static async Task<Guid> KachiSnimkaAsync(HttpClient klient) =>
        (await TestoviPomoshtnitsi.KachiSnimkaAsync(
            klient, klient.DefaultRequestHeaders.Authorization!.Parameter!, 320, 200)).Media.Id;
}
