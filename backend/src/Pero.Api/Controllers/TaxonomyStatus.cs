using Microsoft.AspNetCore.Http;
using Pero.Domain.Stock;

namespace Pero.Api.Controllers;

/// <summary>
/// Кодът на грешка → състоянието по HTTP. Общо за трите оси на таксономията,
/// защото кодовете са общи (`taxonomy.slug_taken`) и разминаване между
/// контролерите би значело, че един и същ отказ изглежда различно според
/// адреса.
/// </summary>
internal static class TaxonomyStatus
{
    public static int Of(string? code) => code switch
    {
        "category.not_found" => StatusCodes.Status404NotFound,
        "blog_comment.not_found" => StatusCodes.Status404NotFound,
        "blog_comment.reply_invalid" => StatusCodes.Status409Conflict,
        "brand.not_found" => StatusCodes.Status404NotFound,
        "series.not_found" => StatusCodes.Status404NotFound,
        "tag.not_found" => StatusCodes.Status404NotFound,
        "attribute.not_found" => StatusCodes.Status404NotFound,
        "attribute_group.not_found" => StatusCodes.Status404NotFound,
        "attribute_value.not_found" => StatusCodes.Status404NotFound,
        "product.not_found" => StatusCodes.Status404NotFound,
        "product_variant.not_found" => StatusCodes.Status404NotFound,

        // Бъндълите (Р218). В ЕДНО място е 400, не 404: непознато ид в
        // `bundleIds` при закачане е стойност в тялото, като „media.not_found“
        // — и `ProductContentController` го презаписва сам.
        "bundle.not_found" => StatusCodes.Status404NotFound,

        // 409: заявката е разбираема и данните са наред, но противоречи на
        // състоянието. Панелът го показва като въпрос („премести ли ги
        // първо?“), не като грешка в поле.
        "category.has_children" => StatusCodes.Status409Conflict,
        "category.has_products" => StatusCodes.Status409Conflict,
        "category.cycle" => StatusCodes.Status409Conflict,
        "brand.has_series" => StatusCodes.Status409Conflict,
        "brand.has_products" => StatusCodes.Status409Conflict,
        "brand.has_children" => StatusCodes.Status409Conflict,
        "brand.cycle" => StatusCodes.Status409Conflict,
        "brand.depth_limit" => StatusCodes.Status409Conflict,
        "series.has_products" => StatusCodes.Status409Conflict,
        "taxonomy.slug_taken" => StatusCodes.Status409Conflict,
        "attribute.has_products" => StatusCodes.Status409Conflict,
        "attribute_value.has_products" => StatusCodes.Status409Conflict,
        "product.sku_taken" => StatusCodes.Status409Conflict,
        "product.gtin_taken" => StatusCodes.Status409Conflict,
        "product.inventory_per_variant" => StatusCodes.Status409Conflict,
        "product.shipping_per_variant" => StatusCodes.Status409Conflict,

        // Наличността от „Инвентар“ (Р208): заявката е вярна, складът вече е друг.
        StockMovementCodes.BelowReserved => StatusCodes.Status409Conflict,
        StockMovementCodes.Changed => StatusCodes.Status409Conflict,
        "product_variant.has_history" => StatusCodes.Status409Conflict,
        "product.axis_combination_taken" => StatusCodes.Status409Conflict,
        "product.image_in_use" => StatusCodes.Status409Conflict,
        "product.trashed" => StatusCodes.Status409Conflict,
        "product.not_trashed" => StatusCodes.Status409Conflict,

        // Блогът (задача „Блог“, 2.1–2.2). Непозната категория или етикет в
        // тялото на публикацията са стойности, не ресурсът на адреса — 400.
        "blog_post.not_found" => StatusCodes.Status404NotFound,
        "blog_category.not_found" => StatusCodes.Status404NotFound,
        "blog_tag.not_found" => StatusCodes.Status404NotFound,
        "blog_post.trashed" => StatusCodes.Status409Conflict,
        "blog_post.slug_taken" => StatusCodes.Status409Conflict,
        "blog_category.slug_taken" => StatusCodes.Status409Conflict,
        "blog_tag.slug_taken" => StatusCodes.Status409Conflict,
        "blog_category.cycle" => StatusCodes.Status409Conflict,
        "blog_category.depth_limit" => StatusCodes.Status409Conflict,

        // „media.not_found“ нарочно остава 400: не липсва ресурсът на този
        // адрес, а стойност в тялото сочи към снимка, която я няма.
        //
        // Вариациите (Р221, Р222) падат тук по същата причина:
        // „product.variations_invalid“ и „product.variations_conflict“ са
        // стойности в тялото — продуктът на адреса си е на мястото.
        _ => StatusCodes.Status400BadRequest,
    };
}
