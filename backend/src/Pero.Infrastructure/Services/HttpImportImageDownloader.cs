using Microsoft.Extensions.Logging;
using Pero.Application.Common.Models;
using Pero.Application.Imports;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Services;

/// <summary>
/// Тегли снимки по адрес от импортния файл (решение 7). Само http/https, с
/// таван на размера като на качване през панела — изтеглената снимка после
/// минава през СЪЩИЯ MediaService поток: подпис, дедупликация, версии.
///
/// Провалът е резултат, не изключение: едно недостъпно чуждо CDN не бива да
/// спира реда, камо ли целия импорт.
/// </summary>
public class HttpImportImageDownloader : IImportImageDownloader
{
    public const string ClientName = "import-images";

    private readonly IHttpClientFactory _fabrika;
    private readonly ILogger<HttpImportImageDownloader> _logger;

    public HttpImportImageDownloader(
        IHttpClientFactory fabrika,
        ILogger<HttpImportImageDownloader> logger)
    {
        _fabrika = fabrika;
        _logger = logger;
    }

    public async Task<Result<DownloadedFile>> DownloadAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var adres)
            || (adres.Scheme != Uri.UriSchemeHttp && adres.Scheme != Uri.UriSchemeHttps))
        {
            return Result<DownloadedFile>.Failure(
                "import.image_url", "адресът не е http/https.");
        }

        try
        {
            var klient = _fabrika.CreateClient(ClientName);

            using var otgovor = await klient.GetAsync(
                adres, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (!otgovor.IsSuccessStatusCode)
            {
                return Result<DownloadedFile>.Failure(
                    "import.image_http", $"сървърът върна {(int)otgovor.StatusCode}.");
            }

            if (otgovor.Content.Headers.ContentLength is { } dalzhina
                && dalzhina > MediaLimits.MaxFileBytes)
            {
                return Result<DownloadedFile>.Failure(
                    "import.image_too_large", "файлът е над тавана на библиотеката.");
            }

            await using var potok = await otgovor.Content.ReadAsStreamAsync(cancellationToken);
            using var pamet = new MemoryStream();

            var bufer = new byte[81920];

            while (true)
            {
                var broy = await potok.ReadAsync(bufer, cancellationToken);

                if (broy == 0)
                {
                    break;
                }

                if (pamet.Length + broy > MediaLimits.MaxFileBytes)
                {
                    return Result<DownloadedFile>.Failure(
                        "import.image_too_large", "файлът е над тавана на библиотеката.");
                }

                await pamet.WriteAsync(bufer.AsMemory(0, broy), cancellationToken);
            }

            return Result<DownloadedFile>.Success(
                new DownloadedFile(pamet.ToArray(), ImeOtAdresa(adres)));
        }
        catch (Exception izklyuchenie) when (izklyuchenie is HttpRequestException
            or TaskCanceledException
            or IOException)
        {
            _logger.LogWarning(izklyuchenie, "Снимката {Adres} не беше изтеглена.", url);

            return Result<DownloadedFile>.Failure("import.image_download", izklyuchenie.Message);
        }
    }

    private static string ImeOtAdresa(Uri adres)
    {
        var ime = Path.GetFileName(adres.AbsolutePath);

        return string.IsNullOrWhiteSpace(ime) ? "snimka.jpg" : Uri.UnescapeDataString(ime);
    }
}
