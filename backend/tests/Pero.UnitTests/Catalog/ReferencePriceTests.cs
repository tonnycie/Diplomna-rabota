using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class ReferencePriceTests
{
    private static readonly DateTimeOffset Sega = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static PricePoint Predi(int dni, decimal cena) =>
        new(Sega.AddDays(-dni), cena);

    [Fact]
    public void Bez_istoriya_nyama_zachertana_cena()
    {
        Assert.Null(ReferencePrice.Zachertana([], Sega, 100m));
    }

    /// <summary>
    /// Най-честият случай и най-лесният за изпускане: продукт, поскъпнал преди
    /// два месеца и непипан оттогава, няма НИТО ЕДИН ред вътре в прозореца — а
    /// цената му е била в сила през целия.
    /// </summary>
    [Fact]
    public void Cenata_v_sila_predi_prozoreca_se_broi()
    {
        var istoriya = new[] { Predi(60, 120m) };

        Assert.Equal(120m, ReferencePrice.NayNiska(istoriya, Sega));
    }

    [Fact]
    public void Nay_niskata_e_ot_prozoreca_a_ne_poslednata_predi_nego()
    {
        var istoriya = new[] { Predi(60, 90m), Predi(20, 140m), Predi(10, 120m) };

        // 90 е извън прозореца по стойност, но В СИЛА в началото му,
        // затова тя е най-ниската.
        Assert.Equal(90m, ReferencePrice.NayNiska(istoriya, Sega));
    }

    [Fact]
    public void Red_po_star_ot_prozoreca_ne_se_broi_dvaz()
    {
        var istoriya = new[] { Predi(90, 200m), Predi(60, 150m), Predi(5, 130m) };

        Assert.Equal(130m, ReferencePrice.NayNiska(istoriya, Sega));
    }

    /// <summary>
    /// Правилото за 30 дни: зачертаното число е най-ниската от прозореца, а не
    /// „редовната цена“. Магазин, вдигнал цената ден преди промоцията, не бива
    /// да я зачертава — точно това забранява чл. 6а.
    /// </summary>
    [Fact]
    public void Zachertana_e_nay_niskata_ot_prozoreca_ne_nay_visokata()
    {
        var istoriya = new[] { Predi(25, 100m), Predi(1, 160m) };

        Assert.Equal(100m, ReferencePrice.Zachertana(istoriya, Sega, 80m));
    }

    /// <summary>
    /// Историята пази и реда, с който е станало самото намаление — базата го
    /// пише при всяка промяна. Броен заедно с останалите, той прави най-ниската
    /// цена равна на текущата и зачертано не се полага НИКОГА веднага след
    /// намаление, тоест точно когато се полага.
    ///
    /// Останалите тестове тук подаваха история БЕЗ текущата цена и затова
    /// мълчаха; проверката на Етап 8 го намери през API-то.
    /// </summary>
    [Fact]
    public void Redat_na_samoto_namalenie_ne_otmenya_zachertanoto()
    {
        var istoriya = new[] { Predi(20, 130m), Predi(0, 100m) };

        Assert.Equal(130m, ReferencePrice.Zachertana(istoriya, Sega, 100m));
    }

    /// <summary>
    /// Но цена, която е била в сила и ПО-РАНО в прозореца, отменя зачертаното:
    /// 100 → 130 → 100 за един месец не е намаление, а връщане. Точно това
    /// забранява чл. 6а, и точно това отличава правилото от „редовната цена“.
    /// </summary>
    [Fact]
    public void Varnata_cena_ne_e_namalenie()
    {
        var istoriya = new[] { Predi(25, 100m), Predi(10, 130m), Predi(0, 100m) };

        Assert.Null(ReferencePrice.Zachertana(istoriya, Sega, 100m));
    }

    /// <summary>
    /// Две последователни записвания на една и съща цена (повторен запис от
    /// панела) не бива да местят началото на прозореца: отрязват се и двете.
    /// </summary>
    [Fact]
    public void Povtorniyat_zapis_na_sashtata_cena_ne_mesti_prozoreca()
    {
        var istoriya = new[] { Predi(20, 130m), Predi(1, 100m), Predi(0, 100m) };

        Assert.Equal(130m, ReferencePrice.Zachertana(istoriya, Sega, 100m));
    }

    [Fact]
    public void Bez_namalenie_nyama_zachertano()
    {
        var istoriya = new[] { Predi(20, 100m) };

        Assert.Null(ReferencePrice.Zachertana(istoriya, Sega, 100m));
        Assert.Null(ReferencePrice.Zachertana(istoriya, Sega, 120m));
    }

    [Fact]
    public void Procentat_se_zakraglya_nadolu()
    {
        // 100 → 81 е 19%, не 20%.
        Assert.Equal(19, ReferencePrice.Procent(100m, 81m));
        Assert.Equal(50, ReferencePrice.Procent(200m, 100m));
    }

    [Fact]
    public void Bez_zachertana_nyama_i_procent()
    {
        Assert.Null(ReferencePrice.Procent(null, 80m));
        Assert.Null(ReferencePrice.Procent(80m, 80m));
    }

    [Fact]
    public void Prozorecat_e_tochno_trideset_dni()
    {
        Assert.Equal(30, ReferencePrice.Prozorec.Days);
    }
}
