using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Audit;
using Pero.Domain.Blog;
using Pero.Domain.Common;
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
using Pero.Infrastructure.Persistence.Configurations;

namespace Pero.Infrastructure.Persistence;

public class PeroDbContext : IdentityDbContext<AppUser, AppRole, Guid>, IPeroDbContext
{
    /// <summary>
    /// Колони, които не влизат в дневника.
    /// Първата група са тайни: хеш на парола и подписи, които в дневник,
    /// четим от панела, биха били изтичане.
    /// Втората е шум: менят се сами при всеки вход или неуспешен опит и биха
    /// задръстили дневника със записи без човешки смисъл. Входът се записва
    /// изрично, с причината си — не през промяната на `LastLoginAt`.
    /// Последната повтаря друга: `ShortDescriptionText` е смятана от
    /// `ShortDescription` и всяка промяна би се записвала два пъти (Р198).
    /// Ако ВСИЧКО променено е оттук, записът се пропуска изцяло.
    /// </summary>
    private static readonly HashSet<string> SkritiKoloni = new(StringComparer.Ordinal)
    {
        "PasswordHash",
        "SecurityStamp",
        "ConcurrencyStamp",
        "TokenHash",
        "ReplacedByTokenHash",

        "AccessFailedCount",
        "LockoutEnd",
        "LastLoginAt",
        "NormalizedEmail",
        "NormalizedUserName",
        "UpdatedAt",

        nameof(Product.ShortDescriptionText),

        // Доставната цена, платеното на куриера и себестойността на реда (Р330):
        // дневникът се чете и от хора без политика `Orders`, а цената, на която
        // магазинът купува, е търговска тайна. Промяната им се записва изрично,
        // без числото (`order.cost_changed`, `order.courier_cost`).
        nameof(ProductVariant.CostPrice),
        nameof(ShippingMethod.CourierCost),
        nameof(OrderItem.UnitCost),
    };

    private static readonly JsonSerializerOptions Nastroyki = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic),
    };

    private readonly IDateTime _clock;
    private readonly ICurrentUser _currentUser;

    public PeroDbContext(
        DbContextOptions<PeroDbContext> options,
        IDateTime clock,
        ICurrentUser currentUser)
        : base(options)
    {
        _clock = clock;
        _currentUser = currentUser;
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>Правата на ролите (задача „Потребители“, решение 8).</summary>
    public DbSet<RolePolicy> RolePolicies => Set<RolePolicy>();

    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<OutboxEmail> EmailOutbox => Set<OutboxEmail>();

    public DbSet<EmailSetting> EmailSettings => Set<EmailSetting>();

    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    public DbSet<MediaRendition> MediaRenditions => Set<MediaRendition>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Brand> Brands => Set<Brand>();

    public DbSet<BrandFaq> BrandFaqs => Set<BrandFaq>();

    public DbSet<ProductSeries> ProductSeries => Set<ProductSeries>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<AttributeGroup> AttributeGroups => Set<AttributeGroup>();

    public DbSet<ProductAttribute> Attributes => Set<ProductAttribute>();

    public DbSet<AttributeValue> AttributeValues => Set<AttributeValue>();

    public DbSet<CategoryAttribute> CategoryAttributes => Set<CategoryAttribute>();

    public DbSet<CategoryFaq> CategoryFaqs => Set<CategoryFaq>();

    public DbSet<UrlRedirect> UrlRedirects => Set<UrlRedirect>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();

    public DbSet<ProductVariantValue> ProductVariantValues => Set<ProductVariantValue>();

    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    public DbSet<ProductSpinImage> ProductSpinImages => Set<ProductSpinImage>();

    public DbSet<ProductAttributeValue> ProductAttributeValues =>
        Set<ProductAttributeValue>();

    public DbSet<ProductPriceHistory> ProductPriceHistory => Set<ProductPriceHistory>();

    public DbSet<ProductCompatibility> ProductCompatibility => Set<ProductCompatibility>();

    public DbSet<ProductLink> ProductLinks => Set<ProductLink>();

    public DbSet<Bundle> Bundles => Set<Bundle>();

    public DbSet<BundleItem> BundleItems => Set<BundleItem>();

    public DbSet<ProductBundle> ProductBundles => Set<ProductBundle>();

    public DbSet<VariantGroup> VariantGroups => Set<VariantGroup>();

    public DbSet<VariantGroupMember> VariantGroupMembers => Set<VariantGroupMember>();

    public DbSet<ProductTag> ProductTags => Set<ProductTag>();

    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();

    public DbSet<ProductBrand> ProductBrands => Set<ProductBrand>();

    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();

    public DbSet<Cart> Carts => Set<Cart>();

    public DbSet<CartItem> CartItems => Set<CartItem>();

    public DbSet<ShippingMethod> ShippingMethods => Set<ShippingMethod>();

    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();

    public DbSet<CourierOffice> CourierOffices => Set<CourierOffice>();

    public DbSet<ShippingClass> ShippingClasses => Set<ShippingClass>();

    public DbSet<TaxYear> TaxYears => Set<TaxYear>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderStatusChange> OrderStatusHistory => Set<OrderStatusChange>();

    public DbSet<OrderNote> OrderNotes => Set<OrderNote>();

    public DbSet<Shipment> Shipments => Set<Shipment>();

    public DbSet<OrderDocument> OrderDocuments => Set<OrderDocument>();

    public DbSet<OrderNumberSequence> OrderNumberSequences => Set<OrderNumberSequence>();

    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();

    public DbSet<Coupon> Coupons => Set<Coupon>();

    public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();

    /// <summary>Книгата на склада (Етап 13, Р144) — append-only.</summary>
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    /// <summary>Запазените профили на експорта (задача „Експорт/импорт“).</summary>
    public DbSet<ExportProfile> ExportProfiles => Set<ExportProfile>();

    /// <summary>Журналът на импортите (задача „Експорт/импорт“, Етап 2).</summary>
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();

    public DbSet<ImportRunError> ImportRunErrors => Set<ImportRunError>();

    /// <summary>Динамичните фидове (задача „Експорт/импорт“, Етап 3).</summary>
    public DbSet<Feed> Feeds => Set<Feed>();

    public DbSet<FeedFetchLog> FeedFetchLogs => Set<FeedFetchLog>();

    /// <summary>Блогът (задача „Блог“): шестте таблици от M0037.</summary>
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();

    public DbSet<BlogCategory> BlogCategories => Set<BlogCategory>();

    public DbSet<BlogTag> BlogTags => Set<BlogTag>();

    public DbSet<BlogPostCategory> BlogPostCategories => Set<BlogPostCategory>();

    public DbSet<BlogPostTag> BlogPostTags => Set<BlogPostTag>();

    public DbSet<BlogComment> BlogComments => Set<BlogComment>();

    public IDbContextTransaction? CurrentTransaction => Database.CurrentTransaction;

    public Task<IDbContextTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Последователността е на модела, не на таблица, затова е тук. Че е без
        // кеш (Р177), пише само в M0017: тази версия на EF Core не го знае.
        builder.HasSequence<int>(ProductConfiguration.NumberSequence);

        // По-четими имена вместо AspNetUserRoles и компания — ERD-то в дипломната
        // работа става разбираемо без обяснения.
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var sega = _clock.Now;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = sega;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = sega;
            }
        }

        // Дневникът се събира ПРЕДИ записа — докато ChangeTracker-ът още пази
        // старите стойности — и влиза в същия `SaveChanges`, тоест в същата
        // транзакция като промяната, която описва.
        var dnevnik = SabiraDnevnika(sega);

        foreach (var red in dnevnik)
        {
            AuditLogs.Add(red);
        }

        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Неуспешният запис не бива да остави редовете си в паметта: услуга,
            // която опитва пак (следващата наставка на зает адрес), иначе би
            // записала дневника два пъти — веднъж за опита, който не е станал.
            foreach (var red in dnevnik)
            {
                Entry(red).State = EntityState.Detached;
            }

            throw;
        }
    }

    private List<AuditLog> SabiraDnevnika(DateTimeOffset sega)
    {
        var redove = new List<AuditLog>();

        // Списъкът се материализира: добавянето на редове в дневника променя
        // самия ChangeTracker, а обхождането му по време на промяна гърми.
        var zasegnati = ChangeTracker.Entries<IAuditable>()
            .Where(entry => entry.State is EntityState.Added
                or EntityState.Modified
                or EntityState.Deleted)
            .ToList();

        foreach (var entry in zasegnati)
        {
            var promeni = Promeni(entry);

            // Всичко променено е скрито — нямаме какво да кажем. Така входът
            // не прави запис при всяко обновяване на LastLoginAt.
            if (entry.State == EntityState.Modified && promeni.Count == 0)
            {
                continue;
            }

            redove.Add(new AuditLog
            {
                OccurredAt = sega,
                UserId = _currentUser.UserId,
                UserEmail = _currentUser.Email ?? "система",
                Action = AuditActions.For(entry.Entity.AuditEntityType, Vid(entry.State)),
                EntityType = entry.Entity.AuditEntityType,
                EntityId = Kluch(entry),
                Changes = promeni.Count == 0
                    ? null
                    : JsonSerializer.Serialize(promeni, Nastroyki),
                Ip = _currentUser.Ip,
            });
        }

        return redove;
    }

    private static Dictionary<string, object?> Promeni(EntityEntry<IAuditable> entry)
    {
        var promeni = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var kolona in entry.Properties)
        {
            var ime = kolona.Metadata.Name;

            if (SkritiKoloni.Contains(ime))
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    if (kolona.CurrentValue is not null && !ShteYaDadeBazata(kolona))
                    {
                        promeni[ime] = new { sled = kolona.CurrentValue };
                    }

                    break;

                case EntityState.Deleted:
                    promeni[ime] = new { predi = kolona.OriginalValue };
                    break;

                default:
                    // IsModified сам по себе си не стига: EF го вдига и когато
                    // стойността е присвоена наново, но е същата.
                    if (kolona.IsModified
                        && !Equals(kolona.OriginalValue, kolona.CurrentValue))
                    {
                        promeni[ime] = new
                        {
                            predi = kolona.OriginalValue,
                            sled = kolona.CurrentValue,
                        };
                    }

                    break;
            }
        }

        return promeni;
    }

    /// <summary>
    /// Стойността още я няма: дава я базата при самия запис, а дневникът се
    /// събира преди него. Нулата, която стои дотогава на мястото на номера на
    /// продукта (Р177), не е номер.
    /// </summary>
    private static bool ShteYaDadeBazata(PropertyEntry kolona) =>
        kolona.Metadata.ValueGenerated == ValueGenerated.OnAdd
        && Equals(kolona.CurrentValue, kolona.Metadata.Sentinel);

    private static string Vid(EntityState state) => state switch
    {
        EntityState.Added => AuditActions.Created,
        EntityState.Deleted => AuditActions.Deleted,
        _ => AuditActions.Updated,
    };

    private static string? Kluch(EntityEntry entry)
    {
        var kluch = entry.Metadata.FindPrimaryKey();

        if (kluch is null)
        {
            return null;
        }

        var slepeno = string.Join(
            '|',
            kluch.Properties.Select(kolona => entry.Property(kolona.Name).CurrentValue?.ToString()));

        return slepeno.Length == 0 ? null : slepeno;
    }
}
