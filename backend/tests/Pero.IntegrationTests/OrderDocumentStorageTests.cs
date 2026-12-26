using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Orders;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Хранилището за документи е отделно от това за снимките (Р182). Документът
/// носи име, телефон и адрес, а `/media/{id}` се отваря без вход.
/// </summary>
[Collection(ApiCollection.Ime)]
public class OrderDocumentStorageTests
{
    private readonly PeroApiFactory _fabrika;

    public OrderDocumentStorageTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public Task Dokumentat_se_zapisva_chete_i_trie() =>
        SHranilishtataAsync(async (dokumenti, _) =>
        {
            var pat = NovPat(Guid.CreateVersion7());
            var sadarzhanie = Encoding.UTF8.GetBytes("%PDF-1.7 проба");

            Assert.False(dokumenti.Exists(pat));

            await dokumenti.SaveAsync(pat, new MemoryStream(sadarzhanie));

            Assert.True(dokumenti.Exists(pat));
            Assert.Equal(sadarzhanie, await ProchetiAsync(dokumenti, pat));

            dokumenti.Delete(pat);

            Assert.False(dokumenti.Exists(pat));

            // Второ изтриване не е грешка: редът и файлът могат да се разминат.
            dokumenti.Delete(pat);
        });

    [Fact]
    public Task Hranilishteto_za_snimki_ne_otvarya_dokument() =>
        SHranilishtataAsync(async (dokumenti, snimki) =>
        {
            var pat = NovPat(Guid.CreateVersion7());

            await dokumenti.SaveAsync(pat, new MemoryStream([1, 2, 3]));

            try
            {
                Assert.Throws<ArgumentException>(() => snimki.OpenRead(pat));
                Assert.Throws<ArgumentException>(() => snimki.Exists(pat));
                Assert.Throws<ArgumentException>(() => snimki.Delete(pat));
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    snimki.SaveAsync(pat, new MemoryStream([4])));

                Assert.Equal([1, 2, 3], await ProchetiAsync(dokumenti, pat));
            }
            finally
            {
                dokumenti.Delete(pat);
            }
        });

    [Theory]
    [InlineData("2026/12/01932f4c12347abc8def0123456789ab.jpg")]
    [InlineData("../../appsettings.json")]
    [InlineData("C:/Windows/win.ini")]
    public Task Hranilishteto_za_dokumenti_otkazva_chuzhd_pat(string pat) =>
        SHranilishtataAsync((dokumenti, _) =>
        {
            Assert.Throws<ArgumentException>(() => dokumenti.OpenRead(pat));
            Assert.Throws<ArgumentException>(() => dokumenti.Delete(pat));

            return Task.CompletedTask;
        });

    [Fact]
    public async Task Publichniyat_adres_ne_poznava_dokumenti()
    {
        var klient = await _fabrika.KlientAsync();
        var id = Guid.CreateVersion7();
        var pat = NovPat(id);

        await SHranilishtataAsync((dokumenti, _) =>
            dokumenti.SaveAsync(pat, new MemoryStream([1, 2, 3])));

        try
        {
            using var otgovor = await klient.GetAsync($"/media/{id}");

            Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        }
        finally
        {
            await SHranilishtataAsync((dokumenti, _) =>
            {
                dokumenti.Delete(pat);

                return Task.CompletedTask;
            });
        }
    }

    private static string NovPat(Guid id) => OrderDocumentPaths.For(
        id, "PERO-2026-000123", DateTimeOffset.UtcNow, OrderDocumentKind.Tovaritelnica);

    private static async Task<byte[]> ProchetiAsync(IOrderDocumentStorage hranilishte, string pat)
    {
        await using var potok = hranilishte.OpenRead(pat);
        using var pamet = new MemoryStream();

        await potok.CopyToAsync(pamet);

        return pamet.ToArray();
    }

    private Task SHranilishtataAsync(Func<IOrderDocumentStorage, IMediaStorage, Task> rabota) =>
        _fabrika.SObhvatAsync(dostavchik => rabota(
            dostavchik.GetRequiredService<IOrderDocumentStorage>(),
            dostavchik.GetRequiredService<IMediaStorage>()));
}
