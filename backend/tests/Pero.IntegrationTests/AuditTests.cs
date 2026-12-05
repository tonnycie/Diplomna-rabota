using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class AuditTests
{
    private readonly PeroApiFactory _fabrika;

    public AuditTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Bez_token_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/audit");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Theory]
    [InlineData(PeroApiFactory.UpravitelImeyl)]
    [InlineData(PeroApiFactory.RedaktorImeyl)]
    public async Task Samo_administratorat_vijda_dnevnika(string imeyl)
    {
        // Дневникът пази имейли и IP адреси и показва кой какво е правил.
        // Управителят няма работа в него, колкото и да е старши в магазина.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/audit", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Uspeshen_vhod_zapisva_red_s_ip()
    {
        var klient = await _fabrika.KlientAsync();
        var vlizasht = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        var stranica = await DnevnikAsync(
            $"?action={AuditActions.LoginSucceeded}&userId={vlizasht.Potrebitel.Id}");

        Assert.NotEmpty(stranica.Items);

        var red = stranica.Items[0];

        Assert.Equal(AuditActions.LoginSucceeded, red.Action);
        Assert.Equal(PeroApiFactory.UpravitelImeyl, red.UserEmail);
        Assert.Equal(AppUser.AuditType, red.EntityType);
        Assert.Equal(vlizasht.Potrebitel.Id, red.UserId);

        // IP-то нарочно не се проверява тук: TestServer не задава адрес на
        // връзката, защото няма истински сокет, и колоната излиза null.
        // Пълненето ѝ се проверява в tools/proverka-etap-01.ps1, който бие
        // по истински HTTP.
    }

    [Fact]
    public async Task Vhod_s_nepoznat_imeyl_zapisva_imeyla_i_prichinata()
    {
        // Отговорът към клиента е нарочно безличен, за да не издава кои
        // имейли съществуват. Дневникът обаче трябва да пази разликата —
        // иначе няма как да се различи сгрешена парола от обхождане на
        // имейли.
        var klient = await _fabrika.KlientAsync();

        const string izmislen = "nyama-takyv-potrebitel@pero.bg";

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = izmislen, password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.Unauthorized, vhod.StatusCode);

        var stranica = await DnevnikAsync($"?action={AuditActions.LoginFailed}");

        var red = stranica.Items.FirstOrDefault(
            zapis => zapis.UserEmail == izmislen);

        Assert.NotNull(red);
        Assert.Null(red!.UserId);
        Assert.Contains("nepoznat_imeyl", red.Changes ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Vhod_s_greshna_parola_zapisva_drugata_prichina()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = PeroApiFactory.GreshkaImeyl, password = "Greshna-Parola-888" });

        Assert.Equal(HttpStatusCode.Unauthorized, vhod.StatusCode);

        var stranica = await DnevnikAsync($"?action={AuditActions.LoginFailed}");

        var red = stranica.Items.FirstOrDefault(
            zapis => zapis.UserEmail == PeroApiFactory.GreshkaImeyl
                && (zapis.Changes ?? string.Empty).Contains("greshna_parola", StringComparison.Ordinal));

        // Същото действие, различна причина — и потребителят е известен,
        // за разлика от предишния случай.
        Assert.NotNull(red);
        Assert.NotNull(red!.UserId);
    }

    [Fact]
    public async Task Vhod_v_izklyuchen_profil_se_otlichava()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = PeroApiFactory.IzklyuchenImeyl, password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.Unauthorized, vhod.StatusCode);

        // Паролата е била вярна. Клиентът не го знае, дневникът — да.
        var stranica = await DnevnikAsync($"?action={AuditActions.LoginInactive}");

        Assert.Contains(stranica.Items, red => red.UserEmail == PeroApiFactory.IzklyuchenImeyl);
    }

    [Fact]
    public async Task Povtorna_upotreba_na_token_zapisva_red()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        using var parva = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var parviOtgovor = await klient.SendAsync(parva);

        Assert.Equal(HttpStatusCode.OK, parviOtgovor.StatusCode);

        using var vtora = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var vtoriOtgovor = await klient.SendAsync(vtora);

        Assert.Equal(HttpStatusCode.Unauthorized, vtoriOtgovor.StatusCode);

        // Това е следа от кражба на токен, не обикновена грешка — трябва да
        // е намираема по-късно, когато някой разследва.
        var stranica = await DnevnikAsync($"?action={AuditActions.TokenReused}");

        Assert.Contains(stranica.Items, red => red.UserEmail == PeroApiFactory.UpravitelImeyl);
    }

    [Fact]
    public async Task Sazdavaneto_na_potrebitel_se_zapisva_avtomatichno()
    {
        // Профилът се създава през UserManager, без никой да вика дневника.
        // Записът идва от SaveChangesAsync — това е смисълът на IAuditable.
        var imeyl = await _fabrika.SazdayVremenenAsync();

        var red = await NameriSazdavaneAsync(imeyl);

        // Няма влязъл потребител, значи действието е системно. Колоната „кой“
        // в панела не бива да зее празна, затова се пише дума, а не null.
        Assert.Null(red.UserId);
        Assert.Equal("система", red.UserEmail);
        Assert.Equal(AppUser.AuditType, red.EntityType);
        Assert.NotNull(red.Changes);
    }

    [Fact]
    public async Task Sazdavaneto_ot_administrator_zapisva_negoviya_imeyl()
    {
        // Обратната страна на горния тест. „Кой направи този профил“ е
        // първият въпрос, щом в панела изникне потребител, когото никой не
        // помни — затова изпълнителят трябва да е в записа.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        var imeyl = $"dnevnik-{Guid.CreateVersion7():N}@pero.bg";

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/users", accessToken: sesiya.AccessToken);

        zayavka.Content = JsonContent.Create(new
        {
            email = imeyl,
            firstName = "Дневник",
            lastName = "Проба",
            role = Roles.Editor,
        });

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var red = await NameriSazdavaneAsync(imeyl);

        Assert.Equal(sesiya.Potrebitel.Id, red.UserId);
        Assert.Equal(PeroApiFactory.AdminImeyl, red.UserEmail);
    }

    [Fact]
    public async Task Dnevnikat_ne_sadarzha_tayni_koloni()
    {
        // Автоматичният запис би сложил в дневника всяка колона на ентитито.
        // Хешът на паролата и подписите за сигурност са точно нещата, които
        // не бива да минават през екран в панела.
        var surovo = await SurovDnevnikAsync("?pageSize=200");

        Assert.Contains("user.created", surovo, StringComparison.Ordinal);

        Assert.DoesNotContain("PasswordHash", surovo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SecurityStamp", surovo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ConcurrencyStamp", surovo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TokenHash", surovo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Filtarat_po_deystvie_vrashta_samo_tyah()
    {
        var klient = await _fabrika.KlientAsync();
        await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        var stranica = await DnevnikAsync($"?action={AuditActions.LoginSucceeded}&pageSize=50");

        Assert.NotEmpty(stranica.Items);
        Assert.All(stranica.Items, red =>
            Assert.Equal(AuditActions.LoginSucceeded, red.Action));
    }

    [Fact]
    public async Task Tarseneto_po_imeyl_vrashta_samo_negovite_redove()
    {
        // Без този филтър дневникът е списък, който не можеш да претърсиш:
        // userId иска guid, а разследването започва от имейл.
        var klient = await _fabrika.KlientAsync();
        await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        var stranica = await DnevnikAsync(
            $"?search={PeroApiFactory.RedaktorImeyl}&pageSize=50");

        Assert.NotEmpty(stranica.Items);
        Assert.All(stranica.Items, red =>
            Assert.Equal(PeroApiFactory.RedaktorImeyl, red.UserEmail));
    }

    [Fact]
    public async Task Tarseneto_hvashta_i_chast_ot_imeyla()
    {
        // Човек пише „redaktor“, не целия адрес.
        var stranica = await DnevnikAsync("?search=redaktor&pageSize=50");

        Assert.NotEmpty(stranica.Items);
        Assert.All(stranica.Items, red =>
            Assert.Contains("redaktor", red.UserEmail, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Stranicirane_vrashta_poiskaniya_razmer()
    {
        var stranica = await DnevnikAsync("?pageSize=2&page=1");

        Assert.Equal(2, stranica.PageSize);
        Assert.Equal(1, stranica.Page);
        Assert.Equal(2, stranica.Items.Length);

        // Записите са повече от една страница — иначе тестът не проверява
        // нищо за страницирането.
        Assert.True(stranica.Total > 2);
        Assert.True(stranica.Pages > 1);
    }

    [Fact]
    public async Task Prekaleno_golyam_razmer_dava_400()
    {
        // Числото идва от адреса. Без горна граница ?pageSize=1000000 е
        // покана да се изтегли цялата таблица в един отговор.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/audit?pageSize=1000000", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("validation_failed", (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Записът „user.created“ за точно този имейл. Нарочно не се взема
    /// най-горният ред: профили създават и сеедът, и администраторът, и всеки
    /// друг тест, така че кой стои най-отгоре се мени с всяка нова проверка.
    /// </summary>
    private async Task<AuditRedTyalo> NameriSazdavaneAsync(string imeyl)
    {
        var stranica = await DnevnikAsync(
            $"?action={AuditActions.For(AppUser.AuditType, AuditActions.Created)}&pageSize=200");

        // Имейлът се търси в самите промени: автоматичният запис пази
        // колоните на ентитито, а Email не е от скритите.
        var namereni = stranica.Items
            .Where(red => red.Changes is not null
                && red.Changes.Contains(imeyl, StringComparison.Ordinal))
            .ToArray();

        Assert.Single(namereni);

        return namereni[0];
    }

    private async Task<AuditStranicaTyalo> DnevnikAsync(string zapitvane)
    {
        using var otgovor = await ChetiAsync(zapitvane);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<AuditStranicaTyalo>()
            ?? throw new InvalidOperationException("Дневникът не върна тяло.");
    }

    private async Task<string> SurovDnevnikAsync(string zapitvane)
    {
        using var otgovor = await ChetiAsync(zapitvane);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadAsStringAsync();
    }

    private async Task<HttpResponseMessage> ChetiAsync(string zapitvane)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/audit" + zapitvane, accessToken: sesiya.AccessToken);

        return await klient.SendAsync(zayavka);
    }
}
