using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Seo;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Редицата „Вариации“ на продуктовата страница и в SEO изгледа (Р221, Р223):
/// секцията `VariantLinks`, членовете по общия ред, текущият отбелязан, само
/// публикуваните; братята не се повтарят в алтернативите (И8); роботът вижда
/// същите връзки (И9).
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductPageVariationsTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductPageVariationsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>
    /// Страницата на член носи секцията и редицата: членовете по `SortOrder`,
    /// текущият е в редицата и е отбелязан, кликът е връзка към ДРУГАТА
    /// страница, миниатюрата е главната снимка.
    /// </summary>
    [Fact]
    public async Task Stranicata_nosi_redicata_v_obshtiya_red()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await PublikuvaniAsync(klient, "vp1");

        await klient.ZapishiAsync<VariaciiTyalo>(
            $"/api/products/{a.Id}/variations",
            new { memberIds = new[] { c.Id, a.Id, b.Id } });

        var stranica = await StranicaAsync(klient, a.Slug);

        Assert.Contains("VariantLinks", stranica.Sections);

        var redica = stranica.Variations!;

        Assert.Equal([c.Id, a.Id, b.Id], redica.Select(vrazka => vrazka.ProductId));
        Assert.Equal([false, true, false], redica.Select(vrazka => vrazka.Selected));
        Assert.Equal(PublicPaths.Product(b.Slug), redica[2].Url);
        Assert.Equal(b.Name, redica[2].Name);

        // Миниатюрата е главната снимка на члена (сложена при публикуването).
        Assert.All(redica, vrazka => Assert.NotNull(vrazka.ThumbMediaAssetId));

        // Същият ред и от страницата на другия член: редът е на групата.
        var otC = await StranicaAsync(klient, c.Slug);

        Assert.Equal([c.Id, a.Id, b.Id], otC.Variations!.Select(vrazka => vrazka.ProductId));
        Assert.Equal([true, false, false], otC.Variations!.Select(vrazka => vrazka.Selected));
    }

    /// <summary>
    /// Непубликуваният член (чернова или кошче) не се показва, но не пада от
    /// групата; остане ли един публикуван, секцията я няма (редица от едно
    /// кръгче не предлага нищо).
    /// </summary>
    [Fact]
    public async Task Samo_publikuvanite_chlenove_se_pokazvat()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await PublikuvaniAsync(klient, "vp2", publikuvayC: false);

        await klient.ZapishiAsync<VariaciiTyalo>(
            $"/api/products/{a.Id}/variations",
            new { memberIds = new[] { a.Id, b.Id, c.Id } });

        // В — чернова: редицата е от двамата публикувани.
        var stranica = await StranicaAsync(klient, a.Slug);

        Assert.Contains("VariantLinks", stranica.Sections);
        Assert.Equal([a.Id, b.Id], stranica.Variations!.Select(vrazka => vrazka.ProductId));

        // Б в кошчето: остава само А — секцията изчезва, членството не.
        await klient.PremestiVKoshchetoAsync(b.Id);

        var sled = await StranicaAsync(klient, a.Slug);

        Assert.DoesNotContain("VariantLinks", sled.Sections);
        Assert.Equal(3, await _fabrika.VBazataAsync(baza =>
            baza.VariantGroupMembers.CountAsync(chlen =>
                chlen.ProductId == a.Id
                || chlen.ProductId == b.Id
                || chlen.ProductId == c.Id)));
    }

    /// <summary>
    /// Братята от групата не се появяват в „Други от същата категория“ (И8):
    /// един продукт не стои на страницата два пъти. Външен продукт от същата
    /// категория си остава там.
    /// </summary>
    [Fact]
    public async Task Bratyata_ne_sa_v_alternativite()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await PublikuvaniAsync(klient, "vp3");
        var osnova = await klient.OsnovaAsync("vp3v");
        var vanshen = await VariationsTests.RazcvetkaAsync(
            klient, osnova, "Външен vp3v", "vp3v-vanshen", "vp3v-SKU-V");

        // Външният е в СЪЩАТА категория като групата.
        await _fabrika.VBazataAsync(async baza =>
        {
            var moy = await baza.Products.FirstAsync(red => red.Id == a.Id);
            var chuzhd = await baza.Products.FirstAsync(red => red.Id == vanshen.Id);

            chuzhd.CategoryId = moy.CategoryId;

            return await baza.SaveChangesAsync();
        });
        await _fabrika.PublikuvayAsync(klient, vanshen.Id);

        await klient.ZapishiAsync<VariaciiTyalo>(
            $"/api/products/{a.Id}/variations",
            new { memberIds = new[] { a.Id, b.Id } });

        var stranica = await StranicaAsync(klient, a.Slug);
        var alternativi = stranica.Alternatives.Select(karta => karta.Id).ToList();

        Assert.Contains(vanshen.Id, alternativi);
        Assert.DoesNotContain(b.Id, alternativi);
        Assert.DoesNotContain(a.Id, alternativi);
    }

    /// <summary>Продукт без група: нищо ново в отговора.</summary>
    [Fact]
    public async Task Bez_grupa_nishto_novo_v_otgovora()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await PublikuvaniAsync(klient, "vp4", publikuvayC: false);

        var stranica = await StranicaAsync(klient, a.Slug);

        Assert.DoesNotContain("VariantLinks", stranica.Sections);
        Assert.Empty(stranica.Variations!);
    }

    /// <summary>
    /// SEO изгледът носи СЪЩИТЕ връзки към братята (И9): те са вътрешни
    /// връзки и са смисълът на цялата задача — SEO на всяка разцветка.
    /// Текущият е текст с `aria-current="page"`, не връзка към себе си.
    /// </summary>
    [Fact]
    public async Task Seo_izgledat_nosi_vrazkite_kam_bratyata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await PublikuvaniAsync(klient, "vp5");

        await klient.ZapishiAsync<VariaciiTyalo>(
            $"/api/products/{a.Id}/variations",
            new { memberIds = new[] { a.Id, b.Id, c.Id } });

        var (kod, html) = await HtmlAsync(klient, PublicPaths.Product(a.Slug));

        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.Contains("aria-label=\"Вариации\"", html);
        Assert.Contains($"href=\"{PublicPaths.Product(b.Slug)}\"", html);
        Assert.Contains($"href=\"{PublicPaths.Product(c.Slug)}\"", html);
        Assert.Contains("aria-current=\"page\"", html);

        // Текущият не е връзка към себе си.
        Assert.DoesNotContain($"href=\"{PublicPaths.Product(a.Slug)}\"", html);
    }

    // --- Помощници ----------------------------------------------------------

    /// <summary>Три продукта от една категория; първите два винаги публикувани.</summary>
    private async Task<(ProduktDetailTyalo A, ProduktDetailTyalo B, ProduktDetailTyalo C)>
        PublikuvaniAsync(HttpClient klient, string prefiks, bool publikuvayC = true)
    {
        // Със SKU: публикуването иска артикулен номер на всеки вариант (Р42).
        // През `RazcvetkaAsync`: без „Писалка“ в краткото описание, за да не
        // пълни резултатите на чуждата сцена на търсенето.
        var osnova = await klient.OsnovaAsync(prefiks);
        var a = await VariationsTests.RazcvetkaAsync(
            klient, osnova, $"А {prefiks}", $"{prefiks}-a", $"{prefiks}-SKU-A");
        var b = await VariationsTests.RazcvetkaAsync(
            klient, osnova, $"Б {prefiks}", $"{prefiks}-b", $"{prefiks}-SKU-B");
        var c = await VariationsTests.RazcvetkaAsync(
            klient, osnova, $"В {prefiks}", $"{prefiks}-c", $"{prefiks}-SKU-C");

        await _fabrika.PublikuvayAsync(klient, a.Id);
        await _fabrika.PublikuvayAsync(klient, b.Id);

        if (publikuvayC)
        {
            await _fabrika.PublikuvayAsync(klient, c.Id);
        }

        return (a, b, c);
    }

    private static async Task<VitrinaProduktTyalo> StranicaAsync(HttpClient klient, string slug)
    {
        using var otgovor = await klient.GetAsync($"/api/catalog/product/{slug}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<VitrinaProduktTyalo>())!;
    }

    private static async Task<(HttpStatusCode Kod, string Tyalo)> HtmlAsync(
        HttpClient klient,
        string pat)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, pat);
        using var otgovor = await klient.SendAsync(zayavka);

        return (otgovor.StatusCode, await otgovor.Content.ReadAsStringAsync());
    }
}
