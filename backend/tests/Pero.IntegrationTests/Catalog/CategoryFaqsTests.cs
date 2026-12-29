using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Media;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Новите полета на категорията (долно описание, ЧЗВ заглавие, банер,
/// подредба по подразбиране) и списъкът ЧЗВ. Тестовете делят една база с
/// цялата колекция, затова всички имена носят представката „ЧЗВ9“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CategoryFaqsTests
{
    private readonly PeroApiFactory _fabrika;

    public CategoryFaqsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Novite_poleta_i_chzv_se_zapisvat_i_se_vrashtat()
    {
        var (klient, token) = await AdminAsync();
        var baner = await SnimkaVBibliotekataAsync();

        var sazdadena = await SazdayAsync(klient, token, new
        {
            name = "ЧЗВ9 пълна",
            description = "Горно описание.",
            bottomDescription = "Долно описание под списъка.",
            faqTitle = "писалки с перо",
            bannerMediaAssetId = baner,
            defaultSort = "nay-novi",
            faqs = new[]
            {
                new { question = "Как се пълни?", answer = "С бутало или патрон." },
                new { question = "Коя е за начинаещи?", answer = "Перо M." },
                new { question = "Как се чисти?", answer = "С хладка вода." },
            },
        });

        // Отговорът на създаването носи всичко — но се чете и наново, за да
        // е сигурно, че е записано, а не само върнато като ехо.
        var podrobno = await DetailAsync(klient, token, sazdadena.Id);

        Assert.Equal("Долно описание под списъка.", podrobno.BottomDescription);
        Assert.Equal("писалки с перо", podrobno.FaqTitle);
        Assert.Equal(baner, podrobno.BannerMediaAssetId);
        Assert.Equal("nay-novi", podrobno.DefaultSort);

        // Редът на списъка е редът на записа.
        Assert.Equal(
            ["Как се пълни?", "Коя е за начинаещи?", "Как се чисти?"],
            podrobno.Faqs.Select(red => red.Question).ToArray());
        Assert.Equal("С бутало или патрон.", podrobno.Faqs[0].Answer);
    }

    [Fact]
    public async Task Put_zamenya_chzv_izcyalo_a_prazen_spisak_gi_trie()
    {
        var (klient, token) = await AdminAsync();

        var sazdadena = await SazdayAsync(klient, token, new
        {
            name = "ЧЗВ9 замяна",
            faqs = new[]
            {
                new { question = "Старият първи?", answer = "Да." },
                new { question = "Старият втори?", answer = "Да." },
            },
        });

        // Нов списък от три реда, с разменен ред: записът е „целият списък
        // наведнъж“, не кръпка по редове.
        await PutAsync(klient, token, sazdadena.Id, new
        {
            name = "ЧЗВ9 замяна",
            isActive = true,
            showInMenu = true,
            faqs = new[]
            {
                new { question = "Новият първи?", answer = "Да." },
                new { question = "Старият първи?", answer = "Вече втори." },
                new { question = "Новият трети?", answer = "Да." },
            },
        });

        var sledZamyana = await DetailAsync(klient, token, sazdadena.Id);

        Assert.Equal(
            ["Новият първи?", "Старият първи?", "Новият трети?"],
            sledZamyana.Faqs.Select(red => red.Question).ToArray());
        Assert.Equal("Вече втори.", sledZamyana.Faqs[1].Answer);
        Assert.Equal(3, await BroyVBazataAsync(sazdadena.Id));

        // Празният списък значи „няма ЧЗВ“ — трие всички.
        await PutAsync(klient, token, sazdadena.Id, new
        {
            name = "ЧЗВ9 замяна",
            isActive = true,
            showInMenu = true,
            faqs = Array.Empty<object>(),
        });

        var sledTriene = await DetailAsync(klient, token, sazdadena.Id);

        Assert.Empty(sledTriene.Faqs);
        Assert.Equal(0, await BroyVBazataAsync(sazdadena.Id));
    }

    [Fact]
    public async Task Povtoren_put_sas_sashtoto_tyalo_e_idempotenten()
    {
        var (klient, token) = await AdminAsync();

        var sazdadena = await SazdayAsync(klient, token, new
        {
            name = "ЧЗВ9 повторение",
            faqs = new[] { new { question = "Въпрос?", answer = "Отговор." } },
        });

        var tyalo = new
        {
            name = "ЧЗВ9 повторение",
            description = "Описание.",
            bottomDescription = "Долно.",
            faqTitle = "повторението",
            defaultSort = "cena-nagore",
            isActive = true,
            showInMenu = true,
            faqs = new[]
            {
                new { question = "Въпрос?", answer = "Отговор." },
                new { question = "Втори?", answer = "Втори отговор." },
            },
        };

        await PutAsync(klient, token, sazdadena.Id, tyalo);
        await PutAsync(klient, token, sazdadena.Id, tyalo);

        // Два еднакви PUT-а оставят същото: нито дублирани редове, нито
        // разместен ред.
        var podrobno = await DetailAsync(klient, token, sazdadena.Id);

        Assert.Equal(
            ["Въпрос?", "Втори?"],
            podrobno.Faqs.Select(red => red.Question).ToArray());
        Assert.Equal(2, await BroyVBazataAsync(sazdadena.Id));
        Assert.Equal("cena-nagore", podrobno.DefaultSort);
    }

    [Fact]
    public async Task Iztrivaneto_na_kategoriya_trie_i_chzv_kaskadno()
    {
        var (klient, token) = await AdminAsync();

        var sazdadena = await SazdayAsync(klient, token, new
        {
            name = "ЧЗВ9 каскада",
            faqs = new[]
            {
                new { question = "Ще оцелея ли?", answer = "Не." },
                new { question = "А аз?", answer = "Също не." },
            },
        });

        Assert.Equal(2, await BroyVBazataAsync(sazdadena.Id));

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/categories/" + sazdadena.Id, accessToken: token);
        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);

        // Каскадата е в базата (FK с cascade delete), не в услугата.
        Assert.Equal(0, await BroyVBazataAsync(sazdadena.Id));
    }

    [Fact]
    public async Task Stara_kategoriya_bez_novite_poleta_raboti_bez_promyana()
    {
        var (klient, token) = await AdminAsync();

        // Тяло като отпреди тази задача: само име. Новите полета са nullable
        // и не бива да личат.
        var sazdadena = await SazdayAsync(klient, token, new { name = "ЧЗВ9 стара" });

        Assert.Null(sazdadena.BottomDescription);
        Assert.Null(sazdadena.FaqTitle);
        Assert.Null(sazdadena.BannerMediaAssetId);
        Assert.Null(sazdadena.DefaultSort);
        Assert.Empty(sazdadena.Faqs);

        // И стар PUT без новите полета минава. Внимание: PUT заменя всичко,
        // значи пропуснатите нови полета стават null, а ЧЗВ се трият — тук
        // не личи, защото тази категория никога не ги е имала.
        await PutAsync(klient, token, sazdadena.Id, new
        {
            name = "ЧЗВ9 стара преименувана",
            isActive = true,
            showInMenu = true,
        });

        var podrobno = await DetailAsync(klient, token, sazdadena.Id);

        Assert.Equal("ЧЗВ9 стара преименувана", podrobno.Name);
        Assert.Empty(podrobno.Faqs);
    }

    [Fact]
    public async Task Nepoznata_podredba_po_podrazbirane_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories",
            new { name = "ЧЗВ9 непозната подредба", defaultSort = "populyarnost" },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Chzv_red_bez_otgovor_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories",
            new
            {
                name = "ЧЗВ9 без отговор",
                faqs = new[] { new { question = "Въпрос без отговор?", answer = "" } },
            },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Baner_koyto_go_nyama_v_bibliotekata_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories",
            new { name = "ЧЗВ9 без банер", bannerMediaAssetId = Guid.CreateVersion7() },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("media.not_found", (await otgovor.ProblemAsync())?.Code);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<KategoriyaDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        object tyalo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/categories", tyalo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task PutAsync(HttpClient klient, string token, Guid id, object tyalo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put, "/api/categories/" + id, tyalo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private static async Task<KategoriyaDetailTyalo> DetailAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Детайлът не върна тяло.");
    }

    /// <summary>Колко ЧЗВ реда има категорията — направо от базата.</summary>
    private Task<int> BroyVBazataAsync(Guid kategoriyaId) =>
        _fabrika.SObhvatAsync(dostavchik => dostavchik
            .GetRequiredService<PeroDbContext>()
            .CategoryFaqs
            .CountAsync(red => red.CategoryId == kategoriyaId));

    /// <summary>
    /// Запис в медийната библиотека, направо в базата: качването по HTTP има
    /// свои тестове, а тук снимката е само предпоставка.
    /// </summary>
    private Task<Guid> SnimkaVBibliotekataAsync() =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var id = Guid.CreateVersion7();

            baza.MediaAssets.Add(new MediaAsset
            {
                Id = id,
                Kind = MediaKind.Image,
                OriginalFileName = "chzv9-baner.webp",
                StoredPath = $"testove/{id:N}.webp",
                ContentType = "image/webp",
                SizeBytes = 123,
                Width = 1200,
                Height = 300,
                Sha256 = $"chzv9-{id:N}",
            });

            await baza.SaveChangesAsync();

            return id;
        });
}
