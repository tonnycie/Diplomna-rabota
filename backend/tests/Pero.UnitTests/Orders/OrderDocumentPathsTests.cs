using Pero.Domain.Media;
using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Пътят на документ към поръчка (Р182). Номерът на поръчката влиза в име на
/// папка, затова проверката му тук е пазач, а не удобство.
/// </summary>
public class OrderDocumentPathsTests
{
    private static readonly Guid Id = Guid.Parse("01932f4c-1234-7abc-8def-0123456789ab");

    private static readonly DateTimeOffset Porachana =
        new(2026, 12, 6, 14, 30, 0, TimeSpan.Zero);

    private const string Nomer = "PERO-2026-000123";

    [Fact]
    public void Patyat_e_po_mesec_porachka_i_vid()
    {
        Assert.Equal(
            "2026/12/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf",
            OrderDocumentPaths.For(Id, Nomer, Porachana, OrderDocumentKind.Tovaritelnica));

        Assert.Equal(
            "2026/12/PERO-2026-000123/invoice-01932f4c12347abc8def0123456789ab.pdf",
            OrderDocumentPaths.For(Id, Nomer, Porachana, OrderDocumentKind.Faktura));
    }

    [Fact]
    public void Mesecat_e_po_UTC()
    {
        // Половин час след полунощ в София на 1 януари е още декември по UTC.
        // Без превръщането папката би зависела от часовата зона на сървъра.
        var novaGodina = new DateTimeOffset(2027, 1, 1, 0, 30, 0, TimeSpan.FromHours(2));

        Assert.StartsWith(
            "2026/12/",
            OrderDocumentPaths.For(Id, Nomer, novaGodina, OrderDocumentKind.Faktura));
    }

    [Theory]
    [InlineData("PERO-2026-000001")]
    // `OrderNumber` не реже номер, прелял над шест цифри.
    [InlineData("PERO-2026-1234567")]
    [InlineData("PERO-2026-2147483647")]
    public void Validniyat_nomer_minava_i_sobstvenata_proverka(string nomer)
    {
        var pat = OrderDocumentPaths.For(Id, nomer, Porachana, OrderDocumentKind.Tovaritelnica);

        Assert.Contains($"/{nomer}/", pat);
        Assert.True(OrderDocumentPaths.IsSafe(pat));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData("../../PERO-2026-000123")]
    [InlineData("PERO-2026-000123/..")]
    [InlineData("PERO-2026-000123\\..")]
    [InlineData("PERO-2026-000123\0")]
    [InlineData("PERO-2026-000123\n")]
    // `OrderNumber.OpitayRazbor` прощава интервали и малки букви, защото чете
    // написаното от човек. Името на папка трябва да е точно едно.
    [InlineData(" PERO-2026-000123")]
    [InlineData("pero-2026-000123")]
    [InlineData("PERO-2026-123")]
    [InlineData("PERO-2026-0001234")]
    [InlineData("PERO-2026-000000")]
    [InlineData("PERO-1999-000123")]
    [InlineData("INV-2026-000123")]
    public void Nevaliden_nomer_hvarlya(string nomer)
    {
        Assert.Throws<ArgumentException>(() =>
            OrderDocumentPaths.For(Id, nomer, Porachana, OrderDocumentKind.Tovaritelnica));
    }

    [Fact]
    public void Lipsvasht_nomer_hvarlya()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            OrderDocumentPaths.For(Id, null!, Porachana, OrderDocumentKind.Tovaritelnica));
    }

    [Theory]
    [InlineData("")]
    [InlineData("waybill")]
    [InlineData("../Waybill")]
    [InlineData("Contract")]
    public void Nepoznat_vid_hvarlya(string vid)
    {
        Assert.Throws<ArgumentException>(() =>
            OrderDocumentPaths.For(Id, Nomer, Porachana, vid));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("..")]
    [InlineData("../../../etc/passwd")]
    [InlineData("2026/12/PERO-2026-000123/../../secrets.pdf")]
    [InlineData("2026/12/%2e%2e/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    // Обратна наклонена, абсолютни пътища и мрежово споделяне.
    [InlineData("2026\\12\\PERO-2026-000123\\waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("/2026/12/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("C:/2026/12/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("\\\\server\\share\\waybill-01932f4c12347abc8def0123456789ab.pdf")]
    // Нулев байт и нов ред накрая: `$` в .NET пуска втория, `\z` не го пуска.
    [InlineData("2026/12/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf\0")]
    [InlineData("2026/12/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf\n")]
    // Правилна форма с части, които този клас никога не строи.
    [InlineData("2026/13/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("2026/12/PERO-2026-000000/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("2026/12/PERO-2026-0001234/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("2026/12/pero-2026-000123/waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("2026/12/PERO-2026-000123/Waybill-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("2026/12/PERO-2026-000123/dogovor-01932f4c12347abc8def0123456789ab.pdf")]
    [InlineData("2026/12/PERO-2026-000123/waybill-01932f4c12347abc8def0123456789ab.html")]
    [InlineData("2026/12/PERO-2026-000123/waybill-.pdf")]
    // Път на снимка: двете хранилища не се разбират едно друго (Р182).
    [InlineData("2026/12/01932f4c12347abc8def0123456789ab.jpg")]
    [InlineData("2026/12/01932f4c12347abc8def0123456789ab.pdf")]
    public void Chuzhd_pat_ne_minava(string? pat)
    {
        Assert.False(OrderDocumentPaths.IsSafe(pat), $"Пътят „{pat}“ мина проверката, а не бива.");
    }

    [Fact]
    public void Hranilishteto_za_snimki_otkazva_pat_na_dokument()
    {
        foreach (var vid in OrderDocumentKind.Vsichki)
        {
            Assert.False(MediaPaths.IsSafe(OrderDocumentPaths.For(Id, Nomer, Porachana, vid)));
        }
    }
}
