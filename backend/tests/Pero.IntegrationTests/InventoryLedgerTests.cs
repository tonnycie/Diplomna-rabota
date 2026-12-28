using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Pero.Domain.Stock;
using Pero.Infrastructure.Persistence.Seed;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Р206: `Stock` се сменя на едно място и винаги с ред в книгата. Тук е
/// раждането, смяната през варианта и изтриването.
/// </summary>
[Collection(ApiCollection.Ime)]
public class InventoryLedgerTests
{
    private readonly PeroApiFactory _fabrika;

    public InventoryLedgerTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Раждането: сборът на книгата е равен на Stock ------------------------

    [Fact]
    public async Task Nov_produkt_zapochva_s_nachalna_nalichnost()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);

        Assert.Equal(["Initial +10"], await scena.KnigataAsync(produkt.Variant));

        // Началното движение казва и кой го е въвел.
        Assert.Equal(PeroApiFactory.AdminImeyl, await _fabrika.VBazataAsync(baza =>
            baza.StockMovements
                .Where(red => red.ProductVariantId == produkt.Variant)
                .Select(red => red.UserEmail)
                .SingleAsync()));

        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    [Fact]
    public async Task Bez_broyki_nyama_red()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(0);

        Assert.Empty(await scena.KnigataAsync(produkt.Variant));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    [Fact]
    public async Task Matricata_noviyat_variant_i_kopieto_zapochvat_s_nachalo()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(6);
        var (os, stoynosti) = await OsAsync(scena.Admin, "invl1");

        // Матрицата дава на всеки вариант бройките на празния (Д49) и го маха.
        await GenerirayAsync(scena.Admin, produkt.Id, os, stoynosti[..2]);

        // Нов вариант, добавен поотделно.
        await scena.Admin.SazdayAsync<VariantTyalo>(
            $"/api/products/{produkt.Id}/variants",
            new
            {
                price = 60m,
                stock = 9,
                isActive = true,
                axes = new[] { new { attributeId = os, attributeValueId = stoynosti[2] } },
            });

        // Копие на продукт с няколко варианта взима и бройките им (Д48).
        var kopie = await scena.Admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                SkladScena.Osnova, "Копие invl1", "invl1-kopie", kopieOt: produkt.Id));

        foreach (var id in new[] { produkt.Id, kopie.Id })
        {
            var varianti = await VariantiteAsync(scena.Admin, id);

            Assert.Equal([6, 6, 9], varianti.Select(red => red.Stock));

            foreach (var variant in varianti)
            {
                Assert.Equal([$"Initial +{variant.Stock}"], await scena.KnigataAsync(variant.Id));
            }

            await _fabrika.SkladatENaredAsync([.. varianti.Select(red => red.Id)]);
        }
    }

    /// <summary>
    /// Своя база: демо каталогът е петдесет продукта и би разместил броячите на
    /// каталожните тестове.
    /// </summary>
    [Fact]
    public async Task Demo_katalogat_zapochva_s_nachalo()
    {
        await using var baza = MigrationM0021Tests.NovaBaza("PeroDb_Test_Demo");

        await baza.Database.EnsureDeletedAsync();

        try
        {
            await baza.Database.MigrateAsync();
            await DemoKatalogSeeder.SeedAsync(baza, NullLogger.Instance);

            Assert.True(await baza.ProductVariants.SumAsync(red => red.Stock) > 0);
            Assert.Equal(SkladProverki.VsichkoENared, await SkladProverki.ProveriAsync(baza));
        }
        finally
        {
            await baza.Database.EnsureDeletedAsync();
        }
    }

    // --- Без следене ----------------------------------------------------------

    /// <summary>
    /// Копието и матрицата взимат следенето и статуса, но не и старото число:
    /// без следене то не значи нищо, а включеното после следене го изисква.
    /// </summary>
    [Fact]
    public async Task Kopieto_i_matricata_prenasyat_sledeneto_bez_starite_broyki()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(28);

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);
        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == produkt.Variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.Gtin, "3501179480541")
                .SetProperty(x => x.Mpn, "1904823")
                .SetProperty(x => x.ExpectedOn, new DateOnly(2027, 1, 15))));

        var kopie = await scena.Admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                SkladScena.Osnova, "Копие invl2", "invl2-kopie", nalichnost: 28, kopieOt: produkt.Id));

        var (os, stoynosti) = await OsAsync(scena.Admin, "invl2");

        await GenerirayAsync(scena.Admin, produkt.Id, os, stoynosti[..2]);

        var novi = await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .AsNoTracking()
            .Where(red => red.ProductId == kopie.Id || red.ProductId == produkt.Id)
            .ToListAsync());

        Assert.Equal(3, novi.Count);
        Assert.All(novi, variant =>
        {
            Assert.False(variant.TrackStock);
            Assert.Equal(StockStatus.InStock, variant.StockStatus);
            Assert.Equal(0, variant.Stock);
            Assert.Null(variant.Gtin);
            Assert.Null(variant.Mpn);
            Assert.Null(variant.ExpectedOn);
        });
        await _fabrika.SkladatENaredAsync([.. novi.Select(red => red.Id)]);
    }

    /// <summary>
    /// EF приема първата стойност на изброимото за „не е зададено“. Нов вариант
    /// трябва да се прочете точно какъвто е записан.
    /// </summary>
    [Fact]
    public async Task Novite_poleta_se_chetat_kakvito_sa_zapisani()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(1);
        var id = Guid.CreateVersion7();

        await _fabrika.VBazataAsync(baza =>
        {
            baza.ProductVariants.Add(new Domain.Catalog.ProductVariant
            {
                Id = id,
                ProductId = produkt.Id,
                AxisKey = "nov",
                TrackStock = false,
                StockStatus = StockStatus.InStock,
            });

            return baza.SaveChangesAsync();
        });

        var prochetan = await _fabrika.VBazataAsync(baza =>
            baza.ProductVariants.AsNoTracking().SingleAsync(red => red.Id == id));

        Assert.False(prochetan.TrackStock);
        Assert.Equal(StockStatus.InStock, prochetan.StockStatus);
    }

    // --- PUT /api/variants/{id} (Д3) ------------------------------------------

    [Fact]
    public async Task Smenenoto_chislo_na_varianta_e_korekciya()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);

        await ZapishiVariantAsync(scena.Admin, produkt, 10);

        Assert.Equal(["Initial +10"], await scena.KnigataAsync(produkt.Variant));

        var zapisan = await ZapishiVariantAsync(scena.Admin, produkt, 4);

        Assert.Equal(4, zapisan.Stock);
        Assert.Equal(["Initial +10", "Adjustment -6"], await scena.KnigataAsync(produkt.Variant));
        Assert.Equal("Сменено с варианта", await _fabrika.VBazataAsync(baza => baza.StockMovements
            .Where(red => red.ProductVariantId == produkt.Variant && red.Kind == "Adjustment")
            .Select(red => red.Reason)
            .SingleAsync()));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    [Fact]
    public async Task Bez_sledene_chisloto_na_varianta_se_prenebregva()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);

        var zapisan = await ZapishiVariantAsync(scena.Admin, produkt, 4);

        // Старото число остава в базата и не излиза навън.
        Assert.Equal(0, zapisan.Stock);
        Assert.Equal(10, await scena.StockAsync(produkt.Variant));
        Assert.Equal(["Initial +10"], await scena.KnigataAsync(produkt.Variant));
    }

    /// <summary>Отказан запис не оставя и движението: двете са в една транзакция.</summary>
    [Fact]
    public async Task Zaet_kod_ne_ostavya_i_dvizhenie()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);
        var drug = await scena.ProduktAsync(1);

        using var otgovor = await scena.Admin.PutAsJsonAsync(
            $"/api/variants/{produkt.Variant}",
            new { sku = drug.Sku, price = 60m, stock = 3, isActive = true });

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal(10, await scena.StockAsync(produkt.Variant));
        Assert.Equal(["Initial +10"], await scena.KnigataAsync(produkt.Variant));
    }

    // --- Изтриването ------------------------------------------------------------

    /// <summary>`Initial` не е история: продукт само с нея изчезва цял.</summary>
    [Fact]
    public async Task Produkt_samo_s_nachalo_se_iztriva_okonchatelno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);

        await scena.Admin.PremestiVKoshchetoAsync(produkt.Id);

        Assert.True(await IztriyAsync(scena.Admin, produkt.Id));
        Assert.Empty(await scena.KnigataAsync(produkt.Variant));
    }

    [Fact]
    public async Task Produkt_s_drugo_dvizhenie_ostava_izcherpan()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10);

        await ZapishiVariantAsync(scena.Admin, produkt, 9);
        await scena.Admin.PremestiVKoshchetoAsync(produkt.Id);

        Assert.False(await IztriyAsync(scena.Admin, produkt.Id));
        Assert.Equal(["Initial +10", "Adjustment -1"], await scena.KnigataAsync(produkt.Variant));
    }

    /// <summary>Д27: вариант с движения се отказва с обяснение, вместо да пада с 500.</summary>
    [Fact]
    public async Task Variant_se_trie_samo_bez_dvizheniya()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);
        var (os, stoynosti) = await OsAsync(scena.Admin, "invl3");

        await GenerirayAsync(scena.Admin, produkt.Id, os, stoynosti[..2]);

        var varianti = await VariantiteAsync(scena.Admin, produkt.Id);

        await ZapishiVariantAsync(
            scena.Admin, new SkladProdukt(produkt.Id, varianti[0].Id, produkt.Slug, "INVL3-1"), 3);

        using var sDvizhenie = await scena.Admin.DeleteAsync($"/api/variants/{varianti[0].Id}");

        Assert.Equal(HttpStatusCode.Conflict, sDvizhenie.StatusCode);

        var otkaz = (await sDvizhenie.ProblemAsync())!;

        Assert.Equal("product_variant.has_history", otkaz.Code);
        Assert.Equal(
            "Вариантът има движения в склада. Изключи го, вместо да го триеш.", otkaz.Title);

        using var samoNachalo = await scena.Admin.DeleteAsync($"/api/variants/{varianti[1].Id}");

        Assert.Equal(HttpStatusCode.NoContent, samoNachalo.StatusCode);
        Assert.Equal(varianti[0].Id, Assert.Single(await VariantiteAsync(scena.Admin, produkt.Id)).Id);
    }

    /// <summary>
    /// Матрицата маха празния вариант. Ако той има история, целият пуск се
    /// отказва: половин матрица до стар вариант без ос е продукт, който се
    /// продава под две имена.
    /// </summary>
    [Fact]
    public async Task Matricata_ne_maha_prazen_variant_s_istoriya()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);
        var (os, stoynosti) = await OsAsync(scena.Admin, "invl4");

        await ZapishiVariantAsync(scena.Admin, produkt, 4);

        using var otgovor = await MatricaAsync(scena.Admin, produkt.Id, os, stoynosti[..2]);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("product_variant.has_history", (await otgovor.ProblemAsync())!.Code);
        Assert.Equal(
            produkt.Variant, Assert.Single(await VariantiteAsync(scena.Admin, produkt.Id)).Id);
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    // --- Помощници --------------------------------------------------------------

    private static Task<VariantTyalo> ZapishiVariantAsync(
        HttpClient klient, SkladProdukt produkt, int nalichnost) =>
        klient.ZapishiAsync<VariantTyalo>(
            $"/api/variants/{produkt.Variant}",
            new { sku = produkt.Sku, price = 60m, stock = nalichnost, isActive = true });

    private static async Task<VariantTyalo[]> VariantiteAsync(HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<VariantTyalo[]>($"/api/products/{produkt}/variants"))!;

    private static async Task<bool> IztriyAsync(HttpClient klient, Guid produkt)
    {
        using var otgovor = await klient.DeleteAsync($"/api/products/{produkt}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<Iztrit>())!.Deleted;
    }

    private static async Task<(Guid Os, Guid[] Stoynosti)> OsAsync(HttpClient klient, string slug)
    {
        var atribut = await klient.SazdayAsync<AtributDetailTyalo>("/api/attributes", new
        {
            name = $"Ос {slug}",
            slug,
            inputKind = "Select",
            isVariantAxis = true,
            isFilterable = true,
            helpText = "Какво значи това свойство за купувача.",
        });

        var stoynosti = new Guid[3];

        for (var nomer = 0; nomer < stoynosti.Length; nomer++)
        {
            stoynosti[nomer] = (await klient.SazdayAsync<StoynostTyalo>(
                $"/api/attributes/{atribut.Id}/values",
                new { name = $"Стойност {slug} {nomer}", slug = $"{slug}-{nomer}" })).Id;
        }

        return (atribut.Id, stoynosti);
    }

    private static Task<HttpResponseMessage> MatricaAsync(
        HttpClient klient, Guid produkt, Guid os, Guid[] stoynosti) =>
        klient.PostAsJsonAsync(
            $"/api/products/{produkt}/variants/generate",
            new { axes = new[] { new { attributeId = os, valueIds = stoynosti } } });

    private static async Task GenerirayAsync(
        HttpClient klient, Guid produkt, Guid os, Guid[] stoynosti)
    {
        using var otgovor = await MatricaAsync(klient, produkt, os, stoynosti);

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());
    }

    private sealed record Iztrit(bool Deleted);
}
