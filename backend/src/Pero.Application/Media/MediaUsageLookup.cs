using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Blog;
using Pero.Domain.Catalog;
using Pero.Domain.Media;
using Pero.Domain.Seo;

namespace Pero.Application.Media;

/// <summary>
/// Намира местата, които сочат към файл от библиотеката (Р189).
///
/// Никъде няма чужд ключ към <see cref="MediaAsset"/>, затова базата не пази
/// снимката и списъкът тук е единственото, което я пази. **Ново поле със снимка
/// се добавя и тук**, иначе тя пак се трие изпод него (Д28).
/// </summary>
public static class MediaUsageLookup
{
    /// <summary>
    /// Първите имена от всяко място и общият брой. Всички редове не се теглят:
    /// снимка на търсен продукт може да е в хиляди поръчки.
    /// </summary>
    public static async Task<(IReadOnlyCollection<string> Mesta, int Obshto)> NameriAsync(
        IPeroDbContext context,
        Guid snimka,
        CancellationToken cancellationToken)
    {
        var mesta = new List<string>();
        var obshto = 0;

        // Пита се от страната на продукта и на поръчката, не на техните редове:
        // така два реда с една снимка са едно място.
        await DobaviAsync(
            context.Products
                .Where(produkt => produkt.Images.Any(red => red.MediaAssetId == snimka))
                .OrderBy(produkt => produkt.Name)
                .Select(produkt => new
                {
                    produkt.Name,
                    VKoshcheto = produkt.Status == ProductStatus.Trashed,
                }),
            produkt => MediaUsage.Produkt(produkt.Name, produkt.VKoshcheto));

        // Кадрите за 360° изглед: без тази проверка файл, ползван само от
        // завъртане, би се изтрил „чисто“ и бутонът на витрината би въртял
        // празни кадри (Д28 важи и тук).
        await DobaviAsync(
            context.Products
                .Where(produkt => produkt.SpinImages.Any(red => red.MediaAssetId == snimka))
                .OrderBy(produkt => produkt.Name)
                .Select(produkt => new
                {
                    produkt.Name,
                    VKoshcheto = produkt.Status == ProductStatus.Trashed,
                }),
            produkt => MediaUsage.Spin360(produkt.Name, produkt.VKoshcheto));

        // Снимка, вмъкната в текста на описанието (Р227): LIKE по ид-то като
        // низ, защото адресът в `src` е `/media/{id}/gallery`, а чужд ключ
        // няма. Двете описания са едно място на продукт.
        var vOpisanie = $"%{snimka}%";

        await DobaviAsync(
            context.Products
                .Where(produkt => EF.Functions.Like(produkt.Description, vOpisanie)
                    || EF.Functions.Like(produkt.ShortDescription, vOpisanie))
                .OrderBy(produkt => produkt.Name)
                .Select(produkt => new
                {
                    produkt.Name,
                    VKoshcheto = produkt.Status == ProductStatus.Trashed,
                }),
            produkt => MediaUsage.OpisanieNaProdukt(produkt.Name, produkt.VKoshcheto));

        // Публикациите в блога (задача „Блог“): картинката им и снимките в
        // текста — в колона, в галерия, с надпис — по същия начин като в
        // описанието на продукта. Едно място на публикация.
        await DobaviAsync(
            context.BlogPosts
                .Where(publikaciya => publikaciya.FeaturedImageMediaAssetId == snimka
                    || EF.Functions.Like(publikaciya.ContentHtml, vOpisanie))
                .OrderBy(publikaciya => publikaciya.Title)
                .Select(publikaciya => new
                {
                    publikaciya.Title,
                    VKoshcheto = publikaciya.Status == BlogPostStatus.Trashed,
                }),
            publikaciya => MediaUsage.Publikaciya(publikaciya.Title, publikaciya.VKoshcheto));

        await DobaviAsync(
            context.Categories
                .Where(kategoriya => kategoriya.ImageMediaAssetId == snimka)
                .OrderBy(kategoriya => kategoriya.Name)
                .Select(kategoriya => kategoriya.Name),
            MediaUsage.Kategoriya);

        await DobaviAsync(
            context.Brands
                .Where(marka => marka.LogoMediaAssetId == snimka)
                .OrderBy(marka => marka.Name)
                .Select(marka => marka.Name),
            MediaUsage.Marka);

        await DobaviAsync(
            context.ProductSeries
                .Where(seriya => seriya.ImageMediaAssetId == snimka)
                .OrderBy(seriya => seriya.Name)
                .Select(seriya => seriya.Name),
            MediaUsage.Seriya);

        await DobaviAsync(
            context.Tags
                .Where(tag => tag.ImageMediaAssetId == snimka)
                .OrderBy(tag => tag.Name)
                .Select(tag => tag.Name),
            MediaUsage.Etiket);

        await DobaviAsync(
            context.AttributeValues
                .Where(stoynost => stoynost.SwatchMediaAssetId == snimka)
                .OrderBy(stoynost => stoynost.Name)
                .Select(stoynost => new { stoynost.Name, Atribut = stoynost.Attribute!.Name }),
            stoynost => MediaUsage.Stoynost(stoynost.Name, stoynost.Atribut));

        // Настройката е текст, затова се сравнява като ид, а не като низ.
        var logo = await context.SiteSettings
            .Where(red => red.Key == SeoSettingKeys.Logo)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        if (Guid.TryParse(logo, out var idNaLogoto) && idNaLogoto == snimka)
        {
            mesta.Add(MediaUsage.Logo);
            obshto++;
        }

        await DobaviAsync(
            context.Orders
                .Where(porachka => porachka.Items.Any(red => red.ImageMediaAssetId == snimka))
                .OrderBy(porachka => porachka.Number)
                .Select(porachka => porachka.Number),
            MediaUsage.Porachka);

        return (mesta, obshto);

        async Task DobaviAsync<T>(IQueryable<T> redove, Func<T, string> ime)
        {
            var parvite = await redove.Take(MediaUsage.NayMnogo).ToListAsync(cancellationToken);

            mesta.AddRange(parvite.Select(ime));

            // Втора заявка има само когато първата не е стигнала до края.
            obshto += parvite.Count < MediaUsage.NayMnogo
                ? parvite.Count
                : await redove.CountAsync(cancellationToken);
        }
    }
}
