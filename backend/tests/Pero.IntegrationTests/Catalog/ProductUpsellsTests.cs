using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// „От по-висок клас“ на продуктовата страница (Р212): само публикуваното, в
/// записания ред, и без да се повтаря в „Други от същата категория“. Проверява се и
/// HTML-ът на сървъра: той и React показват едно (Р67).
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductUpsellsTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductUpsellsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Sekciyata_nosi_samo_publikuvanite_v_zapisaniya_red()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("uv1");
        var moyat = await PublikuvanAsync(klient, osnova, "uv1-moyat");
        var a = await PublikuvanAsync(klient, osnova, "uv1-a");
        var b = await PublikuvanAsync(klient, osnova, "uv1-b");
        var chernova = await klient.ProduktAsync(osnova, "Чернова uv1", "uv1-chernova", "UV1-CHERNOVA");

        // Без връзки няма и секция.
        Assert.DoesNotContain("Upsells", (await StranicaAsync(moyat.Slug)).Sections);

        await VrazkiAsync(klient, moyat.Id, [b.Id, chernova.Id, a.Id]);

        var stranica = await StranicaAsync(moyat.Slug);

        Assert.Contains("Upsells", stranica.Sections);
        Assert.Equal([b.Slug, a.Slug], stranica.Upsells.Select(karta => karta.Slug));

        // Скритият излиза от секцията, макар че връзката му остава.
        using (var skrivane = await klient.PostAsync($"/api/products/{b.Id}/unpublish", null))
        {
            skrivane.EnsureSuccessStatusCode();
        }

        Assert.Equal([a.Slug], (await StranicaAsync(moyat.Slug)).Upsells.Select(karta => karta.Slug));

        // Остане ли само черновата, няма и заглавие.
        await VrazkiAsync(klient, moyat.Id, [chernova.Id]);

        var prazna = await StranicaAsync(moyat.Slug);

        Assert.Empty(prazna.Upsells);
        Assert.DoesNotContain("Upsells", prazna.Sections);
        Assert.DoesNotContain("От по-висок клас", await HtmlAsync(moyat.Slug), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Alternativite_ne_go_povtaryat()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("uv2");
        var moyat = await PublikuvanAsync(klient, osnova, "uv2-moyat");
        var a = await PublikuvanAsync(klient, osnova, "uv2-a");
        var b = await PublikuvanAsync(klient, osnova, "uv2-b");
        var skrit = await PublikuvanAsync(klient, osnova, "uv2-c");

        Assert.Equal(3, (await StranicaAsync(moyat.Slug)).Alternatives.Length);

        await VrazkiAsync(klient, moyat.Id, [a.Id]);

        var stranica = await StranicaAsync(moyat.Slug);

        Assert.Equal([a.Slug], stranica.Upsells.Select(karta => karta.Slug));
        Assert.Equal(
            [b.Slug, skrit.Slug], stranica.Alternatives.Select(karta => karta.Slug).Order());

        // Всички от категорията са горе: долната секция отпада цялата.
        await VrazkiAsync(klient, moyat.Id, [a.Id, b.Id, skrit.Id]);

        Assert.DoesNotContain("Alternatives", (await StranicaAsync(moyat.Slug)).Sections);
    }

    /// <summary>
    /// Допълващият е за количката. На страницата той не се показва и не маха нищо от
    /// алтернативите.
    /// </summary>
    [Fact]
    public async Task Dopalvashtiyat_ne_e_na_stranicata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("uv3");
        var moyat = await PublikuvanAsync(klient, osnova, "uv3-moyat");
        var a = await PublikuvanAsync(klient, osnova, "uv3-a");

        await VrazkiAsync(klient, moyat.Id, [], [a.Id]);

        var stranica = await StranicaAsync(moyat.Slug);

        Assert.Empty(stranica.Upsells);
        Assert.Equal([a.Slug], stranica.Alternatives.Select(karta => karta.Slug));
    }

    [Fact]
    public async Task Html_at_na_servara_go_pokazva_pred_drugite_ot_kategoriyata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("uv4");
        var moyat = await PublikuvanAsync(klient, osnova, "uv4-moyat");
        var a = await PublikuvanAsync(klient, osnova, "uv4-a");

        await PublikuvanAsync(klient, osnova, "uv4-b");
        await VrazkiAsync(klient, moyat.Id, [a.Id]);

        var html = await HtmlAsync(moyat.Slug);
        var poVisok = html.IndexOf("От по-висок клас", StringComparison.Ordinal);
        var drugi = html.IndexOf("Други от същата категория", StringComparison.Ordinal);

        Assert.True(poVisok > 0 && drugi > poVisok, $"по-висок {poVisok}, други {drugi}");
        Assert.Contains($"/produkt/{a.Slug}", html[poVisok..drugi], StringComparison.Ordinal);
    }

    // --- Помощници ----------------------------------------------------------

    private async Task<ProduktDetailTyalo> PublikuvanAsync(
        HttpClient klient, ProduktOsnova osnova, string slug)
    {
        var produkt = await klient.ProduktAsync(
            osnova, $"Продукт {slug}", slug, slug.ToUpperInvariant());

        await _fabrika.PublikuvayAsync(klient, produkt.Id);

        return produkt;
    }

    private static Task<VrazkiTyalo> VrazkiAsync(
        HttpClient klient, Guid produkt, Guid[] upsells, Guid[]? complements = null) =>
        klient.ZapishiAsync<VrazkiTyalo>(
            $"/api/products/{produkt}/links", new { upsells, complements = complements ?? [] });

    private async Task<VitrinaProduktTyalo> StranicaAsync(string slug) =>
        (await (await _fabrika.KlientAsync())
            .GetFromJsonAsync<VitrinaProduktTyalo>($"/api/catalog/product/{slug}"))!;

    private async Task<string> HtmlAsync(string slug) =>
        System.Net.WebUtility.HtmlDecode(
            await (await _fabrika.KlientAsync()).GetStringAsync($"/produkt/{slug}"));
}
