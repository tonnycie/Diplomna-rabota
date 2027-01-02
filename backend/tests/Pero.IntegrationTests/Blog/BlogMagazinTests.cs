using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Pero.Application.Blog;
using Pero.Application.Catalog;
using Pero.Application.Seo;
using Pero.Domain.Blog;
using Pero.Domain.Catalog;
using Pero.Domain.Seo;
using Pero.IntegrationTests.Infrastructure;
using static Pero.IntegrationTests.Infrastructure.BlogPomoshtnitsi;

namespace Pero.IntegrationTests.Blog;

public sealed record KartaTyalo(
    string Title,
    string Url,
    string Excerpt,
    int ReadingMinutes,
    BlogSnimkaTyalo? Image,
    string AuthorName,
    DateTimeOffset PublishedAt,
    TerminTyalo? Category,
    int CommentsCount);

public sealed record TerminTyalo(string Name, string Slug);

public sealed record StatiiStranitsa(KartaTyalo[] Items, int Page, int PageSize, int Total, int Pages);

public sealed record LentaKategoriyaTyalo(string Name, string Slug, int Depth, int PostsCount);

public sealed record NayNovaTyalo(string Title, string Url, DateTimeOffset PublishedAt);

public sealed record LentaTyalo(LentaKategoriyaTyalo[] Categories, NayNovaTyalo[] Latest);

public sealed record SadarzhanieTyalo(string Id, string Text, int Level);

public sealed record StatiyaTyalo(
    string Title,
    string Url,
    string ContentHtml,
    SadarzhanieTyalo[] Contents,
    int ReadingMinutes,
    string AuthorName,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? UpdatedAt,
    bool IsPublished,
    TerminTyalo[] Categories,
    TerminTyalo[] Tags,
    bool CommentsEnabled,
    int CommentsCount,
    KartaTyalo[] Related);

/// <summary>Блогът в магазина (задача „Блог“, Етап 5): без вход.</summary>
[Collection(ApiCollection.Ime)]
public class BlogMagazinTests
{
    private readonly PeroApiFactory _fabrika;

    public BlogMagazinTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    private async Task<HttpResponseMessage> VzemiAsync(string pat)
    {
        var klient = await _fabrika.KlientAsync();

        return await klient.IzpratiAsync(HttpMethod.Get, pat, token: null);
    }

    private async Task<StatiiStranitsa> SpisakAsync(string parametri) =>
        await (await VzemiAsync("/api/blog/articles?" + parametri)).OkAsync<StatiiStranitsa>();

    private async Task<StatiyaTyalo> StatiyaAsync(string slug) =>
        await (await VzemiAsync("/api/blog/articles/" + slug)).OkAsync<StatiyaTyalo>();

    // --- Кое се вижда (5.1) ---------------------------------------------------

    [Fact]
    public async Task Nasrochena_i_ochakvashta_pregled_gi_nyama_v_spisaka_i_na_adresa_si()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();

        var publikuvana = await SazdayAsync(redaktor, token, $"Видима {duma}", publikuvay: true);
        var nasrochena = await SazdayAsync(redaktor, token, $"Насрочена {duma}");
        await StatusAsync(redaktor, token, nasrochena.Id, "Scheduled", DateTimeOffset.UtcNow.AddDays(2));
        var chaka = await SazdayAsync(redaktor, token, $"Чака {duma}");
        await StatusAsync(redaktor, token, chaka.Id, "PendingReview");
        await SazdayAsync(redaktor, token, $"Чернова {duma}");

        var spisak = await SpisakAsync($"search={duma}");

        Assert.Equal([publikuvana.Slug], spisak.Items.Select(karta => karta.Url.Split('/')[^1]));

        foreach (var slug in new[] { nasrochena.Slug, chaka.Slug })
        {
            using var api = await VzemiAsync("/api/blog/articles/" + slug);
            using var stranica = await VzemiAsync(PublicPaths.BlogPost(slug));

            Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, stranica.StatusCode);
        }
    }

    [Fact]
    public async Task Koshche_sled_publikuvane_e_410_sas_stranica_kam_bloga()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var statiya = await SazdayAsync(redaktor, token, "Свалена " + Duma(), publikuvay: true);

        using var _ = await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token, new { ids = new[] { statiya.Id } });

        using var api = await VzemiAsync("/api/blog/articles/" + statiya.Slug);
        using var stranica = await VzemiAsync(PublicPaths.BlogPost(statiya.Slug));
        var html = await stranica.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Gone, api.StatusCode);
        Assert.Contains("blog.article_withdrawn", await api.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Gone, stranica.StatusCode);
        Assert.Contains("Тази статия вече я няма", html);
        Assert.Contains("<a href=\"/blog\">Към блога</a>", html);
    }

    [Fact]
    public async Task Chernovata_se_otvarya_no_ne_e_v_spisaka()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var chernova = await SazdayAsync(redaktor, token, $"Чернова {duma}");

        var statiya = await StatiyaAsync(chernova.Slug);

        Assert.False(statiya.IsPublished);
        Assert.Null(statiya.PublishedAt);
        Assert.Empty((await SpisakAsync($"search={duma}")).Items);
    }

    // --- Текстът ----------------------------------------------------------------

    [Fact]
    public async Task Publikuvanata_se_vizhda_v_sarvarniya_HTML_s_celiya_tekst()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var statiya = await SazdayAsync(
            redaktor,
            token,
            $"Цяла {duma}",
            tekst: $"<p>Преди маркера {duma}.</p><!--more--><h2>Раздел</h2><p>След маркера {duma}.</p>",
            publikuvay: true);

        using var stranica = await VzemiAsync(PublicPaths.BlogPost(statiya.Slug));
        var html = await stranica.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, stranica.StatusCode);
        Assert.Contains($"Преди маркера {duma}.", html);
        Assert.Contains($"След маркера {duma}.", html);
        Assert.Contains("<h2 id=\"r-razdel\">Раздел</h2>", html);
        Assert.DoesNotContain("<!--more-->", html);
        Assert.Contains("<meta name=\"robots\" content=\"index, follow\" />", html);

        // И в списъка на сървъра, с откъса до маркера.
        using var spisak = await VzemiAsync($"/blog?search={duma}");
        var spisakHtml = await spisak.Content.ReadAsStringAsync();

        Assert.Contains($"<a href=\"/blog/{statiya.Slug}\">Цяла {duma}</a>", spisakHtml);
        Assert.Contains($"Преди маркера {duma}.", spisakHtml);
        Assert.DoesNotContain($"След маркера {duma}.", spisakHtml);
    }

    [Fact]
    public async Task Dve_ednakvi_zaglaviya_poluchavat_razlichni_id()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var statiya = await SazdayAsync(
            redaktor,
            token,
            "Котви " + Duma(),
            tekst: "<h2>Мастило</h2><p>а</p><h3>Мастило</h3><p>б</p><h2>Мастило</h2>",
            publikuvay: true);

        var stranica = await StatiyaAsync(statiya.Slug);

        Assert.Contains("<h2 id=\"r-mastilo\">", stranica.ContentHtml);
        Assert.Contains("<h3 id=\"r-mastilo-2\">", stranica.ContentHtml);
        Assert.Contains("<h2 id=\"r-mastilo-3\">", stranica.ContentHtml);
        Assert.Equal(["r-mastilo", "r-mastilo-2", "r-mastilo-3"], stranica.Contents.Select(red => red.Id));
        Assert.Equal([2, 3, 2], stranica.Contents.Select(red => red.Level));
    }

    // --- Блокът „Продукт“ (решение 7) -------------------------------------------

    [Fact]
    public async Task Cenata_e_tekushtata_a_skritiyat_produkt_izchezva_bez_zapis_na_statiyata()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var produkt = await _fabrika.ProduktAsync("Блок " + Duma(), 10m, publikuvay: true);
        var statiya = await SazdayAsync(
            redaktor,
            token,
            "Продукт " + Duma(),
            tekst: $"<p>Преди.</p><div class=\"produkt-blok\" data-produkt=\"{produkt.Id}\"></div><p>След.</p>",
            publikuvay: true);

        var predi = await StatiyaAsync(statiya.Slug);

        Assert.Contains("class=\"produkt-blok\"", predi.ContentHtml);
        Assert.Contains($"href=\"{PublicPaths.Product(produkt.Slug)}\"", predi.ContentHtml);
        Assert.Contains("10,00 €", predi.ContentHtml);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.ProductId == produkt.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.Price, 12.5m)));

        Assert.Contains("12,50 €", (await StatiyaAsync(statiya.Slug)).ContentHtml);

        await _fabrika.VBazataAsync(baza => baza.Products
            .Where(red => red.Id == produkt.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.Status, ProductStatus.Draft)));

        var sled = await StatiyaAsync(statiya.Slug);

        Assert.DoesNotContain("produkt-blok", sled.ContentHtml);
        Assert.Contains("<p>Преди.</p>", sled.ContentHtml);
        Assert.Contains("<p>След.</p>", sled.ContentHtml);
    }

    // --- Филтрите и лентата -----------------------------------------------------

    [Fact]
    public async Task Filtar_po_roditelska_kategoriya_i_broyat_v_lentata()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var roditel = await KategoriyaAsync(redaktor, token, "Родител " + Duma());
        var dete = await KategoriyaAsync(redaktor, token, "Дете " + Duma(), roditel.Id);
        var prazna = await KategoriyaAsync(redaktor, token, "Само чернова " + Duma());

        await SazdayAsync(redaktor, token, "Горе " + Duma(), publikuvay: true, kategorii: [roditel.Id]);
        await SazdayAsync(redaktor, token, "Долу " + Duma(), publikuvay: true, kategorii: [dete.Id]);
        await SazdayAsync(redaktor, token, "И двете " + Duma(), publikuvay: true, kategorii: [roditel.Id, dete.Id]);
        await SazdayAsync(redaktor, token, "Чернова " + Duma(), kategorii: [dete.Id, prazna.Id]);

        var poRoditelya = await SpisakAsync($"kategoriya={roditel.Slug}");
        var poDeteto = await SpisakAsync($"kategoriya={dete.Slug}");
        var lenta = await (await VzemiAsync("/api/blog/sidebar")).OkAsync<LentaTyalo>();

        Assert.Equal(3, poRoditelya.Total);
        Assert.Equal(2, poDeteto.Total);

        var vLentata = lenta.Categories.ToDictionary(red => red.Slug);

        Assert.Equal(3, vLentata[roditel.Slug].PostsCount);
        Assert.Equal(2, vLentata[dete.Slug].PostsCount);
        Assert.Equal(vLentata[roditel.Slug].Depth + 1, vLentata[dete.Slug].Depth);
        Assert.False(vLentata.ContainsKey(prazna.Slug));

        // Категорията на картата е първата по дървото: родителят е преди детето.
        Assert.All(
            poRoditelya.Items.Where(karta => karta.Title.StartsWith("И двете", StringComparison.Ordinal)),
            karta => Assert.Equal(roditel.Slug, karta.Category?.Slug));
    }

    [Fact]
    public async Task Nepoznat_filtar_e_prazen_spisak_a_losh_broy_e_400()
    {
        var nepoznata = await SpisakAsync("kategoriya=nyama-" + Duma());
        var nepoznat = await SpisakAsync("etiket=nyama-" + Duma());

        Assert.Equal(0, nepoznata.Total);
        Assert.Equal(0, nepoznat.Total);

        using var losh = await VzemiAsync("/api/blog/articles?pageSize=7");

        Assert.Equal(HttpStatusCode.BadRequest, losh.StatusCode);
        Assert.Contains("blog.page_size_invalid", await losh.Content.ReadAsStringAsync());

        foreach (var broy in BlogLimits.ListPageSizes)
        {
            Assert.Equal(broy, (await SpisakAsync($"pageSize={broy}")).PageSize);
        }

        Assert.Equal(BlogLimits.ListPageSizeDefault, (await SpisakAsync(string.Empty)).PageSize);
    }

    [Fact]
    public async Task Tarseneto_e_po_zaglavie_i_po_imenata_na_kategoriite_i_etiketite()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var kategoriya = await KategoriyaAsync(redaktor, token, $"Кат {duma}");
        var etiket = await EtiketAsync(redaktor, token, $"Ет {duma}");

        await SazdayAsync(redaktor, token, $"Заглавие {duma}", publikuvay: true);
        await SazdayAsync(redaktor, token, "В категорията " + Duma(), publikuvay: true, kategorii: [kategoriya.Id]);
        await SazdayAsync(redaktor, token, "С етикета " + Duma(), publikuvay: true, etiketi: [etiket.Id]);
        await SazdayAsync(redaktor, token, "Друга " + Duma(), publikuvay: true);

        var namereni = await SpisakAsync($"search={duma}");

        Assert.Equal(3, namereni.Total);

        // Филтрите работят заедно: търсенето и етикетът.
        Assert.Single((await SpisakAsync($"search={duma}&etiket={etiket.Slug}")).Items);
    }

    // --- Коментарите и авторът --------------------------------------------------

    [Fact]
    public async Task Broyat_komentari_e_vidimite()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var statiya = await SazdayAsync(redaktor, token, $"Коментари {duma}", publikuvay: true);

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, tekst: "Горе " + duma);
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Pending, tekst: "Скрит " + duma);
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Spam);

        var idta = await _fabrika.VBazataAsync(baza => baza.BlogComments
            .Where(red => red.BlogPostId == statiya.Id)
            .ToDictionaryAsync(red => red.Body, red => red.Id));

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, idta["Горе " + duma], "Отговор 1");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, idta["Скрит " + duma], "Отговор под скрит");

        Assert.Equal(2, (await StatiyaAsync(statiya.Slug)).CommentsCount);
        Assert.Equal(2, (await SpisakAsync($"search={duma}")).Items.Single().CommentsCount);
    }

    /// <summary>Решение 14: нито имейл, нито потребителско име, нито ид на човек навън.</summary>
    [Fact]
    public async Task Otgovorite_nyamat_imeyl_potrebitelsko_ime_i_id_na_choveka()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var kategoriya = await KategoriyaAsync(redaktor, token, $"Лична {duma}");
        var statiya = await SazdayAsync(redaktor, token, $"Лична {duma}", publikuvay: true, kategorii: [kategoriya.Id]);

        var avtor = await _fabrika.VBazataAsync(baza => baza.Users
            .Where(red => red.Email == PeroApiFactory.RedaktorImeyl)
            .Select(red => new { red.Id, red.UserName, red.FirstName, red.LastName })
            .SingleAsync());

        var otgovori = new List<string>();

        foreach (var pat in new[]
        {
            $"/api/blog/articles?search={duma}",
            "/api/blog/articles/" + statiya.Slug,
            "/api/blog/sidebar",
            PublicPaths.BlogPost(statiya.Slug),
            $"/blog?search={duma}",
        })
        {
            using var otgovor = await VzemiAsync(pat);

            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
            otgovori.Add(await otgovor.Content.ReadAsStringAsync());
        }

        foreach (var tyalo in otgovori)
        {
            Assert.DoesNotContain(PeroApiFactory.RedaktorImeyl, tyalo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(avtor.Id.ToString(), tyalo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("authorId", tyalo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("userName", tyalo, StringComparison.OrdinalIgnoreCase);

            Assert.DoesNotContain($"\"{avtor.UserName}\"", tyalo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain($"От {avtor.UserName}", tyalo, StringComparison.OrdinalIgnoreCase);
        }

        var magazin = await _fabrika.VBazataAsync(baza => baza.SiteSettings
            .Where(red => red.Key == "Site.Name")
            .Select(red => red.Value)
            .FirstOrDefaultAsync());
        var stranica = await StatiyaAsync(statiya.Slug);

        Assert.Equal(
            BlogAuthor.ImeVMagazina(avtor.FirstName, avtor.LastName, string.IsNullOrWhiteSpace(magazin) ? "Перо" : magazin),
            stranica.AuthorName);
    }

    // --- Свързаните и датата ----------------------------------------------------

    [Fact]
    public async Task Svarzanite_sa_nay_novite_ot_kategoriite_bez_neya()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var kategoriya = await KategoriyaAsync(redaktor, token, "Свързани " + Duma());
        var statii = new List<PublikaciyaTyalo>();

        for (var nomer = 1; nomer <= 5; nomer++)
        {
            statii.Add(await SazdayAsync(redaktor, token, $"Свързана {nomer} " + Duma(), publikuvay: true, kategorii: [kategoriya.Id]));
        }

        var samotna = await SazdayAsync(redaktor, token, "Самотна " + Duma(), publikuvay: true);

        var parva = await StatiyaAsync(statii[0].Slug);

        Assert.Equal(
            [statii[4].Title, statii[3].Title, statii[2].Title],
            parva.Related.Select(karta => karta.Title));
        Assert.Empty((await StatiyaAsync(samotna.Slug)).Related);

        // Обновена в същия ден не се пише.
        Assert.Null(parva.UpdatedAt);
    }

    // --- Броят SQL заявки (5, критерий 16) ----------------------------------------

    [Fact]
    public async Task Broyat_SQL_zayavki_ne_zavisi_ot_redovete()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var kategoriya = await KategoriyaAsync(redaktor, token, $"SQL {duma}");
        var produkt = await _fabrika.ProduktAsync("SQL " + Duma(), 5m, publikuvay: true);
        var vtori = await _fabrika.ProduktAsync("SQL " + Duma(), 6m, publikuvay: true);
        var bloko = $"<div class=\"produkt-blok\" data-produkt=\"{produkt.Id}\"></div>";
        var dvaBloka = bloko + $"<div class=\"produkt-blok\" data-produkt=\"{vtori.Id}\"></div>";

        // Своя категория, в която е сама: заявката за свързаните минава и връща нула.
        var sama = await KategoriyaAsync(redaktor, token, $"SQL сама {duma}");
        var malka = await SazdayAsync(redaktor, token, $"SQL малка {duma}", tekst: bloko, publikuvay: true, kategorii: [sama.Id]);
        var golyama = await SazdayAsync(redaktor, token, $"SQL голяма {duma}", tekst: dvaBloka, publikuvay: true, kategorii: [kategoriya.Id]);

        async Task Dobavi(int broy)
        {
            for (var nomer = 0; nomer < broy; nomer++)
            {
                await SazdayAsync(redaktor, token, $"SQL {duma} {Duma()}", publikuvay: true, kategorii: [kategoriya.Id]);
            }
        }

        Task<(int Zayavki, int Redove)> Broy(Func<BlogArticleService, Task<int>> rabota) =>
            BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
            {
                var usluga = new BlogArticleService(
                    baza,
                    new SeoSettingsService(baza, chasovnik),
                    new CatalogCards(baza, new CategoryService(baza, new RedirectWriter(baza, chasovnik),
                        NullLogger<CategoryService>.Instance)));

                brayach.Broy = 0;

                var redove = await rabota(usluga);

                return (brayach.Broy, redove);
            });

        async Task<int> Spisak(BlogArticleService usluga) =>
            (await usluga.ListAsync(new BlogArticleQuery { Search = duma, PageSize = 24 })).Value!.Items.Count;

        async Task<int> Lenta(BlogArticleService usluga) =>
            (await usluga.SidebarAsync()).Categories.Count;

        var spisakPri2 = await Broy(Spisak);
        var lentaPredi = await Broy(Lenta);

        await Dobavi(18);

        var spisakPri20 = await Broy(Spisak);
        var lentaSled = await Broy(Lenta);

        // Статията: един продукт и без свързани срещу два продукта и три свързани.
        var statiyaMalka = await Broy(async usluga => (await usluga.PageAsync(malka.Slug)).Value!.Related.Count);
        var statiyaGolyama = await Broy(async usluga => (await usluga.PageAsync(golyama.Slug)).Value!.Related.Count);

        Assert.Equal(2, spisakPri2.Redove);
        Assert.Equal(20, spisakPri20.Redove);
        Assert.Equal(spisakPri2.Zayavki, spisakPri20.Zayavki);
        Assert.Equal(lentaPredi.Zayavki, lentaSled.Zayavki);
        Assert.Equal(0, statiyaMalka.Redove);
        Assert.Equal(3, statiyaGolyama.Redove);
        Assert.Equal(statiyaMalka.Zayavki, statiyaGolyama.Zayavki);
    }
}
