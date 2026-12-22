using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Orders;

namespace Pero.Infrastructure.Persistence;

/// <summary>
/// Раздава следващия номер на поръчка (решение Р124).
///
/// Живее в Infrastructure, не в Application: единственият начин да е верен
/// минава през СУРОВ SQL с `OUTPUT`, а суровият SQL е знание за базата.
/// </summary>
public interface IOrderNumbers
{
    Task<string> SledvashtiyatAsync(int godina, CancellationToken cancellationToken = default);
}

public class OrderNumbers : IOrderNumbers
{
    private readonly PeroDbContext _context;

    public OrderNumbers(PeroDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Една заявка, едно заключване, върнатото число е само на този, който го
    /// е поискал.
    ///
    /// `MAX(Number) + 1` дава два еднакви номера при две едновременни поръчки:
    /// двете четат същия максимум, преди едната да е записала реда си. А
    /// номерът е в уникален индекс — значи втората поръчка пада, и то в мига,
    /// в който магазинът има най-много клиенти.
    ///
    /// `UPDATE … SET Last = Last + 1 OUTPUT inserted.Last` вдига и връща
    /// наведнъж: SQL Server заключва реда за времето на обновяването, втората
    /// заявка чака и получава следващото число.
    ///
    /// Редът за годината се създава при първата поръчка през нея. Вмъкването
    /// е отделна заявка и може да се състезава със себе си — затова се
    /// повтаря цикълът, вместо да се разчита, че е минало от първия път.
    /// </summary>
    public async Task<string> SledvashtiyatAsync(
        int godina,
        CancellationToken cancellationToken = default)
    {
        for (var opit = 0; opit < 3; opit++)
        {
            var poreden = await VdigniAsync(godina, cancellationToken);

            if (poreden > 0)
            {
                return OrderNumber.Sastavi(godina, poreden);
            }

            await SazdayRedaAsync(godina, cancellationToken);
        }

        throw new InvalidOperationException(
            $"Броячът на номера за {godina} не можа да бъде вдигнат.");
    }

    private async Task<int> VdigniAsync(int godina, CancellationToken cancellationToken)
    {
        // `FromSqlRaw` иска резултат от ентити тип, а тук се връща едно число.
        // Затова заявката минава през `SqlQueryRaw<int>`.
        var redove = await _context.Database
            .SqlQueryRaw<int>(
                """
                UPDATE OrderNumberSequences
                SET Last = Last + 1
                OUTPUT inserted.Last AS Value
                WHERE Year = {0}
                """,
                godina)
            .ToListAsync(cancellationToken);

        return redove.Count == 0 ? 0 : redove[0];
    }

    /// <summary>
    /// Създава реда за годината, ако го няма.
    ///
    /// `WHERE NOT EXISTS` в самото вмъкване, не проверка преди него: две
    /// едновременни първи поръчки на първи януари иначе вмъкват два реда, а
    /// първичният ключ е годината — втората пада.
    /// </summary>
    private Task SazdayRedaAsync(int godina, CancellationToken cancellationToken) =>
        _context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO OrderNumberSequences (Year, Last)
            SELECT {0}, 0
            WHERE NOT EXISTS (SELECT 1 FROM OrderNumberSequences WHERE Year = {0})
            """,
            [godina],
            cancellationToken);
}
