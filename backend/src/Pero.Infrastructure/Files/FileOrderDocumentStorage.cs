using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Files;

/// <summary>
/// Хранилището на документите към поръчките върху файловата система. Приема
/// само пътища от `OrderDocumentPaths` (Р182).
/// </summary>
public class FileOrderDocumentStorage : FolderFileStorage, IOrderDocumentStorage
{
    public FileOrderDocumentStorage(
        IOptions<OrderDocumentStorageOptions> nastroyki,
        ILogger<FileOrderDocumentStorage> logger)
        : base(nastroyki.Value.Root, OrderDocumentPaths.IsSafe, logger)
    {
    }
}
