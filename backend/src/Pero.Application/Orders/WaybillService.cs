using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;

namespace Pero.Application.Orders;

/// <param name="FileName">Името при изтегляне; пътят на диска не се строи от него.</param>
public record WaybillFile(byte[] Content, string FileName, string ContentType);

/// <summary>Товарителницата на поръчка — PDF за печат (Р235).</summary>
public interface IWaybillService
{
    /// <summary>
    /// При ПЪРВОТО искане генерира, записва файла и реда в `OrderDocument`;
    /// при следващите връща записания файл. Издаден документ не се издава
    /// наново — затова и в `OrderDocument` остава точно един ред Waybill.
    /// </summary>
    Task<Result<WaybillFile>> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public class WaybillService : IWaybillService
{
    private const string PdfContentType = "application/pdf";

    private readonly IPeroDbContext _context;
    private readonly IOrderDocumentStorage _hranilishte;
    private readonly ICurrentUser _tekusht;
    private readonly IDateTime _clock;

    public WaybillService(
        IPeroDbContext context,
        IOrderDocumentStorage hranilishte,
        ICurrentUser tekusht,
        IDateTime clock)
    {
        _context = context;
        _hranilishte = hranilishte;
        _tekusht = tekusht;
        _clock = clock;
    }

    public async Task<Result<WaybillFile>> GetAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var porachka = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == orderId, cancellationToken);

        if (porachka is null)
        {
            return Result<WaybillFile>.Failure("order.not_found", "Няма такава поръчка.");
        }

        var zapis = await _context.OrderDocuments
            .FirstOrDefaultAsync(
                red => red.OrderId == orderId && red.Kind == OrderDocumentKind.Tovaritelnica,
                cancellationToken);

        if (zapis is not null && _hranilishte.Exists(zapis.StoredPath))
        {
            await using var potok = _hranilishte.OpenRead(zapis.StoredPath);
            using var pamet = new MemoryStream();

            await potok.CopyToAsync(pamet, cancellationToken);

            return Result<WaybillFile>.Success(
                new WaybillFile(pamet.ToArray(), zapis.FileName, PdfContentType));
        }

        var pdf = WaybillDocument.Generiray(await FaktiAsync(porachka, cancellationToken));

        if (zapis is not null)
        {
            // Записът го има, файлът го няма — изтрито хранилище например.
            // Файлът се ражда наново на СЪЩИЯ път: документът е издаден
            // веднъж и втори ред би казал, че са издавани два.
            await ZapishiAsync(zapis.StoredPath, pdf, cancellationToken);

            return Result<WaybillFile>.Success(
                new WaybillFile(pdf, zapis.FileName, PdfContentType));
        }

        var dokumentId = Guid.CreateVersion7();
        var pat = OrderDocumentPaths.For(
            dokumentId,
            porachka.Number,
            porachka.CreatedAt,
            OrderDocumentKind.Tovaritelnica);

        await ZapishiAsync(pat, pdf, cancellationToken);

        // Товарителницата е документ НА пратка (Р181) и базата го налага с
        // CHECK: без пратка ред не влиза. Затова първото издаване РАЖДА и
        // пратката, когато поръчката още няма — точно това е моментът, в
        // който тя става нещо, което пътува.
        var pratka = await _context.Shipments
            .AsNoTracking()
            .Where(red => red.OrderId == porachka.Id)
            .OrderBy(red => red.CreatedAt)
            .Select(red => (Guid?)red.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (pratka is null)
        {
            var nova = new Shipment
            {
                Id = Guid.CreateVersion7(),
                OrderId = porachka.Id,
                Direction = ShipmentDirection.KamKlienta,
                Status = ShipmentStatus.Sazdadena,
                Carrier = porachka.Carrier,
                TrackingNumber = porachka.TrackingNumber,
            };

            _context.Shipments.Add(nova);
            pratka = nova.Id;
        }

        var imeNaFayla = $"tovaritelnica-{porachka.Number}.pdf";

        _context.OrderDocuments.Add(new OrderDocument
        {
            Id = dokumentId,
            OrderId = porachka.Id,
            ShipmentId = pratka,
            Kind = OrderDocumentKind.Tovaritelnica,
            FileName = imeNaFayla,
            StoredPath = pat,
            ContentType = PdfContentType,
            SizeBytes = pdf.LongLength,
            CreatedAt = _clock.Now,
            UserId = _tekusht.UserId,
            UserEmail = _tekusht.Email,
        });

        await _context.SaveChangesAsync(cancellationToken);

        return Result<WaybillFile>.Success(new WaybillFile(pdf, imeNaFayla, PdfContentType));
    }

    private async Task ZapishiAsync(string pat, byte[] pdf, CancellationToken cancellationToken)
    {
        using var potok = new MemoryStream(pdf, writable: false);

        await _hranilishte.SaveAsync(pat, potok, cancellationToken);
    }

    /// <summary>
    /// Данните на подателя идват от настройките на магазина (`Site.*`), както
    /// при фактурата: адрес, зашит в кода, остава верен до първото преместване.
    /// </summary>
    private async Task<WaybillFakti> FaktiAsync(Order porachka, CancellationToken cancellationToken)
    {
        var klyuchove = new[] { "Site.Name", "Site.Address", "Site.Email", "Site.Phone" };

        var nastroyki = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);

        string Vzemi(string klyuch, string poPodrazbirane = "")
        {
            var stoynost = nastroyki.GetValueOrDefault(klyuch);

            return string.IsNullOrWhiteSpace(stoynost) ? poPodrazbirane : stoynost;
        }

        return new WaybillFakti(
            porachka.Number,
            porachka.CreatedAt,
            Vzemi("Site.Name", "Перо"),
            Vzemi("Site.Address"),
            Vzemi("Site.Email"),
            Vzemi("Site.Phone"),
            porachka.CustomerName,
            porachka.Phone,
            porachka.OfficeLabel,
            porachka.City,
            porachka.Street,
            porachka.PostalCode,
            porachka.ShippingName,
            porachka.TrackingNumber,
            porachka.PaymentCode == PaymentCodes.NalozhenPlatezh,
            porachka.Total);
    }
}
