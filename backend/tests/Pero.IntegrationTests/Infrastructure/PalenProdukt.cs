using System.Net.Http.Json;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Продукт с всичко, което може да виси на него: галерия, два варианта с ос,
/// спецификации и съвместимост в двете посоки. Изтриването трябва да го отнесе
/// цял, а копието да го повтори цял (Р178, Р180), затова сцената е една.
/// </summary>
public sealed record PalenProdukt(
    ProduktOsnova Osnova,
    Guid Id,
    SnimkaTyalo[] Galeriya,
    VariantTyalo[] Varianti,
    SvoystvaTyalo Svoystva,
    SavmestimostTyalo Savmestimost)
{
    public static readonly DateTimeOffset PromociyaOt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset PromociyaDo = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Първият вариант е с промоция и със своя снимка, вторият е изключен:
    /// точно двете неща, които копие „само на видимото“ би изпуснало.
    /// </summary>
    public static async Task<PalenProdukt> SazdayAsync(HttpClient klient, string prefiks)
    {
        var osnova = await klient.OsnovaAsync(prefiks);
        var produkt = await klient.ProduktAsync(osnova, $"Пълен {prefiks}", $"{prefiks}-palen");
        var pat = $"/api/products/{produkt.Id}";

        var galeriya = await GaleriyaAsync(klient, pat);
        var varianti = await VariantiAsync(klient, pat, prefiks, galeriya[1].Id);
        var svoystva = await SvoystvaAsync(klient, pat, prefiks);

        var instrument = await klient.ProduktAsync(
            osnova, $"Инструмент {prefiks}", $"{prefiks}-instrument");
        var parvi = await klient.ProduktAsync(osnova, $"Първи {prefiks}", $"{prefiks}-kons-1");
        var vtori = await klient.ProduktAsync(osnova, $"Втори {prefiks}", $"{prefiks}-kons-2");

        var savmestimost = await klient.ZapishiAsync<SavmestimostTyalo>(
            $"{pat}/compatibility",
            new { fitsOn = new[] { instrument.Id }, consumables = new[] { parvi.Id, vtori.Id } });

        return new PalenProdukt(
            osnova, produkt.Id, galeriya, varianti, svoystva, savmestimost);
    }

    private static async Task<SnimkaTyalo[]> GaleriyaAsync(HttpClient klient, string pat)
    {
        // Токенът вече е в заглавията на клиента, а помощникът го иска отделно.
        var token = klient.DefaultRequestHeaders.Authorization!.Parameter!;
        var parva = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 600, 400);
        var vtora = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 500, 500);

        return await klient.ZapishiAsync<SnimkaTyalo[]>($"{pat}/images", new
        {
            images = new object[]
            {
                new { mediaAssetId = parva.Media.Id, role = "Main", altText = "Перото отблизо" },
                new { mediaAssetId = vtora.Media.Id, role = "Scale" },
            },
        });
    }

    private static async Task<VariantTyalo[]> VariantiAsync(
        HttpClient klient,
        string pat,
        string prefiks,
        Guid snimka)
    {
        var (os, stoynosti) = await AtributAsync(klient, $"{prefiks}-pero", "Select", os: true, broy: 2);

        using var matrica = await klient.PostAsJsonAsync($"{pat}/variants/generate", new
        {
            axes = new[] { new { attributeId = os, valueIds = stoynosti } },
            price = 749.00m,
            stock = 4,
            skuPrefix = prefiks.ToUpperInvariant(),
        });

        matrica.EnsureSuccessStatusCode();

        var novi = await VzemiAsync(klient, pat);

        await klient.ZapishiAsync<VariantTyalo>($"/api/variants/{novi[0].Id}", new
        {
            sku = novi[0].Sku,
            price = 749.00m,
            salePrice = 599.00m,
            saleStartsAt = PromociyaOt,
            saleEndsAt = PromociyaDo,
            stock = 4,
            lowStockThreshold = 5,
            productImageId = snimka,
            packSize = 6,
            isActive = true,
        });

        // Бройките остават, каквито ги е дала матрицата: сменено число е движение в
        // склада (Р208), а продукт с движение вече има история и не се трие.
        await klient.ZapishiAsync<VariantTyalo>($"/api/variants/{novi[1].Id}", new
        {
            sku = novi[1].Sku,
            price = 899.00m,
            stock = 4,
            isActive = false,
        });

        return await VzemiAsync(klient, pat);
    }

    private static async Task<VariantTyalo[]> VzemiAsync(HttpClient klient, string pat) =>
        (await klient.GetFromJsonAsync<VariantTyalo[]>($"{pat}/variants"))!;

    private static async Task<SvoystvaTyalo> SvoystvaAsync(
        HttpClient klient,
        string pat,
        string prefiks)
    {
        var (material, stoynosti) = await AtributAsync(
            klient, $"{prefiks}-material", "MultiSelect", os: false, broy: 2);
        var (dalzhina, _) = await AtributAsync(
            klient, $"{prefiks}-dalzhina", "Number", os: false, broy: 0);

        return await klient.ZapishiAsync<SvoystvaTyalo>($"{pat}/specs", new
        {
            specs = new object[]
            {
                new { attributeId = material, attributeValueId = stoynosti[0], isHighlight = true },
                new { attributeId = material, attributeValueId = stoynosti[1], isHighlight = true },
                new { attributeId = dalzhina, rawValue = "139" },
            },
        });
    }

    private static async Task<(Guid Atribut, Guid[] Stoynosti)> AtributAsync(
        HttpClient klient,
        string slug,
        string vid,
        bool os,
        int broy)
    {
        var atribut = await klient.SazdayAsync<AtributDetailTyalo>("/api/attributes", new
        {
            name = $"Атрибут {slug}",
            slug,
            inputKind = vid,
            isVariantAxis = os,
            isFilterable = true,
            helpText = "Какво значи това свойство за купувача.",
        });

        var stoynosti = new Guid[broy];

        for (var nomer = 0; nomer < broy; nomer++)
        {
            var stoynost = await klient.SazdayAsync<StoynostTyalo>(
                $"/api/attributes/{atribut.Id}/values",
                new { name = $"Стойност {slug} {nomer}", slug = $"{slug}-{nomer}" });

            stoynosti[nomer] = stoynost.Id;
        }

        return (atribut.Id, stoynosti);
    }
}
