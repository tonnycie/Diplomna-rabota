using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class RateLimitTests
{
    private readonly PeroApiFactory _fabrika;

    public RateLimitTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Mnogo_opiti_za_vhod_ot_edin_adres_davat_429()
    {
        // Заключването на Identity брои по профил, значи не вижда скрипт,
        // който обхожда чужди имейли с една и съща парола: всеки имейл има
        // свой брояч и никой не прелива. Това го вижда.
        var klient = await _fabrika.KlientAsync();

        var otkaz = await IzcherpiVhodaAsync(klient, "203.0.113.11");

        Assert.Equal(HttpStatusCode.TooManyRequests, otkaz.Status);
        Assert.Equal("too_many_requests", otkaz.Kod);

        // Retry-After казва кога има смисъл да се опита пак. Без него
        // клиентът или чака напразно, или дърпа в цикъл.
        Assert.True(otkaz.ImaRetryAfter, "Отказът дойде без заглавка Retry-After.");

        // Лимит, който отказва от първия опит, е счупен вход, не защита.
        Assert.True(otkaz.Minali >= 3, $"Пропуснати са само {otkaz.Minali} опита.");
    }

    [Fact]
    public async Task Ogranichenieto_e_po_adres_a_ne_obshto()
    {
        // Общ брояч би значел, че един нападател затваря входа за всички —
        // отказ на услуга, подарен от самата защита.
        var klient = await _fabrika.KlientAsync();

        var otkaz = await IzcherpiVhodaAsync(klient, "203.0.113.21");

        Assert.Equal(HttpStatusCode.TooManyRequests, otkaz.Status);

        using var otDrugAdres = await VhodAsync(
            klient, "203.0.113.22", PeroApiFactory.AdminImeyl, PeroApiFactory.Parola);

        Assert.Equal(HttpStatusCode.OK, otDrugAdres.StatusCode);
    }

    [Fact]
    public async Task Zabravenata_parola_se_ogranichava_po_strogo_ot_vhoda()
    {
        // Входът само проверява парола. Забравената парола праща писмо до
        // чужда кутия, и то с нашето име на подателя — второто трябва да е
        // по-скъпо от първото.
        var klient = await _fabrika.KlientAsync();

        var vhod = await KolkoMinavatAsync(
            () => VhodAsync(klient, "203.0.113.31", "nyama@pero.bg"));

        var zabravena = await KolkoMinavatAsync(
            () => ZabravenaAsync(klient, "203.0.113.32"));

        Assert.True(
            zabravena < vhod,
            $"Забравена парола: {zabravena} заявки, вход: {vhod}.");
    }

    [Fact]
    public async Task Opitite_po_token_sashto_se_ogranichavat()
    {
        // Токенът е дълъг и подписан, но нищо не пречи да се опитва в
        // цикъл — освен това. Проверката е, че и третата политика е
        // закачена, а не само регистрирана.
        var klient = await _fabrika.KlientAsync();

        var minali = await KolkoMinavatAsync(() => NulirayAsync(klient, "203.0.113.41"));

        Assert.True(minali < Tavan, "Нулирането на парола приема опити без ограничение.");
    }

    private const int Tavan = 20;

    /// <summary>Какво е върнал отказът и колко заявки са минали преди него.</summary>
    private sealed record Otkaz(int Minali, HttpStatusCode Status, string? Kod, bool ImaRetryAfter);

    private static async Task<Otkaz> IzcherpiVhodaAsync(HttpClient klient, string adres)
    {
        for (var opit = 1; opit <= Tavan; opit++)
        {
            // Непознати имейли нарочно: истински профил би се заключил и
            // следващите тестове щяха да падат по неясна причина.
            using var otgovor = await VhodAsync(klient, adres, $"nyama-{opit}@pero.bg");

            if (otgovor.StatusCode != HttpStatusCode.TooManyRequests)
            {
                continue;
            }

            return new Otkaz(
                opit - 1,
                otgovor.StatusCode,
                (await otgovor.ProblemAsync())?.Code,
                otgovor.Headers.RetryAfter is not null);
        }

        return new Otkaz(Tavan, HttpStatusCode.Unauthorized, null, false);
    }

    /// <summary>Колко заявки минават, преди да дойде отказ.</summary>
    private static async Task<int> KolkoMinavatAsync(Func<Task<HttpResponseMessage>> zayavka)
    {
        for (var opit = 1; opit <= Tavan; opit++)
        {
            using var otgovor = await zayavka();

            if (otgovor.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return opit - 1;
            }
        }

        return Tavan;
    }

    private static Task<HttpResponseMessage> VhodAsync(
        HttpClient klient,
        string adres,
        string imeyl,
        string parola = "Greshna-Parola-999") =>
        IzpratiAsync(klient, adres, "/api/auth/login", new { email = imeyl, password = parola });

    private static Task<HttpResponseMessage> ZabravenaAsync(HttpClient klient, string adres) =>
        IzpratiAsync(klient, adres, "/api/auth/forgot-password", new { email = "nyama@pero.bg" });

    private static Task<HttpResponseMessage> NulirayAsync(HttpClient klient, string adres) =>
        IzpratiAsync(klient, adres, "/api/auth/reset-password", new
        {
            email = "nyama@pero.bg",
            token = "ne-e-token",
            password = "Nyakakva-Parola-1",
        });

    private static async Task<HttpResponseMessage> IzpratiAsync(
        HttpClient klient,
        string adres,
        string pat,
        object tyalo)
    {
        using var zayavka = new HttpRequestMessage(HttpMethod.Post, pat);

        // Адресът идва от заглавка, защото TestServer няма сокет и не задава
        // адрес на връзката. Приложението я чете единствено в „Testing“.
        zayavka.Headers.Add(RateLimits.TestIpHeader, adres);
        zayavka.Content = JsonContent.Create(tyalo);

        return await klient.SendAsync(zayavka);
    }
}
