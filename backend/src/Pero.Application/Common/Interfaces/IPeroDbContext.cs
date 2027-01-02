using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Pero.Domain.Audit;
using Pero.Domain.Blog;
using Pero.Domain.Email;
using Pero.Domain.Identity;
using Pero.Domain.Carts;
using Pero.Domain.Catalog;
using Pero.Domain.Customers;
using Pero.Domain.Exports;
using Pero.Domain.Feeds;
using Pero.Domain.Imports;
using Pero.Domain.Media;
using Pero.Domain.Orders;
using Pero.Domain.Seo;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;
using Pero.Domain.Taxes;

namespace Pero.Application.Common.Interfaces;

public interface IPeroDbContext
{
    DbSet<AppUser> Users { get; }

    DbSet<AppRole> Roles { get; }

    /// <summary>
    /// Връзката потребител–роля. Нужна е, защото ролята се чете и филтрира в
    /// списъка на потребителите, а `UserManager.GetRolesAsync` работи по един
    /// потребител — на страница от двайсет и пет това са двайсет и пет заявки.
    /// </summary>
    DbSet<IdentityUserRole<Guid>> UserRoles { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    /// <summary>
    /// Правата на ролите (задача „Потребители“, решение 8): кой ред роля коя
    /// политика удовлетворява. Чете се от проверката на политиките (с кеш) и
    /// от екрана „Роли“.
    /// </summary>
    DbSet<RolePolicy> RolePolicies { get; }

    DbSet<SiteSetting> SiteSettings { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<OutboxEmail> EmailOutbox { get; }

    /// <summary>
    /// Включено ли е писмо от даден вид (Етап „Поръчки“). Липсващ ред значи
    /// „включено“; видовете `user.*` не минават оттук.
    /// </summary>
    DbSet<EmailSetting> EmailSettings { get; }

    DbSet<MediaAsset> MediaAssets { get; }

    /// <summary>
    /// Версиите се четат и отделно от оригинала: отдаването на файл по
    /// път не знае на кой запис принадлежи, докато не го намери.
    /// </summary>
    DbSet<MediaRendition> MediaRenditions { get; }

    /// <summary>
    /// Цялото дърво. Чете се наведнъж, а не възел по възел: категориите са
    /// десетки, а обхождането надолу по заявка на ниво прави N+1 точно там,
    /// където всяка страница на витрината минава.
    /// </summary>
    DbSet<Category> Categories { get; }

    DbSet<Brand> Brands { get; }

    /// <summary>ЧЗВ редовете на марките, в реда на показване.</summary>
    DbSet<BrandFaq> BrandFaqs { get; }

    DbSet<ProductSeries> ProductSeries { get; }

    DbSet<Tag> Tags { get; }

    /// <summary>Групите за спецификациите: „Писане“, „Размери“.</summary>
    DbSet<AttributeGroup> AttributeGroups { get; }

    /// <summary>Атрибутите — четвъртата ос: свойството.</summary>
    DbSet<ProductAttribute> Attributes { get; }

    /// <summary>Речникът на стойностите за списък, множество и мостра.</summary>
    DbSet<AttributeValue> AttributeValues { get; }

    /// <summary>Кои атрибути са филтри в коя категория и в какъв ред.</summary>
    DbSet<CategoryAttribute> CategoryAttributes { get; }

    /// <summary>ЧЗВ редовете на категориите, в реда на показване.</summary>
    DbSet<CategoryFaq> CategoryFaqs { get; }

    /// <summary>
    /// Пренасочванията. Пълни се от Етап 3, чете се от Етап 7 — всяка
    /// заявка, която иначе би станала 404, първо пита тук.
    /// </summary>
    DbSet<UrlRedirect> UrlRedirects { get; }

    /// <summary>Продуктите. Мястото, където се събират четирите оси.</summary>
    DbSet<Product> Products { get; }

    /// <summary>
    /// Вариантите — онова, което клиентът слага в количката. Цената, SKU-то и
    /// наличността са тук, не на продукта (Р40).
    /// </summary>
    DbSet<ProductVariant> ProductVariants { get; }

    /// <summary>По кои оси се различава вариантът: по един ред на ос.</summary>
    DbSet<ProductVariantValue> ProductVariantValues { get; }

    /// <summary>Галерията, с подредба и роля на всяка снимка.</summary>
    DbSet<ProductImage> ProductImages { get; }

    /// <summary>Кадрите за 360° изглед: редът е редът на въртене.</summary>
    DbSet<ProductSpinImage> ProductSpinImages { get; }

    /// <summary>Спецификациите: стойност от речник или сурова стойност.</summary>
    DbSet<ProductAttributeValue> ProductAttributeValues { get; }

    /// <summary>
    /// История на цените. Пълни се от Етап 5, чете се от Етап 8 за правилото
    /// „най-ниската от последните 30 дни“ — наваксване няма.
    /// </summary>
    DbSet<ProductPriceHistory> ProductPriceHistory { get; }

    /// <summary>Съвместимост: кой консуматив пасва на кой инструмент.</summary>
    DbSet<ProductCompatibility> ProductCompatibility { get; }

    /// <summary>„От по-висок клас“ и „Допълващи продукти“ (Р212).</summary>
    DbSet<ProductLink> ProductLinks { get; }

    /// <summary>Бъндълите „Често купувани заедно“ — глобални (Р218).</summary>
    DbSet<Bundle> Bundles { get; }

    /// <summary>Съставът на бъндъла: продукт, намаление, място (Р218).</summary>
    DbSet<BundleItem> BundleItems { get; }

    /// <summary>Закачанията: кой продукт показва кой бъндъл (Р218).</summary>
    DbSet<ProductBundle> ProductBundles { get; }

    /// <summary>Групите вариации: „тези продукти са един модел“ (Р221).</summary>
    DbSet<VariantGroup> VariantGroups { get; }

    /// <summary>Членствата, с общия ред; продукт е в най-много една група (Р222).</summary>
    DbSet<VariantGroupMember> VariantGroupMembers { get; }

    /// <summary>Таговете на продукта — третата ос получава употреба.</summary>
    DbSet<ProductTag> ProductTags { get; }

    /// <summary>Категориите на продукта; основната остава в `Products.CategoryId` (Р229).</summary>
    DbSet<ProductCategory> ProductCategories { get; }

    /// <summary>Марките на продукта; основната остава в `Products.BrandId` (Р229).</summary>
    DbSet<ProductBrand> ProductBrands { get; }

    /// <summary>Адресната книга на клиента (Етап 9, Р86).</summary>
    DbSet<CustomerAddress> CustomerAddresses { get; }

    /// <summary>Количките — на сървъра, за гост и за влязъл (Етап 10, Р94).</summary>
    DbSet<Cart> Carts { get; }

    /// <summary>Редовете на количките (Етап 10, Р98).</summary>
    DbSet<CartItem> CartItems { get; }

    /// <summary>Методите на доставка (Етап 11, Р106).</summary>
    DbSet<ShippingMethod> ShippingMethods { get; }

    /// <summary>Начините на плащане (Етап 11).</summary>
    DbSet<PaymentMethod> PaymentMethods { get; }

    /// <summary>Офисите на куриерите — локална таблица (Етап 11, Р107).</summary>
    DbSet<CourierOffice> CourierOffices { get; }

    /// <summary>Класовете за доставка (Р318).</summary>
    DbSet<ShippingClass> ShippingClasses { get; }

    /// <summary>Данъчните ставки по години (Р322).</summary>
    DbSet<TaxYear> TaxYears { get; }

    /// <summary>Поръчките — снимка на сделката, не връзки (Етап 12, Р122).</summary>
    DbSet<Order> Orders { get; }

    /// <summary>Редовете на поръчките.</summary>
    DbSet<OrderItem> OrderItems { get; }

    DbSet<OrderStatusChange> OrderStatusHistory { get; }

    DbSet<OrderNote> OrderNotes { get; }

    /// <summary>Пратките към поръчките (Р181). Празна до задачата за товарителницата.</summary>
    DbSet<Shipment> Shipments { get; }

    /// <summary>
    /// Документите към поръчките (Р181): само записите, файловете са в
    /// `IOrderDocumentStorage`. Append-only.
    /// </summary>
    DbSet<OrderDocument> OrderDocuments { get; }

    /// <summary>Броячът на поредните номера, по година (Етап 12, Р124).</summary>
    DbSet<OrderNumberSequence> OrderNumberSequences { get; }

    /// <summary>Ключовете срещу двойна поръчка (Етап 12, Р137).</summary>
    DbSet<IdempotencyKey> IdempotencyKeys { get; }

    /// <summary>Купоните (Етап 12, Р131).</summary>
    DbSet<Coupon> Coupons { get; }

    /// <summary>Употребите на купони — append-only (Етап 12, Р133).</summary>
    DbSet<CouponRedemption> CouponRedemptions { get; }

    /// <summary>
    /// Книгата на склада (Етап 13, Р144) — append-only. Пише в нея само
    /// `StockLedger` (Р206).
    /// </summary>
    DbSet<StockMovement> StockMovements { get; }

    /// <summary>Доставчиците (Р209).</summary>
    DbSet<Supplier> Suppliers { get; }

    /// <summary>Запазените профили на експорта (задача „Експорт/импорт“).</summary>
    DbSet<ExportProfile> ExportProfiles { get; }

    /// <summary>Журналът на импортите (задача „Експорт/импорт“, Етап 2).</summary>
    DbSet<ImportRun> ImportRuns { get; }

    DbSet<ImportRunError> ImportRunErrors { get; }

    /// <summary>Динамичните фидове (задача „Експорт/импорт“, Етап 3).</summary>
    DbSet<Feed> Feeds { get; }

    DbSet<FeedFetchLog> FeedFetchLogs { get; }

    /// <summary>Публикациите в блога (задача „Блог“).</summary>
    DbSet<BlogPost> BlogPosts { get; }

    /// <summary>Категориите на блога — отделни от продуктовите (решение 3).</summary>
    DbSet<BlogCategory> BlogCategories { get; }

    DbSet<BlogTag> BlogTags { get; }

    DbSet<BlogPostCategory> BlogPostCategories { get; }

    DbSet<BlogPostTag> BlogPostTags { get; }

    /// <summary>Коментарите под статиите. Не са в автоматичния дневник (1.1).</summary>
    DbSet<BlogComment> BlogComments { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Отваря транзакция за действие от няколко записа. Без `CommitAsync` всичко
    /// се връща: `await using` стига, изричен отказ не е нужен.
    ///
    /// Нужна е там, където участва `ExecuteUpdateAsync`: той записва веднага и
    /// не чака `SaveChangesAsync`.
    /// </summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Отворената транзакция или `null`.</summary>
    IDbContextTransaction? CurrentTransaction { get; }
}
