using Pero.Domain.Seo;

namespace Pero.UnitTests.Seo;

/// <summary>
/// Шаблоните за мета заглавия (Р51, Р57). Чисти функции — най-силното място
/// за единични тестове, защото поведението им се вижда в резултатите на
/// търсачката, където поправката струва седмици.
/// </summary>
public class SeoTemplateTests
{
    [Fact]
    public void Popalva_promenlivite()
    {
        var izhod = SeoTemplate.Popalni("{{name}} — {{brand}} | {{site}}", new Dictionary<string, string?>
        {
            ["name"] = "Parker Sonnet",
            ["brand"] = "Parker",
            ["site"] = "Перо",
        });

        Assert.Equal("Parker Sonnet — Parker | Перо", izhod);
    }

    [Fact]
    public void Prazna_stoynost_svliva_razdelitelya()
    {
        // Наивната замяна дава „Parker Sonnet —  | Перо“. Дефектът се вижда
        // едва в резултатите на търсачката.
        var izhod = SeoTemplate.Popalni("{{name}} — {{brand}} | {{site}}", new Dictionary<string, string?>
        {
            ["name"] = "Parker Sonnet",
            ["brand"] = null,
            ["site"] = "Перо",
        });

        Assert.Equal("Parker Sonnet — Перо", izhod);
    }

    [Fact]
    public void Lipsvashta_promenliva_se_chete_kato_prazna()
    {
        var izhod = SeoTemplate.Popalni("{{name}} | {{site}}", new Dictionary<string, string?>
        {
            ["name"] = "Мастила",
        });

        Assert.Equal("Мастила", izhod);
    }

    [Fact]
    public void Vsichki_stoynosti_prazni_davat_prazen_niz()
    {
        var izhod = SeoTemplate.Popalni("{{name}} — {{brand}}", new Dictionary<string, string?>());

        Assert.Equal(string.Empty, izhod);
    }

    [Fact]
    public void Tekstat_okolo_promenlivite_ostava()
    {
        var izhod = SeoTemplate.Popalni(
            "Купи {{name}} от {{site}}",
            new Dictionary<string, string?> { ["name"] = "писалка", ["site"] = "Перо" });

        Assert.Equal("Купи писалка от Перо", izhod);
    }

    [Fact]
    public void Prazen_shablon_dava_prazen_niz()
    {
        Assert.Equal(string.Empty, SeoTemplate.Popalni(null, new Dictionary<string, string?>()));
        Assert.Equal(string.Empty, SeoTemplate.Popalni("   ", new Dictionary<string, string?>()));
    }

    [Fact]
    public void Nepoznata_promenliva_se_izbroyava()
    {
        var nepoznati = SeoTemplate.Nepoznati("{{name}} — {{brnd}} | {{site}}", SeoPageKind.Product);

        Assert.Equal(["brnd"], nepoznati);
    }

    [Fact]
    public void Promenliva_ot_drug_vid_stranica_e_nepoznata()
    {
        // „brand“ значи нещо в продуктова страница и нищо в началната.
        Assert.Empty(SeoTemplate.Nepoznati("{{name}} — {{brand}}", SeoPageKind.Product));
        Assert.Equal(["brand"], SeoTemplate.Nepoznati("{{site}} — {{brand}}", SeoPageKind.Home));
    }

    [Fact]
    public void Edna_i_sashta_nepoznata_se_broi_vednazh()
    {
        var nepoznati = SeoTemplate.Nepoznati("{{x}} {{x}} {{x}}", SeoPageKind.Category);

        Assert.Single(nepoznati);
    }

    [Fact]
    public void Beli_znaci_v_skobite_se_podminavat()
    {
        var izhod = SeoTemplate.Popalni(
            "{{ name }} | {{site}}",
            new Dictionary<string, string?> { ["name"] = "Перо", ["site"] = "магазин" });

        Assert.Equal("Перо | магазин", izhod);
    }

    [Fact]
    public void Vsyako_podrazbirane_minava_svoite_pravila()
    {
        // Шаблон по подразбиране с непозната променлива би бил дефект, който
        // никой не вижда: екранът показва точно него като начална стойност.
        foreach (var vid in Enum.GetValues<SeoPageKind>())
        {
            Assert.Empty(SeoTemplate.Nepoznati(SeoTemplate.ZaglavieNaPodrazbirane(vid), vid));
            Assert.Empty(SeoTemplate.Nepoznati(SeoTemplate.OpisanieNaPodrazbirane(vid), vid));
        }
    }

    [Fact]
    public void Vseki_vid_ima_poneje_edna_promenliva()
    {
        foreach (var vid in Enum.GetValues<SeoPageKind>())
        {
            Assert.NotEmpty(SeoTemplate.Promenlivi(vid));
        }
    }
}
