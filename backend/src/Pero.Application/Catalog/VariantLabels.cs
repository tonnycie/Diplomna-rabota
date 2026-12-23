using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;

namespace Pero.Application.Catalog;

/// <summary>
/// Етикетът на вариант: „Черна · Средно-тънко“ (Етап 13).
///
/// Правилото живееше в `CartService` от Етап 10 и Етап 13 щеше да му направи
/// втори препис в склада. Два преписа на една подредба се разминават при
/// първия нов атрибут — и тогава количката казва „Черна · EF“, а складът
/// „EF · Черна“ за един и същ вариант.
///
/// Подредбата е по `SortOrder` на атрибута, после по името му: тя е същата,
/// по която се рисуват и селекторите на продуктовата страница, затова
/// етикетът се чете в реда, в който човекът е избирал.
/// </summary>
public static class VariantLabels
{
    public const string Razdelitel = " · ";

    public static async Task<Dictionary<Guid, string>> ZaVariantiteAsync(
        IPeroDbContext context,
        IReadOnlyCollection<Guid> varianti,
        CancellationToken cancellationToken = default)
    {
        if (varianti.Count == 0)
        {
            return [];
        }

        var osi = await context.ProductVariantValues
            .AsNoTracking()
            .Where(os => varianti.Contains(os.ProductVariantId))
            .Select(os => new
            {
                os.ProductVariantId,
                AtributRed = os.Attribute!.SortOrder,
                AtributIme = os.Attribute!.Name,
                StoynostIme = os.AttributeValue!.Name,
            })
            .ToListAsync(cancellationToken);

        return osi
            .GroupBy(os => os.ProductVariantId)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => string.Join(
                    Razdelitel,
                    grupa
                        .OrderBy(os => os.AtributRed)
                        .ThenBy(os => os.AtributIme, StringComparer.Ordinal)
                        .Select(os => os.StoynostIme)));
    }

    /// <summary>
    /// Етикетът на ЕДИН вариант. Отделен метод, за да не изглежда правилно
    /// викането на множественото с едноелементен списък — то прави същата
    /// заявка, но се чете като грешка.
    /// </summary>
    public static async Task<string?> ZaVariantAsync(
        IPeroDbContext context,
        Guid variant,
        CancellationToken cancellationToken = default)
    {
        var etiketi = await ZaVariantiteAsync(context, [variant], cancellationToken);

        return etiketi.GetValueOrDefault(variant);
    }
}
