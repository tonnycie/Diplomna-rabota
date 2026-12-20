using Microsoft.Extensions.Logging.Abstractions;
using Pero.Application.Checkout;
using Pero.Domain.Shipping;
using Pero.Infrastructure.Payments;

namespace Pero.IntegrationTests;

/// <summary>
/// Трите доставчика на плащане (Етап 11, Р118 и Р120).
///
/// Живеят тук, а не сред единичните тестове, по границата, която проектът пази
/// от Етап 0: `Pero.UnitTests` вижда САМО `Pero.Domain` и `Pero.Application`.
/// Реализациите са в `Pero.Infrastructure`, защото утре Stripe ще иска HTTP —
/// и препратка оттам към единичните тестове би отворила вратата за тест, който
/// пипа базата и се нарича единичен.
///
/// Тестовете обаче не искат нито база, нито фабрика: затова класът НЕ е в
/// `ApiCollection` и се пуска за милисекунди.
///
/// Предметът е ИЗХОДЪТ, не механиката: всеки от трите казва различно нещо за
/// това дали поръчката може да тръгне веднага. Наложеният платеж одобрява
/// (куриерът ще събере сумата), банковият превод чака (парите още ги няма), а
/// картата решава по правило, което демонстрацията трябва да може да покаже и
/// в трите изхода.
/// </summary>
public class PaymentProvidersTests
{
    private static PaymentRequest Zayavka(decimal suma) =>
        new(suma, "EUR", "PERO-2026-000123");

    private static SimulatedCardProvider Karta() =>
        new(NullLogger<SimulatedCardProvider>.Instance);

    // --- Кой какво обслужва -------------------------------------------------

    [Fact]
    public async Task Vseki_dostavchik_obsluzhva_tochno_svoya_kod()
    {
        var nalozhen = new CashOnDeliveryProvider();
        var prevod = new BankTransferProvider();
        var karta = Karta();

        Assert.True(nalozhen.Obsluzhva(PaymentCodes.NalozhenPlatezh));
        Assert.False(nalozhen.Obsluzhva(PaymentCodes.BankovPrevod));
        Assert.False(nalozhen.Obsluzhva(PaymentCodes.Karta));

        Assert.True(prevod.Obsluzhva(PaymentCodes.BankovPrevod));
        Assert.False(prevod.Obsluzhva(PaymentCodes.NalozhenPlatezh));

        Assert.True(karta.Obsluzhva(PaymentCodes.Karta));
        Assert.False(karta.Obsluzhva(PaymentCodes.NalozhenPlatezh));

        await Task.CompletedTask;
    }

    // --- Офлайн плащанията --------------------------------------------------

    /// <summary>
    /// Наложеният платеж одобрява веднага: парите идват при доставката, но
    /// поръчката може да тръгне сега.
    /// </summary>
    [Fact]
    public async Task Nalozheniyat_platezh_odobryava_vednaga()
    {
        var rezultat = await new CashOnDeliveryProvider().ChargeAsync(Zayavka(86.40m));

        Assert.Equal(PaymentOutcome.Odobreno, rezultat.Outcome);
        Assert.Null(rezultat.Message);

        // Референцията е номерът на поръчката: при офлайн плащане няма чужда
        // система, в която да се търси, а търговецът ще сверява точно него с
        // разписката на куриера.
        Assert.Equal("PERO-2026-000123", rezultat.Reference);
    }

    /// <summary>
    /// Банковият превод ЧАКА (Р118). Отделна реализация от наложения платеж
    /// именно заради този различен изход.
    /// </summary>
    [Fact]
    public async Task Bankoviyat_prevod_chaka_i_kazva_zashto()
    {
        var rezultat = await new BankTransferProvider().ChargeAsync(Zayavka(86.40m));

        Assert.Equal(PaymentOutcome.Chaka, rezultat.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(rezultat.Message));
    }

    // --- Симулираната карта (критерий 12) -----------------------------------

    /// <summary>
    /// Трите изхода. Решава ПОСЛЕДНАТА ЦИФРА на стотинките, за да може
    /// демонстрацията да покаже всеки случай, без да чака случайност.
    /// </summary>
    [Theory]
    [InlineData(10.01, PaymentOutcome.Otkazano)]
    [InlineData(99.91, PaymentOutcome.Otkazano)]
    [InlineData(10.02, PaymentOutcome.Chaka)]
    [InlineData(7.12, PaymentOutcome.Chaka)]
    [InlineData(10.00, PaymentOutcome.Odobreno)]
    [InlineData(86.40, PaymentOutcome.Odobreno)]
    [InlineData(19.99, PaymentOutcome.Odobreno)]
    public async Task Kartata_vrashta_i_trite_izhoda(decimal suma, PaymentOutcome ochakvan)
    {
        var rezultat = await Karta().ChargeAsync(Zayavka(suma));

        Assert.Equal(ochakvan, rezultat.Outcome);
    }

    [Fact]
    public async Task Otkazanoto_i_chakashtoto_nosyat_obyasnenie_a_odobrenoto_ne()
    {
        var karta = Karta();

        var otkazano = await karta.ChargeAsync(Zayavka(10.01m));
        var chaka = await karta.ChargeAsync(Zayavka(10.02m));
        var odobreno = await karta.ChargeAsync(Zayavka(10.00m));

        Assert.False(string.IsNullOrWhiteSpace(otkazano.Message));
        Assert.False(string.IsNullOrWhiteSpace(chaka.Message));

        // Одобреното няма какво да обясни: съобщение при успех е шум, който
        // кара клиента да търси проблем там, където няма.
        Assert.Null(odobreno.Message);
    }

    /// <summary>
    /// Референцията е различна за всяко плащане и се познава като симулирана.
    /// Референция, която изглежда като истинска банкова, е по-опасна от
    /// липсваща: някой ще я потърси в извлечение.
    /// </summary>
    [Fact]
    public async Task Referenciyata_na_kartata_e_unikalna_i_lichi_che_e_simulirana()
    {
        var karta = Karta();

        var parvo = await karta.ChargeAsync(Zayavka(10.00m));
        var vtoro = await karta.ChargeAsync(Zayavka(10.00m));

        Assert.StartsWith("SIM-", parvo.Reference, StringComparison.Ordinal);
        Assert.NotEqual(parvo.Reference, vtoro.Reference);
    }

    /// <summary>
    /// Закръгляването е „от нулата“, не банково: 10,005 € дава 1001 стотинки,
    /// тоест отказано. Банковото закръгляване би дало 1000 и одобрено — и
    /// същата сума би се държала различно на различни машини.
    /// </summary>
    [Fact]
    public async Task Stotinkite_se_zakraglyat_ot_nulata()
    {
        var rezultat = await Karta().ChargeAsync(Zayavka(10.005m));

        Assert.Equal(PaymentOutcome.Otkazano, rezultat.Outcome);
    }
}
