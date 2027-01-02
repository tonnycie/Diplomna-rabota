using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Audit;
using Pero.Domain.Blog;
using Pero.Domain.Common;
using Pero.Domain.Seo;
using Pero.IntegrationTests.Infrastructure;
using static Pero.IntegrationTests.Infrastructure.BlogPomoshtnitsi;

namespace Pero.IntegrationTests.Blog;

public sealed record OtgovorVMagazinaTyalo(Guid Id, string AuthorName, bool IsShop, string Body, DateTimeOffset CreatedAt);

public sealed record KomentarVMagazinaTyalo(
    Guid Id,
    string AuthorName,
    bool IsShop,
    string Body,
    DateTimeOffset CreatedAt,
    OtgovorVMagazinaTyalo[] Replies);

public sealed record KomentariStranitsa(KomentarVMagazinaTyalo[] Items, int Page, int PageSize, int Total, int Pages);

public sealed record KomentarRedTyalo(
    Guid Id,
    string AuthorName,
    bool IsShop,
    string Body,
    string Status,
    DateTimeOffset CreatedAt,
    Guid PostId,
    string PostTitle,
    Guid? ParentId,
    string? ReplyTo,
    int RepliesCount);

public sealed record KomentariVPanelaStranitsa(KomentarRedTyalo[] Items, int Page, int PageSize, int Total);

public sealed record BroyachiNaKomentariteTyalo(int All, int Pending, int Approved, int Spam, int Trashed);

public sealed record RedSBroyTyalo(Guid Id, string Title, int ApprovedComments, int PendingComments, int TotalComments);

public sealed record RedoveSBroyStranitsa(RedSBroyTyalo[] Items, int Total);

/// <summary>Коментарите (задача „Блог“, Етап 6).</summary>
[Collection(ApiCollection.Ime)]
public class BlogKomentariTests
{
    private readonly PeroApiFactory _fabrika;

    public BlogKomentariTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Помощници ------------------------------------------------------------

    private static async Task<HttpResponseMessage> KomentiraiAsync(
        HttpClient klient,
        string? token,
        string slug,
        string tekst,
        Guid? roditel = null,
        string? ime = null,
        string? adres = null)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/blog/articles/{slug}/comments", accessToken: token);

        // Всяка заявка в тестовете иначе е от свой адрес (`Program.cs`): лимитът
        // се проверява само с общ адрес, както в `RateLimitTests`.
        zayavka.Headers.Add(RateLimits.TestIpHeader, adres ?? $"10.{Random.Shared.Next(1, 250)}.{Random.Shared.Next(1, 250)}.{Random.Shared.Next(1, 250)}");
        zayavka.Content = JsonContent.Create(new { body = tekst, parentId = roditel, name = ime });

        return await klient.SendAsync(zayavka);
    }

    /// <summary>Клиент със собствено име в профила — „Мария П.“ над коментара.</summary>
    private async Task<(HttpClient Klient, string Token, string Imeyl)> KlientSImeAsync(string ime = "Мария", string familiya = "Петрова")
    {
        var (klient, token, imeyl) = await KlientAsync(_fabrika);

        await _fabrika.VBazataAsync(baza => baza.Users
            .Where(red => red.Email == imeyl)
            .ExecuteUpdateAsync(red => red
                .SetProperty(pole => pole.FirstName, ime)
                .SetProperty(pole => pole.LastName, familiya)));

        return (klient, token, imeyl);
    }

    private async Task<PublikaciyaTyalo> StatiyaAsync(bool publikuvay = true, bool komentari = true)
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        return await SazdayAsync(redaktor, token, "Коментари " + Duma(), publikuvay: publikuvay, komentari: komentari);
    }

    private async Task<KomentariStranitsa> VMagazinaAsync(string slug)
    {
        var klient = await _fabrika.KlientAsync();

        return await (await klient.IzpratiAsync(HttpMethod.Get, $"/api/blog/articles/{slug}/comments", null))
            .OkAsync<KomentariStranitsa>();
    }

    private async Task<KomentarRedTyalo[]> VPanelaAsync(Guid publikaciya, string status = "")
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        return (await (await redaktor.IzpratiAsync(
                HttpMethod.Get, $"/api/blog/comments?postId={publikaciya}&status={status}&pageSize=100", token))
            .OkAsync<KomentariVPanelaStranitsa>()).Items;
    }

    private async Task<OtchetTyalo> StatusNaKomentarAsync(string status, params Guid[] idta)
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        return await (await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/comments/status", token, new { ids = idta, status }))
            .OkAsync<OtchetTyalo>();
    }

    private Task<Guid> IdNaKomentaraAsync(Guid publikaciya, string tekst) =>
        _fabrika.VBazataAsync(baza => baza.BlogComments
            .Where(red => red.BlogPostId == publikaciya && red.Body == tekst)
            .Select(red => red.Id)
            .SingleAsync());

    // --- Писане в магазина (6.1) -------------------------------------------------

    [Fact]
    public async Task Bez_vhod_e_401()
    {
        var statiya = await StatiyaAsync();
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await KomentiraiAsync(klient, null, statiya.Slug, "Здравейте");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Fact]
    public async Task Novoto_chaka_i_ne_izliza_nikade_v_magazina()
    {
        var statiya = await StatiyaAsync();
        var (klient, token, _) = await KlientSImeAsync();
        var duma = "Чакащ " + Duma();

        using var otgovor = await KomentiraiAsync(klient, token, statiya.Slug, duma);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);
        Assert.Contains("\"Pending\"", await otgovor.Content.ReadAsStringAsync());

        var spisak = await VMagazinaAsync(statiya.Slug);
        var anon = await _fabrika.KlientAsync();
        using var stranica = await anon.IzpratiAsync(HttpMethod.Get, PublicPaths.BlogPost(statiya.Slug), null);
        var html = await stranica.Content.ReadAsStringAsync();
        var karta = await (await anon.IzpratiAsync(HttpMethod.Get, "/api/blog/articles/" + statiya.Slug, null))
            .OkAsync<StatiyaTyalo>();

        Assert.Empty(spisak.Items);
        Assert.DoesNotContain(duma, html);
        Assert.Equal(0, karta.CommentsCount);

        // Името е от профила, не от потребителското име.
        var red = Assert.Single(await VPanelaAsync(statiya.Id, "Pending"));

        Assert.Equal("Мария П.", red.AuthorName);
        Assert.False(red.IsShop);
    }

    [Fact]
    public async Task Html_v_teksta_izliza_kato_tekst()
    {
        var statiya = await StatiyaAsync();
        var (klient, token, _) = await KlientSImeAsync();
        const string tekst = "<script>alert('х')</script> и <b>удебелено</b>";

        using var _ = await KomentiraiAsync(klient, token, statiya.Slug, tekst);
        await StatusNaKomentarAsync("Approved", await IdNaKomentaraAsync(statiya.Id, tekst));

        var spisak = await VMagazinaAsync(statiya.Slug);
        var anon = await _fabrika.KlientAsync();
        using var stranica = await anon.IzpratiAsync(HttpMethod.Get, PublicPaths.BlogPost(statiya.Slug), null);
        var html = await stranica.Content.ReadAsStringAsync();

        Assert.Equal(tekst, Assert.Single(spisak.Items).Body);
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public async Task Shestiyat_za_10_minuti_e_429()
    {
        var statiya = await StatiyaAsync();
        var (klient, token, _) = await KlientSImeAsync();
        var adres = $"10.77.{Random.Shared.Next(1, 250)}.{Random.Shared.Next(1, 250)}";

        for (var nomer = 1; nomer <= 5; nomer++)
        {
            using var otgovor = await KomentiraiAsync(klient, token, statiya.Slug, $"Коментар {nomer} {Duma()}", adres: adres);

            Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);
        }

        using var shesti = await KomentiraiAsync(klient, token, statiya.Slug, "Шести " + Duma(), adres: adres);

        Assert.Equal(HttpStatusCode.TooManyRequests, shesti.StatusCode);
    }

    [Fact]
    public async Task Otgovor_samo_pod_vidim_goren_ot_sashtata_statiya()
    {
        var statiya = await StatiyaAsync();
        var druga = await StatiyaAsync();
        var (klient, token, _) = await KlientSImeAsync();

        using var _1 = await KomentiraiAsync(klient, token, statiya.Slug, "Горен одобрен");
        using var _2 = await KomentiraiAsync(klient, token, statiya.Slug, "Горен чакащ");
        var odobren = await IdNaKomentaraAsync(statiya.Id, "Горен одобрен");
        var chakasht = await IdNaKomentaraAsync(statiya.Id, "Горен чакащ");

        await StatusNaKomentarAsync("Approved", odobren);

        using var _3 = await KomentiraiAsync(klient, token, statiya.Slug, "Отговор", odobren);
        var otgovorId = await IdNaKomentaraAsync(statiya.Id, "Отговор");
        await StatusNaKomentarAsync("Approved", otgovorId);

        foreach (var (slug, roditel) in new[] { (druga.Slug, odobren), (statiya.Slug, chakasht), (statiya.Slug, otgovorId), (statiya.Slug, Guid.NewGuid()) })
        {
            using var otkaz = await KomentiraiAsync(klient, token, slug, "Опит " + Duma(), roditel);

            Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
            Assert.Contains("blog_comment.parent_invalid", await otkaz.Content.ReadAsStringAsync());
        }

        var vMagazina = Assert.Single((await VMagazinaAsync(statiya.Slug)).Items);

        Assert.Equal("Отговор", Assert.Single(vMagazina.Replies).Body);
    }

    [Fact]
    public async Task Chernova_i_izklyuchena_diskusiya_sa_zatvoreni()
    {
        var chernova = await StatiyaAsync(publikuvay: false);
        var zatvorena = await StatiyaAsync(komentari: false);
        var (klient, token, _) = await KlientSImeAsync();

        foreach (var slug in new[] { chernova.Slug, zatvorena.Slug })
        {
            using var otkaz = await KomentiraiAsync(klient, token, slug, "Здравейте " + Duma());

            Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
            Assert.Contains("blog_comment.closed", await otkaz.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Ime_tekst_i_povtorenie()
    {
        var statiya = await StatiyaAsync();
        var (bezIme, tokenBezIme, _) = await KlientAsync(_fabrika);

        using var bezImeOtkaz = await KomentiraiAsync(bezIme, tokenBezIme, statiya.Slug, "Без име");
        var tyalo = await bezImeOtkaz.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, bezImeOtkaz.StatusCode);
        Assert.Contains("blog_comment.name_required", tyalo);
        Assert.Contains("\"name\"", tyalo);

        using var sIme = await KomentiraiAsync(bezIme, tokenBezIme, statiya.Slug, "С име", ime: "  Иван   Иванов ");

        Assert.Equal(HttpStatusCode.Created, sIme.StatusCode);
        Assert.Equal("Иван Иванов", Assert.Single(await VPanelaAsync(statiya.Id, "Pending")).AuthorName);

        // Профил със собствено име: написаното име се пренебрегва.
        var (klient, token, _) = await KlientSImeAsync("Елена", "Георгиева");

        using var prenebregnato = await KomentiraiAsync(klient, token, statiya.Slug, "Друго " + Duma(), ime: "Перо");

        Assert.Equal(HttpStatusCode.Created, prenebregnato.StatusCode);
        Assert.Contains(await VPanelaAsync(statiya.Id, "Pending"), red => red.AuthorName == "Елена Г.");

        using var kratak = await KomentiraiAsync(klient, token, statiya.Slug, " а ");

        Assert.Equal(HttpStatusCode.BadRequest, kratak.StatusCode);
        Assert.Contains("\"body\"", await kratak.Content.ReadAsStringAsync());

        using var dalag = await KomentiraiAsync(klient, token, statiya.Slug, new string('а', BlogLimits.CommentMax + 1));

        Assert.Equal(HttpStatusCode.BadRequest, dalag.StatusCode);

        // Същият текст до 10 минути — 409; с повече празни редове е същият текст.
        using var parvi = await KomentiraiAsync(klient, token, statiya.Slug, "Едно\n\nдве");
        using var vtori = await KomentiraiAsync(klient, token, statiya.Slug, "  Едно\n\n\n\nдве ");

        Assert.Equal(HttpStatusCode.Created, parvi.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, vtori.StatusCode);
        Assert.Contains("blog_comment.duplicate", await vtori.Content.ReadAsStringAsync());
    }

    // --- Панелът ------------------------------------------------------------------

    [Fact]
    public async Task Pravata_na_panela()
    {
        var (_, tokenNaUpravitelya) = await UpravitelAsync(_fabrika);
        var (klient, tokenNaKlienta, _) = await KlientAsync(_fabrika);

        foreach (var (metod, pat, tyalo) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, "/api/blog/comments", null),
            (HttpMethod.Get, "/api/blog/comments/counts", null),
            (HttpMethod.Post, "/api/blog/comments/status", new { ids = new[] { Guid.NewGuid() }, status = "Approved" }),
            (HttpMethod.Post, $"/api/blog/comments/{Guid.NewGuid()}/reply", new { body = "Отговор" }),
            (HttpMethod.Post, "/api/blog/comments/delete", new { ids = new[] { Guid.NewGuid() } }),
        })
        {
            using var bezVhod = await klient.IzpratiAsync(metod, pat, null, tyalo);
            using var upravitel = await klient.IzpratiAsync(metod, pat, tokenNaUpravitelya, tyalo);
            using var klientat = await klient.IzpratiAsync(metod, pat, tokenNaKlienta, tyalo);

            Assert.Equal(HttpStatusCode.Unauthorized, bezVhod.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, upravitel.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, klientat.StatusCode);
        }
    }

    [Fact]
    public async Task Sastoyaniyata_i_propusnatiyat_prehod()
    {
        var statiya = await StatiyaAsync();

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Pending, tekst: "Състояния");
        var id = await IdNaKomentaraAsync(statiya.Id, "Състояния");

        async Task<string> Sega() => await _fabrika.VBazataAsync(baza =>
            baza.BlogComments.Where(red => red.Id == id).Select(red => red.Status.ToString()).SingleAsync());

        Assert.Equal(1, (await StatusNaKomentarAsync("Approved", id)).Succeeded);
        Assert.Equal("Approved", await Sega());
        Assert.Equal(1, (await StatusNaKomentarAsync("Pending", id)).Succeeded);
        Assert.Equal(1, (await StatusNaKomentarAsync("Spam", id)).Succeeded);

        // От спама само в „Чакащ“: одобрението е пропуснато с причина.
        var otkaz = await StatusNaKomentarAsync("Approved", id);

        Assert.Equal(0, otkaz.Succeeded);
        Assert.Equal("От „Спам“ коментарът се връща само в „Чакащ“.", Assert.Single(otkaz.Skipped).Reason);
        Assert.Equal(1, (await StatusNaKomentarAsync("Pending", id)).Succeeded);
        Assert.Equal(1, (await StatusNaKomentarAsync("Trashed", id)).Succeeded);
        Assert.Equal(1, (await StatusNaKomentarAsync("Pending", id)).Succeeded);
        Assert.Equal("Pending", await Sega());

        var nyama = await StatusNaKomentarAsync("Approved", Guid.NewGuid());

        Assert.Equal("Няма такъв коментар.", Assert.Single(nyama.Skipped).Reason);
    }

    [Fact]
    public async Task Otgovorat_odobryava_chakashtiya_i_e_na_magazina()
    {
        var statiya = await StatiyaAsync();
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Pending, tekst: "Въпрос");
        var vapros = await IdNaKomentaraAsync(statiya.Id, "Въпрос");

        var otgovor = await (await redaktor.IzpratiAsync(
                HttpMethod.Post, $"/api/blog/comments/{vapros}/reply", token, new { body = "Отговор от магазина" }))
            .OkAsync<KomentarRedTyalo>(HttpStatusCode.Created);

        Assert.True(otgovor.IsShop);
        Assert.Equal("Approved", otgovor.Status);
        Assert.Equal(vapros, otgovor.ParentId);

        // Отговор на отговора се закача за същия горен.
        var vtori = await (await redaktor.IzpratiAsync(
                HttpMethod.Post, $"/api/blog/comments/{otgovor.Id}/reply", token, new { body = "Още нещо" }))
            .OkAsync<KomentarRedTyalo>(HttpStatusCode.Created);

        Assert.Equal(vapros, vtori.ParentId);

        var vMagazina = Assert.Single((await VMagazinaAsync(statiya.Slug)).Items);

        Assert.Equal("Въпрос", vMagazina.Body);
        Assert.Equal(["Отговор от магазина", "Още нещо"], vMagazina.Replies.Select(red => red.Body));
        Assert.All(vMagazina.Replies, red => Assert.True(red.IsShop));

        // На коментар в спама не се отговаря.
        await StatusNaKomentarAsync("Pending", vapros);
        await StatusNaKomentarAsync("Spam", vapros);

        using var otkaz = await redaktor.IzpratiAsync(
            HttpMethod.Post, $"/api/blog/comments/{vapros}/reply", token, new { body = "Не" });

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
    }

    [Fact]
    public async Task Iztrivaneto_zavinagi_e_samo_ot_spam_i_koshche_s_otgovorite()
    {
        var statiya = await StatiyaAsync();
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, tekst: "Горен за триене");
        var goren = await IdNaKomentaraAsync(statiya.Id, "Горен за триене");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, goren, "Отговор за триене");

        var otkaz = await (await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/comments/delete", token, new { ids = new[] { goren } }))
            .OkAsync<OtchetTyalo>();

        Assert.Equal(0, otkaz.Succeeded);
        Assert.Single(otkaz.Skipped);

        await StatusNaKomentarAsync("Trashed", goren);

        var otchet = await (await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/comments/delete", token, new { ids = new[] { goren } }))
            .OkAsync<OtchetTyalo>();

        Assert.Equal(1, otchet.Succeeded);
        Assert.Equal(0, await _fabrika.VBazataAsync(baza => baza.BlogComments.CountAsync(red => red.BlogPostId == statiya.Id)));
    }

    [Fact]
    public async Task Statiya_s_komentari_i_otgovori_se_trie_zavinagi()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var statiya = await StatiyaAsync();

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, tekst: "Горен");
        var goren = await IdNaKomentaraAsync(statiya.Id, "Горен");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Pending, goren, "Отговор");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Spam, tekst: "Спам");

        // Ид-тата като низове в C#, не в SQL: там `ToString()` дава главни букви.
        var idta = (await _fabrika.VBazataAsync(baza => baza.BlogComments
                .Where(red => red.BlogPostId == statiya.Id)
                .Select(red => red.Id)
                .ToListAsync()))
            .Select(id => id.ToString())
            .ToList();

        using var _1 = await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token, new { ids = new[] { statiya.Id } });

        // Въпросът в панела казва колко коментара падат — и спама (4.1).
        var red = Assert.Single((await (await redaktor.IzpratiAsync(
                HttpMethod.Get, $"/api/blog/posts?status=Trashed&search={Uri.EscapeDataString(statiya.Title)}", token))
            .OkAsync<RedoveSBroyStranitsa>()).Items);

        Assert.Equal(3, red.TotalComments);

        var otchet = await (await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/delete", token, new { ids = new[] { statiya.Id } }))
            .OkAsync<OtchetTyalo>();

        Assert.Equal(1, otchet.Succeeded);
        Assert.Equal(0, await _fabrika.VBazataAsync(baza => baza.BlogComments.CountAsync(red => red.BlogPostId == statiya.Id)));

        // Всяко изтриване на коментар е изричен ред (6.1), и по каскадата от статията.
        var redove = await _fabrika.VBazataAsync(baza => baza.AuditLogs
            .Where(red => red.Action == AuditActions.BlogCommentDeleted && idta.Contains(red.EntityId!))
            .Select(red => red.EntityId)
            .ToListAsync());

        Assert.Equal(idta.Order(), redove.Order());
    }

    [Fact]
    public async Task Praznata_masova_smyana_e_400_a_dalgoto_tarsene_e_prazen_spisak()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        using var prazna = await redaktor.IzpratiAsync(
            HttpMethod.Post, "/api/blog/comments/status", token, new { ids = Array.Empty<Guid>(), status = "Approved" });

        Assert.Equal(HttpStatusCode.BadRequest, prazna.StatusCode);

        var dalgo = new string('я', 500);

        // В панела — отказ с полето, както при продуктите; в магазина думата е от адреса и се реже.
        using var vPanela = await redaktor.IzpratiAsync(HttpMethod.Get, $"/api/blog/comments?search={dalgo}", token);

        Assert.Equal(HttpStatusCode.BadRequest, vPanela.StatusCode);
        Assert.Contains("search", await vPanela.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var anon = await _fabrika.KlientAsync();
        var spisak = await (await anon.IzpratiAsync(HttpMethod.Get, $"/api/blog/articles?search={dalgo}", null))
            .OkAsync<StatiiStranitsa>();

        Assert.Equal(0, spisak.Total);

        using var stranica = await anon.IzpratiAsync(HttpMethod.Get, $"/blog?search={dalgo}", null);

        Assert.Equal(HttpStatusCode.OK, stranica.StatusCode);
    }

    [Fact]
    public async Task Iztrit_potrebitel_ostava_kato_Iztrit_potrebitel()
    {
        var statiya = await StatiyaAsync();
        var (klient, token, imeyl) = await KlientSImeAsync();
        var (admin, tokenNaAdmina) = await AdminAsync(_fabrika);

        using var _ = await KomentiraiAsync(klient, token, statiya.Slug, "От клиент, който си тръгва");
        var idNaChoveka = await _fabrika.IdNaPotrebitelAsync(imeyl);

        using var iztrivane = await admin.IzpratiAsync(HttpMethod.Delete, $"/api/users/{idNaChoveka}", tokenNaAdmina);

        Assert.True(iztrivane.IsSuccessStatusCode, await iztrivane.Content.ReadAsStringAsync());

        var komentar = await _fabrika.VBazataAsync(baza => baza.BlogComments
            .Where(red => red.BlogPostId == statiya.Id)
            .Select(red => new { red.AuthorName, red.UserId })
            .SingleAsync());

        Assert.Equal("Изтрит потребител", komentar.AuthorName);
        Assert.Null(komentar.UserId);
    }

    // --- Броят и личните данни -------------------------------------------------------

    /// <summary>
    /// `CommentsCount` е едно число навсякъде в магазина (5.1): в списъка, в
    /// статията и броят показани съвпадат — и при скрит горен с одобрен отговор.
    /// </summary>
    [Fact]
    public async Task Broyat_v_spisaka_v_statiyata_i_pokazanite_savpadat()
    {
        var statiya = await StatiyaAsync();
        var duma = statiya.Title[^12..];

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, tekst: "Видим горен");
        var vidim = await IdNaKomentaraAsync(statiya.Id, "Видим горен");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, vidim, "Видим отговор");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Pending, vidim, "Чакащ отговор");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Trashed, tekst: "Скрит горен");
        var skrit = await IdNaKomentaraAsync(statiya.Id, "Скрит горен");
        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Approved, skrit, "Отговор под скрит");

        var anon = await _fabrika.KlientAsync();
        var vStatiyata = await (await anon.IzpratiAsync(HttpMethod.Get, "/api/blog/articles/" + statiya.Slug, null)).OkAsync<StatiyaTyalo>();
        var vSpisaka = Assert.Single((await (await anon.IzpratiAsync(HttpMethod.Get, $"/api/blog/articles?search={duma}", null))
            .OkAsync<StatiiStranitsa>()).Items);
        var pokazani = (await VMagazinaAsync(statiya.Slug)).Items.Sum(red => 1 + red.Replies.Length);

        Assert.Equal(2, pokazani);
        Assert.Equal(pokazani, vStatiyata.CommentsCount);
        Assert.Equal(pokazani, vSpisaka.CommentsCount);
    }

    [Fact]
    public async Task Nito_edin_otgovor_nyama_imeyl_potrebitelsko_ime_i_userId()
    {
        var statiya = await StatiyaAsync();
        var (klient, token, imeyl) = await KlientSImeAsync();
        var (redaktor, tokenNaRedaktora) = await RedaktorAsync(_fabrika);

        using var _ = await KomentiraiAsync(klient, token, statiya.Slug, "Личните данни");
        var id = await IdNaKomentaraAsync(statiya.Id, "Личните данни");
        await StatusNaKomentarAsync("Approved", id);

        using var otgovor = await redaktor.IzpratiAsync(
            HttpMethod.Post, $"/api/blog/comments/{id}/reply", tokenNaRedaktora, new { body = "Отговор на магазина" });

        var hora = await _fabrika.VBazataAsync(baza => baza.Users
            .Where(red => red.Email == imeyl || red.Email == PeroApiFactory.RedaktorImeyl)
            .Select(red => new { red.Id, red.Email, red.UserName })
            .ToListAsync());

        var anon = await _fabrika.KlientAsync();
        var otgovori = new List<string> { await otgovor.Content.ReadAsStringAsync() };

        foreach (var (kogo, pat, tok) in new (HttpClient, string, string?)[]
        {
            (anon, $"/api/blog/articles/{statiya.Slug}/comments", null),
            (anon, PublicPaths.BlogPost(statiya.Slug), null),
            (redaktor, $"/api/blog/comments?postId={statiya.Id}", tokenNaRedaktora),
        })
        {
            using var otg = await kogo.IzpratiAsync(HttpMethod.Get, pat, tok);

            Assert.Equal(HttpStatusCode.OK, otg.StatusCode);
            otgovori.Add(await otg.Content.ReadAsStringAsync());
        }

        foreach (var tyalo in otgovori)
        {
            // Ключовете се търсят в JSON отговорите; сървърната страница носи
            // имейла на МАГАЗИНА в разметката на организацията — той не е личен.
            if (!tyalo.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase))
            {
                Assert.DoesNotContain("userId", tyalo, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("email", tyalo, StringComparison.OrdinalIgnoreCase);
            }

            foreach (var chovek in hora)
            {
                Assert.DoesNotContain(chovek.Id.ToString(), tyalo, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(chovek.Email!, tyalo, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain($"\"{chovek.UserName}\"", tyalo, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public async Task Dnevnikat_nyama_teksta_i_imeto()
    {
        var statiya = await StatiyaAsync();
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var tekst = "Тайният текст " + Duma();

        await _fabrika.KomentarVBazataAsync(statiya.Id, BlogCommentStatus.Pending, tekst: tekst, ime: "Тайно Име");
        var id = await IdNaKomentaraAsync(statiya.Id, tekst);

        await StatusNaKomentarAsync("Approved", id);
        using var _1 = await redaktor.IzpratiAsync(HttpMethod.Post, $"/api/blog/comments/{id}/reply", token, new { body = "Отговор " + tekst });
        await StatusNaKomentarAsync("Trashed", id);
        using var _2 = await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/comments/delete", token, new { ids = new[] { id } });

        var redove = await _fabrika.VBazataAsync(baza => baza.AuditLogs
            .Where(red => red.EntityType == BlogComment.AuditType && (red.EntityId == id.ToString() || red.Changes!.Contains(id.ToString())))
            .Select(red => new { red.Action, red.Changes })
            .ToListAsync());

        Assert.Contains(redove, red => red.Action == AuditActions.BlogCommentStatusChanged);
        Assert.Contains(redove, red => red.Action == AuditActions.BlogCommentReplied);
        Assert.Contains(redove, red => red.Action == AuditActions.BlogCommentDeleted);
        Assert.All(redove, red =>
        {
            Assert.DoesNotContain("Тайният текст", red.Changes ?? string.Empty);
            Assert.DoesNotContain("Тайно Име", red.Changes ?? string.Empty);
            Assert.Contains(statiya.Id.ToString(), red.Changes ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        });
    }
}
