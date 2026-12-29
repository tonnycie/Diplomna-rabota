using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Exports;
using Pero.Domain.Imports;

namespace Pero.Application.Imports;

/// <summary>Какво ще стане с един продукт от файла.</summary>
public enum PlanAction
{
    Create,
    Update,
    Skip,
}

/// <summary>Бележка по ред: грешка (редът не влиза) или предупреждение.</summary>
public sealed record PlanBelezhka(int RowNumber, string Message, bool Warning, string RawRow);

/// <summary>Един вариант от плана: суровите стойности плюс резултата от мачването.</summary>
public sealed class PlanVariant
{
    public required int RowNumber { get; init; }

    public required string Surov { get; init; }

    /// <summary>Стойностите по ключ на поле — само непразните (празно не трие, решение 8).</summary>
    public required Dictionary<string, string> Poleta { get; init; }

    /// <summary>Осите: име на атрибут → една стойност.</summary>
    public List<(string Atribut, string Stoynost)> Osi { get; } = [];

    public string? Sku => Poleta.GetValueOrDefault("sku");

    public string? Gtin => Poleta.GetValueOrDefault("gtin");

    /// <summary>Съществуващият вариант, ако мачването намери такъв.</summary>
    public Guid? MatchVariantId { get; set; }

    /// <summary>Грешките на реда — вариантът се пропуска, продуктът продължава.</summary>
    public List<string> Greshki { get; } = [];
}

/// <summary>Един продукт от файла: редът-родител (или простият ред) с вариантите му.</summary>
public sealed class PlanProdukt
{
    public required int RowNumber { get; init; }

    public required string Surov { get; init; }

    public required Dictionary<string, string> Poleta { get; init; }

    public List<PlanVariant> Varianti { get; } = [];

    /// <summary>Спецификациите (атрибут → стойности „А | Б“), без осите.</summary>
    public List<(string Atribut, string Stoynost)> Specs { get; } = [];

    /// <summary>Пътищата на категориите като списъци от имена, основната първа.</summary>
    public List<string[]> Kategorii { get; } = [];

    public List<string> Marki { get; } = [];

    public List<string> Tagove { get; } = [];

    public string? Seriya { get; set; }

    /// <summary>Адресите на снимките на продукта, главната първа.</summary>
    public List<string> Snimki { get; } = [];

    /// <summary>Суровите референции „По-скъпи“ (SKU или `id:N`).</summary>
    public List<string> Upsells { get; } = [];

    public List<string> CrossSells { get; } = [];

    public string Ime => Poleta.GetValueOrDefault("name") ?? string.Empty;

    /// <summary>Съществуващият продукт при съвпадение.</summary>
    public Guid? MatchProductId { get; set; }

    public PlanAction Action { get; set; } = PlanAction.Create;

    /// <summary>Защо се пропуска, когато Action е Skip.</summary>
    public string? SkipPrichina { get; set; }

    public List<PlanBelezhka> Belezhki { get; } = [];
}

/// <summary>Планът на целия файл — обща основа на прегледа и на изпълнението.</summary>
public sealed class ImportPlan
{
    public required ImportSource Source { get; init; }

    /// <summary>Делителят на цените: 1 за EUR, фиксираният курс за BGN (решение 9).</summary>
    public required decimal KursDelitel { get; init; }

    public required int TotalRows { get; init; }

    public List<PlanProdukt> Produkti { get; } = [];

    /// <summary>Бележките извън продукт: осиротели вариации, пропуснати grouped…</summary>
    public List<PlanBelezhka> Globalni { get; } = [];
}

/// <summary>
/// Планировчикът: файл + съпоставяне → план. Обща основа на прегледа (dry run)
/// и на изпълнението — прегледът показва точно онова, което пускането ще
/// направи, защото е същата сметка (Р от протичането в промпта).
///
/// Планирането само ЧЕТЕ: мачването (SKU → GTIN → наше ID, решение 5) пита
/// базата с няколко общи заявки, но не пише нищо.
/// </summary>
public class ImportPlanner
{
    private readonly IPeroDbContext _context;

    public ImportPlanner(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<ImportPlan> PlanirayAsync(
        CsvTable tablica,
        ImportSource source,
        string currency,
        IReadOnlyList<ImportMapEntry> mapping,
        CancellationToken cancellationToken = default)
    {
        var plan = new ImportPlan
        {
            Source = source,
            KursDelitel = string.Equals(currency, "BGN", StringComparison.OrdinalIgnoreCase)
                ? Money.EvroKamLeva
                : 1m,
            TotalRows = tablica.Rows.Count,
        };

        var redove = Razcheti(tablica, mapping);

        if (source == ImportSource.Magento)
        {
            GrupirayMagento(plan, redove);
        }
        else
        {
            GrupirayWcNash(plan, redove);
        }

        await MachniAsync(plan, cancellationToken);

        return plan;
    }

    // --- Разчитане на редовете по съпоставянето -------------------------------

    private sealed record RedOtFayla(
        int RowNumber,
        string Surov,
        Dictionary<string, string> Poleta,
        List<(string Ime, string Stoynost)> Atributi);

    private static List<RedOtFayla> Razcheti(
        CsvTable tablica,
        IReadOnlyList<ImportMapEntry> mapping)
    {
        // Индекс → поле, само валидните. Няколко колони към „images“ са
        // позволени (Magento: base_image + additional_images) — сливат се по
        // реда на колоните.
        var koloni = mapping
            .Where(red => red.Field is not null
                && red.Index >= 0
                && red.Index < tablica.Headers.Count)
            .OrderBy(red => red.Index)
            .ToList();

        var redove = new List<RedOtFayla>(tablica.Rows.Count);

        foreach (var red in tablica.Rows)
        {
            var poleta = new Dictionary<string, string>(StringComparer.Ordinal);
            var imenaNaAtributi = new List<string>();
            var stoynostiNaAtributi = new List<string>();

            foreach (var kolona in koloni)
            {
                var stoynost = red.Fields[kolona.Index].Trim();

                if (stoynost.Length == 0)
                {
                    // Празна клетка не е стойност (решение 8) — но при
                    // атрибутите мястото в редицата се пази, за да не се
                    // разместят двойките име/стойност.
                    if (kolona.Field == ImportFields.AttributeName)
                    {
                        imenaNaAtributi.Add(string.Empty);
                    }
                    else if (kolona.Field == ImportFields.AttributeValue)
                    {
                        stoynostiNaAtributi.Add(string.Empty);
                    }

                    continue;
                }

                switch (kolona.Field)
                {
                    case ImportFields.AttributeName:
                        imenaNaAtributi.Add(stoynost);
                        break;

                    case ImportFields.AttributeValue:
                        stoynostiNaAtributi.Add(stoynost);
                        break;

                    case "images":
                        // Сливане: няколко колони и няколко адреса в колона.
                        poleta["images"] = poleta.TryGetValue("images", out var dosega)
                            ? dosega + ", " + stoynost
                            : stoynost;
                        break;

                    default:
                        // Първата непразна печели: втора колона със същото
                        // поле не замазва първата.
                        poleta.TryAdd(kolona.Field!, stoynost);
                        break;
                }
            }

            var atributi = new List<(string, string)>();

            for (var i = 0; i < imenaNaAtributi.Count; i++)
            {
                var ime = imenaNaAtributi[i];
                var stoynost = i < stoynostiNaAtributi.Count ? stoynostiNaAtributi[i] : string.Empty;

                if (ime.Length > 0 && stoynost.Length > 0)
                {
                    atributi.Add((ime, stoynost));
                }
            }

            redove.Add(new RedOtFayla(
                red.LineNumber,
                Surov(red.Fields),
                poleta,
                atributi));
        }

        return redove;
    }

    /// <summary>Началото на реда — колкото да се познае записът в отчета.</summary>
    private static string Surov(IReadOnlyList<string> poleta)
    {
        var slepen = string.Join(" | ", poleta.Where(pole => pole.Length > 0).Take(4));

        return slepen.Length > ImportRunError.RawRowMaxLength
            ? slepen[..ImportRunError.RawRowMaxLength]
            : slepen;
    }

    // --- Групиране: WooCommerce и наш формат -----------------------------------

    private static void GrupirayWcNash(ImportPlan plan, List<RedOtFayla> redove)
    {
        // Родителите по „ID“ и по SKU — вариацията сочи с „id:N“ или със SKU.
        var roditeliPoNomer = new Dictionary<string, PlanProdukt>(StringComparer.Ordinal);
        var roditeliPoSku = new Dictionary<string, PlanProdukt>(StringComparer.Ordinal);
        var chakashtiVariacii = new List<RedOtFayla>();

        foreach (var red in redove)
        {
            var vid = red.Poleta.GetValueOrDefault("row_kind", ExportColumns.VidProst)
                .ToLowerInvariant();

            switch (vid)
            {
                case ExportColumns.VidProst:
                {
                    var produkt = NovProdukt(red, plan.Source);
                    var variant = NovVariant(red);

                    // На простия ред атрибутите са спецификации.
                    produkt.Specs.AddRange(red.Atributi);
                    produkt.Varianti.Add(variant);
                    plan.Produkti.Add(produkt);
                    Zapomni(produkt, red, roditeliPoNomer, roditeliPoSku);
                    break;
                }

                case ExportColumns.VidRoditel:
                {
                    var produkt = NovProdukt(red, plan.Source);

                    // Атрибутите на родителя са дефиниции на оси И спецификации;
                    // кое какво е, се решава след като вариациите кажат своите
                    // оси (виж Dorazdeli).
                    produkt.Specs.AddRange(red.Atributi);
                    plan.Produkti.Add(produkt);
                    Zapomni(produkt, red, roditeliPoNomer, roditeliPoSku);
                    break;
                }

                case ExportColumns.VidVariaciya:
                    chakashtiVariacii.Add(red);
                    break;

                default:
                    // grouped, external и всичко непознато: пропуска се с
                    // предупреждение (решение 18).
                    plan.Globalni.Add(new PlanBelezhka(
                        red.RowNumber,
                        $"Ред от вид „{vid}“ няма еквивалент при нас и се пропуска.",
                        Warning: true,
                        red.Surov));
                    break;
            }
        }

        foreach (var red in chakashtiVariacii)
        {
            var roditel = NamerRoditel(red, roditeliPoNomer, roditeliPoSku);

            if (roditel is null)
            {
                plan.Globalni.Add(new PlanBelezhka(
                    red.RowNumber,
                    "Вариация без ред-родител във файла — пропусната.",
                    Warning: false,
                    red.Surov));

                continue;
            }

            var variant = NovVariant(red);

            variant.Osi.AddRange(red.Atributi);
            roditel.Varianti.Add(variant);
        }

        foreach (var produkt in plan.Produkti)
        {
            Dorazdeli(produkt);
        }
    }

    private static void Zapomni(
        PlanProdukt produkt,
        RedOtFayla red,
        Dictionary<string, PlanProdukt> poNomer,
        Dictionary<string, PlanProdukt> poSku)
    {
        if (red.Poleta.TryGetValue("product_number", out var nomer))
        {
            poNomer.TryAdd(nomer, produkt);
        }

        if (red.Poleta.TryGetValue("sku", out var sku))
        {
            poSku.TryAdd(sku, produkt);
        }
    }

    private static PlanProdukt? NamerRoditel(
        RedOtFayla red,
        Dictionary<string, PlanProdukt> poNomer,
        Dictionary<string, PlanProdukt> poSku)
    {
        var roditelski = red.Poleta.GetValueOrDefault("parent");

        if (string.IsNullOrEmpty(roditelski))
        {
            return null;
        }

        if (roditelski.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
        {
            return poNomer.GetValueOrDefault(roditelski[3..].Trim());
        }

        return poSku.GetValueOrDefault(roditelski)
            ?? poNomer.GetValueOrDefault(roditelski);
    }

    /// <summary>
    /// Разделя атрибутите на родителя: което вариациите ползват като ос, е
    /// дефиниция на ос (маха се от спецификациите); останалото е спецификация.
    /// </summary>
    private static void Dorazdeli(PlanProdukt produkt)
    {
        if (produkt.Varianti.Count == 0)
        {
            return;
        }

        var osi = produkt.Varianti
            .SelectMany(variant => variant.Osi)
            .Select(os => os.Atribut)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (osi.Count == 0)
        {
            return;
        }

        produkt.Specs.RemoveAll(spec => osi.Contains(spec.Atribut));
    }

    // --- Групиране: Magento ----------------------------------------------------

    private static void GrupirayMagento(ImportPlan plan, List<RedOtFayla> redove)
    {
        var prosti = new Dictionary<string, (RedOtFayla Red, PlanVariant Variant)>(
            StringComparer.OrdinalIgnoreCase);

        var konfigurebali = new List<(RedOtFayla Red, PlanProdukt Produkt)>();

        foreach (var red in redove)
        {
            var vid = red.Poleta.GetValueOrDefault("row_kind", "simple").ToLowerInvariant();

            switch (vid)
            {
                case "simple":
                {
                    var variant = NovVariant(red);

                    if (variant.Sku is { } sku)
                    {
                        prosti.TryAdd(sku, (red, variant));
                    }
                    else
                    {
                        plan.Globalni.Add(new PlanBelezhka(
                            red.RowNumber,
                            "Magento ред без sku — пропуснат (sku е ключът на формата).",
                            Warning: false,
                            red.Surov));
                    }

                    break;
                }

                case "configurable":
                {
                    var produkt = NovProdukt(red, ImportSource.Magento);

                    konfigurebali.Add((red, produkt));
                    plan.Produkti.Add(produkt);
                    break;
                }

                default:
                    plan.Globalni.Add(new PlanBelezhka(
                        red.RowNumber,
                        $"Magento ред от вид „{vid}“ няма еквивалент при нас и се пропуска.",
                        Warning: true,
                        red.Surov));
                    break;
            }
        }

        var pogalnati = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (red, produkt) in konfigurebali)
        {
            var opisanie = red.Poleta.GetValueOrDefault(ImportFields.MagentoVariations);

            foreach (var vhod in RazcheteniVariacii(opisanie))
            {
                if (!prosti.TryGetValue(vhod.Sku, out var prost))
                {
                    produkt.Belezhki.Add(new PlanBelezhka(
                        red.RowNumber,
                        $"configurable_variations сочи sku „{vhod.Sku}“, който не е във файла.",
                        Warning: true,
                        red.Surov));

                    continue;
                }

                prost.Variant.Osi.AddRange(vhod.Osi);
                produkt.Varianti.Add(prost.Variant);
                pogalnati.Add(vhod.Sku);
            }

            // Атрибутите на конфигуребъла, без имената на осите.
            var imenaNaOsi = produkt.Varianti
                .SelectMany(variant => variant.Osi)
                .Select(os => os.Atribut)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            produkt.Specs.AddRange(MagentoAtributi(red)
                .Where(par => !imenaNaOsi.Contains(par.Ime))
                .Select(par => (par.Ime, par.Stoynost)));
        }

        // Непогълнатите прости редове са самостоятелни продукти.
        foreach (var (sku, (red, variant)) in prosti)
        {
            if (pogalnati.Contains(sku))
            {
                continue;
            }

            var produkt = NovProdukt(red, ImportSource.Magento);

            produkt.Specs.AddRange(MagentoAtributi(red).Select(par => (par.Ime, par.Stoynost)));
            produkt.Varianti.Add(variant);
            plan.Produkti.Add(produkt);
        }
    }

    /// <summary>`sku=A,color=Blue|sku=B,color=Red` → по един вход на вариант.</summary>
    private static IEnumerable<(string Sku, List<(string Atribut, string Stoynost)> Osi)>
        RazcheteniVariacii(string? opisanie)
    {
        if (string.IsNullOrWhiteSpace(opisanie))
        {
            yield break;
        }

        foreach (var vhod in opisanie.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string? sku = null;
            var osi = new List<(string, string)>();

            foreach (var dvoyka in vhod.Split(','))
            {
                var znak = dvoyka.IndexOf('=', StringComparison.Ordinal);

                if (znak <= 0)
                {
                    continue;
                }

                var klyuch = dvoyka[..znak].Trim();
                var stoynost = dvoyka[(znak + 1)..].Trim();

                if (klyuch.Equals("sku", StringComparison.OrdinalIgnoreCase))
                {
                    sku = stoynost;
                }
                else if (stoynost.Length > 0)
                {
                    osi.Add((klyuch, stoynost));
                }
            }

            if (sku is not null)
            {
                yield return (sku, osi);
            }
        }
    }

    /// <summary>`цвят=син,размер=M` от additional_attributes.</summary>
    private static IEnumerable<(string Ime, string Stoynost)> MagentoAtributi(RedOtFayla red)
    {
        var opisanie = red.Poleta.GetValueOrDefault(ImportFields.MagentoAttributes);

        if (string.IsNullOrWhiteSpace(opisanie))
        {
            yield break;
        }

        foreach (var dvoyka in opisanie.Split(','))
        {
            var znak = dvoyka.IndexOf('=', StringComparison.Ordinal);

            if (znak <= 0)
            {
                continue;
            }

            var ime = dvoyka[..znak].Trim();
            var stoynost = dvoyka[(znak + 1)..].Trim();

            if (ime.Length > 0 && stoynost.Length > 0)
            {
                // Многото стойности на multiselect идват с „|“ — като нашето
                // „А | Б“ при спецификациите.
                yield return (ime, stoynost.Replace("|", " | ", StringComparison.Ordinal));
            }
        }
    }

    // --- Общи строители ---------------------------------------------------------

    private static PlanProdukt NovProdukt(RedOtFayla red, ImportSource source)
    {
        var produkt = new PlanProdukt
        {
            RowNumber = red.RowNumber,
            Surov = red.Surov,
            Poleta = red.Poleta,
        };

        if (red.Poleta.TryGetValue("categories", out var kategorii))
        {
            var razdelitel = source == ImportSource.Magento ? '/' : '>';

            foreach (var pat in kategorii.Split(','))
            {
                var zvena = pat
                    .Split(razdelitel)
                    .Select(zveno => zveno.Trim())
                    .Where(zveno => zveno.Length > 0)

                    // Magento винаги тръгва от „Default Category“ — това е
                    // коренът на тяхното дърво, не наша категория.
                    .Where(zveno => !zveno.Equals("Default Category", StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                if (zvena.Length > 0)
                {
                    produkt.Kategorii.Add(zvena);
                }
            }
        }

        produkt.Marki.AddRange(Spisak(red.Poleta.GetValueOrDefault("brands")));
        produkt.Tagove.AddRange(Spisak(red.Poleta.GetValueOrDefault("tags")));
        produkt.Seriya = red.Poleta.GetValueOrDefault("series");
        produkt.Snimki.AddRange(Spisak(red.Poleta.GetValueOrDefault("images")));
        produkt.Upsells.AddRange(Spisak(red.Poleta.GetValueOrDefault("upsells")));
        produkt.CrossSells.AddRange(Spisak(red.Poleta.GetValueOrDefault("cross_sells")));

        return produkt;
    }

    private static PlanVariant NovVariant(RedOtFayla red) => new()
    {
        RowNumber = red.RowNumber,
        Surov = red.Surov,
        Poleta = red.Poleta,
    };

    private static IEnumerable<string> Spisak(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost)
            ? []
            : stoynost.Split(',')
                .Select(chast => chast.Trim())
                .Where(chast => chast.Length > 0);

    // --- Мачването: SKU → GTIN → наше ID (решение 5) -----------------------------

    private async Task MachniAsync(ImportPlan plan, CancellationToken cancellationToken)
    {
        var skuta = new HashSet<string>(StringComparer.Ordinal);
        var gtini = new HashSet<string>(StringComparer.Ordinal);
        var variantIds = new HashSet<Guid>();
        var produktIds = new HashSet<Guid>();
        var nomera = new HashSet<int>();
        var adresi = new HashSet<string>(StringComparer.Ordinal);

        foreach (var produkt in plan.Produkti)
        {
            if (Guid.TryParse(produkt.Poleta.GetValueOrDefault("product_id"), out var id))
            {
                produktIds.Add(id);
            }

            if (int.TryParse(produkt.Poleta.GetValueOrDefault("product_number"), out var nomer))
            {
                nomera.Add(nomer);
            }

            var rezervenAdres = RezervenAdres(produkt);

            if (rezervenAdres is not null)
            {
                adresi.Add(rezervenAdres);
            }

            foreach (var variant in produkt.Varianti)
            {
                if (variant.Sku is { } sku)
                {
                    skuta.Add(sku);
                }

                if (variant.Gtin is { } gtin)
                {
                    gtini.Add(gtin);
                }

                if (Guid.TryParse(variant.Poleta.GetValueOrDefault("variant_id"), out var vid))
                {
                    variantIds.Add(vid);
                }
            }
        }

        // Няколко общи заявки вместо по една на ред.
        var poSku = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.Sku != null && skuta.Contains(variant.Sku))
            .Select(variant => new { variant.Sku, variant.Id, variant.ProductId })
            .ToDictionaryAsync(
                variant => variant.Sku!,
                variant => (variant.Id, variant.ProductId),
                StringComparer.Ordinal,
                cancellationToken);

        var poGtin = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variant.Gtin != null && gtini.Contains(variant.Gtin))
            .Select(variant => new { variant.Gtin, variant.Id, variant.ProductId })
            .ToDictionaryAsync(
                variant => variant.Gtin!,
                variant => (variant.Id, variant.ProductId),
                StringComparer.Ordinal,
                cancellationToken);

        var poVariantId = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => variantIds.Contains(variant.Id))
            .Select(variant => new { variant.Id, variant.ProductId })
            .ToDictionaryAsync(
                variant => variant.Id,
                variant => variant.ProductId,
                cancellationToken);

        var poProduktId = await _context.Products
            .AsNoTracking()
            .Where(produkt => produktIds.Contains(produkt.Id))
            .Select(produkt => new { produkt.Id, produkt.Status })
            .ToDictionaryAsync(produkt => produkt.Id, produkt => produkt.Status, cancellationToken);

        var poNomer = await _context.Products
            .AsNoTracking()
            .Where(produkt => nomera.Contains(produkt.Number))
            .Select(produkt => new { produkt.Number, produkt.Id, produkt.Status })
            .ToDictionaryAsync(
                produkt => produkt.Number,
                produkt => (produkt.Id, produkt.Status),
                cancellationToken);

        var poAdres = await _context.Products
            .AsNoTracking()
            .Where(produkt => adresi.Contains(produkt.Slug))
            .Select(produkt => new { produkt.Slug, produkt.Id, produkt.Status })
            .ToDictionaryAsync(
                produkt => produkt.Slug,
                produkt => (produkt.Id, produkt.Status),
                StringComparer.Ordinal,
                cancellationToken);

        var statusPoProdukt = new Dictionary<Guid, ProductStatus>(poProduktId);

        foreach (var red in poNomer.Values)
        {
            statusPoProdukt.TryAdd(red.Id, red.Status);
        }

        foreach (var red in poAdres.Values)
        {
            statusPoProdukt.TryAdd(red.Id, red.Status);
        }

        foreach (var produkt in plan.Produkti)
        {
            // 1) Нашите ид-та — САМО при наш формат: в чужд файл колоната
            //    „ID“ е чуждото ид (WC post id) и съвпадението ѝ с наш номер
            //    е случайност, която би презаписала чужд продукт.
            var imaIdentifikatori = false;

            if (plan.Source == ImportSource.Nash)
            {
                var imaGuid = Guid.TryParse(
                    produkt.Poleta.GetValueOrDefault("product_id"), out var id);

                var imaNomer = int.TryParse(
                    produkt.Poleta.GetValueOrDefault("product_number"), out var nomer);

                // Нашето ид Е идентификатор и когато не намери нищо: ред с
                // непознат наш номер е нов продукт, не кандидат за мачване
                // по име.
                imaIdentifikatori = imaGuid || imaNomer;

                if (imaGuid && poProduktId.ContainsKey(id))
                {
                    produkt.MatchProductId = id;
                }
                else if (imaNomer && poNomer.TryGetValue(nomer, out var poN))
                {
                    produkt.MatchProductId = poN.Id;
                }
            }

            // 2) Вариантите: SKU → GTIN → наше ид на варианта.
            foreach (var variant in produkt.Varianti)
            {
                (Guid VariantId, Guid ProductId)? nameren = null;

                if (variant.Sku is { } sku && poSku.TryGetValue(sku, out var otSku))
                {
                    nameren = otSku;
                }
                else if (variant.Gtin is { } gtin && poGtin.TryGetValue(gtin, out var otGtin))
                {
                    nameren = otGtin;
                }
                else if (Guid.TryParse(variant.Poleta.GetValueOrDefault("variant_id"), out var vid)
                    && poVariantId.TryGetValue(vid, out var produktId))
                {
                    nameren = (vid, produktId);
                }

                if (variant.Sku is not null || variant.Gtin is not null)
                {
                    imaIdentifikatori = true;
                }

                if (nameren is null)
                {
                    continue;
                }

                if (produkt.MatchProductId is null)
                {
                    produkt.MatchProductId = nameren.Value.ProductId;
                }
                else if (produkt.MatchProductId != nameren.Value.ProductId)
                {
                    variant.Greshki.Add(
                        $"Кодът/баркодът на реда принадлежи на друг продукт — редът е пропуснат.");

                    continue;
                }

                variant.MatchVariantId = nameren.Value.VariantId;
            }

            // 3) Без никакви идентификатори (реалният WooCommerce експорт няма
            //    нито SKU, нито GTIN): последната котва е адресът от името —
            //    така вторият пуск на същия файл намира продуктите от първия,
            //    вместо да ги създаде отново (критерий 3).
            if (produkt.MatchProductId is null && !imaIdentifikatori)
            {
                var adres = RezervenAdres(produkt);

                if (adres is not null && poAdres.TryGetValue(adres, out var poA))
                {
                    produkt.MatchProductId = poA.Id;
                }
            }

            // Присъдата.
            if (produkt.MatchProductId is { } nasheId)
            {
                if (statusPoProdukt.TryGetValue(nasheId, out var status)
                    && status == ProductStatus.Trashed)
                {
                    produkt.Action = PlanAction.Skip;
                    produkt.SkipPrichina = "Продуктът е в кошчето — импортът не пипа кошчето.";
                }
                else
                {
                    produkt.Action = PlanAction.Update;
                }
            }
            else if (produkt.Ime.Length == 0)
            {
                produkt.Action = PlanAction.Skip;
                produkt.SkipPrichina = "Ред без име и без съвпадение — няма какво да се създаде.";
            }
            else
            {
                produkt.Action = PlanAction.Create;
            }

            ProveriVariantite(produkt);
        }
    }

    /// <summary>Адресът, по който продукт без идентификатори се разпознава.</summary>
    private static string? RezervenAdres(PlanProdukt produkt)
    {
        var izrichen = produkt.Poleta.GetValueOrDefault("slug");

        if (!string.IsNullOrEmpty(izrichen))
        {
            return izrichen;
        }

        var ime = produkt.Ime;

        if (ime.Length == 0)
        {
            return null;
        }

        var adres = Slug.Create(ime);

        return adres.Length == 0 ? null : adres;
    }

    /// <summary>
    /// Правилата на вариантите: нов продукт с няколко варианта иска оси на
    /// всеки (два празни подписа се удрят в уникалния индекс), повторено
    /// съчетание или SKU във файла е грешка на реда.
    /// </summary>
    private static void ProveriVariantite(PlanProdukt produkt)
    {
        if (produkt.Action == PlanAction.Skip)
        {
            return;
        }

        var videniSkuta = new HashSet<string>(StringComparer.Ordinal);
        var videniOsi = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var variant in produkt.Varianti)
        {
            if (variant.Sku is { } sku && !videniSkuta.Add(sku))
            {
                variant.Greshki.Add($"SKU „{sku}“ се повтаря във файла — редът е пропуснат.");

                continue;
            }

            if (produkt.Varianti.Count > 1 && variant.MatchVariantId is null)
            {
                if (variant.Osi.Count == 0)
                {
                    variant.Greshki.Add(
                        "Вариация без стойности на оси — няма как да се различи от другите.");

                    continue;
                }

                var podpis = string.Join(
                    "|",
                    variant.Osi
                        .OrderBy(os => os.Atribut, StringComparer.OrdinalIgnoreCase)
                        .Select(os => $"{os.Atribut}={os.Stoynost}"));

                if (!videniOsi.Add(podpis))
                {
                    variant.Greshki.Add("Две вариации с едно и също съчетание от оси във файла.");
                }
            }
        }
    }

    /// <summary>Парсери на стойности, общи за писача и прегледа.</summary>
    public static class Stoynosti
    {
        /// <summary>
        /// Число с точка ИЛИ запетая за десетичен знак: файлът може да идва и
        /// от нашия Excel диалект. Запетая при липса на точка е десетичната.
        /// </summary>
        public static decimal? Chislo(string? tekst)
        {
            if (string.IsNullOrWhiteSpace(tekst))
            {
                return null;
            }

            var chist = tekst.Trim();

            if (chist.Contains(',') && !chist.Contains('.'))
            {
                chist = chist.Replace(',', '.');
            }

            return decimal.TryParse(
                chist,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var chislo)
                ? chislo
                : null;
        }

        public static int? Cyalo(string? tekst) =>
            int.TryParse(tekst?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var chislo)
                ? chislo
                : null;

        /// <summary>1/0, true/false, да/не — каквото пишат трите формата.</summary>
        public static bool? DaNe(string? tekst) => tekst?.Trim().ToLowerInvariant() switch
        {
            null or "" => null,
            "1" or "true" or "yes" or "da" or "да" => true,
            "0" or "false" or "no" or "ne" or "не" or "-1" => false,
            _ => null,
        };

        /// <summary>Дата „2026-06-01“ или „2026-06-01 00:00:00“ (Magento).</summary>
        public static DateOnly? Data(string? tekst)
        {
            if (string.IsNullOrWhiteSpace(tekst))
            {
                return null;
            }

            var chist = tekst.Trim();

            if (DateOnly.TryParse(chist, CultureInfo.InvariantCulture, out var den))
            {
                return den;
            }

            return DateTime.TryParse(chist, CultureInfo.InvariantCulture, DateTimeStyles.None, out var moment)
                ? DateOnly.FromDateTime(moment)
                : null;
        }
    }
}
