using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Пътят на описанието: от редактора, през базата, до магазина (Р196, Р197).
/// Самото чистене има единични тестове ред по ред; тук се пази, че нищо по пътя
/// не добавя и не маха.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductDescriptionTests
{
    /// <summary>
    /// Всяко действие от лентата на редактора, накуп. Краткото описание е със същия
    /// редактор и минава със същия текст (Р198).
    /// </summary>
    internal const string OtRedaktora =
        "<p>Едно <strong>две</strong> <em>три</em> <del>четири</del> "
        + "<span style=\"color: #6b2f38;\">пет</span></p>"
        + "<p><a href=\"https://pero.bg/x\">навън</a> и <a href=\"/marka/pero\">у нас</a></p>"
        + "<h1>Първо</h1><h2>Второ</h2><h3>Трето</h3><h4>Четвърто</h4><h5>Пето</h5><h6>Шесто</h6>"
        + "<p style=\"text-align: left;\">ляво</p><p style=\"text-align: right;\">дясно</p>"
        + "<p style=\"padding-left: 40px;\">отстъп</p><p style=\"padding-left: 160px;\">четири</p>"
        + "<h2 style=\"text-align: center; padding-left: 80px;\">двете</h2>"
        + "<ul><li><p>точка</p><ul><li><p>вложена</p></li></ul></li></ul>"
        + "<ol><li><p>номер</p></li></ol>"
        + "<blockquote><p>цитат</p></blockquote><p></p>"
        + "<p>ред<br>нов ред</p><hr><!--more--><p>след маркера</p>";

    internal static readonly string VBazata = OtRedaktora
        .Replace("/x\">", "/x\" rel=\"nofollow noopener\">", StringComparison.Ordinal)
        .Replace("<br>", "<br />", StringComparison.Ordinal)
        .Replace("<hr>", "<hr />", StringComparison.Ordinal);

    private readonly PeroApiFactory _fabrika;

    public ProductDescriptionTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Vsichko_ot_redaktora_se_zapisva_i_se_chete()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(klient, "op1", OtRedaktora);

        Assert.Equal(VBazata, produkt.Description);

        // Вторият запис праща прочетеното: така прави „Обновяване“, когато е
        // сменено само името (Р199).
        var pak = await klient.ZapishiAsync<ProduktDetailTyalo>(
            $"/api/products/{produkt.Id}", Tyalo(produkt, produkt.Description));

        Assert.Equal(VBazata, pak.Description);
        Assert.Equal(VBazata, (await klient.ProchetiProduktaAsync(produkt.Id)).Description);
    }

    [Theory]
    [InlineData("op2", "<p></p>")]
    [InlineData("op3", "<p>&nbsp;</p><hr><!--more--><ul><li><p></p></li></ul>")]
    public async Task Opisanie_bez_vidim_tekst_ne_stiga_za_publikuvane(string prefiks, string opisanie)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var produkt = await SazdayAsync(klient, prefiks, opisanie);

        Assert.Contains(produkt.PublishGaps, lipsa => lipsa.Field == "description");

        using var otkaz = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
    }

    [Fact]
    public async Task Magazinat_poluchava_teksta_razdelen_na_dve()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await SazdayAsync(klient, "op4", "<p>видимо</p><!--more--><p>скрито</p>");
        await SazdayAsync(klient, "op5", "<p>видимо</p><!--more-->");

        var razdeleno = await StranicaAsync(klient, "op4");
        var tsyalo = await StranicaAsync(klient, "op5");

        Assert.Equal("<p>видимо</p>", razdeleno.Description);
        Assert.Equal("<p>скрито</p>", razdeleno.DescriptionMore);
        Assert.Equal("<p>видимо</p>", tsyalo.Description);
        Assert.Null(tsyalo.DescriptionMore);
    }

    /// <summary>
    /// Търсачката и посетителят без JavaScript четат целия текст: бутон, който
    /// не работи, би скрил половината завинаги.
    /// </summary>
    [Fact]
    public async Task Bez_javascript_se_chete_i_tekstat_sled_markera()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await SazdayAsync(klient, "op6", OtRedaktora);

        var html = await klient.GetStringAsync("/produkt/op6-opisanie");

        Assert.Contains("<h1>Първо</h1><h2>Второ</h2>", html, StringComparison.Ordinal);
        Assert.Contains("<p>след маркера</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<!--more-->", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Praznoto_opisanie_nyama_zaglavie_v_magazina()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await SazdayAsync(klient, "op7", "<p></p>");

        Assert.Equal(string.Empty, (await StranicaAsync(klient, "op7")).Description);
        Assert.DoesNotContain(
            "aria-label=\"Описание\"",
            await klient.GetStringAsync("/produkt/op7-opisanie"),
            StringComparison.Ordinal);
    }

    // --- Помощници ------------------------------------------------------

    private static async Task<ProduktDetailTyalo> SazdayAsync(
        HttpClient klient,
        string prefiks,
        string opisanie)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return await klient.SazdayAsync<ProduktDetailTyalo>("/api/products", new
        {
            name = $"Описание {prefiks}",
            slug = $"{prefiks}-opisanie",
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            shortDescription = "Кратко описание.",
            description = opisanie,
        });
    }

    private static object Tyalo(ProduktDetailTyalo produkt, string opisanie) => new
    {
        name = produkt.Name,
        kind = produkt.Kind,
        categoryId = produkt.CategoryId,
        brandId = produkt.BrandId,
        shortDescription = produkt.ShortDescription,
        description = opisanie,
    };

    private static async Task<VitrinaProduktTyalo> StranicaAsync(HttpClient klient, string prefiks) =>
        (await klient.GetFromJsonAsync<VitrinaProduktTyalo>(
            $"/api/catalog/product/{prefiks}-opisanie"))!;
}
