using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Краткото описание (Р198): HTML със същия списък като описанието, а до него
/// чистият му текст. Всеки, който чете, трябва да взима точното от двете.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductShortDescriptionTests
{
    private const int Tavan = 2000;

    private readonly PeroApiFactory _fabrika;

    public ProductShortDescriptionTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Vsichko_ot_redaktora_se_zapisva_i_se_chete()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(klient, "kr1", ProductDescriptionTests.OtRedaktora);

        Assert.Equal(ProductDescriptionTests.VBazata, produkt.ShortDescription);

        var pak = await klient.ZapishiAsync<ProduktDetailTyalo>(
            $"/api/products/{produkt.Id}", Tyalo(produkt, produkt.ShortDescription));

        Assert.Equal(ProductDescriptionTests.VBazata, pak.ShortDescription);
    }

    /// <summary>
    /// Броят се видимите знаци. С етикетите вътре два еднакви текста биха имали
    /// различен таван според това колко е удебелено.
    /// </summary>
    [Fact]
    public async Task Tavanat_ne_broi_formatiraneto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        var produkt = await SazdayAsync(
            klient,
            "kr2",
            string.Concat(Enumerable.Repeat("<strong>а</strong>", Tavan)));

        Assert.Equal(Tavan, await TekstatAsync(produkt.Id, tekst => tekst.Length));
    }

    [Theory]
    [InlineData("kr3")]
    [InlineData("kr4")]
    public async Task Nad_tavana_se_otkazva_pod_imeto_na_poleto(string prefiks)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(klient, prefiks, "<p>кратко</p>");
        var dalgo = $"<p>{new string('а', Tavan + 1)}</p>";

        // И при създаване, и при промяна: двата валидатора са отделни.
        using var otkaz = prefiks == "kr3"
            ? await klient.PostAsJsonAsync("/api/products", Tyalo(produkt, dalgo, $"{prefiks}-drug"))
            : await klient.PutAsJsonAsync($"/api/products/{produkt.Id}", Tyalo(produkt, dalgo));

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

        using var tyalo = JsonDocument.Parse(await otkaz.Content.ReadAsStringAsync());

        var (pole, greshki) = Assert.Single(
            tyalo.RootElement.GetProperty("errors").EnumerateObject()
                .Select(red => (red.Name, red.Value)));

        Assert.Equal("shortDescription", pole, ignoreCase: true);
        Assert.Equal(
            "Краткото описание е до 2000 знака, без да се брои форматирането.",
            greshki[0].GetString());
    }

    [Fact]
    public async Task Tarseneto_chete_dumite_a_ne_etiketite()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(
            klient, "kr5", "<p>Корпус от <strong>кераМИК</strong>окс &amp; лак</p>", palen: true);

        await _fabrika.PublikuvayAsync(klient, produkt.Id);

        // Удебелената сричка не бива да крие думата, а „strong“ не е дума от текста.
        Assert.Equal([produkt.Id], await NamereniAsync(klient, "керамикокс"));
        Assert.Equal([produkt.Id], await NamereniAsync(klient, "керамикокс & лак"));
        Assert.DoesNotContain(produkt.Id, await NamereniAsync(klient, "strong"));
    }

    [Fact]
    public async Task Razmetkata_za_Google_e_bez_etiketi()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await SazdayAsync(
            klient, "kr6", "<p>Перо <strong>18K</strong></p><!--more--><ul><li>лак</li></ul>");

        var html = await klient.GetStringAsync("/produkt/kr6-kratko");

        // Razor пише плюса в „ld+json“ като знаков код.
        var opisanie = Regex
            .Matches(html, "<script type=\"application/ld[^\"]*\">(.*?)</script>", RegexOptions.Singleline)
            .Select(blok => JsonDocument.Parse(blok.Groups[1].Value).RootElement)
            .Single(blok => blok.GetProperty("@type").ToString() == "Product")
            .GetProperty("description")
            .GetString();

        Assert.Equal("Перо 18K лак", opisanie);
    }

    [Fact]
    public async Task Magazinat_go_poluchava_razdeleno_a_bez_javascript_e_tsyalo()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await SazdayAsync(klient, "kr7", "<p>видимо</p><!--more--><p>скрито</p>");

        var stranica = (await klient.GetFromJsonAsync<VitrinaProduktTyalo>(
            "/api/catalog/product/kr7-kratko"))!;

        Assert.Equal("<p>видимо</p>", stranica.ShortDescription);
        Assert.Equal("<p>скрито</p>", stranica.ShortDescriptionMore);
        Assert.Equal("видимо скрито", stranica.ShortDescriptionText);

        var html = await klient.GetStringAsync("/produkt/kr7-kratko");
        var cena = html.IndexOf("aria-label=\"Цена и наличност\"", StringComparison.Ordinal);
        var kratko = html.IndexOf("aria-label=\"Кратко описание\"", StringComparison.Ordinal);

        Assert.True(cena > 0 && kratko > cena, $"cena {cena}, kratko {kratko}");
        Assert.Contains("<p>видимо</p>", html, StringComparison.Ordinal);
        Assert.Contains("<p>скрито</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Prazniyat_abzats_ne_stiga_za_publikuvane_i_ne_se_pokazva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(klient, "kr8", "<p></p>");

        Assert.Contains(produkt.PublishGaps, lipsa => lipsa.Field == "shortDescription");

        using var otkaz = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
        Assert.DoesNotContain(
            "aria-label=\"Кратко описание\"",
            await klient.GetStringAsync("/produkt/kr8-kratko"),
            StringComparison.Ordinal);
    }

    /// <summary>Двете колони се сменят заедно, но промяната е една.</summary>
    [Fact]
    public async Task Dnevnikat_pishe_promyanata_vednazh()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(klient, "kr9", "<p>преди</p>");

        await klient.ZapishiAsync<ProduktDetailTyalo>(
            $"/api/products/{produkt.Id}", Tyalo(produkt, "<p>след</p>"));

        var red = await klient.RedVDnevnikaAsync(
            produkt.Id, AuditActions.For(Product.AuditType, AuditActions.Updated));

        using var promeni = JsonDocument.Parse(red.Changes!);

        Assert.Equal(
            ["ShortDescription"],
            promeni.RootElement.EnumerateObject().Select(pole => pole.Name));
    }

    // --- Помощници ------------------------------------------------------

    private Task<int> TekstatAsync(Guid produkt, Func<string, int> kakvo) =>
        _fabrika.VBazataAsync(async baza => kakvo(await baza.Database
            .SqlQuery<string>(
                $"SELECT [ShortDescriptionText] AS [Value] FROM [Products] WHERE [Id] = {produkt}")
            .SingleAsync()));

    private static async Task<Guid[]> NamereniAsync(HttpClient klient, string duma) =>
        (await klient.GetFromJsonAsync<KatalogStranicaTyalo>(
            $"/api/catalog/search?q={Uri.EscapeDataString(duma)}"))!
        .Items.Select(karta => karta.Id).ToArray();

    private static async Task<ProduktDetailTyalo> SazdayAsync(
        HttpClient klient,
        string prefiks,
        string kratko,
        bool palen = false)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return await klient.SazdayAsync<ProduktDetailTyalo>("/api/products", new
        {
            name = $"Кратко {prefiks}",
            slug = $"{prefiks}-kratko",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            shortDescription = kratko,
            description = "<p>Описание.</p>",
            manufacturerName = palen ? "Производител" : null,
            manufacturerAddress = palen ? "Адрес" : null,
            euResponsibleName = palen ? "Отговорно лице" : null,
            euResponsibleAddress = palen ? "Адрес" : null,
            sku = palen ? $"{prefiks}-SKU" : null,
            price = 10m,
        });
    }

    private static object Tyalo(ProduktDetailTyalo produkt, string kratko, string? slug = null) => new
    {
        name = produkt.Name,
        slug,
        kind = produkt.Kind,
        categoryId = produkt.CategoryId,
        brandId = produkt.BrandId,
        shortDescription = kratko,
        description = produkt.Description,
    };
}
