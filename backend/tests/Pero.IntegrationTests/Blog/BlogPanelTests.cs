using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pero.Application.Blog;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Seo;
using Pero.Domain.Blog;
using Pero.IntegrationTests.Infrastructure;
using static Pero.IntegrationTests.Infrastructure.BlogPomoshtnitsi;

namespace Pero.IntegrationTests.Blog;

/// <summary>Сървърът за панела (задача „Блог“, Етап 2).</summary>
[Collection(ApiCollection.Ime)]
public class BlogPanelTests
{
    private readonly PeroApiFactory _fabrika;

    public BlogPanelTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Правата (решение 2) --------------------------------------------------

    /// <summary>
    /// Всяка крайна точка: редакторът — 200/201, управителят и клиентът — 403,
    /// без вход — 401.
    /// </summary>
    [Fact]
    public async Task Pravata_na_vsyaka_kraina_tochka()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var (_, tokenNaUpravitelya) = await UpravitelAsync(_fabrika);
        var (_, tokenNaKlienta, _) = await KlientAsync(_fabrika);

        var publikaciya = await SazdayAsync(redaktor, token, "Права " + Duma());
        var kategoriya = await KategoriyaAsync(redaktor, token, "Права " + Duma());
        var etiket = await EtiketAsync(redaktor, token, "Права " + Duma());

        var tochki = new (HttpMethod Metod, string Pat, Func<object?> Tyalo, HttpStatusCode Ochakvan)[]
        {
            (HttpMethod.Get, "/api/blog/posts", () => null, HttpStatusCode.OK),
            (HttpMethod.Get, "/api/blog/posts/counts", () => null, HttpStatusCode.OK),
            (HttpMethod.Get, $"/api/blog/posts/{publikaciya.Id}", () => null, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/posts", () => new { title = "Права " + Duma() }, HttpStatusCode.Created),
            (HttpMethod.Put, $"/api/blog/posts/{publikaciya.Id}", () => new { title = publikaciya.Title, slug = publikaciya.Slug }, HttpStatusCode.OK),
            (HttpMethod.Post, $"/api/blog/posts/{publikaciya.Id}/status", () => new { status = "PendingReview" }, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/posts/trash", () => new { ids = new[] { Guid.NewGuid() } }, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/posts/restore", () => new { ids = new[] { Guid.NewGuid() } }, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/posts/delete", () => new { ids = new[] { Guid.NewGuid() } }, HttpStatusCode.OK),
            (HttpMethod.Get, "/api/blog/authors", () => null, HttpStatusCode.OK),
            (HttpMethod.Get, $"/api/blog/product-cards?ids={Guid.NewGuid()}", () => null, HttpStatusCode.OK),
            (HttpMethod.Get, "/api/blog/categories", () => null, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/categories", () => new { name = "Права " + Duma() }, HttpStatusCode.Created),
            (HttpMethod.Put, $"/api/blog/categories/{kategoriya.Id}", () => new { name = kategoriya.Name, slug = kategoriya.Slug }, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/categories/delete", () => new { ids = new[] { Guid.NewGuid() } }, HttpStatusCode.OK),
            (HttpMethod.Get, "/api/blog/tags", () => null, HttpStatusCode.OK),
            (HttpMethod.Get, "/api/blog/tags/options", () => null, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/tags", () => new { name = "Права " + Duma() }, HttpStatusCode.Created),
            (HttpMethod.Put, $"/api/blog/tags/{etiket.Id}", () => new { name = etiket.Name, slug = etiket.Slug }, HttpStatusCode.OK),
            (HttpMethod.Post, "/api/blog/tags/delete", () => new { ids = new[] { Guid.NewGuid() } }, HttpStatusCode.OK),
        };

        foreach (var (metod, pat, tyalo, ochakvan) in tochki)
        {
            using var bezVhod = await redaktor.IzpratiAsync(metod, pat, null, tyalo());
            Assert.True(HttpStatusCode.Unauthorized == bezVhod.StatusCode, $"{metod} {pat} без вход: {bezVhod.StatusCode}");

            using var upravitel = await redaktor.IzpratiAsync(metod, pat, tokenNaUpravitelya, tyalo());
            Assert.True(HttpStatusCode.Forbidden == upravitel.StatusCode, $"{metod} {pat} управител: {upravitel.StatusCode}");

            using var klient = await redaktor.IzpratiAsync(metod, pat, tokenNaKlienta, tyalo());
            Assert.True(HttpStatusCode.Forbidden == klient.StatusCode, $"{metod} {pat} клиент: {klient.StatusCode}");

            using var otgovor = await redaktor.IzpratiAsync(metod, pat, token, tyalo());
            Assert.True(ochakvan == otgovor.StatusCode,
                $"{metod} {pat} редактор: {otgovor.StatusCode} {await otgovor.Content.ReadAsStringAsync()}");
        }
    }

    // --- Краткото име (решение 9) ---------------------------------------------

    [Fact]
    public async Task Dve_ednakvi_zaglaviya_davat_nastavka()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var zaglavie = "Как се избира перо " + Duma();

        var parva = await SazdayAsync(klient, token, zaglavie);
        var vtora = await SazdayAsync(klient, token, zaglavie);
        var treta = await SazdayAsync(klient, token, zaglavie);

        Assert.Equal(parva.Slug + "-2", vtora.Slug);
        Assert.Equal(parva.Slug + "-3", treta.Slug);
        Assert.StartsWith("kak-se-izbira-pero-", parva.Slug, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Zaet_rachen_adres_e_409()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var adres = "rachen-" + Duma();

        await SazdayAsync(klient, token, "Първа " + Duma(), slug: adres);

        using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts", token,
            new { title = "Втора " + Duma(), slug = adres });

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("blog_post.slug_taken", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Zaglavie_bez_adres_e_400_po_slug()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);

        using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts", token, new { title = "!!!" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.True((await otgovor.ProblemAsync())?.Errors?.ContainsKey("Slug"));

        // С написано кратко име минава.
        var publikaciya = await SazdayAsync(klient, token, "!!!", slug: "udivitelno-" + Duma());

        Assert.StartsWith("udivitelno-", publikaciya.Slug, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Smyanata_na_zaglavieto_ne_smenya_adresa()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var publikaciya = await SazdayAsync(klient, token, "Старо заглавие " + Duma(), publikuvay: true);

        var sled = await PromeniAsync(klient, token, publikaciya, zaglavie: "Ново заглавие " + Duma());

        Assert.Equal(publikaciya.Slug, sled.Slug);
        Assert.Empty(await _fabrika.PrenasochvaniyaAsync($"/blog/{publikaciya.Slug}"));
    }

    [Fact]
    public async Task Prenasochvane_samo_za_nyakoga_publikuvana()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);

        var chernova = await SazdayAsync(klient, token, "Чернова " + Duma());
        var novAdresNaChernovata = "chernova-nova-" + Duma();

        await PromeniAsync(klient, token, chernova, slug: novAdresNaChernovata);

        Assert.Empty(await _fabrika.PrenasochvaniyaAsync($"/blog/{chernova.Slug}"));

        var publikuvana = await SazdayAsync(klient, token, "Публикувана " + Duma(), publikuvay: true);
        var nov = "publikuvana-nova-" + Duma();

        await PromeniAsync(klient, token, publikuvana, slug: nov);

        var red = Assert.Single(await _fabrika.PrenasochvaniyaAsync($"/blog/{publikuvana.Slug}"));

        Assert.Equal($"/blog/{nov}", red.ToPath);
        Assert.Equal(301, red.StatusCode);

        // Свалената в чернова е била навън: и тя пренасочва.
        var svalena = await SazdayAsync(klient, token, "Свалена " + Duma(), publikuvay: true);

        svalena = await StatusAsync(klient, token, svalena.Id, "Draft");
        await PromeniAsync(klient, token, svalena, slug: "svalena-nova-" + Duma());

        Assert.Single(await _fabrika.PrenasochvaniyaAsync($"/blog/{svalena.Slug}"));
    }

    [Fact]
    public async Task Prazno_kratko_ime_pri_promyana_e_ot_zaglavieto()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var publikaciya = await SazdayAsync(klient, token, "Първо " + duma, slug: "rachno-" + duma);

        var sled = await PromeniAsync(klient, token, publikaciya, zaglavie: "Второ " + duma, slug: "   ");

        Assert.Equal("vtoro-" + duma, sled.Slug);
    }

    // --- Статусите (решение 4) ------------------------------------------------

    [Fact]
    public async Task PublishedAt_se_slaga_vednazh()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var publikaciya = await SazdayAsync(klient, token, "Дата " + Duma(), publikuvay: true);

        Assert.Equal("Published", publikaciya.Status);
        Assert.NotNull(publikaciya.PublishedAt);

        var chernova = await StatusAsync(klient, token, publikaciya.Id, "Draft");
        Assert.Equal(publikaciya.PublishedAt, chernova.PublishedAt);

        await Task.Delay(20);
        var pak = await StatusAsync(klient, token, publikaciya.Id, "Published");

        Assert.Equal(publikaciya.PublishedAt, pak.PublishedAt);

        // Същият избор втори път не променя нищо.
        var vtori = await StatusAsync(klient, token, publikaciya.Id, "Published");
        Assert.Equal(pak.UpdatedAt, vtori.UpdatedAt);
    }

    [Fact]
    public async Task Nasrochvaneto()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var publikaciya = await SazdayAsync(klient, token, "Насрочване " + Duma());

        // Минала дата по часовника на сървъра.
        using var minala = await klient.IzpratiAsync(HttpMethod.Post, $"/api/blog/posts/{publikaciya.Id}/status", token,
            new { status = "Scheduled", scheduledFor = DateTimeOffset.UtcNow.AddMinutes(-1) });

        Assert.Equal(HttpStatusCode.BadRequest, minala.StatusCode);
        Assert.Equal("blog_post.schedule_in_past", (await minala.ProblemAsync())?.Code);

        var kogato = DateTimeOffset.UtcNow.AddHours(2);
        var nasrochena = await StatusAsync(klient, token, publikaciya.Id, "Scheduled", kogato);

        Assert.Equal("Scheduled", nasrochena.Status);
        Assert.Null(nasrochena.PublishedAt);
        Assert.NotNull(nasrochena.ScheduledFor);

        // Всяка смяна освен насрочването чисти часа.
        var chakashta = await StatusAsync(klient, token, publikaciya.Id, "PendingReview");
        Assert.Null(chakashta.ScheduledFor);

        // Публикувана не се насрочва.
        var publikuvana = await SazdayAsync(klient, token, "Вече навън " + Duma(), publikuvay: true);

        using var veche = await klient.IzpratiAsync(HttpMethod.Post, $"/api/blog/posts/{publikuvana.Id}/status", token,
            new { status = "Scheduled", scheduledFor = kogato });

        Assert.Equal("blog_post.already_published", (await veche.ProblemAsync())?.Code);

        // Непознат статус и кошчето по този път.
        using var nepoznat = await klient.IzpratiAsync(HttpMethod.Post, $"/api/blog/posts/{publikaciya.Id}/status", token,
            new { status = "Trashed" });

        Assert.Equal(HttpStatusCode.BadRequest, nepoznat.StatusCode);
        Assert.Equal("blog_post.status_invalid", (await nepoznat.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Zadachata_publikuva_uzrelite_i_ne_pipa_varnatite()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);

        var uzryala = await SazdayAsync(klient, token, "Узряла " + Duma());
        var varnata = await SazdayAsync(klient, token, "Върната " + Duma());
        var badeshta = await SazdayAsync(klient, token, "Бъдеща " + Duma());

        foreach (var publikaciya in new[] { uzryala, varnata, badeshta })
        {
            await StatusAsync(klient, token, publikaciya.Id, "Scheduled", DateTimeOffset.UtcNow.AddHours(1));
        }

        // Върнатата в чернова, преди часът да дойде.
        await StatusAsync(klient, token, varnata.Id, "Draft");

        await _fabrika.VBazataAsync(baza => baza.BlogPosts
            .Where(red => red.Id == uzryala.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.ScheduledFor, DateTimeOffset.UtcNow.AddMinutes(-1))));

        await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<IBlogPostService>().PublishDueScheduledAsync());

        var (admin, tokenNaAdmina) = await AdminAsync(_fabrika);

        Assert.Equal("Published", (await Vzemi(admin, tokenNaAdmina, uzryala.Id)).Status);
        Assert.NotNull((await Vzemi(admin, tokenNaAdmina, uzryala.Id)).PublishedAt);
        Assert.Equal("Draft", (await Vzemi(admin, tokenNaAdmina, varnata.Id)).Status);
        Assert.Equal("Scheduled", (await Vzemi(admin, tokenNaAdmina, badeshta.Id)).Status);
    }

    [Fact]
    public async Task PUT_v_koshcheto_e_409()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var publikaciya = await SazdayAsync(klient, token, "Кошче " + Duma());

        using var vKoshche = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token,
            new { ids = new[] { publikaciya.Id } });

        Assert.Equal(1, (await vKoshche.OkAsync<OtchetTyalo>()).Succeeded);

        using var otgovor = await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/posts/{publikaciya.Id}", token,
            new { title = publikaciya.Title, slug = publikaciya.Slug });

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("blog_post.trashed", (await otgovor.ProblemAsync())?.Code);

        // Статусът по същия път — и той.
        using var status = await klient.IzpratiAsync(HttpMethod.Post, $"/api/blog/posts/{publikaciya.Id}/status", token,
            new { status = "Published" });

        Assert.Equal("blog_post.trashed", (await status.ProblemAsync())?.Code);

        // Върнатата е чернова.
        using var varni = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/restore", token,
            new { ids = new[] { publikaciya.Id } });

        Assert.Equal(1, (await varni.OkAsync<OtchetTyalo>()).Succeeded);
        Assert.Equal("Draft", (await Vzemi(klient, token, publikaciya.Id)).Status);
    }

    [Fact]
    public async Task Masovoto_iztrivane_propuska_reda_izvan_koshcheto()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var vKoshche = await SazdayAsync(klient, token, "Изтриване А " + duma);
        var izvan = await SazdayAsync(klient, token, "Изтриване Б " + duma);
        var lipsvashto = Guid.NewGuid();

        await _fabrika.KomentarVBazataAsync(vKoshche.Id, BlogCommentStatus.Approved);

        using var koshche = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token,
            new { ids = new[] { vKoshche.Id } });
        await koshche.OkAsync<OtchetTyalo>();

        using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/delete", token,
            new { ids = new[] { vKoshche.Id, izvan.Id, lipsvashto } });

        var otchet = await otgovor.OkAsync<OtchetTyalo>();

        Assert.Equal(1, otchet.Succeeded);
        Assert.Equal(2, otchet.Skipped.Length);
        Assert.Contains(otchet.Skipped, red => red.Id == izvan.Id && red.Reason.Contains("кошчето", StringComparison.Ordinal));
        Assert.Contains(otchet.Skipped, red => red.Id == lipsvashto);

        using var iztrita = await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts/{vKoshche.Id}", token);
        Assert.Equal(HttpStatusCode.NotFound, iztrita.StatusCode);
        Assert.Equal("blog_post.not_found", (await iztrita.ProblemAsync())?.Code);

        Assert.Equal(0, await _fabrika.VBazataAsync(baza =>
            baza.BlogComments.CountAsync(red => red.BlogPostId == vKoshche.Id)));
    }

    [Fact]
    public async Task Spisakat_i_broyachite()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var kategoriya = await KategoriyaAsync(klient, token, "Списък " + duma);
        var etiket = await EtiketAsync(klient, token, "Етикет " + duma);

        var publikuvana = await SazdayAsync(klient, token, "Списък А " + duma, publikuvay: true,
            kategorii: [kategoriya.Id], etiketi: [etiket.Id]);
        var koshche = await SazdayAsync(klient, token, "Списък Б " + duma);

        await _fabrika.KomentarVBazataAsync(publikuvana.Id, BlogCommentStatus.Approved, tekst: "Одобрен " + duma);
        await _fabrika.KomentarVBazataAsync(publikuvana.Id, BlogCommentStatus.Pending, tekst: "Чака " + duma);
        await _fabrika.KomentarVBazataAsync(publikuvana.Id, BlogCommentStatus.Spam, tekst: "Спам " + duma);

        using var trash = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token,
            new { ids = new[] { koshche.Id } });
        await trash.OkAsync<OtchetTyalo>();

        var vsichki = await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts?search={duma}", token);
        var stranitsa = await vsichki.OkAsync<PublikaciiStranitsa>();

        // Кошчето излиза само при status=Trashed.
        var red = Assert.Single(stranitsa.Items);

        Assert.Equal(publikuvana.Id, red.Id);
        Assert.Equal([kategoriya.Name], red.Categories);
        Assert.Equal([etiket.Name], red.Tags);
        Assert.Equal(1, red.ApprovedComments);
        Assert.Equal(1, red.PendingComments);

        var vKoshcheto = await (await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts?status=Trashed&search={duma}", token))
            .OkAsync<PublikaciiStranitsa>();

        Assert.Equal(koshche.Id, Assert.Single(vKoshcheto.Items).Id);

        var broyachi = await (await klient.IzpratiAsync(HttpMethod.Get, "/api/blog/posts/counts", token))
            .OkAsync<BroyachiNaBlogaTyalo>();

        Assert.Equal(
            broyachi.Published + broyachi.Drafts + broyachi.PendingReview + broyachi.Scheduled + broyachi.Private,
            broyachi.All);
        Assert.True(broyachi.Trashed >= 1);
    }

    [Fact]
    public async Task Avtorat()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var redaktor = await _fabrika.IdNaPotrebitelAsync(PeroApiFactory.RedaktorImeyl);
        var admin = await _fabrika.IdNaPotrebitelAsync(PeroApiFactory.AdminImeyl);
        var upravitel = await _fabrika.IdNaPotrebitelAsync(PeroApiFactory.UpravitelImeyl);

        // По подразбиране — който създава.
        var publikaciya = await SazdayAsync(klient, token, "Автор " + Duma());
        Assert.Equal(redaktor, publikaciya.AuthorId);

        // Авторите: с право „Съдържание“, без имейл и без управителя.
        var avtori = await (await klient.IzpratiAsync(HttpMethod.Get, "/api/blog/authors", token))
            .OkAsync<AvtorTyalo[]>();

        Assert.Contains(avtori, avtor => avtor.Id == admin);
        Assert.Contains(avtori, avtor => avtor.Id == redaktor);
        Assert.DoesNotContain(avtori, avtor => avtor.Id == upravitel);
        Assert.DoesNotContain(avtori, avtor => avtor.Name.Contains('@', StringComparison.Ordinal));

        // Смяна към друг с право минава; към управителя е 400.
        var kamAdmina = await (await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/posts/{publikaciya.Id}", token,
                new { title = publikaciya.Title, slug = publikaciya.Slug, authorId = admin }))
            .OkAsync<PublikaciyaTyalo>();

        Assert.Equal(admin, kamAdmina.AuthorId);

        using var kamUpravitelya = await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/posts/{publikaciya.Id}", token,
            new { title = publikaciya.Title, slug = publikaciya.Slug, authorId = upravitel });

        Assert.Equal(HttpStatusCode.BadRequest, kamUpravitelya.StatusCode);
        Assert.Equal("blog_post.author_invalid", (await kamUpravitelya.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Avtor_bez_pravo_ne_spira_zapisa_no_nov_takav_e_400()
    {
        var (admin, tokenNaAdmina) = await AdminAsync(_fabrika);
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var vremenen = await _fabrika.IdNaPotrebitelAsync(imeyl);

        var publikaciya = await SazdayAsync(admin, tokenNaAdmina, "Бивш редактор " + Duma(), avtor: vremenen);

        // Редакторът става неактивен: вече не е в списъка.
        await _fabrika.VBazataAsync(baza => baza.Users
            .Where(red => red.Id == vremenen)
            .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.IsActive, false)));

        var pak = await PromeniAsync(admin, tokenNaAdmina, publikaciya, zaglavie: "Пак " + Duma());
        Assert.Equal(vremenen, pak.AuthorId);

        using var nova = await admin.IzpratiAsync(HttpMethod.Post, "/api/blog/posts", tokenNaAdmina,
            new { title = "Нова " + Duma(), authorId = vremenen });

        Assert.Equal("blog_post.author_invalid", (await nova.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Nepoznati_termini_i_snimka_sa_400()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);

        foreach (var (tyalo, kod) in new (object, string)[]
        {
            (new { title = "Т " + Duma(), categoryIds = new[] { Guid.NewGuid() } }, "blog_post.category_not_found"),
            (new { title = "Т " + Duma(), tagIds = new[] { Guid.NewGuid() } }, "blog_post.tag_not_found"),
            (new { title = "Т " + Duma(), featuredImageMediaAssetId = Guid.NewGuid() }, "media.not_found"),
        })
        {
            using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts", token, tyalo);

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
            Assert.Equal(kod, (await otgovor.ProblemAsync())?.Code);
        }
    }

    [Fact]
    public async Task Tekstat_minava_prez_CleanBlog()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);

        var publikaciya = await SazdayAsync(klient, token, "Чистене " + Duma(),
            tekst: "<div class=\"koloni evil\" onclick=\"x\"><p>а</p></div><iframe src=\"//x\"></iframe>"
                + "<p class=\"buton\"><a href=\"javascript:alert(1)\">б</a></p><h1>в</h1>");

        Assert.Equal("<p>а</p><p class=\"buton\"><a>б</a></p>в", publikaciya.ContentHtml);
    }

    // --- Категории и етикети (2.2) ----------------------------------------------

    [Fact]
    public async Task Etiket_s_publikatsii_se_trie_a_publikatsiyata_ostava()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var etiket = await EtiketAsync(klient, token, "Трие се " + Duma());
        var publikaciya = await SazdayAsync(klient, token, "С етикет " + Duma(), etiketi: [etiket.Id]);

        var spisak = await (await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/tags?search={etiket.Name}", token))
            .OkAsync<BlogEtiketiStranitsa>();

        Assert.Equal(1, Assert.Single(spisak.Items).PostsCount);

        using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/tags/delete", token,
            new { ids = new[] { etiket.Id } });

        Assert.Equal(1, (await otgovor.OkAsync<OtchetTyalo>()).Succeeded);

        var sled = await Vzemi(klient, token, publikaciya.Id);

        Assert.Empty(sled.TagIds);
    }

    [Fact]
    public async Task Iztrivane_na_roditelska_kategoriya_kachva_detsata()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var koren = await KategoriyaAsync(klient, token, "Корен " + duma);
        var roditel = await KategoriyaAsync(klient, token, "Родител " + duma, koren.Id);
        var dete = await KategoriyaAsync(klient, token, "Дете " + duma, roditel.Id);
        var publikaciya = await SazdayAsync(klient, token, "В родителя " + duma, kategorii: [roditel.Id, dete.Id]);

        Assert.Equal(2, dete.Depth);

        // Родителят сам: детето отива под корена.
        var otchet = await (await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/categories/delete", token,
            new { ids = new[] { roditel.Id } })).OkAsync<OtchetTyalo>();

        Assert.Equal(1, otchet.Succeeded);

        var sled = await Kategorii(klient, token, duma);

        Assert.Equal(2, sled.Length);
        Assert.Equal(koren.Id, sled.Single(red => red.Id == dete.Id).ParentId);
        Assert.Equal(1, sled.Single(red => red.Id == dete.Id).Depth);
        Assert.Equal([dete.Id], (await Vzemi(klient, token, publikaciya.Id)).CategoryIds);

        // Родител и дядо в един избор: внучето става корен, в същата транзакция.
        var drug = Duma();
        var a = await KategoriyaAsync(klient, token, "А " + drug);
        var b = await KategoriyaAsync(klient, token, "Б " + drug, a.Id);
        var v = await KategoriyaAsync(klient, token, "В " + drug, b.Id);

        otchet = await (await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/categories/delete", token,
            new { ids = new[] { b.Id, a.Id } })).OkAsync<OtchetTyalo>();

        Assert.Equal(2, otchet.Succeeded);

        var nakraya = Assert.Single(await Kategorii(klient, token, drug));

        Assert.Equal(v.Id, nakraya.Id);
        Assert.Null(nakraya.ParentId);
        Assert.Equal(0, nakraya.Depth);
    }

    [Fact]
    public async Task Kragat_i_dalbochinata_na_kategoriite()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var a = await KategoriyaAsync(klient, token, "А " + duma);
        var b = await KategoriyaAsync(klient, token, "Б " + duma, a.Id);
        var v = await KategoriyaAsync(klient, token, "В " + duma, b.Id);

        using var chetvarto = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/categories", token,
            new { name = "Г " + duma, parentId = v.Id });

        Assert.Equal(HttpStatusCode.Conflict, chetvarto.StatusCode);
        Assert.Equal("blog_category.depth_limit", (await chetvarto.ProblemAsync())?.Code);

        using var krag = await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/categories/{a.Id}", token,
            new { name = a.Name, slug = a.Slug, parentId = v.Id });

        Assert.Equal(HttpStatusCode.Conflict, krag.StatusCode);
        Assert.Equal("blog_category.cycle", (await krag.ProblemAsync())?.Code);

        using var nyama = await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/categories/{Guid.NewGuid()}", token,
            new { name = "Няма" });

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
        Assert.Equal("blog_category.not_found", (await nyama.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Kratkoto_ime_na_terminite()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var ime = "Новини " + Duma();

        var parva = await KategoriyaAsync(klient, token, ime);
        var vtora = await KategoriyaAsync(klient, token, ime);

        Assert.Equal(parva.Slug + "-2", vtora.Slug);

        using var zaeta = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/categories", token,
            new { name = "Друго " + Duma(), slug = parva.Slug });

        Assert.Equal("blog_category.slug_taken", (await zaeta.ProblemAsync())?.Code);

        var etiket = await EtiketAsync(klient, token, ime);
        var vtoriEtiket = await EtiketAsync(klient, token, ime);

        Assert.Equal(etiket.Slug + "-2", vtoriEtiket.Slug);

        using var zaet = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/tags", token,
            new { name = "Друг " + Duma(), slug = etiket.Slug });

        Assert.Equal(HttpStatusCode.Conflict, zaet.StatusCode);
        Assert.Equal("blog_tag.slug_taken", (await zaet.ProblemAsync())?.Code);
    }

    // --- Връзки с останалото (2.3) ----------------------------------------------

    [Fact]
    public async Task Izpolzvan_fayl_ne_se_trie()
    {
        var (admin, token) = await AdminAsync(_fabrika);
        var duma = Duma();

        var kartinka = (await TestoviPomoshtnitsi.KachiSnimkaAsync(admin, token, 40, 40)).Media.Id;
        var vKolona = (await TestoviPomoshtnitsi.KachiSnimkaAsync(admin, token, 41, 40)).Media.Id;
        var vGaleriya = (await TestoviPomoshtnitsi.KachiSnimkaAsync(admin, token, 42, 40)).Media.Id;

        await SazdayAsync(admin, token, "Картинка " + duma, snimka: kartinka);
        await SazdayAsync(admin, token, "Колона " + duma,
            tekst: $"<div class=\"koloni koloni--33-66\"><div class=\"kolona\"><img src=\"/media/{vKolona}/gallery\" alt=\"\" /></div><div class=\"kolona\"><p>а</p></div></div>");
        var sGaleriya = await SazdayAsync(admin, token, "Галерия " + duma,
            tekst: $"<div class=\"galeriya\"><img src=\"/media/{vGaleriya}/gallery\" alt=\"\" /><img src=\"/media/{vKolona}/gallery\" alt=\"\" /></div>");

        using var trash = await admin.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token,
            new { ids = new[] { sGaleriya.Id } });
        await trash.OkAsync<OtchetTyalo>();

        foreach (var (snimka, mesto) in new[]
        {
            (kartinka, $"публикация „Картинка {duma}“"),
            (vKolona, $"публикация „Колона {duma}“"),
            (vGaleriya, $"публикация „Галерия {duma}“ (в кошчето)"),
        })
        {
            using var otgovor = await admin.IzpratiAsync(HttpMethod.Delete, $"/api/media/{snimka}", token);

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

            var problem = await otgovor.ProblemAsync();

            Assert.Equal("media.in_use", problem?.Code);
            Assert.Contains(mesto, problem?.Title, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Potrebitel_s_publikatsiya_ne_se_trie()
    {
        var (admin, token) = await AdminAsync(_fabrika);
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var avtor = await _fabrika.IdNaPotrebitelAsync(imeyl);

        var publikaciya = await SazdayAsync(admin, token, "На автора " + Duma(), avtor: avtor);

        using var trash = await admin.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token,
            new { ids = new[] { publikaciya.Id } });
        await trash.OkAsync<OtchetTyalo>();

        // И в кошчето се брои.
        using var otgovor = await admin.IzpratiAsync(HttpMethod.Delete, $"/api/users/{avtor}", token);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("users.has_posts", problem?.Code);
        Assert.Equal(
            "Потребителят е автор на публикации. Първо ги прехвърли на друг автор или ги изтрий.",
            problem?.Title);

        // Без публикации — вече се трие, а коментарите му остават подписани.
        var klientImeyl = await _fabrika.SazdayVremenenAsync(Pero.Domain.Common.Roles.Customer);
        var klient = await _fabrika.IdNaPotrebitelAsync(klientImeyl);
        var drugaPublikaciya = await SazdayAsync(admin, token, "С коментар " + Duma(), publikuvay: true);

        await _fabrika.KomentarVBazataAsync(drugaPublikaciya.Id, BlogCommentStatus.Approved, potrebitel: klient);

        using var iztrit = await admin.IzpratiAsync(HttpMethod.Delete, $"/api/users/{klient}", token);

        Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);

        var komentar = await _fabrika.VBazataAsync(baza =>
            baza.BlogComments.AsNoTracking().SingleAsync(red => red.BlogPostId == drugaPublikaciya.Id));

        Assert.Null(komentar.UserId);
        Assert.Equal("Изтрит потребител", komentar.AuthorName);
    }

    [Fact]
    public async Task Kartichkite_na_produktite()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var (chernova, _) = await _fabrika.ProduktAsync("Блог карта " + Duma(), 45.5m, publikuvay: false);
        var (publikuvan, _) = await _fabrika.ProduktAsync("Блог карта " + Duma(), 12m, publikuvay: true);

        var karti = await (await klient.IzpratiAsync(HttpMethod.Get,
                $"/api/blog/product-cards?ids={chernova}&ids={Guid.NewGuid()}&ids={publikuvan}", token))
            .OkAsync<ProduktovaKartichkaTyalo[]>();

        Assert.Equal([chernova, publikuvan], karti.Select(karta => karta.Id));
        Assert.Equal(45.5m, karti[0].Price);
        Assert.False(karti[0].Visible);
        Assert.Equal(12m, karti[1].Price);
        Assert.True(karti[1].Visible);
    }

    // --- Броят SQL заявки ---------------------------------------------------------

    [Fact]
    public async Task Broyat_SQL_zayavki_e_ednakav_pri_2_i_pri_20()
    {
        var (klient, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var kategoriya = await KategoriyaAsync(klient, token, "SQL А " + duma);
        var vtora = await KategoriyaAsync(klient, token, "SQL Б " + duma);
        var etiket = await EtiketAsync(klient, token, "SQL " + duma);

        async Task Dobavi(int broy)
        {
            for (var nomer = 0; nomer < broy; nomer++)
            {
                var publikaciya = await SazdayAsync(klient, token, $"SQL {duma} {nomer}", publikuvay: nomer % 2 == 0,
                    kategorii: [kategoriya.Id, vtora.Id], etiketi: [etiket.Id]);

                await _fabrika.KomentarVBazataAsync(publikaciya.Id, BlogCommentStatus.Approved, tekst: $"к {duma} {nomer}");
            }
        }

        async Task<(int Zayavki, int Redove)> Broy() =>
            await BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
            {
                var usluga = await _fabrika.SObhvatAsync(dostavchik => Task.FromResult(new BlogPostService(
                    baza,
                    dostavchik.GetRequiredService<ICurrentUser>(),
                    chasovnik,
                    new RedirectWriter(baza, chasovnik),
                    new CatalogCards(baza, new CategoryService(baza, new RedirectWriter(baza, chasovnik),
                        NullLogger<CategoryService>.Instance)),
                    dostavchik.GetRequiredService<IAuditLog>(),
                    NullLogger<BlogPostService>.Instance)));

                brayach.Broy = 0;

                var stranitsa = await usluga.SearchAsync(new BlogPostQuery { Search = "SQL " + duma, PageSize = 20 });

                return (brayach.Broy, stranitsa.Items.Count);
            });

        await Dobavi(2);
        var pri2 = await Broy();

        await Dobavi(18);
        var pri20 = await Broy();

        Assert.Equal(2, pri2.Redove);
        Assert.Equal(20, pri20.Redove);
        Assert.Equal(pri2.Zayavki, pri20.Zayavki);
    }

    private static async Task<PublikaciyaTyalo> Vzemi(HttpClient klient, string token, Guid id) =>
        await (await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts/{id}", token)).OkAsync<PublikaciyaTyalo>();

    private static async Task<BlogKategoriyaTyalo[]> Kategorii(HttpClient klient, string token, string duma) =>
        await (await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/categories?search={duma}", token))
            .OkAsync<BlogKategoriyaTyalo[]>();
}
