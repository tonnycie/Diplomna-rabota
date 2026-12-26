using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Pero.Application.Common.Interfaces;
using Pero.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Двете папки за файлове при старт (Р182): нито една не е празна и никоя не е
/// в другата.
///
/// Без втора `PeroApiFactory` и без променливи на средата: те са общи за всички
/// тестове в процеса и биха сменили папките и на другите. Вместо това се вдига
/// празен `Host` със същата регистрация, която ползва и API-то: така се вижда,
/// че стартът наистина спира, а не само че проверката я има.
/// </summary>
public class StorageFoldersTests
{
    [Fact]
    public async Task Podrazbiranite_papki_minavat()
    {
        // Без секции: важат стойностите в класовете с настройки.
        using var host = NovHost([]);

        await host.StartAsync();
        await host.StopAsync();
    }

    [Theory]
    [InlineData("storage/media", "storage/media")]
    [InlineData("storage/media", "storage/media/orders")]
    [InlineData("storage/orders/media", "storage/orders")]
    [InlineData("storage/media", "STORAGE/Media/")]
    // Различно написани, но същата папка: сравняват се пълните пътища.
    [InlineData("storage/media", "storage/orders/../media")]
    public async Task Zastapvashti_se_papki_spirat_starta(string media, string dokumenti)
    {
        var greshka = await OtkazPriStartAsync(media, dokumenti);

        // Текстът трябва да стига за поправката, значи казва и двата пътя.
        Assert.Contains("Media:Root", greshka);
        Assert.Contains("OrderDocuments:Root", greshka);
        Assert.Contains(Path.GetFullPath(media), greshka);
        Assert.Contains(Path.GetFullPath(dokumenti), greshka);
    }

    [Theory]
    [InlineData("", "storage/orders", "Media:Root")]
    [InlineData("  ", "storage/orders", "Media:Root")]
    [InlineData("storage/media", "", "OrderDocuments:Root")]
    [InlineData("storage/media", "  ", "OrderDocuments:Root")]
    public async Task Prazna_papka_spira_starta(string media, string dokumenti, string koya)
    {
        Assert.Contains(
            $"{koya} не бива да е празен",
            await OtkazPriStartAsync(media, dokumenti));
    }

    [Fact]
    public async Task Sasedni_papki_s_obshto_nachalo_na_imeto_minavat()
    {
        using var host = NovHost(Nastroyki("storage/media", "storage/media-2"));

        await host.StartAsync();
        await host.StopAsync();
    }

    [Fact]
    public void Dvete_hranilishta_sa_razlichni_uslugi()
    {
        using var host = NovHost([]);

        Assert.IsNotAssignableFrom<IOrderDocumentStorage>(
            host.Services.GetRequiredService<IMediaStorage>());
        Assert.IsNotAssignableFrom<IMediaStorage>(
            host.Services.GetRequiredService<IOrderDocumentStorage>());
    }

    private static async Task<string> OtkazPriStartAsync(string media, string dokumenti)
    {
        using var host = NovHost(Nastroyki(media, dokumenti));

        var greshka = await Record.ExceptionAsync(() => host.StartAsync());

        Assert.NotNull(greshka);

        return greshka.ToString();
    }

    private static Dictionary<string, string?> Nastroyki(string media, string dokumenti) => new()
    {
        ["Media:Root"] = media,
        ["OrderDocuments:Root"] = dokumenti,
    };

    private static IHost NovHost(Dictionary<string, string?> nastroyki)
    {
        var stroitel = Host.CreateEmptyApplicationBuilder(settings: null);

        stroitel.Configuration.AddInMemoryCollection(nastroyki);
        stroitel.Services.AddPeroFileStorage(stroitel.Configuration);

        return stroitel.Build();
    }
}
