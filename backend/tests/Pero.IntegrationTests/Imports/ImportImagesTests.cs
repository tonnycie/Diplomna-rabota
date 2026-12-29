using System.Net.Http.Json;
using ImageMagick;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Models;
using Pero.Application.Imports;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Imports;

/// <summary>
/// Снимките при импорт (решение 7): теглят се и влизат в библиотеката през
/// същия поток като качването от панела. Тегличът е подменен с фалшив — тест,
/// който тегли от истинския интернет, е тест на чуждото CDN, не на нашия код.
/// Провалено тегление не спира реда, а се отчита.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ImportImagesTests
{
    private readonly PeroApiFactory _fabrika;

    public ImportImagesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>Тегли „от мрежата“: връща истинска снимка, а за `losha` — отказ.</summary>
    private sealed class FalshivTeglich : IImportImageDownloader
    {
        public Task<Result<DownloadedFile>> DownloadAsync(
            string url,
            CancellationToken cancellationToken = default)
        {
            if (url.Contains("losha", StringComparison.Ordinal))
            {
                return Task.FromResult(Result<DownloadedFile>.Failure(
                    "import.image_http", "сървърът върна 404."));
            }

            // Различен цвят за всеки адрес: дедупликацията по хеш иначе би
            // слепила двете снимки на един продукт.
            var sluchayni = System.Security.Cryptography.MD5.HashData(
                System.Text.Encoding.UTF8.GetBytes(url));

            using var snimka = new MagickImage(
                new MagickColor(sluchayni[0], sluchayni[1], sluchayni[2]),
                320,
                240);

            snimka.Format = MagickFormat.Jpeg;

            return Task.FromResult(Result<DownloadedFile>.Success(
                new DownloadedFile(snimka.ToByteArray(), Path.GetFileName(url))));
        }
    }

    [Fact]
    public async Task Snimkite_se_teglyat_v_bibliotekata_a_provalat_ne_spira_reda()
    {
        // Базата е готова чак след първия клиент на общата фабрика.
        await _fabrika.KlientAsync();

        // Същото приложение, само тегличът е фалшив.
        using var fabrika = _fabrika.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddSingleton<IImportImageDownloader>(new FalshivTeglich())));

        var klient = fabrika.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = false,
            });

        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        var csv = "Име,Код,Изображения\r\n"
            + "Снимков im2,IM2-SNIMKI,\"https://primer.bg/dobra-1.jpg, "
            + "https://primer.bg/losha.jpg, https://primer.bg/dobra-2.jpg\"\r\n";

        var kachen = await ImportTests.KachiAsync(
            klient, sesiya.AccessToken, System.Text.Encoding.UTF8.GetBytes(csv), "snimki.csv");

        await ImportTests.StartirayAsync(
            klient, sesiya.AccessToken, kachen.RunId, ImportTests.Mapvane(kachen));

        // Изпълнителят — от scope на фабриката с фалшивия теглич.
        using (var scope = fabrika.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ImportRunner>().RunAsync(kachen.RunId);
        }

        var sastoyanie = await ImportTests.SastoyanieAsync(klient, sesiya.AccessToken, kachen.RunId);

        Assert.Equal("Done", sastoyanie.Status);
        Assert.Equal(1, sastoyanie.Created);
        Assert.Equal(2, sastoyanie.ImagesDownloaded);
        Assert.Equal(1, sastoyanie.ImagesFailed);

        // Снимките са записи в библиотеката, вързани в галерията, главната първа.
        var galeriya = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.ProductImages
                .AsNoTracking()
                .Where(red => red.Product!.Name == "Снимков im2")
                .OrderBy(red => red.SortOrder)
                .ToListAsync();
        });

        Assert.Equal(2, galeriya.Count);
        Assert.Equal(Pero.Domain.Catalog.ProductImageRole.Main, galeriya[0].Role);

        var imaFayl = await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.MediaAssets.AnyAsync(red => red.Id == galeriya[0].MediaAssetId);
        });

        Assert.True(imaFayl);

        // Провалът е предупреждение по ред, не грешка.
        var greshki = await ImportTests.GreshkiAsync(klient, sesiya.AccessToken, kachen.RunId);

        Assert.Contains(greshki, red => red.Warning
            && red.Message.Contains("losha.jpg", StringComparison.Ordinal));
    }
}
