namespace Pero.Domain.Audit;

/// <summary>
/// Имената на действията. Низове на едно място, защото по тях се филтрира —
/// а печатна грешка в низ, разпръснат по услугите, прави запис, който никой
/// филтър няма да намери и никой тест няма да хване.
/// </summary>
public static class AuditActions
{
    public const string LoginSucceeded = "auth.login";
    public const string LoginFailed = "auth.login_failed";
    public const string LoginBlocked = "auth.login_blocked";
    public const string LoginInactive = "auth.login_inactive";
    public const string Logout = "auth.logout";

    /// <summary>
    /// Refresh токен, подаден втори път. Не е обикновена грешка — значи, че
    /// някой има копие на токена, и затова пада цялата верига.
    /// </summary>
    public const string TokenReused = "auth.token_reused";

    public const string PasswordChanged = "auth.password_changed";
    public const string PasswordChangeFailed = "auth.password_change_failed";

    /// <summary>
    /// Заявена нова парола. Записва се и когато имейлът е непознат — иначе
    /// обхождането на имейли през тази форма не оставя никаква следа.
    /// </summary>
    public const string PasswordResetRequested = "auth.password_reset_requested";

    public const string PasswordReset = "auth.password_reset";
    public const string PasswordResetFailed = "auth.password_reset_failed";

    /// <summary>
    /// Смяна на роля. Изрично, защото ролята живее в `UserRoles` — таблица,
    /// която не е `IAuditable`, значи автоматичният запис не я вижда.
    /// </summary>
    public const string UserRoleChanged = "user.role_changed";

    /// <summary>Отмяна на всички сесии от администратор.</summary>
    public const string UserSessionsRevoked = "user.sessions_revoked";

    /// <summary>Изпратена покана — първа или повторна.</summary>
    public const string UserInvited = "user.invited";

    public const string InviteAccepted = "user.invite_accepted";
    public const string InviteFailed = "user.invite_failed";

    /// <summary>
    /// Администратор изпрати връзка за смяна на паролата (задача
    /// „Потребители“, решение 7). Изрично, защото писмото не променя запис —
    /// автоматичният дневник няма какво да види.
    /// </summary>
    public const string UserPasswordResetSent = "user.password_reset_sent";

    /// <summary>
    /// Смяна на потребителското име от самия собственик (решение 5).
    /// Изричен, защото казва и защо: автоматичният `user.updated` вече е
    /// записан от SaveChanges на Identity.
    /// </summary>
    public const string UserUsernameChanged = "user.username_changed";

    // --- Роли с права (задача „Потребители“, решение 8) --------------------

    /// <summary>
    /// Изрични, защото правата живеят в `RolePolicies` — таблица без
    /// `IAuditable`; записът носи преди/след на правата.
    /// </summary>
    public const string RoleCreated = "role.created";
    public const string RoleUpdated = "role.updated";
    public const string RoleDeleted = "role.deleted";

    // --- Клиентският профил (Етап 9) --------------------------------------

    /// <summary>
    /// Регистрация от витрината. Отделно от `user.created`: автоматичният
    /// запис казва „създаден потребител“, а тук е важно КОЙ го е създал — сам
    /// себе си, не администратор с покана.
    /// </summary>
    public const string CustomerRegistered = "customer.registered";

    /// <summary>Опит за регистрация със зает имейл — записва се, отговорът не го казва.</summary>
    public const string CustomerRegisterRejected = "customer.register_rejected";

    public const string EmailConfirmationSent = "customer.email_confirmation_sent";
    public const string EmailConfirmed = "customer.email_confirmed";
    public const string EmailConfirmationFailed = "customer.email_confirmation_failed";

    /// <summary>
    /// Количката на госта не можа да се пренесе в профилната при вход
    /// (Етап 10). Единственото действие на количката, което влиза в дневника:
    /// добавянето и премахването са събития на посетителя и биха залели екрана
    /// на администратора, а това тук е ОТКАЗ, тоест нещо, което някой трябва
    /// да види.
    /// </summary>
    public const string CartMergeFailed = "customer.cart_merge_failed";

    // --- Поръчки (Етап 12) ---------------------------------------------------

    /// <summary>
    /// Създадена поръчка.
    ///
    /// Изричен запис, не автоматичният от `IAuditable`: автоматичният казва
    /// „създаден ред в Orders“, а тук трябва да се види номерът и сумата, без
    /// да се отваря поръчката. Дневникът е първото място, където търговецът
    /// гледа, когато клиент се обади.
    /// </summary>
    public const string OrderPlaced = "order.placed";

    // --- Складът (Етап 13) ---------------------------------------------------

    /// <summary>
    /// Ръчна корекция на наличност.
    ///
    /// Записва се И в дневника, И в книгата на склада — нарочно. Книгата
    /// отговаря на „защо наличността е толкова“, дневникът на „кой какво е
    /// правил в магазина“. Двата въпроса се задават от различни хора и в
    /// различни екрани.
    /// </summary>
    public const string StockAdjusted = "order.stock_adjusted";

    /// <summary>Отписване: счупено, изгубено, негодно.</summary>
    public const string StockWrittenOff = "order.stock_written_off";

    /// <summary>Получена стока (Р209). Без доставната цена.</summary>
    public const string StockReceived = "order.stock_received";

    /// <summary>Смяна на състоянието на поръчка.</summary>
    public const string OrderStatusChanged = "order.status_changed";

    /// <summary>Смяна на състоянието на плащането, ръчно (Р158).</summary>
    public const string OrderPaymentChanged = "order.payment_changed";

    /// <summary>Въведен или сменен номер на товарителница.</summary>
    public const string OrderTracking = "order.tracking";

    /// <summary>Вътрешна бележка по поръчка.</summary>
    public const string OrderNoteAdded = "order.note_added";

    /// <summary>
    /// Преместване в кошчето (Р232). В одитния дневник, не в историята на
    /// поръчката: тя пази само статусни преходи, а кошчето не е статус.
    /// </summary>
    public const string OrderTrashed = "order.trashed";

    /// <summary>Връщане от кошчето — поръчката се появява в статуса си.</summary>
    public const string OrderRestored = "order.restored";

    /// <summary>
    /// Поръчки на гост, вързани за профил при потвърждаване на имейла
    /// (Р127, Р155). Записва се, за да може да се обясни как поръчки, които
    /// клиентът не помни да е правил с профил, се появяват в „Моите поръчки“.
    /// </summary>
    public const string OrdersLinked = "customer.orders_linked";

    /// <summary>
    /// Генериран експортен файл (задача „Експорт/импорт“). Изрично, защото
    /// експортът не променя нито един запис — а кой какво е изнесъл от
    /// каталога е точно въпросът, който одитът после получава.
    /// </summary>
    public const string ProductsExported = "product.exported";

    /// <summary>
    /// Приключил импорт (задача „Експорт/импорт“, Етап 2). Един ред на пуск,
    /// с броячите; подробностите по ред живеят в ImportRuns/ImportRunErrors.
    /// Прогресът нарочно не се одитира — ImportRun не е IAuditable.
    /// </summary>
    public const string ProductsImported = "product.imported";

    /// <summary>
    /// Ръчно „Генерирай сега“ на фид (Етап 3). Фоновото генериране по график
    /// НЕ пише в дневника — то е на всеки половин час и статистиката му живее
    /// на самия фид; дневникът е за човешки действия.
    /// </summary>
    public const string FeedGenerated = "feed.generated";

    /// <summary>
    /// Изтеглена справка от „Анализи“ (задача „Анализи → Приходи“, Р271).
    /// Изрично, както експортът на продукти: изтеглянето не променя нито един
    /// запис, а кой какви търговски числа е изнесъл е въпрос за одита.
    /// </summary>
    public const string ReportExported = "report.exported";

    /// <summary>
    /// Коментарите на блога (задача „Блог“, 6.1): всяка смяна на състояние,
    /// всяко изтриване и всеки отговор от панела е изричен ред — ид, публикация,
    /// преди и след. Без текста и без името: дневникът не пази чужди думи.
    ///
    /// Не са в <see cref="Explicit"/>: пространството е на ентитито
    /// („blog_comment“, като „role.*“ при ролите), а `Explicit` е за
    /// пространствата без ентити. Панелът ги показва по имената си
    /// (`api/audit.ts`).
    /// </summary>
    public const string BlogCommentStatusChanged = "blog_comment.status_changed";

    public const string BlogCommentDeleted = "blog_comment.deleted";

    public const string BlogCommentReplied = "blog_comment.replied";

    /// <summary>
    /// „Данъци“ (Р321, Р322): смяна на регистрацията или ставката на ДДС и на
    /// данъчна година — с предишната и новата стойност.
    /// </summary>
    public const string TaxVatChanged = "tax.vat_changed";

    /// <summary>
    /// Доставната цена на вариант е сменена на ръка / платеното на куриера по
    /// поръчка е сменено (Р327, Р330) — БЕЗ числото: дневникът се чете и извън
    /// политика `Orders`.
    /// </summary>
    public const string OrderCostChanged = "order.cost_changed";
    public const string OrderCourierCost = "order.courier_cost";

    /// <summary>„Попълни липсващите“ в „Печалба“ — с броя редове и поръчки, без числата.</summary>
    public const string ReportCostsFilled = "report.costs_filled";
    public const string TaxYearChanged = "tax.year_changed";
    public const string TaxYearDeleted = "tax.year_deleted";

    /// <summary>Наставките на автоматичните записи.</summary>
    public const string Created = "created";
    public const string Updated = "updated";
    public const string Deleted = "deleted";

    /// <summary>Изричните действия — за филтъра в панела и за тестовете.</summary>
    public static readonly string[] Explicit =
    [
        LoginSucceeded,
        LoginFailed,
        LoginBlocked,
        LoginInactive,
        Logout,
        TokenReused,
        PasswordChanged,
        PasswordChangeFailed,
        PasswordResetRequested,
        PasswordReset,
        PasswordResetFailed,
        UserRoleChanged,
        UserSessionsRevoked,
        UserInvited,
        InviteAccepted,
        InviteFailed,
        CustomerRegistered,
        CustomerRegisterRejected,
        EmailConfirmationSent,
        EmailConfirmed,
        EmailConfirmationFailed,
        CartMergeFailed,
        OrderPlaced,
        StockAdjusted,
        StockWrittenOff,
        StockReceived,
        OrderStatusChanged,
        OrderPaymentChanged,
        OrderTracking,
        OrderNoteAdded,
        OrderTrashed,
        OrderRestored,
        OrdersLinked,
        ProductsExported,
        ProductsImported,
        FeedGenerated,
        ReportExported,
        TaxVatChanged,
        TaxYearChanged,
        TaxYearDeleted,
        OrderCostChanged,
        OrderCourierCost,
        ReportCostsFilled,
    ];

    /// <summary>„user“ + „created“ → „user.created“.</summary>
    public static string For(string entityType, string change) => $"{entityType}.{change}";
}
