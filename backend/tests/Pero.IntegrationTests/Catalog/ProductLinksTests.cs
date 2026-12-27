using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// „От по-висок клас“ и „Допълващи продукти“ (Р212): `GET` и `PUT
/// /api/products/{id}/links`.
///
/// Предметът са данните: записаното е точно пратеното, в неговия ред, без двойни и
/// без осиротели редове, през целия живот на продукта: запис, корекция, копиране,
/// кошче и изтриване.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductLinksTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductLinksTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Записът ------------------------------------------------------------

    [Fact]
    public async Task Dvata_spisaka_se_zapisvat_i_chetat_v_svoya_red()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, c) = await ChetiriAsync(klient, "lk1");

        var zapisani = await ZapishiAsync(klient, moyat.Id, [b.Id, a.Id], [c.Id]);
        var procheteni = await VrazkiAsync(klient, moyat.Id);

        foreach (var vrazki in new[] { zapisani, procheteni })
        {
            Assert.Equal([b.Id, a.Id], vrazki.Upsells.Select(red => red.Id));
            Assert.Equal([0, 1], vrazki.Upsells.Select(red => red.SortOrder));
            Assert.Equal([c.Id], vrazki.Complements.Select(red => red.Id));
        }

        // Елементът носи каквото редът в панела показва.
        Assert.Equal(
            (b.Name, b.Slug, "Draft", b.BrandName),
            (zapisani.Upsells[0].Name, zapisani.Upsells[0].Slug,
                zapisani.Upsells[0].Status, zapisani.Upsells[0].BrandName));

        // Връзката е в една посока: че А предлага Б, не значи, че Б предлага А.
        var drugata = await VrazkiAsync(klient, b.Id);

        Assert.Empty(drugata.Upsells);
        Assert.Empty(drugata.Complements);
    }

    [Fact]
    public async Task Prenarezhdane_i_mahane_v_edin_spisak_ne_pipa_drugiya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, c) = await ChetiriAsync(klient, "lk2");

        await ZapishiAsync(klient, moyat.Id, [a.Id, b.Id, c.Id], [c.Id, a.Id]);
        await ZapishiAsync(klient, moyat.Id, [c.Id, a.Id], [c.Id, a.Id]);

        var sled = await VrazkiAsync(klient, moyat.Id);

        Assert.Equal([c.Id, a.Id], sled.Upsells.Select(red => red.Id));
        Assert.Equal([0, 1], sled.Upsells.Select(red => red.SortOrder));
        Assert.Equal([c.Id, a.Id], sled.Complements.Select(red => red.Id));
        Assert.Equal(4, await BroyAsync(moyat.Id));

        // Празните списъци махат всичко, включително в базата.
        await ZapishiAsync(klient, moyat.Id, [], []);

        Assert.Equal(0, await BroyAsync(moyat.Id));
    }

    /// <summary>
    /// Двата вида са различни места, не противоречие (Р212). При съвместимостта
    /// същото е отказ, защото там посоката носи смисъла.
    /// </summary>
    [Fact]
    public async Task Edin_produkt_mozhe_da_e_i_v_dvata_spisaka()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, _) = await ChetiriAsync(klient, "lk3");

        await ZapishiAsync(klient, moyat.Id, [a.Id, b.Id], [b.Id, a.Id]);

        var sled = await VrazkiAsync(klient, moyat.Id);

        Assert.Equal([a.Id, b.Id], sled.Upsells.Select(red => red.Id));
        Assert.Equal([b.Id, a.Id], sled.Complements.Select(red => red.Id));

        // Махнат от единия, той остава в другия.
        await ZapishiAsync(klient, moyat.Id, [], [b.Id, a.Id]);

        Assert.Equal([b.Id, a.Id], (await VrazkiAsync(klient, moyat.Id))
            .Complements.Select(red => red.Id));
    }

    /// <summary>
    /// Трите списъка на таба са в две таблици и с две заявки: записът на едната не
    /// бива да пипа другата.
    /// </summary>
    [Fact]
    public async Task Vrazkite_i_savmestimostta_ne_si_prechat()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, c) = await ChetiriAsync(klient, "lk4");
        var savmestimost = $"/api/products/{moyat.Id}/compatibility";

        await klient.ZapishiAsync<SavmestimostTyalo>(
            savmestimost, new { fitsOn = new[] { a.Id }, consumables = new[] { b.Id, c.Id } });
        await ZapishiAsync(klient, moyat.Id, [a.Id], [b.Id]);
        await ZapishiAsync(klient, moyat.Id, [], [c.Id]);

        var sled = (await klient.GetFromJsonAsync<SavmestimostTyalo>(savmestimost))!;

        Assert.Equal([a.Id], sled.FitsOn.Select(red => red.Id));
        Assert.Equal([b.Id, c.Id], sled.Consumables.Select(red => red.Id));

        await klient.ZapishiAsync<SavmestimostTyalo>(
            savmestimost, new { fitsOn = Array.Empty<Guid>(), consumables = Array.Empty<Guid>() });

        Assert.Equal([c.Id], (await VrazkiAsync(klient, moyat.Id)).Complements.Select(red => red.Id));
    }

    // --- Отказите -----------------------------------------------------------

    /// <summary>
    /// Отказите от договора, за всеки от двата списъка. След всеки записаното е
    /// същото: половин приет списък е по-лош от отказан.
    /// </summary>
    [Theory]
    [InlineData("sebe", "product.links_invalid", "Продукт не може да сочи към себе си.")]
    [InlineData("nepoznat", "product.links_invalid", "Един от посочените продукти го няма.")]
    [InlineData("dva-pati", null, "Един и същ продукт е посочен два пъти.")]
    [InlineData("prazno", null, "Празно ид в списъка.")]
    public async Task Otkaz_v_koyto_i_da_e_spisak(string sluchay, string? kod, string tekst)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, _) = await ChetiriAsync(klient, $"lk5-{sluchay}");

        await ZapishiAsync(klient, moyat.Id, [a.Id], [b.Id]);

        Guid[] greshen = sluchay switch
        {
            "sebe" => [b.Id, moyat.Id],
            "nepoznat" => [b.Id, Guid.CreateVersion7()],
            "dva-pati" => [b.Id, a.Id, b.Id],
            _ => [b.Id, Guid.Empty],
        };

        foreach (var (upsells, complements, pole) in new[]
        {
            (greshen, new[] { a.Id }, "Upsells"),
            (new[] { b.Id }, greshen, "Complements"),
        })
        {
            using var otgovor = await klient.PutAsJsonAsync(
                Pat(moyat.Id), new { upsells, complements });
            var problem = (await otgovor.ProblemAsync())!;

            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

            if (kod is not null)
            {
                Assert.Equal((kod, tekst), (problem.Code, problem.Title));
            }
            else
            {
                var greshka = Assert.Single(problem.Errors!);

                Assert.StartsWith(pole, greshka.Key, StringComparison.Ordinal);
                Assert.Equal([tekst], greshka.Value);
            }

            var sled = await VrazkiAsync(klient, moyat.Id);

            Assert.Equal([a.Id], sled.Upsells.Select(red => red.Id));
            Assert.Equal([b.Id], sled.Complements.Select(red => red.Id));
        }
    }

    /// <summary>Пропуснат списък не значи „изчисти го“: иначе половин заявка трие.</summary>
    [Fact]
    public async Task Propusnat_spisak_se_otkazva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, _) = await ChetiriAsync(klient, "lk6");

        await ZapishiAsync(klient, moyat.Id, [a.Id], [b.Id]);

        using var otgovor = await klient.PutAsJsonAsync(
            Pat(moyat.Id), new { upsells = new[] { a.Id } });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal(2, await BroyAsync(moyat.Id));
    }

    [Fact]
    public async Task Nepoznat_produkt_dava_404()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var pat = Pat(Guid.CreateVersion7());

        using var chetene = await klient.GetAsync(pat);
        using var zapis = await klient.PutAsJsonAsync(
            pat, new { upsells = Array.Empty<Guid>(), complements = Array.Empty<Guid>() });

        Assert.Equal(HttpStatusCode.NotFound, chetene.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, zapis.StatusCode);
        Assert.Equal("product.not_found", (await zapis.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_chete_no_ne_pishe()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, _, _) = await ChetiriAsync(admin, "lk7");

        await ZapishiAsync(admin, moyat.Id, [a.Id], []);

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
        var neznaen = await _fabrika.KlientAsync();
        var prazni = new { upsells = Array.Empty<Guid>(), complements = Array.Empty<Guid>() };

        Assert.Equal([a.Id], (await VrazkiAsync(redaktor, moyat.Id)).Upsells.Select(red => red.Id));

        using var otRedaktora = await redaktor.PutAsJsonAsync(Pat(moyat.Id), prazni);
        using var bezVhod = await neznaen.GetAsync(Pat(moyat.Id));

        Assert.Equal(HttpStatusCode.Forbidden, otRedaktora.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, bezVhod.StatusCode);
        Assert.Equal(1, await BroyAsync(moyat.Id));
    }

    // --- Животът на продукта --------------------------------------------------

    /// <summary>
    /// Вторият чужд ключ е без каскада по принуда. Забравено чистене значи, че
    /// продукт, който някой предлага, не може да се изтрие никога.
    /// </summary>
    [Fact]
    public async Task Iztrivaneto_maha_vrazkite_i_ot_dvete_strani()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, c) = await ChetiriAsync(klient, "lk8");

        await ZapishiAsync(klient, moyat.Id, [a.Id], [b.Id]);
        await ZapishiAsync(klient, a.Id, [moyat.Id, c.Id], [moyat.Id]);
        await ZapishiAsync(klient, b.Id, [], [c.Id, moyat.Id]);

        await klient.PremestiVKoshchetoAsync(moyat.Id);

        using var iztrivane = await klient.DeleteAsync($"/api/products/{moyat.Id}");

        Assert.Equal(HttpStatusCode.OK, iztrivane.StatusCode);
        Assert.Equal(0, await _fabrika.VBazataAsync(baza => baza.ProductLinks
            .CountAsync(red => red.ProductId == moyat.Id || red.LinkedProductId == moyat.Id)));

        // Останалите връзки на другите са непокътнати.
        var naA = await VrazkiAsync(klient, a.Id);

        Assert.Equal([c.Id], naA.Upsells.Select(red => red.Id));
        Assert.Empty(naA.Complements);
        Assert.Equal([c.Id], (await VrazkiAsync(klient, b.Id)).Complements.Select(red => red.Id));
    }

    [Fact]
    public async Task Koshcheto_i_vrashtaneto_pazyat_vrazkite()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b, _) = await ChetiriAsync(klient, "lk9");

        await ZapishiAsync(klient, moyat.Id, [a.Id, b.Id], [b.Id]);
        await ZapishiAsync(klient, a.Id, [moyat.Id], []);

        await klient.PremestiVKoshchetoAsync(moyat.Id);

        // В кошчето продуктът още е закачен и редът му казва къде е.
        Assert.Equal("Trashed", Assert.Single((await VrazkiAsync(klient, a.Id)).Upsells).Status);

        using var vrashtane = await klient.PostAsync($"/api/products/{moyat.Id}/restore", null);

        vrashtane.EnsureSuccessStatusCode();

        var sled = await VrazkiAsync(klient, moyat.Id);

        Assert.Equal([a.Id, b.Id], sled.Upsells.Select(red => red.Id));
        Assert.Equal([b.Id], sled.Complements.Select(red => red.Id));
        Assert.Equal([moyat.Id], (await VrazkiAsync(klient, a.Id)).Upsells.Select(red => red.Id));
    }

    /// <summary>
    /// Копието застава на мястото на оригинала в двойката, и в двете посоки, както
    /// при съвместимостта (Р180). Оригиналът остава, какъвто е бил.
    /// </summary>
    [Fact]
    public async Task Kopieto_nosi_vrazkite_v_dvete_posoki_teglo_i_razmeri()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("lk10");
        var moyat = await klient.ProduktAsync(osnova, "Оригинал lk10", "lk10-original");
        var a = await klient.ProduktAsync(osnova, "А lk10", "lk10-a");
        var b = await klient.ProduktAsync(osnova, "Б lk10", "lk10-b");

        await ZapishiAsync(klient, moyat.Id, [b.Id, a.Id], [a.Id]);
        await ZapishiAsync(klient, a.Id, [b.Id, moyat.Id], [moyat.Id]);
        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(variant => variant.ProductId == moyat.Id)
            .ExecuteUpdateAsync(red => red
                .SetProperty(variant => variant.WeightGrams, 27)
                .SetProperty(variant => variant.LengthCm, 16.5m)
                .SetProperty(variant => variant.WidthCm, 7m)
                .SetProperty(variant => variant.HeightCm, 4.1m)));

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, "Копие lk10", "lk10-kopie", kopieOt: moyat.Id));

        foreach (var produkt in new[] { kopie.Id, moyat.Id })
        {
            var negovi = await VrazkiAsync(klient, produkt);

            Assert.Equal([b.Id, a.Id], negovi.Upsells.Select(red => red.Id));
            Assert.Equal([a.Id], negovi.Complements.Select(red => red.Id));
        }

        // Който предлага оригинала, предлага и копието, веднага след него.
        var naA = await VrazkiAsync(klient, a.Id);

        Assert.Equal([b.Id, moyat.Id, kopie.Id], naA.Upsells.Select(red => red.Id));
        Assert.Equal([moyat.Id, kopie.Id], naA.Complements.Select(red => red.Id));

        var izmereno = await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .AsNoTracking()
            .SingleAsync(variant => variant.ProductId == kopie.Id));

        Assert.Equal(
            (27, 16.5m, 7m, 4.1m),
            (izmereno.WeightGrams, izmereno.LengthCm, izmereno.WidthCm, izmereno.HeightCm));
    }

    // --- Помощници ----------------------------------------------------------

    private static string Pat(Guid produkt) => $"/api/products/{produkt}/links";

    private static async Task<(ProduktDetailTyalo Moyat, ProduktDetailTyalo A, ProduktDetailTyalo B, ProduktDetailTyalo C)>
        ChetiriAsync(HttpClient klient, string prefiks)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return (
            await klient.ProduktAsync(osnova, $"Моят {prefiks}", $"{prefiks}-moyat"),
            await klient.ProduktAsync(osnova, $"А {prefiks}", $"{prefiks}-a"),
            await klient.ProduktAsync(osnova, $"Б {prefiks}", $"{prefiks}-b"),
            await klient.ProduktAsync(osnova, $"В {prefiks}", $"{prefiks}-c"));
    }

    private static Task<VrazkiTyalo> ZapishiAsync(
        HttpClient klient, Guid produkt, Guid[] upsells, Guid[] complements) =>
        klient.ZapishiAsync<VrazkiTyalo>(Pat(produkt), new { upsells, complements });

    private static async Task<VrazkiTyalo> VrazkiAsync(HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<VrazkiTyalo>(Pat(produkt)))!;

    private Task<int> BroyAsync(Guid produkt) => _fabrika.VBazataAsync(baza =>
        baza.Set<ProductLink>().CountAsync(red => red.ProductId == produkt));
}
