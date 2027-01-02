using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Броячът на SQL заявките — същият като в `AnaliziProduktiTests`: ОТДЕЛЕН
/// контекст към същата база с прихващач, защото нова `PeroApiFactory` би
/// изтрила базата.
/// </summary>
public sealed class BrayachNaSql : DbCommandInterceptor
{
    public int Broy;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref Broy);

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <summary>Контекстът с брояча и часовникът на приложението — за услуга, създадена направо.</summary>
    public static async Task<T> SBrayachAsync<T>(
        PeroApiFactory fabrika,
        Func<PeroDbContext, IDateTime, BrayachNaSql, Task<T>> rabota) =>
        await fabrika.SObhvatAsync(async dostavchik =>
        {
            var brayach = new BrayachNaSql();
            var vrazka = Environment.GetEnvironmentVariable("ConnectionStrings__PeroDb")!;
            var nastroyki = new DbContextOptionsBuilder<PeroDbContext>()
                .UseSqlServer(vrazka)
                .AddInterceptors(brayach)
                .Options;

            await using var baza = new PeroDbContext(
                nastroyki,
                dostavchik.GetRequiredService<IDateTime>(),
                dostavchik.GetRequiredService<ICurrentUser>());

            return await rabota(baza, dostavchik.GetRequiredService<IDateTime>(), brayach);
        });
}
