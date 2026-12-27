using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Шестте проверки на склада: същите, с които собственикът гледа базата си.
/// Всяка трябва да е нула (Р206).
///
/// Подават се вариантите на теста. Цялата база не е мярка: старите сцени пишат
/// `Stock` направо, покрай книгата.
/// </summary>
public static class SkladProverki
{
    private const string Zayavka =
        """
        WITH V AS (
            SELECT * FROM ProductVariants
            WHERE @varianti IS NULL OR Id IN (SELECT CAST(value AS uniqueidentifier) FROM OPENJSON(@varianti))
        ), M AS (
            SELECT * FROM StockMovements WHERE ProductVariantId IN (SELECT Id FROM V)
        )
        SELECT CONCAT(
            N'отрицателна наличност: ', (SELECT COUNT(*) FROM V WHERE Stock < 0),
            N'; книгата не дава наличността: ', (
                SELECT COUNT(*) FROM V
                WHERE Stock <> ISNULL((SELECT SUM(Quantity) FROM M WHERE ProductVariantId = V.Id), 0)),
            N'; последното движение казва друго: ', (
                SELECT COUNT(*) FROM V
                CROSS APPLY (
                    SELECT TOP (1) StockAfter FROM M WHERE ProductVariantId = V.Id
                    ORDER BY CreatedAt DESC, Id DESC) AS P
                WHERE P.StockAfter <> V.Stock),
            N'; прекъсната верига: ', (
                SELECT COUNT(*) FROM (
                    SELECT Quantity, StockAfter, LAG(StockAfter) OVER (
                        PARTITION BY ProductVariantId ORDER BY CreatedAt, Id) AS Predi
                    FROM M) AS R
                WHERE R.Predi + R.Quantity <> R.StockAfter),
            N'; поръчка, свалила друг брой: ', (
                SELECT COUNT(*) FROM (
                    SELECT OrderId, ProductVariantId, SUM(Quantity) AS Svaleni
                    FROM M WHERE Kind = 'Order' GROUP BY OrderId, ProductVariantId) AS S
                WHERE S.Svaleni <> -ISNULL((
                    SELECT SUM(I.Quantity) FROM OrderItems AS I
                    WHERE I.OrderId = S.OrderId AND I.ProductVariantId = S.ProductVariantId), 0)),
            N'; отказана с невърнати: ', (
                SELECT COUNT(*) FROM (
                    SELECT M.OrderId, M.ProductVariantId FROM M
                    JOIN Orders AS O ON O.Id = M.OrderId
                    WHERE O.Status IN ('Cancelled', 'Returned')
                    GROUP BY M.OrderId, M.ProductVariantId
                    HAVING SUM(M.Quantity) <> 0) AS N)
        ) AS Value
        """;

    public const string VsichkoENared =
        "отрицателна наличност: 0; книгата не дава наличността: 0;"
        + " последното движение казва друго: 0; прекъсната верига: 0;"
        + " поръчка, свалила друг брой: 0; отказана с невърнати: 0";

    /// <summary>Без варианти гледа цялата база.</summary>
    public static async Task<string> ProveriAsync(PeroDbContext baza, params Guid[] varianti)
    {
        var vrazka = baza.Database.GetDbConnection();
        await baza.Database.OpenConnectionAsync();

        await using var komanda = vrazka.CreateCommand();
        komanda.CommandText = Zayavka;

        var parametar = komanda.CreateParameter();
        parametar.ParameterName = "@varianti";
        parametar.DbType = System.Data.DbType.String;
        parametar.Value = varianti.Length == 0 ? DBNull.Value : JsonSerializer.Serialize(varianti);
        komanda.Parameters.Add(parametar);

        return Convert.ToString(await komanda.ExecuteScalarAsync(), CultureInfo.InvariantCulture)!;
    }

    /// <summary>Шестте нули за вариантите на теста.</summary>
    public static async Task SkladatENaredAsync(this PeroApiFactory fabrika, params Guid[] varianti)
    {
        Assert.NotEmpty(varianti);
        Assert.Equal(
            VsichkoENared,
            await fabrika.VBazataAsync(baza => ProveriAsync(baza, varianti)));
    }
}
