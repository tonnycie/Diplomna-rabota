using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Audit;
using Pero.Domain.Orders;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Правилата за пратките и документите, които пази САМАТА БАЗА (Р181).
///
/// Крайни точки още няма, затова всичко се пише направо през контекста.
/// Триенето е с `ExecuteDeleteAsync`: с `Remove` EF може да откаже сам, преди
/// заявката да е тръгнала, и тестът би проверил него, а не чуждия ключ.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ShipmentsAndDocumentsTests
{
    /// <summary>Нарушен чужд ключ или проверка.</summary>
    private const int NarushenaVrazka = 547;

    /// <summary>Повторена стойност в уникален индекс.</summary>
    private const int PovtorenaStoynost = 2601;

    private static int _poreden;

    private readonly PeroApiFactory _fabrika;

    public ShipmentsAndDocumentsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Faktura_bez_pratka_i_tovaritelnica_s_pratka_se_zapisvat()
    {
        var porachka = await PorachkaAsync();
        var pratka = await PratkaAsync(porachka);

        var faktura = await ZapishiAsync(Dokument(porachka, null, OrderDocumentKind.Faktura));
        var tovaritelnica = await ZapishiAsync(
            Dokument(porachka, pratka, OrderDocumentKind.Tovaritelnica));

        var zapisani = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().OrderDocuments
                .AsNoTracking()
                .Where(red => red.OrderId == porachka.Id)
                .ToDictionaryAsync(red => red.Id));

        Assert.Equal(2, zapisani.Count);
        Assert.Null(zapisani[faktura.Id].ShipmentId);
        Assert.Equal(pratka.Id, zapisani[tovaritelnica.Id].ShipmentId);
        Assert.Equal(tovaritelnica.StoredPath, zapisani[tovaritelnica.Id].StoredPath);
    }

    [Fact]
    public async Task Tovaritelnica_bez_pratka_se_otkazva_ot_bazata()
    {
        var porachka = await PorachkaAsync();

        var greshka = await OtkazPriZapisAsync(
            Dokument(porachka, null, OrderDocumentKind.Tovaritelnica));

        Assert.Equal(NarushenaVrazka, greshka.Number);
        Assert.Contains("CK_OrderDocuments_TovaritelnicaSPratka", greshka.Message);
    }

    [Fact]
    public async Task Dokument_ne_moze_da_sochi_kam_pratka_na_druga_porachka()
    {
        var porachkaA = await PorachkaAsync();
        var porachkaB = await PorachkaAsync();
        var pratkaB = await PratkaAsync(porachkaB);

        var greshka = await OtkazPriZapisAsync(
            Dokument(porachkaA, pratkaB, OrderDocumentKind.Tovaritelnica));

        Assert.Equal(NarushenaVrazka, greshka.Number);
        Assert.Contains("FK_OrderDocuments_Shipments_ShipmentId_OrderId", greshka.Message);
    }

    [Fact]
    public async Task Dve_pratki_vsyaka_sas_svoyata_tovaritelnica()
    {
        var porachka = await PorachkaAsync();
        var parva = await PratkaAsync(porachka);
        var vtora = await PratkaAsync(porachka, ShipmentDirection.Obratno);

        var naParvata = await ZapishiAsync(
            Dokument(porachka, parva, OrderDocumentKind.Tovaritelnica));
        var naVtorata = await ZapishiAsync(
            Dokument(porachka, vtora, OrderDocumentKind.Tovaritelnica));

        Assert.Equal([naParvata.Id], await DokumentiNaPratkaAsync(parva));
        Assert.Equal([naVtorata.Id], await DokumentiNaPratkaAsync(vtora));
    }

    [Fact]
    public async Task Porachka_s_pratka_ne_se_trie()
    {
        var porachka = await PorachkaAsync();
        var pratka = await PratkaAsync(porachka);

        var greshka = await OtkazPriTrieneAsync(baza =>
            baza.Orders.Where(red => red.Id == porachka.Id));

        Assert.Equal(NarushenaVrazka, greshka.Number);
        Assert.Contains("FK_Shipments_Orders_OrderId", greshka.Message);
        Assert.True(await ImaAsync(baza => baza.Orders.Where(red => red.Id == porachka.Id)));
        Assert.True(await ImaAsync(baza => baza.Shipments.Where(red => red.Id == pratka.Id)));
    }

    [Fact]
    public async Task Porachka_samo_s_dokument_ne_se_trie()
    {
        var porachka = await PorachkaAsync();
        var faktura = await ZapishiAsync(Dokument(porachka, null, OrderDocumentKind.Faktura));

        var greshka = await OtkazPriTrieneAsync(baza =>
            baza.Orders.Where(red => red.Id == porachka.Id));

        Assert.Equal(NarushenaVrazka, greshka.Number);
        Assert.Contains("FK_OrderDocuments_Orders_OrderId", greshka.Message);
        Assert.True(await ImaAsync(baza => baza.Orders.Where(red => red.Id == porachka.Id)));
        Assert.True(await ImaAsync(baza =>
            baza.OrderDocuments.Where(red => red.Id == faktura.Id)));
    }

    [Fact]
    public async Task Pratka_s_dokument_ne_se_trie()
    {
        var porachka = await PorachkaAsync();
        var pratka = await PratkaAsync(porachka);
        var tovaritelnica = await ZapishiAsync(
            Dokument(porachka, pratka, OrderDocumentKind.Tovaritelnica));

        var greshka = await OtkazPriTrieneAsync(baza =>
            baza.Shipments.Where(red => red.Id == pratka.Id));

        Assert.Equal(NarushenaVrazka, greshka.Number);
        Assert.Contains("FK_OrderDocuments_Shipments_ShipmentId_OrderId", greshka.Message);
        Assert.True(await ImaAsync(baza => baza.Shipments.Where(red => red.Id == pratka.Id)));
        Assert.True(await ImaAsync(baza =>
            baza.OrderDocuments.Where(red => red.Id == tovaritelnica.Id)));
    }

    [Fact]
    public async Task Edin_fayl_ima_edin_zapis()
    {
        var porachka = await PorachkaAsync();
        var parvi = await ZapishiAsync(Dokument(porachka, null, OrderDocumentKind.Faktura));

        var vtori = Dokument(porachka, null, OrderDocumentKind.Faktura);
        vtori.StoredPath = parvi.StoredPath;

        var greshka = await OtkazPriZapisAsync(vtori);

        Assert.Equal(PovtorenaStoynost, greshka.Number);
        Assert.Contains("IX_OrderDocuments_StoredPath", greshka.Message);
    }

    [Fact]
    public async Task Nova_pratka_ostavya_red_v_dnevnika()
    {
        var porachka = await PorachkaAsync();
        var pratka = await PratkaAsync(porachka);

        var redove = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().Set<AuditLog>()
                .AsNoTracking()
                .Where(red => red.EntityId == pratka.Id.ToString())
                .Select(red => red.Action)
                .ToListAsync());

        Assert.Equal(["shipment.created"], redove);
    }

    // --- Помощници ------------------------------------------------------------

    /// <summary>
    /// Поръчка, писана направо в базата. Номерата са от 900000 нагоре, за да не
    /// се сблъскат с тези, които броячът дава на поръчките в другите тестове.
    /// </summary>
    private async Task<Order> PorachkaAsync()
    {
        var porachka = new Order
        {
            Id = Guid.CreateVersion7(),
            Number = OrderNumber.Sastavi(2026, 900_000 + Interlocked.Increment(ref _poreden)),
            Email = $"pratka-{Guid.NewGuid():N}@pero.test",
            AccessToken = Guid.NewGuid().ToString("N"),
        };

        await DobaviAsync(porachka);

        return porachka;
    }

    private async Task<Shipment> PratkaAsync(
        Order porachka,
        string posoka = ShipmentDirection.KamKlienta)
    {
        var pratka = new Shipment
        {
            Id = Guid.CreateVersion7(),
            OrderId = porachka.Id,
            Direction = posoka,
        };

        await DobaviAsync(pratka);

        return pratka;
    }

    private static OrderDocument Dokument(Order porachka, Shipment? pratka, string vid)
    {
        var id = Guid.CreateVersion7();

        return new OrderDocument
        {
            Id = id,
            OrderId = porachka.Id,
            ShipmentId = pratka?.Id,
            Kind = vid,
            FileName = $"{porachka.Number}.pdf",
            StoredPath = OrderDocumentPaths.For(id, porachka.Number, porachka.CreatedAt, vid),
            ContentType = "application/pdf",
            SizeBytes = 1024,
            CreatedAt = DateTimeOffset.UtcNow,
        };
    }

    private async Task<OrderDocument> ZapishiAsync(OrderDocument dokument)
    {
        await DobaviAsync(dokument);

        return dokument;
    }

    /// <summary>
    /// Всеки запис е в собствен контекст: така EF не знае за другите редове и
    /// отказът идва от базата, не от него.
    /// </summary>
    private Task DobaviAsync<T>(T zapis)
        where T : class =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            baza.Set<T>().Add(zapis);

            await baza.SaveChangesAsync();
        });

    private async Task<SqlException> OtkazPriZapisAsync(OrderDocument dokument)
    {
        var greshka = await Assert.ThrowsAsync<DbUpdateException>(() => DobaviAsync(dokument));

        Assert.False(await ImaAsync(baza =>
            baza.OrderDocuments.Where(red => red.Id == dokument.Id)));

        return Assert.IsType<SqlException>(greshka.InnerException);
    }

    private Task<SqlException> OtkazPriTrieneAsync<T>(Func<PeroDbContext, IQueryable<T>> koi)
        where T : class =>
        Assert.ThrowsAsync<SqlException>(() => _fabrika.SObhvatAsync(dostavchik =>
            koi(dostavchik.GetRequiredService<PeroDbContext>()).ExecuteDeleteAsync()));

    private Task<bool> ImaAsync<T>(Func<PeroDbContext, IQueryable<T>> koi)
        where T : class =>
        _fabrika.SObhvatAsync(dostavchik =>
            koi(dostavchik.GetRequiredService<PeroDbContext>()).AnyAsync());

    private Task<List<Guid>> DokumentiNaPratkaAsync(Shipment pratka) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().OrderDocuments
                .Where(red => red.ShipmentId == pratka.Id)
                .Select(red => red.Id)
                .ToListAsync());
}
