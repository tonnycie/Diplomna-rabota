using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Теглото и размерите от „Доставка“ (Р214): `shipping` в `PUT /api/products/{id}` и
/// в отговора му, по правилата на `inventory` (Р208).
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductShippingTests
{
    private const string Teglo = "Теглото е в грамове, цяло число от 1 до 999 999.";

    private const string Razmer =
        "Размерът е в сантиметри, от 0,1 до 999,9, с до един знак след запетаята.";

    private readonly PeroApiFactory _fabrika;

    public ProductShippingTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Chetirite_poleta_se_zapisvat_i_se_chetat()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        Assert.Equal(
            Ochakvano(produkt, "null", "null", "null", "null"),
            (await DetaylAsync(scena, produkt))["shipping"]!.ToJsonString());

        var zapisan = await UspehAsync(scena, produkt, Dostavka(27, 16.5m, 7m, 4.1m));

        Assert.Equal(
            Ochakvano(produkt, "27", "16.5", "7.0", "4.1"), zapisan["shipping"]!.ToJsonString());
        Assert.Equal(
            Ochakvano(produkt, "27", "16.5", "7.0", "4.1"),
            (await DetaylAsync(scena, produkt))["shipping"]!.ToJsonString());

        // Най-отзад в отговора: новите полета не местят старите. След Р229
        // последни са наборите `categoryIds` и `brandIds`, а `shipping`,
        // `hasVariations` и `scheduledFor` стоят точно преди тях.
        Assert.Equal(
            ["shipping", "hasVariations", "scheduledFor", "categoryIds", "brandIds"],
            zapisan.Skip(zapisan.Count - 5).Select(pole => pole.Key));
    }

    /// <summary>
    /// Страница, отворена от сутринта, не бива да върне старото: липсващото и
    /// празното `shipping` значат „не пипай“ (Р199).
    /// </summary>
    [Fact]
    public async Task Bez_shipping_nishto_ne_se_pipa()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        await UspehAsync(scena, produkt, Dostavka(27, 16.5m, 7m, 4.1m));

        var sNull = await UspehAsync(scena, produkt, null, telo => telo["name"] = "Само името");
        var bezNego = await UspehAsync(scena, produkt, null, telo => telo.Remove("shipping"));

        Assert.Equal("Само името", (string)sNull["name"]!);

        foreach (var sled in new[] { sNull, bezNego })
        {
            Assert.Equal(
                Ochakvano(produkt, "27", "16.5", "7.0", "4.1"), sled["shipping"]!.ToJsonString());
        }
    }

    [Fact]
    public async Task Praznoto_pole_se_izchistva_a_drugite_ostavat()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        await UspehAsync(scena, produkt, Dostavka(27, 16.5m, 7m, 4.1m));

        var bezShirina = await UspehAsync(scena, produkt, Dostavka(27, 16.5m, null, 4.1m));

        Assert.Equal(
            Ochakvano(produkt, "27", "16.5", "null", "4.1"), bezShirina["shipping"]!.ToJsonString());

        var prazno = await UspehAsync(scena, produkt, Dostavka(null, null, null, null));

        Assert.Equal(
            Ochakvano(produkt, "null", "null", "null", "null"), prazno["shipping"]!.ToJsonString());
    }

    /// <summary>Границите влизат; останалото от договора е в единичните тестове.</summary>
    [Theory]
    [InlineData("weightGrams", 0, "WeightGrams", Teglo)]
    [InlineData("weightGrams", -2, "WeightGrams", Teglo)]
    [InlineData("weightGrams", 3.5, "WeightGrams", Teglo)]
    [InlineData("weightGrams", 1_000_000, "WeightGrams", Teglo)]
    [InlineData("lengthCm", 0, "LengthCm", Razmer)]
    [InlineData("lengthCm", 16.55, "LengthCm", Razmer)]
    [InlineData("widthCm", 1000, "WidthCm", Razmer)]
    [InlineData("heightCm", -4, "HeightCm", Razmer)]
    public async Task Greshno_chislo_se_otkazva_po_pole(
        string pole, double stoynost, string imeNaPoleto, string tekst)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        await UspehAsync(scena, produkt, Dostavka(27, 16.5m, 7m, 4.1m));

        var greshna = Dostavka(30, 17m, 8m, 5m);

        greshna[pole] = (decimal)stoynost;

        using var otgovor = await ZapishiAsync(
            scena, produkt, greshna, telo => telo["name"] = "Не бива да се запише");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var greshka = Assert.Single((await otgovor.ProblemAsync())!.Errors!);

        Assert.Equal(imeNaPoleto, greshka.Key);
        Assert.Equal([tekst], greshka.Value);

        var sled = await DetaylAsync(scena, produkt);

        Assert.NotEqual("Не бива да се запише", (string)sled["name"]!);
        Assert.Equal(
            Ochakvano(produkt, "27", "16.5", "7.0", "4.1"), sled["shipping"]!.ToJsonString());
    }

    [Fact]
    public async Task Cenata_inventarat_i_dostavkata_se_zapisvat_zaedno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        var sled = await UspehAsync(scena, produkt, Dostavka(999_999, 0.1m, 999.9m, 1m), telo =>
        {
            telo["pricing"] = new JsonObject { ["price"] = 70m };
            telo["inventory"] = new JsonObject
            {
                ["sku"] = produkt.Sku,
                ["mpn"] = "M-214",
                ["trackStock"] = true,
                ["onShelf"] = 9,
                ["seenOnShelf"] = 5,
                ["reason"] = "Преброено",
            };
        });

        Assert.Equal(70m, (decimal)sled["pricing"]!["price"]!);
        Assert.Equal((9, "M-214"), (
            (int)sled["inventory"]!["onShelf"]!, (string)sled["inventory"]!["mpn"]!));
        Assert.Equal(
            Ochakvano(produkt, "999999", "0.1", "999.9", "1.0"), sled["shipping"]!.ToJsonString());
        Assert.Equal(["Initial +5", "Adjustment +4"], await scena.KnigataAsync(produkt.Variant));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    /// <summary>
    /// При два включени варианта „теглото“ не е ничие. Отказът е преди първата
    /// промяна: и името, и цената остават, каквито са били.
    /// </summary>
    [Fact]
    public async Task Pri_dva_varianta_nishto_ne_se_zapisva()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5, etiket: true);
        var vtori = await DobaviVariantAsync(produkt.Id, vklyuchen: true);
        var predi = await DetaylAsync(scena, produkt);

        Assert.True(predi.ContainsKey("shipping"));
        Assert.Null(predi["shipping"]);

        using (var otgovor = await ZapishiAsync(scena, produkt, Dostavka(27, null, null, null), telo =>
        {
            telo["name"] = "Не бива да се запише";
            telo["slug"] = $"{produkt.Slug}-nov";
            telo["pricing"] = new JsonObject { ["price"] = 99m };
        }))
        {
            var problem = (await otgovor.ProblemAsync())!;

            Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
            Assert.Equal(
                ("product.shipping_per_variant", "Продуктът има варианти. Презареди страницата."),
                (problem.Code, problem.Title));
        }

        var sled = await DetaylAsync(scena, produkt);

        Assert.Equal(BezChasa(predi), BezChasa(sled));
        Assert.Equal(0, await MereniAsync(produkt.Id));

        // Изключеният не е в употреба (Р211): теглото отива само на другия.
        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == vtori)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.IsActive, false)));

        var saEdin = await UspehAsync(scena, produkt, Dostavka(27, null, null, null));

        Assert.Equal(
            Ochakvano(produkt, "27", "null", "null", "null"), saEdin["shipping"]!.ToJsonString());
        Assert.Equal(1, await MereniAsync(produkt.Id));
    }

    /// <summary>Теглото е за товарителницата и за фийда (Р214), не за страницата.</summary>
    [Fact]
    public async Task Magazinat_ne_go_pokazva_nikade()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        await UspehAsync(scena, produkt, Dostavka(73_519, 16.5m, 7m, 4.1m));

        var klient = await _fabrika.KlientAsync();

        foreach (var pat in new[] { $"/api/catalog/product/{produkt.Slug}", $"/produkt/{produkt.Slug}" })
        {
            var tyalo = await klient.GetStringAsync(pat);

            Assert.DoesNotContain("73519", tyalo, StringComparison.Ordinal);
            Assert.DoesNotContain("weightGrams", tyalo, StringComparison.OrdinalIgnoreCase);
        }
    }

    // --- Помощници ----------------------------------------------------------

    private static JsonObject Dostavka(int? teglo, decimal? dalzhina, decimal? shirina, decimal? visochina) =>
        new()
        {
            ["weightGrams"] = teglo,
            ["lengthCm"] = dalzhina,
            ["widthCm"] = shirina,
            ["heightCm"] = visochina,
        };

    private static string Ochakvano(
        SkladProdukt produkt, string teglo, string dalzhina, string shirina, string visochina) =>
        $$"""{"variantId":"{{produkt.Variant}}","weightGrams":{{teglo}},"lengthCm":{{dalzhina}},"widthCm":{{shirina}},"heightCm":{{visochina}}}""";

    private static async Task<JsonObject> DetaylAsync(SkladScena scena, SkladProdukt produkt) =>
        (await scena.Admin.GetFromJsonAsync<JsonObject>($"/api/products/{produkt.Id}"))!;

    /// <summary>Тялото на панела: записаното, с непипани цена и инвентар.</summary>
    private static async Task<HttpResponseMessage> ZapishiAsync(
        SkladScena scena,
        SkladProdukt produkt,
        JsonObject? dostavka,
        Action<JsonObject>? promeni = null)
    {
        var telo = await DetaylAsync(scena, produkt);

        telo["pricing"] = null;
        telo["inventory"] = null;
        telo["sortOrder"] = null;
        telo["shipping"] = dostavka;
        promeni?.Invoke(telo);

        return await scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo);
    }

    private static async Task<JsonObject> UspehAsync(
        SkladScena scena,
        SkladProdukt produkt,
        JsonObject? dostavka,
        Action<JsonObject>? promeni = null)
    {
        using var otgovor = await ZapishiAsync(scena, produkt, dostavka, promeni);

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        return (await otgovor.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    private Task<Guid> DobaviVariantAsync(Guid produkt, bool vklyuchen) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var variant = new ProductVariant
            {
                Id = Guid.CreateVersion7(),
                ProductId = produkt,
                AxisKey = "vtori",
                Price = 60m,
                IsActive = vklyuchen,
            };

            baza.ProductVariants.Add(variant);
            await baza.SaveChangesAsync();

            return variant.Id;
        });

    private Task<int> MereniAsync(Guid produkt) => _fabrika.VBazataAsync(baza =>
        baza.ProductVariants.CountAsync(red => red.ProductId == produkt && red.WeightGrams != null));

    private static string BezChasa(JsonObject detayl)
    {
        var kopie = detayl.DeepClone().AsObject();

        kopie.Remove("serverNow");

        return kopie.ToJsonString();
    }
}
