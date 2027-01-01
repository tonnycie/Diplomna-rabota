using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Кодът в „Анализи → Кодове за отстъпка“ (задача „Анализи → четири
/// справки“, 2.4): видът, валидността по българския ден и състоянието.
/// </summary>
public class CouponReportTests
{
    /// <summary>Полунощ по българско време — както формата в „Купони“ пази датите.</summary>
    private static DateTimeOffset Polunosht(int g, int m, int d) =>
        new(g, m, d, 0, 0, 0, TimeSpan.FromHours(2));

    [Theory]
    [InlineData(CouponKind.Procent, 0.15, "Процент · 15%")]
    [InlineData(CouponKind.Procent, 0.125, "Процент · 12,5%")]
    [InlineData(CouponKind.Procent, 0.10, "Процент · 10%")]
    [InlineData(CouponKind.Suma, 10, "Сума · 10,00 €")]
    [InlineData(CouponKind.Suma, 5, "Сума · 5,00 €")]
    public void Vidat(string vid, double stoynost, string ochakvano) =>
        Assert.Equal(ochakvano, CouponReport.Vid(vid, (decimal)stoynost));

    [Fact]
    public void Validnostta_v_edin_mesec()
    {
        Assert.Equal("1–31 дек. 2026", CouponReport.Validnost(Polunosht(2026, 12, 1), Polunosht(2026, 12, 31)));
    }

    [Fact]
    public void Validnostta_v_razlichni_meseci_i_godini()
    {
        Assert.Equal("15 ноем. – 31 дек. 2026", CouponReport.Validnost(Polunosht(2026, 11, 15), Polunosht(2026, 12, 31)));
        Assert.Equal("15 дек. 2025 – 10 ян. 2026", CouponReport.Validnost(Polunosht(2025, 12, 15), Polunosht(2026, 1, 10)));
    }

    [Fact]
    public void Validnostta_s_edin_kray_i_bez_krayshta()
    {
        Assert.Equal("от 01.12.2026", CouponReport.Validnost(Polunosht(2026, 12, 1), null));
        Assert.Equal("до 31.12.2026", CouponReport.Validnost(null, Polunosht(2026, 12, 31)));
        Assert.Equal("безсрочен", CouponReport.Validnost(null, null));
    }

    /// <summary>Полунощ на 1 декември в София е 30 ноември по UTC: денят е българският.</summary>
    [Fact]
    public void Denyat_e_balgarskiyat()
    {
        var utc = new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero);

        Assert.Equal("от 01.12.2026", CouponReport.Validnost(utc, null));
    }

    [Fact]
    public void Posledniyat_den_e_vklyuchitelno()
    {
        var ot = Polunosht(2024, 12, 1);
        var doKoga = Polunosht(2024, 12, 31);

        Assert.Equal(CouponState.Valid, CouponReport.Sastoyanie(true, ot, doKoga, 0, 0, new DateOnly(2024, 12, 31)));
        Assert.Equal(CouponState.Expired, CouponReport.Sastoyanie(true, ot, doKoga, 0, 0, new DateOnly(2025, 1, 1)));
        Assert.Equal(CouponState.Valid, CouponReport.Sastoyanie(true, ot, doKoga, 0, 0, new DateOnly(2024, 12, 1)));
        Assert.Equal(CouponState.NotStarted, CouponReport.Sastoyanie(true, ot, doKoga, 0, 0, new DateOnly(2024, 11, 30)));
    }

    [Fact]
    public void Izcherpan_i_bezsrochen()
    {
        Assert.Equal(CouponState.Exhausted, CouponReport.Sastoyanie(true, null, null, 3, 3, new DateOnly(2026, 1, 1)));
        Assert.Equal(CouponState.Valid, CouponReport.Sastoyanie(true, null, null, 3, 2, new DateOnly(2026, 1, 1)));
        Assert.Equal(CouponState.Valid, CouponReport.Sastoyanie(true, null, null, 0, 500, new DateOnly(2026, 1, 1)));
    }

    /// <summary>Редът при няколко причини е като `zashtoNeVazhi`: изключен, още не, изтекъл, изчерпан.</summary>
    [Fact]
    public void Redat_pri_nyakolko_prichini()
    {
        var dnes = new DateOnly(2026, 6, 1);

        Assert.Equal(CouponState.Disabled, CouponReport.Sastoyanie(false, Polunosht(2026, 7, 1), Polunosht(2026, 5, 1), 1, 1, dnes));
        Assert.Equal(CouponState.NotStarted, CouponReport.Sastoyanie(true, Polunosht(2026, 7, 1), Polunosht(2026, 5, 1), 1, 1, dnes));
        Assert.Equal(CouponState.Expired, CouponReport.Sastoyanie(true, null, Polunosht(2026, 5, 1), 1, 1, dnes));
        Assert.Equal(CouponState.Exhausted, CouponReport.Sastoyanie(true, null, null, 1, 1, dnes));
    }

    [Theory]
    [InlineData(CouponState.Valid, "")]
    [InlineData(CouponState.NotStarted, "още не е започнал")]
    [InlineData(CouponState.Expired, "изтекъл")]
    [InlineData(CouponState.Disabled, "изключен")]
    [InlineData(CouponState.Exhausted, "изчерпан")]
    public void Tekstat_na_sastoyanieto(string sastoyanie, string tekst) =>
        Assert.Equal(tekst, CouponReport.TekstNaSastoyanieto(sastoyanie));

    // --- Ключът на кода (решение 7) — един и същ за „Поръчки“ и „Кодове“ ---------------

    private static readonly Guid Kupon = Guid.Parse("5f2c8a3e-1b7d-4c9a-9e61-0d4b2a7c3f10");

    [Fact]
    public void Klyuchat_e_kuponat_kogato_go_ima_kakavto_i_da_e_tekstat()
    {
        Assert.Equal("c:" + Kupon, CouponReport.Klyuch(Kupon, "SPRPREDI"));
        Assert.Equal("c:" + Kupon, CouponReport.Klyuch(Kupon, "spr10"));
        Assert.Equal("c:" + Kupon, CouponReport.Klyuch(Kupon, null));
        Assert.Equal("c:" + Kupon, CouponReport.Klyuch(Kupon, "   "));
    }

    [Theory]
    [InlineData("SPRSTAR", "t:SPRSTAR")]
    [InlineData("sprstar", "t:SPRSTAR")]
    [InlineData("  SprStar ", "t:SPRSTAR")]
    public void Bez_kupon_klyuchat_e_tekstat_bez_krayni_intervali_s_glavni(string tekst, string ochakvano) =>
        Assert.Equal(ochakvano, CouponReport.Klyuch(null, tekst));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t ")]
    public void Prazen_tekst_bez_kupon_e_bez_kod(string? tekst)
    {
        Assert.Null(CouponReport.Klyuch(null, tekst));
        Assert.Null(CouponReport.Tekst(tekst));
    }

    /// <summary>Текстът в реда на „Поръчки“ е този от поръчката — само без интервалите в краищата.</summary>
    [Fact]
    public void Tekstat_ostava_kakto_e_v_porachkata_bez_krayni_intervali()
    {
        Assert.Equal("SprStar", CouponReport.Tekst("  SprStar "));
    }

    /// <summary>Условието за базата („С код за отстъпка“) е същото като ключа: има код точно когато има ключ.</summary>
    [Theory]
    [InlineData(true, null)]
    [InlineData(true, "   ")]
    [InlineData(true, "SPR10")]
    [InlineData(false, "SPR10")]
    [InlineData(false, " spr5 ")]
    [InlineData(false, null)]
    [InlineData(false, "")]
    [InlineData(false, "   ")]
    public void Uslovieto_za_bazata_e_kato_klyucha(bool sKupon, string? tekst)
    {
        var porachka = new Order { CouponId = sKupon ? Kupon : null, CouponCode = tekst };

        Assert.Equal(CouponReport.Klyuch(porachka.CouponId, porachka.CouponCode) is not null, CouponReport.SKod.Compile()(porachka));
    }
}
