using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Купоните (Р131–Р134).
///
/// Предметът е ОТКАЗЪТ, не успехът: трите тавана дават три различни кода,
/// защото „купонът не важи“ без причина кара клиента да пробва същия код още
/// пет пъти.
/// </summary>
public class CouponRulesTests
{
    private static readonly DateTime Sega = new(2026, 12, 20, 14, 0, 0, DateTimeKind.Utc);

    private static CouponFacts Kupon(
        string vid = CouponKind.Procent,
        decimal stoynost = 0.15m,
        decimal minimalna = 0m,
        DateTime? ot = null,
        DateTime? do_ = null,
        int tavanObshto = 0,
        int tavanNaKlient = 0,
        string obhvat = CouponScope.Vsichko,
        bool aktiven = true) =>
        new("PROBA", vid, stoynost, minimalna, ot, do_, tavanObshto, tavanNaKlient, obhvat, aktiven);

    private static CartFacts Kolichka(
        decimal suma = 100m,
        decimal? vObhvata = null,
        int obshto = 0,
        int otKlienta = 0) =>
        new(suma, vObhvata ?? suma, obshto, otKlienta);

    // --- Сметката ------------------------------------------------------------

    [Fact]
    public void Procentat_svalya_dyal_ot_sumata()
    {
        var izhod = CouponRules.Proveri(Kupon(stoynost: 0.15m), Kolichka(suma: 200m), Sega);

        Assert.True(izhod.Vazhi);
        Assert.Equal(30m, izhod.Otstapka);
    }

    [Fact]
    public void Sumata_svalya_tochno_sebe_si()
    {
        var izhod = CouponRules.Proveri(
            Kupon(vid: CouponKind.Suma, stoynost: 10m),
            Kolichka(suma: 200m),
            Sega);

        Assert.True(izhod.Vazhi);
        Assert.Equal(10m, izhod.Otstapka);
    }

    /// <summary>
    /// Отстъпката никога не надхвърля онова, върху което важи. Поръчка с
    /// отрицателна сума не е поръчка, а искане магазинът да плати на клиента.
    /// </summary>
    [Fact]
    public void Otstapka_nad_sumata_se_ogranichava()
    {
        var izhod = CouponRules.Proveri(
            Kupon(vid: CouponKind.Suma, stoynost: 50m),
            Kolichka(suma: 30m),
            Sega);

        Assert.True(izhod.Vazhi);
        Assert.Equal(30m, izhod.Otstapka);
    }

    [Fact]
    public void Otstapkata_se_zakraglya_do_stotinka()
    {
        var izhod = CouponRules.Proveri(Kupon(stoynost: 0.13m), Kolichka(suma: 99.99m), Sega);

        // 99,99 × 0,13 = 12,9987 → 13,00
        Assert.Equal(13.00m, izhod.Otstapka);
    }

    /// <summary>
    /// При обхват „категория“ процентът пада върху ЧАСТТА, не върху цялата
    /// количка: купон за аксесоари не бива да сваля от цената на писалката.
    /// </summary>
    [Fact]
    public void Obhvatat_ogranichava_varhu_kakvo_pada_procentat()
    {
        var izhod = CouponRules.Proveri(
            Kupon(stoynost: 0.20m, obhvat: CouponScope.Kategoriya),
            Kolichka(suma: 200m, vObhvata: 50m),
            Sega);

        Assert.True(izhod.Vazhi);
        Assert.Equal(10m, izhod.Otstapka);
    }

    // --- Отказите ------------------------------------------------------------

    /// <summary>
    /// Изключеният купон се отказва като НЕСЪЩЕСТВУВАЩ. Отказ „изключен“ би
    /// потвърдил, че кодът е истински, и би подсказал на налучкващия, че е
    /// близо.
    /// </summary>
    [Fact]
    public void Izklyuchen_kupon_se_otkazva_kato_nesashtestvuvasht()
    {
        var izhod = CouponRules.Proveri(Kupon(aktiven: false), Kolichka(), Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.not_found", izhod.Kod);
        Assert.DoesNotContain("изключ", izhod.Prichina, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Kupon_predi_nachaloto_si_ne_vazhi()
    {
        var izhod = CouponRules.Proveri(
            Kupon(ot: Sega.AddDays(1)),
            Kolichka(),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.expired", izhod.Kod);
    }

    /// <summary>
    /// Крайната дата е ВКЛЮЧИТЕЛНО: купон „до 31 декември“ важи през целия
    /// 31-ви, не умира в полунощ срещу него.
    /// </summary>
    [Fact]
    public void Posledniyat_den_ot_sroka_vse_oshte_vazhi()
    {
        var izhod = CouponRules.Proveri(
            Kupon(do_: new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc)),
            Kolichka(),
            Sega);

        Assert.True(izhod.Vazhi);
    }

    [Fact]
    public void Denyat_sled_sroka_veche_ne_vazhi()
    {
        var izhod = CouponRules.Proveri(
            Kupon(do_: new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc)),
            Kolichka(),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.expired", izhod.Kod);
    }

    /// <summary>
    /// Прагът не просто отказва — казва КОЛКО ОСТАВА. Клиент, който научава,
    /// че му трябват още седем евро, обикновено ги добавя.
    /// </summary>
    [Fact]
    public void Pod_praga_otkazat_kazva_kolko_ostava()
    {
        var izhod = CouponRules.Proveri(
            Kupon(minimalna: 50m),
            Kolichka(suma: 43m),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.below_minimum", izhod.Kod);
        Assert.Contains("7,00", izhod.Prichina, StringComparison.Ordinal);
    }

    [Fact]
    public void Suma_tochno_na_praga_minava()
    {
        var izhod = CouponRules.Proveri(Kupon(minimalna: 50m), Kolichka(suma: 50m), Sega);

        Assert.True(izhod.Vazhi);
    }

    /// <summary>Трите тавана дават ТРИ РАЗЛИЧНИ кода (Р133).</summary>
    [Fact]
    public void Izcherpan_obsht_tavan_dava_svoy_kod()
    {
        var izhod = CouponRules.Proveri(
            Kupon(tavanObshto: 100),
            Kolichka(obshto: 100),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.limit_reached", izhod.Kod);
    }

    [Fact]
    public void Izcherpan_tavan_na_klienta_dava_drug_kod()
    {
        var izhod = CouponRules.Proveri(
            Kupon(tavanNaKlient: 1),
            Kolichka(otKlienta: 1),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.already_used", izhod.Kod);
    }

    [Fact]
    public void Nula_v_tavana_znachi_bez_tavan()
    {
        var izhod = CouponRules.Proveri(
            Kupon(tavanObshto: 0, tavanNaKlient: 0),
            Kolichka(obshto: 5_000, otKlienta: 99),
            Sega);

        Assert.True(izhod.Vazhi);
    }

    [Fact]
    public void Kupon_za_produkti_koito_gi_nyama_v_kolichkata_se_otkazva()
    {
        var izhod = CouponRules.Proveri(
            Kupon(obhvat: CouponScope.Kategoriya),
            Kolichka(suma: 200m, vObhvata: 0m),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.not_applicable", izhod.Kod);
    }

    /// <summary>
    /// Купон, чиято отстъпка се закръгля до нула, също е отказ: „приложен“
    /// купон, който не сваля нищо, е по-лош от отказан.
    /// </summary>
    [Fact]
    public void Otstapka_nula_e_otkaz()
    {
        var izhod = CouponRules.Proveri(
            Kupon(stoynost: 0.001m),
            Kolichka(suma: 1m),
            Sega);

        Assert.False(izhod.Vazhi);
        Assert.Equal("coupon.not_applicable", izhod.Kod);
    }

    [Fact]
    public void Vseki_otkaz_nosi_prichina_a_uspehat_ne()
    {
        var uspeh = CouponRules.Proveri(Kupon(), Kolichka(), Sega);

        Assert.Empty(uspeh.Kod);
        Assert.Empty(uspeh.Prichina);

        var otkaz = CouponRules.Proveri(Kupon(aktiven: false), Kolichka(), Sega);

        Assert.False(string.IsNullOrWhiteSpace(otkaz.Kod));
        Assert.False(string.IsNullOrWhiteSpace(otkaz.Prichina));
        Assert.Equal(0m, otkaz.Otstapka);
    }

    // --- Валидност на самия запис ---------------------------------------------

    /// <summary>
    /// Процентът е ДРОБ, както ставката на ДДС (Р110). „15“ вместо „0,15“ е
    /// същата печатна грешка и тук тя подарява петнайсет пъти цената.
    /// </summary>
    [Fact]
    public void Petnaiset_vmesto_nula_petnaiset_se_otkazva()
    {
        Assert.False(CouponRules.Validen(CouponKind.Procent, 15m, out var prichina));
        Assert.Contains("дроб", prichina, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CouponKind.Procent, 0.15)]
    [InlineData(CouponKind.Procent, 0.99)]
    [InlineData(CouponKind.Suma, 10)]
    [InlineData(CouponKind.Suma, 500)]
    public void Razumnite_stoynosti_minavat(string vid, double stoynost) =>
        Assert.True(CouponRules.Validen(vid, (decimal)stoynost, out _));

    [Theory]
    [InlineData(CouponKind.Procent, 0)]
    [InlineData(CouponKind.Procent, -0.1)]
    [InlineData(CouponKind.Suma, 0)]
    [InlineData(CouponKind.Suma, -5)]
    public void Nula_i_otricatelno_se_otkazvat(string vid, double stoynost) =>
        Assert.False(CouponRules.Validen(vid, (decimal)stoynost, out _));

    [Fact]
    public void Nepoznat_vid_se_otkazva() =>
        Assert.False(CouponRules.Validen("Izmislen", 0.15m, out _));

    /// <summary>
    /// Сума над единица е нормална (купон за 500 €), процент над единица — не.
    /// Същото число, различен смисъл.
    /// </summary>
    [Fact]
    public void Edno_i_sashto_chislo_e_valido_kato_suma_i_nevalido_kato_procent()
    {
        Assert.True(CouponRules.Validen(CouponKind.Suma, 15m, out _));
        Assert.False(CouponRules.Validen(CouponKind.Procent, 15m, out _));
    }
}
