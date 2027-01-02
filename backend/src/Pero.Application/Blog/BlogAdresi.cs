using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Blog;
using Pero.Domain.Common;

namespace Pero.Application.Blog;

/// <summary>
/// Краткото име на публикация, категория и етикет (решение 9) — едно правило за
/// трите. Празно значи „направи го от заглавието“: тогава зает адрес става
/// `-2`, `-3`…; написаният на ръка и зает се отказва с 409.
/// </summary>
internal static class BlogAdresi
{
    /// <summary>Колко пъти се опитва следващата наставка при едновременен запис.</summary>
    public const int Opiti = 5;

    /// <summary>
    /// Свободният адрес, или `null`, когато написаният на ръка е зает.
    /// `drugi` са адресите на ДРУГИТЕ записи (без самия редактиран). Наставките
    /// се търсят с една заявка: всички адреси с общо начало.
    /// </summary>
    public static async Task<string?> SvobodenAsync(
        IQueryable<string> drugi,
        BlogSlugRequest iskan,
        CancellationToken cancellationToken)
    {
        if (!iskan.OtImeto)
        {
            return await drugi.AnyAsync(adres => adres == iskan.Osnova, cancellationToken)
                ? null
                : iskan.Osnova;
        }

        // Наставката може да отреже края на дълга основа (BlogSlug): началото
        // е по-късо, за да хване и тях.
        var nachalo = iskan.Osnova.Length > 180 ? iskan.Osnova[..180] : iskan.Osnova;

        var zaeti = (await drugi
                .Where(adres => adres.StartsWith(nachalo))
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        for (var nomer = 1; ; nomer++)
        {
            var kandidat = BlogSlug.SNastavka(iskan.Osnova, nomer);

            if (!zaeti.Contains(kandidat))
            {
                return kandidat;
            }
        }
    }

    /// <summary>
    /// Записът с краткото име. Проверката преди записа не стига: два
    /// едновременни записа с един адрес минават и двата, а уникалният индекс
    /// пуска само първия (Р26). Тогава адрес от заглавието опитва следващата
    /// наставка, а написаният на ръка е отказ. Връща заетия адрес или `null`
    /// при успех. `slozhi` слага адреса (и пренасочването, ако трябва).
    /// </summary>
    public static async Task<string?> ZapishiAsync(
        IPeroDbContext context,
        Func<IQueryable<string>> drugi,
        BlogSlugRequest iskan,
        Func<string, Task> slozhi,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        for (var opit = 1; ; opit++)
        {
            var adres = await SvobodenAsync(drugi(), iskan, cancellationToken);

            if (adres is null)
            {
                return iskan.Osnova;
            }

            await slozhi(adres);

            try
            {
                await context.SaveChangesAsync(cancellationToken);

                return null;
            }
            catch (DbUpdateException greshka)
            {
                // Диагнозата е положителна — пита се пак дали адресът е зает —
                // вместо по номер на грешка от доставчика (като в CategoryService).
                if (!await drugi().AnyAsync(zaet => zaet == adres, cancellationToken))
                {
                    throw;
                }

                logger.LogWarning(greshka, "Два едновременни записа с адрес {Slug}", adres);

                if (!iskan.OtImeto || opit >= Opiti)
                {
                    return adres;
                }
            }
        }
    }
}
