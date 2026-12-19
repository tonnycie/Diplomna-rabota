using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class DeliveryDateTests
{
    private const int ChasNaPriklyuchvane = 16;

    private static DateTimeOffset Moment(int godina, int mesec, int den, int chas) =>
        new(new DateTime(godina, mesec, den, chas, 0, 0), TimeSpan.FromHours(2));

    [Fact]
    public void Porachka_predi_chasa_tragva_sashtiya_den()
    {
        // Понеделник, 2 февруари 2026, 10:00. Срок един работен ден → вторник.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 2, 10), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 3), prozorec.Ot);
        Assert.True(prozorec.EdinDen);
    }

    /// <summary>
    /// Критерий 4: поръчка след часа на приключване получава дата един работен
    /// ден по-късно. Това е разликата между „утре“ и „вдругиден“, и тя е
    /// причината магазини да се извиняват.
    /// </summary>
    [Fact]
    public void Porachka_sled_chasa_tragva_na_sledvashtiya_raboten_den()
    {
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 2, 17), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 4), prozorec.Ot);
    }

    [Fact]
    public void Tochno_na_chasa_veche_e_kasno()
    {
        // 16:00 е ВЪН: `>=`, не `>`. Инак поръчка в 16:00:00 минава, а в
        // 16:00:01 не — разлика, която никой не може да обясни на клиент.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 2, 16), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 4), prozorec.Ot);
    }

    [Fact]
    public void Porachka_v_petak_vecher_tragva_v_ponedelnik()
    {
        // Петък, 6 февруари 2026, 18:00 → тръгва понеделник 9 → доставка вторник 10.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 6, 18), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 10), prozorec.Ot);
    }

    [Fact]
    public void Porachka_v_sabota_tragva_v_ponedelnik()
    {
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 7, 10), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 10), prozorec.Ot);
    }

    /// <summary>
    /// Критерий 3: датата прескача празник. 3 март 2026 е вторник.
    /// </summary>
    [Fact]
    public void Datata_preskacha_praznik()
    {
        // Понеделник, 2 март, 10:00. Срок един работен ден: вторник е 3 март
        // (Освобождението), значи доставката е сряда 4 март.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 3, 2, 10), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 3, 4), prozorec.Ot);
    }

    [Fact]
    public void Datata_preskacha_i_chetirite_dni_okolo_Velikden()
    {
        // Четвъртък, 9 април 2026, 10:00. Петък 10, събота 11, Великден 12 и
        // понеделник 13 са неработни → първият работен е вторник 14.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 4, 9, 10), 1, 1, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 4, 14), prozorec.Ot);
    }

    [Fact]
    public void Nulev_srok_znachi_sashtiya_den()
    {
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 2, 10), 0, 0, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 2), prozorec.Ot);
    }

    [Fact]
    public void Diapazonat_dava_dve_razlichni_dati()
    {
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 2, 10), 1, 2, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2026, 2, 3), prozorec.Ot);
        Assert.Equal(new DateOnly(2026, 2, 4), prozorec.Do);
        Assert.False(prozorec.EdinDen);
    }

    [Fact]
    public void Maksimumat_nikoga_ne_e_pred_minimuma()
    {
        // Разменени числа не бива да дадат прозорец наопаки.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 2, 2, 10), 3, 1, ChasNaPriklyuchvane);

        Assert.True(prozorec.Do >= prozorec.Ot);
    }

    /// <summary>
    /// Поръчка на 30 декември се доставя през януари. Набор с празници само за
    /// текущата година би пропуснал Нова година — и магазинът би обещал
    /// доставка на 1 януари.
    /// </summary>
    [Fact]
    public void Prez_novata_godina_praznicite_na_sledvashtata_sa_predvideni()
    {
        // Сряда, 30 декември 2026, 10:00. Четвъртък 31 е работен, петък
        // 1 януари е празник, събота и неделя също → доставката при срок два
        // работни дни е понеделник, 4 януари 2027.
        var prozorec = DeliveryDate.Prozorec(Moment(2026, 12, 30, 10), 2, 2, ChasNaPriklyuchvane);

        Assert.Equal(new DateOnly(2027, 1, 4), prozorec.Ot);
    }

    [Fact]
    public void Praznicite_za_dve_godini_sadarzhat_i_dvete()
    {
        var praznici = DeliveryDate.PrazniciZa(2026, 2027);

        Assert.Contains(new DateOnly(2026, 3, 3), praznici);
        Assert.Contains(new DateOnly(2027, 3, 3), praznici);
    }
}
