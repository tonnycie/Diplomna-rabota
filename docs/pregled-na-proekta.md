# Преглед на проекта — магазин „Перо“ (дипломна работа)

Пълна снимка на това **какво има, как се кодира и къде се записва кой вид код**.
Направена на **25.12.2026** от реалните файлове в `D:\Diplomna Kod` и от документите в проекта „Дипломна работа Код“.

Състояние, за което важи: клон `etap-14-klienti`, комит `173fda6` + 3 незаписани в git файла (вж. т. 2).

**Как да се ползва:** нова сесия чете т. 1–5 и вече може да работи. Останалото е справочник.
Числа и състояние остаряват. Преди работа винаги се проверяват с `git status` и `git log -5`.

## Съдържание

1. [Накратко](#1-накратко)
2. [Къде сме в момента](#2-къде-сме-в-момента)
3. [Къде живее всичко](#3-къде-живее-всичко)
4. [Технологии: какво е заявено и какво реално се ползва](#4-технологии-какво-е-заявено-и-какво-реално-се-ползва)
5. [Къде се записва кой вид код](#5-къде-се-записва-кой-вид-код)
6. [Архитектура](#6-архитектура)
7. [Backend подробно](#7-backend-подробно)
8. [База данни](#8-база-данни)
9. [REST API — всички крайни точки](#9-rest-api--всички-крайни-точки)
10. [Сървърно рендиране и SEO](#10-сървърно-рендиране-и-seo)
11. [Frontend подробно](#11-frontend-подробно)
12. [Как кодим — правилата](#12-как-кодим--правилата)
13. [Тестове и проверка](#13-тестове-и-проверка)
14. [Пускане на проекта](#14-пускане-на-проекта)
15. [Документите в проекта](#15-документите-в-проекта)
16. [Функционалности: готово и оставащо](#16-функционалности-готово-и-оставащо)
17. [Ключови решения](#17-ключови-решения)
18. [Находки: дефекти и разминавания](#18-находки-дефекти-и-разминавания)
19. [Отворени дългове](#19-отворени-дългове)
20. [Какво да влезе в следващите промптове](#20-какво-да-влезе-в-следващите-промптове)
21. [Речник на имената в кода](#21-речник-на-имената-в-кода)
22. [Как е направен прегледът](#22-как-е-направен-прегледът)

---

## 1. Накратко

- **Какво е:** онлайн магазин за луксозни пишещи средства. Има витрина за клиента, административен панел и REST API.
- **От какво е направен:** ASP.NET Core (.NET 10) + EF Core + SQL Server отзад; React 19 + TypeScript + Vite отпред.
- **Как е разделен:** 4 backend проекта (Domain · Application · Infrastructure · Api), 2 тестови, 2 отделни React приложения (`storefront`, `admin`) и малка обща папка `shared`.
- **Докъде е:** етапи 0–13 са готови и слети в `main`. Етап 14 (клиенти, табло, отчети) е започнат. Общо са планирани етапи 0–24.
- **Как се работи:** един етап наведнъж → план по 8 точки → твоето потвърждение → клон → подстъпки с комит → проверяващ скрипт → сливане в `main`.
- **Най-важното за поправяне:** поръчката не е в една транзакция, датата на доставка се смята по UTC, а формата на варианта заобикаля складовата книга (т. 18). Трите са поправени: Д1 и Д3 на 27.12.2026, Д2 на 30.12.2026 (задача „Доставка“, Р242).

| Част | Файлове | Редове |
| --- | ---: | ---: |
| `Pero.Domain` | 105 | 8 375 |
| `Pero.Application` | 120 | 22 411 |
| `Pero.Infrastructure` (без миграциите) | 60 | 4 199 |
| `Pero.Api` (`.cs`) | 44 | 5 009 |
| Razor изгледи (`.cshtml`) | 5 | 789 |
| `Pero.UnitTests` | 59 | 7 525 |
| `Pero.IntegrationTests` | 55 | 19 020 |
| `admin` — TS/TSX · CSS | 73 · 15 | 19 231 · 3 299 |
| `storefront` — TS/TSX · CSS | 71 · 14 | 10 220 · 5 542 |
| `shared` | 3 | 224 |
| `tools` (`.ps1`) | 19 | 11 233 |

---

## 2. Къде сме в момента

### Git

- Хранилище: `https://github.com/tonnycie/Diplomna-rabota.git`, работна папка `D:\Diplomna Kod`.
- Текущ клон: **`etap-14-klienti`**, с един комит пред `main` (`173fda6`, 24.12.2026).
- `main` е на `d311e59` (23.12.2026) и съвпада с GitHub. Общо 138 комита до текущия.
- **`etap-14-klienti` не е качен в GitHub.** Работата по Етап 14 съществува само на този компютър.
- Незаписани в git (нови файлове):
  - `backend/src/Pero.Application/Customers/CustomerDtos.cs`
  - `backend/src/Pero.Application/Customers/ICustomerService.cs`
  - `backend/src/Pero.Domain/Reports/RevenueOrders.cs`

### Етап 14 по подстъпки

| # | Подстъпка | Състояние |
| --- | --- | --- |
| 14.1 | Правила: `ReportPeriod`, `Trend`, `SalesBuckets`, `CsvWriter` + 4 тестови файла | ✅ комит `173fda6` |
| 14.2 | `CustomerService` и крайни точки | 🔄 има DTO-та, интерфейс и `RevenueOrders`; **няма** реализация, контролер, DI регистрация и тестове |
| 14.3 | `DashboardService` | ⬜ |
| 14.4 | ~~`ReportService` и CSV~~ → **„Анализи“** (Р254) | ✅ „Анализи → Продукти“: `ProductReportService`, `ReportsController` (`/api/reports/products`, `…/summary`); задача „Анализи“, клон `analizi`. ✅ „Анализи → Приходи“ и общото изтегляне: `RevenueReportService` (`/api/reports/revenue`), `ReportExportService` (`POST …/revenue/export`, `…/products/export` — Excel, CSV, PDF; заменя `…/products/csv`); задача „Анализи → Приходи“, клон `analizi-prihodi`. ✅ „Поръчки“, „Вариации“, „Категории“, „Кодове за отстъпка“: `OrderReportService`, `VariationReportService`, `CategoryReportService`, `CouponReportService` (`/api/reports/orders`, `…/variations`, `…/categories`, `…/coupons` + `/summary` и `POST …/export`); задача „Анализи → четири справки“, клон `analizi-chetiri-spravki` |
| 14.5 | `/klienti` — списък | ⬜ в панела стои `Placeholder` |
| 14.6 | `/klienti/:id` — детайл | ⬜ |
| 14.7 | `/` — табло | ⬜ в панела стои `Placeholder` |
| 14.8 | ~~`/otcheti`~~ → **„Анализи“** в менюто (Р254) | ✅ група със седем подстраници; съдържание имат „Продукти“, „Приходи“, „Поръчки“, „Вариации“, „Категории“ и „Кодове за отстъпка“ (`/analizi/kodove`); „Наличност“ е заглушка. Къде отива отчетът за клиенти — отворено |
| 14.9 | Проверка, документация, сливане | ⬜ |

**Следващата конкретна крачка:** `CustomerService.cs` + `CustomersController.cs` + ред в `Pero.Application/DependencyInjection.cs` + интеграционни тестове.
Планът е в `claude/План_Етап_14.md` (решения Р159–Р170).

---

## 3. Къде живее всичко

| Какво | Къде | Бележка |
| --- | --- | --- |
| Кодът | `D:\Diplomna Kod` | работното копие |
| Резервно копие и история | GitHub (по-горе) | без `etap-14-klienti` |
| Плановете по етапи | проектът → `claude/План_Етап_01…14.md` | по един на етап |
| Указателят (най-важният документ) | проектът → `claude/План_за_кода_указател.md` | решения Р1–Р158, поуки, дългове |
| Пълният план | Claude Docs, връзката е в `docs/plan.md` | **не е в хранилището** |
| Изискванията | проектът → `Функционалности на Дипломна работа.docx` | Раздели 0–VII |
| Макети и проучвания | проектът → `KontekstZaDiplomna/` | **не са в хранилището** |
| Документация на кода | `D:\Diplomna Kod\docs\` | `api.md`, `erd.md`, `dnevnik.md`, `plan.md` |
| Тайните | `dotnet user-secrets` на `Pero.Api` | никога в git, чат или документ |
| Работна база | SQL Server, база `PeroDb` | връзката е в user-secrets |
| Тестова база | `PeroDb_Test` | изтрива се и се прави наново при всеки тестов пуск |
| Качени снимки | `backend/src/Pero.Api/storage/media/` | в `.gitignore`; документите към поръчките са отделно, в `storage/orders/` |
| Писмата (вместо SMTP) | `backend/src/Pero.Api/logs/emails/*.eml` | в `.gitignore` |
| Логове | `backend/src/Pero.Api/logs/pero-ГГГГММДД.log` | пазят се 14 файла |

---

## 4. Технологии: какво е заявено и какво реално се ползва

| Заявено в Раздел VII | Реално в кода | Съвпада ли |
| --- | --- | --- |
| C# / ASP.NET Core Web API | `net10.0`, SDK 10.0.403, контролери | ✅ |
| Entity Framework Core | 10.0.15, SQL Server доставчик | ✅ |
| Identity + JWT | Identity Core + JwtBearer 10.0.15; access 15 мин, refresh 14 дни в HttpOnly бисквитка | ✅ |
| Swagger / OpenAPI | `Microsoft.AspNetCore.OpenApi` + Swagger UI на `/swagger`, само в Development | ✅ |
| React | 19.3.1, **две** приложения | ✅ |
| HTML5 | в JSX и в Razor изгледите (`.cshtml`) | ✅ |
| CSS3 | чист CSS с променливи; без Tailwind, SCSS или UI библиотека | ✅ |
| JavaScript | **TypeScript 7.0.2** навсякъде (`.ts`/`.tsx`), нито един `.js` файл | ⚠️ да се опише в дипломната |
| Microsoft SQL Server | 54 таблици + схема `hangfire` | ✅ |
| SSMS | за ръчен преглед; схемата се прави само с миграции | ✅ |
| EF Core Migrations | 23 миграции, `M0001`–`M0023` | ✅ |
| REST API + JSON | префикс `/api`, camelCase, грешките са `ProblemDetails` | ✅ |
| HTTPS | API на `https://localhost:7114`; фронтендите в разработка са на `http` | ✅ |
| Visual Studio / VS Code | решението е `backend/Pero.slnx` (новият формат, не `.sln`) | ✅ |
| Git и GitHub | клон на етап, сливане с `--no-ff` | ✅ |

### Използвани, но незаявени (трябва да се споменат в текста на дипломната)

| Технология | Версия | За какво |
| --- | --- | --- |
| TypeScript | 7.0.2 | типове върху JavaScript |
| Vite | 8.4.0 | билд и сървър за разработка |
| TanStack Query | 5.108.4 | заявки и кеш в двата фронтенда |
| React Router | 8.5.3 | **само** в панела |
| Razor изгледи | част от ASP.NET Core | сървърен HTML за търсачки и AI |
| FluentValidation | 12.2.0 | проверка на входа |
| Hangfire | 1.8.25 | фонови задачи |
| Magick.NET-Q8-AnyCPU | 15.1.1 | обработка на снимки, WebP |
| Serilog | 11.0.0 | логове |
| xUnit | 2.9.3 | тестове |
| PowerShell 5.1 | — | скриптовете в `tools/` |

### Настройки, които не се пипат

- `InvariantGlobalization = false` — иначе спира сравнението на кирилица и българското форматиране на числа.
- `TreatWarningsAsErrors = true` — предупреждение спира билда.
- `noUncheckedIndexedAccess: true` във фронтенда — `masiv[i]` може да е `undefined`.
- Версиите на основните npm пакети са точни, без `^`.

---

## 5. Къде се записва кой вид код

### 5.1 Бърза таблица

| Искам да добавя… | Файл / папка |
| --- | --- |
| Таблица (ентити) | `backend/src/Pero.Domain/<Област>/<Име>.cs` |
| Бизнес правило, сметка, преход | `backend/src/Pero.Domain/<Област>/<Име>Rules.cs` — чиста статична функция |
| Колони, индекси, връзки | `backend/src/Pero.Infrastructure/Persistence/Configurations/<Име>Configuration.cs` |
| Достъп до таблицата | `DbSet` в `IPeroDbContext.cs` **и** в `PeroDbContext.cs` |
| Миграция | `tools\migraciya.ps1 M00NN_Ime` → `Persistence/Migrations/` |
| DTO (вход и изход на API) | `backend/src/Pero.Application/<Област>/<Име>Dtos.cs` |
| Проверка на входа | `backend/src/Pero.Application/<Област>/<Име>Validators.cs` |
| Услуга (случай на употреба) | `I<Име>Service.cs` + `<Име>Service.cs` в същата област |
| Регистрация на услуга | `Pero.Application/DependencyInjection.cs` или `Pero.Infrastructure/DependencyInjection.cs` |
| Крайна точка | `backend/src/Pero.Api/Controllers/<Име>Controller.cs` |
| Право на достъп | `Pero.Domain/Common/Policies.cs` |
| Лимит на честота | `Pero.Domain/Common/RateLimits.cs` + `Pero.Api/Options/RateLimitOptions.cs` + `Program.cs` |
| Фонова задача | `Pero.Infrastructure/Jobs/<Име>Job.cs` + разписание в `Program.cs` |
| Текст на писмо | `backend/src/Pero.Application/Email/` |
| Работа с външен свят (файлове, плащане, SMTP) | интерфейс в `Application`, реализация в `Infrastructure` |
| Настройка, която търговецът сменя | ключ в `ShopSettingKeys.cs` или `SeoSettingKeys.cs`, стойност в `SiteSettings` |
| Настройка на средата | `appsettings.json` + клас `<Име>Options` |
| Тайна | `dotnet user-secrets`, никъде другаде |
| Начални данни | `Pero.Infrastructure/Persistence/Seed/` |
| HTML за търсачки | `Pero.Api/Controllers/SeoController.cs`, `Pero.Api/Seo/`, `Pero.Api/Views/Seo/` |
| Публичен адрес | `Pero.Domain/Seo/PublicPaths.cs` |
| Екран в панела | `frontend/admin/src/pages/<Име>Page.tsx` (списък), `<Име>Form.tsx`, `<Име>Detail.tsx` |
| Маршрут в панела | `frontend/admin/src/App.tsx`; вход в менюто → `navigation.ts` |
| Страница във витрината | `frontend/storefront/src/pages/<Име>Page.tsx` + условие в `App.tsx` **и** маршрут в `SeoController` |
| Компонент на витрината | `frontend/storefront/src/components/<област>/` |
| Заявки към API от React | `frontend/<приложение>/src/api/<област>.ts` — никога `fetch` в компонент |
| Цвят, шрифт, отстояние | `frontend/shared/src/styles/tokens.css` |
| Нулиране и помощни CSS класове | `frontend/shared/src/styles/base.css` |
| CSS на екран | до самия екран: `Katalog.css`, `Porachki.css` |
| Форматиране на цена (витрина) | `frontend/shared/src/pari.ts` |
| Видеото в статията (`data-video`) — панел и витрина | `frontend/shared/src/video.ts` |
| Единичен тест | `backend/tests/Pero.UnitTests/<Област>/<Име>Tests.cs` |
| Интеграционен тест | `backend/tests/Pero.IntegrationTests/` |
| Проверка на етап | `tools/proverka-etap-NN.ps1` |
| Описание на крайна точка · таблица · решение | `docs/api.md` · `docs/erd.md` · `docs/dnevnik.md` |

### 5.2 Редът за нова функционалност

1. **Domain** — правилото като чиста функция и ентитито. Веднага единични тестове.
2. **Infrastructure** — конфигурация, `DbSet` на двете места, миграция.
3. **Application** — DTO-та, валидатори, интерфейс, услуга, ред в `DependencyInjection.cs`.
4. **Api** — тънък контролер с политика. Интеграционни тестове по HTTP.
5. **admin** — `api/<област>.ts`, екран, маршрут в `App.tsx`, вход в `navigation.ts`.
6. **storefront** — `api/<област>.ts`, компоненти, страница, условие в `App.tsx`, маршрут в `SeoController`.
7. **Документация и проверка** — `docs/*.md`, `tools/proverka-etap-NN.ps1`.

Образец за цялата верига, къс и четим, е **складът**:
`StockMovementRules.cs` → `StockMovementConfiguration.cs` → `StockService.cs` → `StockController.cs` → `api/sklad.ts` → `SkladPage.tsx` → `StockTests.cs`.

### 5.3 Какво НЕ се прави

- Бизнес логика или `DbContext` в контролер.
- Ентити, върнато направо през API.
- Сума, цена или наличност, сметната в браузъра.
- Цвят, записан направо в компонент.
- Ръчна промяна на базата през SSMS или редакция на вече приложена миграция.

---

## 6. Архитектура

```
 Браузър
  ├─ Витрина  React  http://localhost:5173 ─┐  Vite препраща /api и /media
  ├─ Панел    React  http://localhost:5174 ─┤
  └─ Търсачка / AI (HTML без JavaScript) ───┤
                                            ▼
        Pero.Api        https://localhost:7114
        контролери · Razor SEO · Swagger · Hangfire табло
                                            │
        Pero.Application   услуги, DTO, валидатори, интерфейси
                                            │
        Pero.Domain        ентитита и чисти правила
                                            ▲
        Pero.Infrastructure  EF Core, Identity, JWT, файлове, писма, задачи
                                            │
                              Microsoft SQL Server
```

**Зависимости:** `Api → Application → Domain` и `Infrastructure → Application → Domain`. Domain не зависи от другите три проекта.

**Пътят на една заявка:**
контролер → `ValidationFilter` пуска валидатора → услуга връща `Result<T>` → контролерът превежда кода на грешката в HTTP статус → JSON или `ProblemDetails`.

### Дървото на папката

```
D:\Diplomna Kod
├─ README.md                 пускане от нула (остарял, вж. т. 18)
├─ docs\                     api.md · erd.md · dnevnik.md · plan.md · pregled-na-proekta.md (този файл)
├─ tools\                    bild · start · test · migraciya · smeseni-azbuki · proverka-etap-00…13
├─ logs\                     помощен скрипт, извън git
├─ backend\
│  ├─ Pero.slnx              решението
│  ├─ Directory.Build.props  общи настройки за всички проекти
│  ├─ src\
│  │  ├─ Pero.Domain\        Audit Carts Catalog Common Customers Email Identity Media
│  │  │                      Orders Reports Seo Settings Shipping Stock
│  │  ├─ Pero.Application\   Account Audit Auth Carts Catalog Checkout Common Customers
│  │  │                      Email Media Orders Reports Seo Stock Users
│  │  ├─ Pero.Infrastructure\ Audit Email Identity Jobs Media Payments Persistence Services
│  │  └─ Pero.Api\           Catalog Controllers Filters Middleware Navigation Options
│  │                         Seo Services Views\Seo · Program.cs · appsettings.json
│  └─ tests\                 Pero.UnitTests · Pero.IntegrationTests
└─ frontend\
   ├─ shared\src\            pari.ts · styles\tokens.css · styles\base.css
   ├─ storefront\src\        api auth components kolichka pages · App.tsx adres.ts navigaciya.tsx
   └─ admin\src\             api auth components hooks pages · App.tsx navigation.ts vitrina.ts
```

---

## 7. Backend подробно

### 7.1 `Pero.Domain` — правилата

Без база, без HTTP. Почти всяко решение е чиста функция с тестове.

| Област | Основни класове |
| --- | --- |
| `Common` | `BaseEntity` (Id, CreatedAt, UpdatedAt), `IAuditable`, `Roles`, `Policies`, `RateLimits`, `Money`, `Slug`, `HtmlSanitizer`, `SecurityDefaults` |
| `Catalog` | `Category`, `Brand`, `ProductSeries`, `Tag`, `ProductAttribute`, `Product`, `ProductVariant`; правила: `CategoryTree`, `AttributeRules`, `VariantAxisKey`, `VariantMatrix`, `VariantPrice`, `ReferencePrice`, `FacetRules`, `PriceBuckets`, `CatalogSort`, `CatalogLimits`, `GalleryRules`, `ProductPublishRules`, `ProductSections` |
| `Carts` | `Cart`, `CartItem`, `CartLimits`, `CartMath`, `EngravingRules`, `FreeShipping` |
| `Orders` | `Order`, `OrderItem`, `OrderStatusChange`, `OrderNote`, `Coupon`; правила: `CheckoutValidation`, `CouponRules`, `OrderTotals`, `OrderNumber`, `OrderStatusTransitions`, `OrderWorkflow`, `InvoiceNumber` |
| `Shipping` | `ShippingMethod`, `PaymentMethod`, `CourierOffice`; `DeliveryDate`, `BulgarianHolidays`, `ShippingPrice`, `VatBreakdown`, `PaymentCompatibility` |
| `Stock` | `StockMovement`, `StockMovementRules`, `LowStock` |
| `Reports` | `ReportPeriod`, `Trend`, `SalesBuckets`, `CsvWriter`, `RevenueOrders` (Етап 14); `ReportPreset`, `ReportGroups`, `ReportPoints` (общото обхождане на кофите `Kofi`), `NetLines` (задача „Анализи“); `RevenueSplit` и `RevenueSums` (седемте суми на поръчка), `RevenuePoints`, `ReportTable` (общата таблица на файл: колони с вид, `ReportTables.Izberi`), `ReportText` (текстовете като на екрана), `PdfZnaci` (позволените знаци за PDF), `ReportPdfLimit`, `XlsxWriter` (стар и нов начин) (задача „Анализи → Приходи“); `ReportAverage` (средните: точна и показана стойност, процентът от точните), `CategorySales` (продажбите по категории с родителите, всяка веднъж), `CouponReport` и `CouponState` (вид, валидност, състояние на кода; ключът на кода `Klyuch`, текстът `Tekst` и условието за базата `SKod` — едни за „Поръчки“ и „Кодове“), `OrderProducts` (продуктите на поръчка, един продукт — един запис) (задача „Анализи → четири справки“). В `Orders`: `CustomerOrderRank` (коя поред е поръчката за имейла ѝ); в `Stock`: `StockAvailability.SastoyanieNaProdukta`, `Broeni` (кои варианти се броят за целия продукт) и `BroykaNaProdukta` (бройката и „следи ли се“ за тях — кутията „Наличност“, „Продукти“ и „Вариации“) |
| `Seo` | `SeoTemplate`, `MetaRobots`, `CanonicalUrl`, `SitemapXml`, `PublicPaths`, `UrlRedirect`, `SeoSettingKeys` |
| `Customers` | `CustomerAddress`, `AddressRules`, `CustomerLimits` |
| `Media` | `MediaAsset`, `MediaRendition`, `MediaLimits`, `MediaVariants`, `MediaPaths`, `ImageSignatures` |
| `Audit`, `Email`, `Identity`, `Settings` | `AuditLog`, `AuditActions`, `OutboxEmail`, `AppUser`, `AppRole`, `RefreshToken`, `SiteSetting`, `ShopSettingKeys` |

### 7.2 `Pero.Application` — услугите

Във всяка област стои една и съща четворка: `*Dtos.cs`, `*Validators.cs`, `I*Service.cs`, `*Service.cs`.
Методите са асинхронни, носят `CancellationToken` и връщат `Result<T>` или `PagedResult<T>`.

| Услуга | Отговаря за |
| --- | --- |
| `AuthService` | вход, ротация на токени, регистрация, потвърждение, пароли, покани |
| `UserService` · `AccountService` | служителите · собственият профил и адресите на клиента |
| `CategoryService`, `BrandService`, `SeriesService`, `TagService`, `AttributeService`, `AttributeGroupService` | таксономията |
| `ProductService`, `ProductVariantService`, `ProductContentService` | продукт · варианти и матрица · галерия, спецификации, съвместимост |
| `CatalogService`, `ProductPageService`, `CatalogCards` | публичното четене за витрината |
| `CartService` | количката |
| `CheckoutOptionsService`, `ShippingAdminService` | методи, дати, офиси |
| `OrderService`, `OrderAdminService`, `InvoiceDocument` | създаване · обработка · фактура като HTML |
| `CouponService`, `CouponAdminService` | проверка · управление на купони |
| `StockService` | складът |
| `MediaService`, `SeoSettingsService`, `SitemapService`, `RedirectService`, `RedirectWriter`, `AuditService` | медия, SEO, дневник |
| `ProductReportService`, `RevenueReportService`, `ReportSelection` | „Анализи → Продукти“ и „Приходи“; общият избор на период и сравнение |
| `OrderReportService`, `VariationReportService`, `CategoryReportService`, `CouponReportService` | „Анализи → Поръчки, Вариации, Категории, Кодове за отстъпка“. Общото четене е във вътрешните `ReportOrderLines` (редовете с разпределената отстъпка — първо се разпределя, после се филтрира) и `ReportRevenueOrders` (разделените поръчки на „Приходи“); сметката на „Продукти“ над прочетените редове е `ProductSalesTable` — една за „Продукти“ и „Вариации“; полето за подредба с отказа и страницата — `ReportTablePage`; проверката на страницата и търсенето — `ReportPageQueryValidator` / `ReportSearchQueryValidator` (`IReportPageQuery`, `IReportSearchQuery`). Колоните на файловете — `…ReportExport`, пътят — `ReportExportService.Spravki.cs` (`IzteglyaneAsync`, по който минава и „Продукти“) |
| `ReportExportService`, `ReportPdfDocument`, `Common/Pdf/PdfLibrary` | общото изтегляне на справките (Excel, CSV, PDF, ред в дневника); PDF на справка; настройките на QuestPDF за всички документи (и товарителницата) |

`ICustomerService` е обявен, но още няма реализация.

### 7.3 `Pero.Infrastructure` — външният свят

- **`Persistence`** — `PeroDbContext`, 33 конфигурационни файла, миграциите, `OrderNumbers` (единственият суров SQL).
- **`Identity`** — `JwtTokenService`, отделни доставчици на токени за покана и за потвърждение, грешките на Identity на български.
- **`Media`** — `MagickImageProcessor`, `FileMediaStorage`.
- **`Email`** — `EmailQueue` пише в базата; `FileEmailSender` прави `.eml` файлове. Истински SMTP е за Етап 23.
- **`Payments`** — `CashOnDeliveryProvider`, `BankTransferProvider`, `SimulatedCardProvider`.
- **`Persistence/Seed`** — `DbSeeder` (миграции, роли, профили, настройки), `ShippingSeeder`, `DemoKatalogSeeder` (53 продукта, само при `Seed:DemoCatalog=true`).

**Симулираната карта** решава по последната цифра на стотинките: 1 → отказ, 2 → чака, друго → одобрено.

### 7.4 `Pero.Api` — редът на посредниците в `Program.cs`

1. Serilog лог на заявките
2. Обработчик на изключения → `ProblemDetails`
3. Страници за статус кодове
4. CORS
5. OpenAPI и Swagger UI (само Development)
6. Пренасочване към HTTPS (само извън Development)
7. `UrlRedirectMiddleware` — 301 от таблицата `UrlRedirects`
8. Култура `bg-BG`
9. Маршрутизиране
10. Ограничаване на честотата
11. Удостоверяване и права
12. Табло на Hangfire
13. Контролери и `/health`

Редът има значение и причините са в коментарите на файла.

### 7.5 Грешките — един формат

```json
{ "status": 409, "title": "Съобщение на български", "code": "brand.has_products",
  "instance": "DELETE /api/brands/…", "traceId": "…", "errors": { "поле": ["…"] } }
```

- Кодът е `област.причина` на английски; съобщението е на български.
- **Очаквана** грешка → `Result<T>.Failure(код, текст)`. **Неочаквана** → изключение.
- 400 невалиден вход · 401 без вход · 402 отказано плащане · 403 без право · 404 няма такъв · 409 пречи състоянието · 410 свален продукт · 429 твърде много опити.
- Чужд адрес или чужда поръчка дават **404, не 403**, за да не се потвърди, че съществуват.

### 7.6 Роли и права

| Политика | Администратор | Управител | Редактор | Пази |
| --- | :---: | :---: | :---: | --- |
| `Admin` | ✅ | — | — | потребители, дневник, настройки, доставка |
| `Catalog` | ✅ | ✅ | — | промяна на каталога |
| `Orders` | ✅ | ✅ | — | поръчки, склад, купони, клиенти |
| `Content` | ✅ | — | ✅ | блогът: публикации, категории, етикети, коментари (задача „Блог“); статичните страници — Етап 15 |
| `Staff` | ✅ | ✅ | ✅ | четене на каталога, медия |

Четвъртата роля **„Клиент“** е нарочно извън `Roles.All` и се дава само при регистрация.
Правата се определят на едно място: `Policies.RolesByPolicy`.

### 7.7 Сигурност

- Access токенът живее само в паметта на страницата. Refresh токенът е в HttpOnly бисквитка с ротация; повторна употреба сваля цялата верига.
- Парола: поне 10 знака, главна, малка, цифра и знак. Заключване за 15 минути след 5 грешки.
- Лимити по IP: вход 10 / 5 мин · забравена парола 3 / час · токен 10 / 5 мин · регистрация 5 / час.
- Качване: до 15 MB, до 50 мегапиксела, проверка по подпис на съдържанието, прекодиране, което маха EXIF.
- HTML в описанията минава през бял списък (`HtmlSanitizer`).
- Дневник на действията: автоматичен за `IAuditable`, изричен за вход, роли, склад и други.

### 7.8 Фонови задачи (Hangfire)

| Задача | Разписание в кода | Какво прави |
| --- | --- | --- |
| `proverka-na-bazata` | всеки час | доказва, че работникът върви |
| `izprashtane-na-imeyli` | всяка минута | праща опашката; изчакване 1, 2, 4, 8, 16 мин, до 5 опита |
| `pochistvane-na-kolichki` | `40 3 * * *` | трие изтекли гост-колички (60 дни) |
| `napomnyane-za-niska-nalichnost` | `20 7 * * *` | едно писмо със списък до администратори и управители |

---

## 8. База данни

### 8.1 Таблиците (74 в `dbo` след `M0039_KlasoveDanatsiPechalba`, плюс схема `hangfire`)

| Група | Таблици |
| --- | --- |
| Потребители | `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`, `RefreshTokens`, `CustomerAddresses` |
| Система | `SiteSettings`, `AuditLogs`, `EmailOutbox`, `UrlRedirects` |
| Медия | `MediaAssets`, `MediaRenditions` |
| Таксономия | `Categories`, `Brands`, `ProductSeries`, `Tags` |
| Атрибути | `AttributeGroups`, `Attributes`, `AttributeValues`, `CategoryAttributes` |
| Продукти | `Products`, `ProductVariants`, `ProductVariantValues`, `ProductImages`, `ProductAttributeValues`, `ProductPriceHistory`, `ProductCompatibility`, `ProductLinks`, `ProductTags` |
| Количка | `Carts`, `CartItems` |
| Доставка и плащане | `ShippingMethods`, `PaymentMethods`, `CourierOffices` (резервният списък, Р314), `ShippingClasses` (класовете за доставка, Р318) |
| Данъци | `TaxYears` — видът на фирмата и двете ставки по години (Р322) |
| Поръчки | `Orders`, `OrderItems`, `OrderStatusHistory`, `OrderNotes`, `OrderNumberSequences`, `IdempotencyKeys`, `Coupons`, `CouponRedemptions`, `Shipments`, `OrderDocuments` |
| Склад | `StockMovements`, `Suppliers` |
| Блог | `BlogPosts`, `BlogCategories`, `BlogTags`, `BlogPostCategories`, `BlogPostTags`, `BlogComments` (задача „Блог“, `docs/erd.md`) |

### 8.2 Миграциите

| Миграция | Съдържание | Етап |
| --- | --- | --- |
| `M0001_Initial` | Identity, `RefreshTokens`, `SiteSettings` | 0 |
| `M0002_AuditLog` · `M0003_EmailOutbox` | дневник · опашка за писма | 1 |
| `M0004_Media` | медийна библиотека | 2 |
| `M0005_Taxonomy` | категории, марки, серии, тагове, пренасочвания | 3 |
| `M0006_Attributes` | атрибути | 4 |
| `M0007_Products` · `M0008_SkuPriChernova` | продукти · незадължителен SKU при чернова | 5 |
| `M0009_PromotedFilters` | `CategoryAttributes.IsPromoted` | 7 |
| `M0010_Highlights` | `ProductAttributeValues.IsHighlight` | 8 |
| `M0011_Customers` | адресна книга | 9 |
| `M0012_Cart` | количка | 10 |
| `M0013_Shipping` | доставка и плащане | 11 |
| `M0014_OrdersAndCoupons` | поръчки и купони | 12 |
| `M0015_Stock` · `M0016_OrderWorkflow` | складова книга · обработка | 13 |
| `M0017_ProductNumber` · `M0018_ShipmentsAndDocuments` · `M0019_ShortDescriptionHtml` · `M0020_PriceHistoryPeriod` | номер на продукта · пратки и документи · краткото описание като HTML · периодът в историята на цените | 14 |
| `M0021_Inventory` | GTIN, MPN, следене, статус и „Очаква се на“; доставчици; доставна цена; начални редове в книгата (Р205–Р210) | 14 |
| `M0022_SingleVariant` | само данни: оставя по един включен вариант на продукт, другите изключва (Р211) | 14 |
| `M0023_ShippingAndLinks` | тегло и размери на варианта (Р214); `ProductLinks` за свързаните продукти (Р212) | 14 |
| `M0037_Blog` | шестте таблици на блога, само нови таблици и индекси (задача „Блог“) | 14 |
| `M0038_BlogShablon` | `BlogPosts.Template` — шаблонът на статията, подразбиране `'Standard'` (довършване на блога, Р307) | 14 |
| `M0039_KlasoveDanatsiPechalba` | `ShippingClasses`, `TaxYears`; на варианта клас и доставна цена (`CostPrice`, средната от „Получена стока“); на метода `CourierCost`; в поръчката `OfficeCode`, `ShippingSurcharge`, `ShippingClassName`, `CourierCost`, `OfficeLabel` до 500 знака; в реда `UnitCost`. Данни: доставната цена от получената стока, методът „До автомат“ без превозвач, новото описание на „До офис“ (Р314–Р330) | 14 |

Етап 6 е без миграция. Миграциите се прилагат сами при пускане на API-то в Development.

### 8.3 Правила на модела

- Ключът е `Guid` v7 (расте с времето).
- Моментите са `datetimeoffset` в UTC; обещаният срок на доставка е само дата. Парите са `decimal(18,2)` в **евро**; левовете се смятат с курс 1,95583.
- Изброимите стойности се пазят като **низ**, не като число.
- **Цената, SKU и наличността са на варианта**, никога на продукта. Всеки продукт има поне един вариант.
- **Поръчката е снимка:** имена, цени, адрес и ДДС се преписват като стойности. Така и офисът от картата на куриера (Р316), надбавката и името на класа, доставната цена на реда и платеното на куриера (Р327).
- Категориите са с материализиран път `/<ид>/<ид>/`, до 6 нива.
- `AxisKey` + `ProductId` е уникален: едно съчетание по оси = един вариант.
- `Sku` е уникален с филтър `[Sku] IS NOT NULL`.
- Само за добавяне (append-only): `AuditLogs`, `ProductPriceHistory`, `StockMovements`, `OrderStatusHistory`, `OrderNotes`, `CouponRedemptions`.
- Номерът на поръчка е `PERO-2026-000123`, от таблица-брояч с `UPDATE … OUTPUT`.

### 8.4 Състояния

```
Поръчка:   New → Accepted → Shipped → Delivered → Returned
             └────────┴→ Cancelled
Плащане:   Pending · Paid · OnDelivery · Declined · Refunded     (отделно поле, сменя се ръчно)
Продукт:   Draft · Published · Hidden                            (Hidden дава 410)
Склад:     Order · Cancel · Return · Adjustment · Writeoff · Initial · Receipt   (количество със знак)
Наличност: при следене числото, без следене InStock · OutOfStock (Р207)
```

- За „Изпратена“ е задължителен номер на товарителница.
- „Отказана“ и „Върната“ връщат точно каквото поръчката е свалила (Р206).
- Писмо се праща при приемане, изпращане и отказ.
- Клиентът може сам да откаже само докато поръчката е `New`.

### 8.5 Настройките в `SiteSettings`

| Префикс | Примери | Екран |
| --- | --- | --- |
| `Site.` | име, девиз, имейл, телефон, адрес (публични) | `/nastroyki/seo` |
| `Seo.` | шаблони за заглавия, robots, каноничен домейн | `/nastroyki/seo` |
| `Shop.` | праг за безплатна доставка, час на приключване, банка, шаблон за проследяване | `/nastroyki/magazin` |
| `Shop.VatRate`, `Shop.VatRegistered` | ставката на ДДС (`0.20`, **не** `20`) и регистрирана ли е фирмата; без регистрация новите поръчки са със ставка 0 (Р321) | `/nastroyki/danatsi` (само администратор) |

---

## 9. REST API — всички крайни точки

Пълното описание с примери е в `docs/api.md`. На живо: `https://localhost:7114/swagger`.

### Публични (витрина)

| Метод и път | Какво |
| --- | --- |
| `GET /api/catalog/home` | началната страница |
| `GET /api/catalog/category/{slug}` · `/brand/{slug}` · `/brand/{марка}/{серия}` · `/tag/{вид}/{slug}` | списъци с филтри |
| `GET /api/catalog/product/{slug}` | продуктовата страница с една заявка |
| `GET /api/catalog/search` · `/suggest` | търсене и подсказки |
| `GET /api/navigation/menu` · `GET /api/settings/public` | меню и данни за магазина |
| `GET·DELETE /api/cart` · `POST /api/cart/items` · `PUT·DELETE /api/cart/items/{id}` · `GET /api/cart/suggestions` | количката и „Допълни поръчката“ |
| `GET /api/checkout/options` · `/offices` | методи, дати, офиси |
| `POST /api/orders` · `POST /api/orders/coupon` | поръчка (офисът от картата на куриера е `carrierOffice`, Р316) · проба на купон |
| `GET /api/orders/{номер}` · `/{номер}/faktura` | с токен за гост или с профил |
| `GET /media/{id}` · `/media/{id}/{вариант}` | снимки: `thumb` 160, `card` 400, `gallery` 800, `zoom` 1600 px |
| `GET /api/blog/articles` · `/sidebar` · `/articles/{slug}` · `/articles/{slug}/comments` | блогът: списъкът, лентата, статията, одобрените коментари |
| `POST /api/blog/articles/{slug}/comments` | коментар — с вход и лимит 5 на 10 минути |

Филтрите са в адреса: `?cvyat=cheren,sin&cena=100-300&sort=…&page=2`. Различните ключове са „И“, стойностите в един ключ са „ИЛИ“.

### Вход и профил

| Метод и път | Достъп |
| --- | --- |
| `POST /api/auth/login`, `register`, `refresh`, `confirm-email`, `forgot-password`, `reset-password`, `accept-invite` | анонимно (всички без `refresh` са с лимит) |
| `POST /api/auth/logout`, `change-password`, `resend-confirmation` · `GET /api/auth/me`, `permissions` | влязъл |
| `GET·PUT /api/account/profile` · `/api/account/addresses` (+ `/{id}`, `/{id}/default`) | влязъл клиент |
| `GET /api/account/orders` · `POST /api/account/orders/{номер}/cancel` | влязъл клиент |

### Административни

| Път | Четене | Писане |
| --- | --- | --- |
| `/api/categories` (+ `move`, `reorder`, `{id}/attributes`) | Staff | Catalog |
| `/api/brands`, `/api/brands/{id}/series`, `/api/series/{id}`, `/api/tags` | Staff | Catalog |
| `/api/attribute-groups`, `/api/attributes`, `/api/attribute-values` | Staff | Catalog |
| `/api/products` (+ `publish`, `unpublish`, `images`, `specs`, `compatibility`, `links`, `variants`, `variants/generate`, `variants/reorder`) | Staff | Catalog |
| `/api/variants/{id}` (+ `price-history`) | Staff | Catalog |
| `/api/media` | Staff | Staff; изтриване — Catalog |
| `/api/redirects` | Staff | Catalog |
| `/api/seo/settings` · `/api/seo/preview` | Admin · Staff | Admin |
| `/api/orders/admin` (+ `status`, `payment-status`, `tracking`, `notes`, `courier-cost`) | Orders | Orders |
| `/api/stock` (+ `low`, `{вариант}/movements`, `adjust`, `write-off`, `receive`, `{вариант}/cost`; `?withoutCost=true`) | Orders | Orders |
| `/api/coupons` | Orders | Orders |
| `/api/users` (+ `activate`, `deactivate`, `resend-invite`, `revoke-sessions`) | Admin | Admin |
| `/api/audit` | Admin | — |
| `/api/blog/posts` (+ `counts`, `status`, `trash`, `restore`, `delete`), `/api/blog/authors`, `/api/blog/product-cards`, `/api/blog/categories`, `/api/blog/tags`, `/api/blog/comments` (+ `counts`, `status`, `reply`, `delete`) | Content | Content |
| `/api/reports/products` (+ `summary`), `/api/reports/revenue`, `/api/reports/profit` · `POST /api/reports/*/export` · `POST /api/reports/profit/fill-missing` | Orders | Orders (изтеглянето и попълването пишат в дневника) |
| `/api/shop/settings`, `/api/shipping/methods`, `/api/payment/methods` | Admin | Admin |
| `/api/shipping/classes` | Staff | Admin |
| `/api/tax` (`settings`, `vat`, `years/{година}`) | Admin | Admin |

**Планирани в Етап 14, още ги няма:** `/api/customers`, `/api/dashboard`.

---

## 10. Сървърно рендиране и SEO

Решение Р1: ASP.NET Core връща готов семантичен HTML, за да се чете и без JavaScript. Данните идват от **същите услуги**, които отговарят и на React.

| Адрес | Съдържание от сървъра |
| --- | --- |
| `/` | само заглавие и увод |
| `/produkt/{slug}` | пълна страница, `Product` + `Offer`; 410 с алтернативи за скрит продукт |
| `/kategoriya/{slug}`, `/marka/…`, `/podaraci/{вид}/{slug}` | списък с филтри, `CollectionPage` + `ItemList` |
| `/tarsene` | резултати, `noindex` |
| `/profil/*`, `/vhod`, `/registraciya`, `/kolichka`, `/poracha`, `/porachka/{номер}` и формите за парола | празна рамка, `noindex` (лично съдържание) |
| `/blog` | статиите, лентата, страниците; филтрираният — `noindex, follow` |
| `/blog/{slug}` | статията с готовия HTML, лентата (при „Широк“ шаблон — без нея и без заявката за нея), първите 20 коментара, свързаните; черновата — `noindex`, свалената (и личната, някога публикувана) — 410 с връзка към блога |
| `/robots.txt`, `/sitemap.xml`, `/sitemap-{част}.xml` | генерирани от базата |

Файлове: `SeoController.cs` → `SeoPageFactory.cs` → `Views/Seo/Shell.cshtml` + `_Katalog.cshtml`, `_Produkt.cshtml`, `_ProduktoviKarti.cshtml`, `_Statii.cshtml`, `_Statiya.cshtml`, `_StatiyaKarta.cshtml`, `_LentaNaBloga.cshtml`, `_TekstNaKomentar.cshtml`.

⚠️ React бандълът **още не е вързан** към тези страници (т. 18, Д4).

---

## 11. Frontend подробно

### 11.1 Общото (`frontend/shared`)

- `tokens.css` — палитра, шрифтове, геометрия. `base.css` — нулиране, `.wrap`, `.sr`, `.skip-link`, видим фокус.
- `pari.ts` — `evro()`, `leva()`, `cenaNaKarta()`. Внася се с `@shared/…`.
- Палитра: мастило `#141413`, вторичен текст `#6E675C`, линии `#C9C2B2` и `#E2DCCF`, фон `#FFFFFF`, карта `#FBF9F4`, крем `#F6F3EC`, злато `#9C7A33`, тъмно злато `#7A5F26`, бордо `#6B2F38`, успех `#2F6B4F`, грешка `#A23B32`.
- Шрифтове: Playfair Display (заглавия), Golos Text (текст).
- Точки на пречупване от макета: 1280 · 1180 · 860 · 420 px.

### 11.2 Витрината (`storefront`, порт 5173)

- **Няма router** (Р73). `useAdres()` в `adres.ts` държи адреса, а `App.tsx` избира страницата с условия.
- Обикновени `<a href>` навсякъде; `Vrazka` без презареждане само в профила.
- Общо състояние: `VhodatProvider` (вход, три състояния) и `KolichkataProvider` (количка).
- Стъпките на плащане имат свой затворен хедър и футър.
- Офис и автомат се избират от **картата на самия куриер** в `<iframe>` (Спиди, Еконт; `components/porachka/IzborNaObekt.tsx`, чистите функции — `kartaNaKuriera.ts`): картата се зарежда чак след избора на куриер (Р315), съобщение се приема само от адреса и рамката на отворения куриер, при недостъпен куриер веднага „Картата не отговаря“ и резервният списък `CourierOffices` (Р314). Под 720 px картата е в `<dialog>` на цял екран. Логата — `frontend/shared/src/kurieri.ts` (липсващо лого не чупи билда).

| Страница | Адрес |
| --- | --- |
| `NachalnaPage` | `/` |
| `KatalogPage` | `/kategoriya/*`, `/marka/*`, `/podaraci/*`, `/tarsene` |
| `ProduktPage` | `/produkt/*` |
| `KolichkaPage` · `PorachkaPage` · `GotovoPage` | `/kolichka` · `/poracha` · `/porachka/{номер}` |
| `ProfilPage` (зад `PazenaZona`) | `/profil`, `/profil/porachki`, `/profil/adresi`, `/profil/nastroyki` |
| `VhodPage`, `RegistraciyaPage`, `ZabravenaParolaPage`, `NovaParolaPage`, `PotvardiImeylPage` | едноименните адреси |
| `BlogPage` · `StatiyaPage` (лентата `LentaNaBloga`, картата `KartaNaStatiya`, коментарите `Komentari`) | `/blog` · `/blog/{slug}` |

Компонентите са в `components/`: `header`, `footer`, `katalog`, `produkt`, `kolichka`, `porachka`, `profil`.

### 11.3 Панелът (`admin`, порт 5174)

- React Router с `createBrowserRouter`; екраните се зареждат с `lazy()`.
- `ProtectedRoute` крие екрани по роля. Истинската забрана е на сървъра.
- Нов екран стъпва на един от **трите шаблона** в `components/templates/`:
  - `DataTablePage` — таблица с търсене, филтри, подредба, страници
  - `FormPage` — форма с табове и предупреждение при незаписани промени
  - `DetailPage` — детайл със секции или табове

| Екран | Адрес | Роли |
| --- | --- | --- |
| Табло (**заглушка**) | `/` | всички |
| Продукти, Категории, Марки, Тагове, Атрибути | `/produkti`, `/kategorii`, `/marki`, `/tagove`, `/atributi` | всички четат, редакторът не пише |
| Продукт: „Редактиране на продукт“ и „Добавяне на нов продукт“ (работят заглавието, постоянната връзка, двете описания, „Обновяване“, Р196–Р199, и седем таба в „Данни за продукт“ — „Основни“: една цена за целия продукт и „Дата за разпродажба“, Р201, Р202, Р204, „Инвентар“ и кутията „Наличност“, Р205–Р211, „Доставка“, Р214, „Свързани продукти“, Р212, Р215, „Атрибути“: спецификациите с изгледа на WooCommerce, Р216, Р217, „Вариации“: групата от самостоятелни продукти, видим при „Продукт с вариации“ от менюто „Вид на продукта“, Р221–Р223, и „Често купувани“: закачените бъндъли, с попъпите „Редактирай“ и „Добави бъндъли“, Р218–Р220; в лентата вдясно работят „Публикуване“ — статусът, насрочването от „Публикувано на“, „Преглед“, „Копиране като нова чернова“ и „Преместване в кошчето“, Р224, Р225 — „Изображение за продукт“ и „Продуктова галерия“ през прозореца за файлове, Р226–Р228, „Добавяне на файл“ над двете описания, и трите таксономични секции — „Продукти производител“, „Категории продукти“ и „Етикети на продукта“: списъци с отметки по истинските данни, много категории и марки с кръгче „основна“, етикетите само избор; нищо от тях не пише при цъкане — всичко тръгва с единия бутон, Р229, Р230; нов продукт се записва от панела с „Публикуване“, Р231, а на маршрута за копие бутонът чака попълването при дублиране; „Разширени“, „SEO“, „Галерия за 360°“ и „Отзиви“ са само вид, Р194; старата форма е в кода, без маршрут) | `/produkti/<ид>`, `/produkti/nov`, `/produkti/nov/kopie/<ид>` | всички отварят `/produkti/<ид>`, редакторът няма достъп до другите два |
| Често купувани заедно: мениджърът на бъндълите — списъкът, „Добави нов“ и редакцията с кутията „Публикуване“ (Р218, Р219) | `/chesto-kupuvani`, `/chesto-kupuvani/nov`, `/chesto-kupuvani/<ид>` | администратор, управител |
| Файлове: „Добави снимка“, „Библиотека“ (Р185) и „Редактиране на информация за файл“ (Р188) | `/mediya/dobavi`, `/mediya`, `/mediya/<ид>` | всички качват и редактират, редакторът не трие |
| Поръчки, Склад, Купони | `/porachki`, `/sklad` (`?q=` попълва търсенето, `&dvizheniya=<вариант>` отваря книгата му), `/kuponi` | администратор, управител |
| Клиенти (**заглушка**) | `/klienti` | администратор, управител |
| Анализи: „Продукти“, „Приходи“, „Поръчки“, „Вариации“, „Категории“, „Кодове за отстъпка“, „Печалба“ (карти, графика, таблица, прозорецът „Изтегляне“ на две стъпки; „Печалба“ и сметката с данъците и „Попълни липсващите“ — `pages/AnaliziPechalbaPage.tsx`, графиката с отрицателни числа — `grafikaMashtab.ts`). Общият скелет е `components/analizi/SkeletNaSpravka.tsx` (`useSpravka`, `GornaChastNaSpravka`, `LentaNaSpravka`, `TablicaNaSpravka`); изборът за „Сравнение“ — `IzborZaSravnenie.tsx` (`useIzborZaSravnenie`, `ChipoveNaIzbora`, `ButonSravnenie`, `liniiSIzbor`, `belezhkaZaTablicata`); клетката с „+2 повече“ — `KletkaSPoveche.tsx`; адресите — `adresNaSpravkite.ts` + своите (`adresNaPorachkite.ts`, `adresNaIzbora.ts` и т.н.); текстът — `spravkiVTekst.ts`. „Наличност“ е заглушка | `/analizi/produkti`, `/analizi/prihodi`, `/analizi/pechalba`, `/analizi/porachki`, `/analizi/variacii`, `/analizi/kategorii`, `/analizi/kodove` | администратор, управител |
| Блог публикации: „Всички“, „Добавяне на публикация“ и редакцията (редакторът с блокове), „Категории“, „Етикети“, „Коментари“ (броят на чакащите в менюто) | `/publikacii`, `/publikacii/nova`, `/publikacii/<ид>`, `/publikacii/kategorii`, `/publikacii/etiketi`, `/publikacii/komentari` | администратор, редактор |
| Потребители, Дневник, Настройки | `/potrebiteli`, `/dnevnik`, `/nastroyki` + `seo`, `magazin`, `dostavka` (с „Класове за доставка“ и „Платено на куриера“), `danatsi` (ДДС и данъчните години), `prenasochvaniya` | администратор |
| Профил | `/profil` | всеки влязъл |

### 11.4 Общи правила за фронтенда

- Заявките минават само през `api/client.ts`. При 401 токенът се подновява веднъж и заявката се повтаря.
- Четене с `useQuery`, запис с `useMutation` + `invalidateQueries`.
- CSS класовете са на транслитериран български, с `__` за елемент и `--` за вариант: `forma__but--tih`.
- Диалозите са `<dialog>` с `showModal()`.
- Достъпност: видим фокус, тап-зони от 24 px, `aria-*`, второ действие вместо влачене, `prefers-reduced-motion`.
- Маршрут `…/nov` стои **преди** `…/:id`, иначе „nov“ се чете като идентификатор.

---

## 12. Как кодим — правилата

### Език в кода

| Какво | Език | Пример |
| --- | --- | --- |
| Класове, публични методи, DTO, таблици | английски | `ProductVariant`, `CreateAsync` |
| Локални променливи, частни методи, тестове, CSS класове | български с латиница | `nalichnost`, `ZapishiAsync` |
| Файлове на екрани | български с латиница | `SkladPage.tsx` |
| Текст към потребителя и коментари | български на кирилица | „Няма такъв вариант.“ |
| Скриптове `.ps1` за проверка | чиста латиница | PowerShell 5.1 чупи кирилицата |

⚠️ Смесена азбука в една дума (кирилско „а“ в латинско име) се компилира, но после не се намира. Проверява се с `tools\smeseni-azbuki.ps1`.

### Стил

- Коментарът обяснява **защо**, не какво, и сочи решението: „(Р40)“.
- Всяко правило живее на едно място. Числата са константи (`CatalogLimits`, `CartLimits`).
- Интерфейс се прави само при нужда от втора реализация или граница.
- Нов пакет се добавя само с причина. Етапи 5 и 6 не добавиха нито един.
- Подресурс в таб (снимки, стойности) се записва веднага; настройките — с един бутон.

### Работен процес

1. План на етапа по 8 точки: какво включва · решения · база · backend · админ екрани · витрина · критерии за готовност · демо за защитата.
2. Твоето потвърждение. **Без него не се пише код.**
3. Клон `etap-NN-ime`.
4. Подстъпка → код и тестове → комит (`Етап 13.5: …`).
5. `tools\test.ps1`, билд на двата фронтенда, `tools\proverka-etap-NN.ps1`.
6. Обновяване на `docs/` и на указателя в проекта.
7. Сливане в `main` с `--no-ff` и качване в GitHub.

Разминаване с плана се допуска, но се **записва** в „Разминавания с плана“.

### Най-скъпите поуки

- Промяна в сеед или общ код не е довършена без пълен тестов пуск.
- Работещото API заключва DLL-ите: билдът пада с `MSB3027`. Първо се спира.
- При падаща проверка първо се съмняваме в скрипта, после в кода.
- Екран е готов, когато **се отваря от меню или таб**, не когато файлът съществува.
- Твърдението в теста е за поведението по HTTP, не за реда в таблицата.
- При нов запис с готов `Guid`, закачен за следена поръчка, EF прави `UPDATE` вместо `INSERT`. Добавя се през `DbSet`.

---

## 13. Тестове и проверка

| Вид | Къде | Какво |
| --- | --- | --- |
| Единични | `Pero.UnitTests` | правила и валидатори, без база |
| Интеграционни | `Pero.IntegrationTests` | цялото API през `PeroApiFactory` срещу истински SQL Server (`PeroDb_Test`) |
| Проверка на етап | `tools/proverka-etap-NN.ps1` | живото API по HTTP, HTML, файлове, билд |

По документация след Етап 13: **1362 теста** (788 единични, 574 интеграционни) и 55 от 55 проверки. Етап 14.1 добавя още четири тестови файла. **При този преглед тестовете не са пускани**, защото скриптът спира работещото API.

- Всеки тестов пуск **изтрива** тестовата база. Предпазител отказва база без „Test“ в името.
- Имената описват поведение: `Izprashtane_bez_tovaritelnica_se_otkazva`.
- Няма фронтенд тестове, ESLint и CI. Проверката на фронтенда е `npm run build` (`tsc --noEmit && vite build`).

| Скрипт | Прави |
| --- | --- |
| `tools\start.ps1` | пуска API, витрина и панел, ако не вървят |
| `tools\bild.ps1` | спира API и билдва |
| `tools\test.ps1` | спира API и пуска всички тестове |
| `tools\migraciya.ps1 M00NN_Ime` | прави миграция |
| `tools\smeseni-azbuki.ps1` | търси смесени азбуки |
| `tools\proverka-etap-00…13.ps1` | проверки по етапи; `-Parola` приемат само 01 и 07–13, другите питат |

---

## 14. Пускане на проекта

**Нужно е:** .NET SDK 10.0.403+, Node.js 22.13+, SQL Server или LocalDB, Git, `dotnet-ef` 10.0.15.

```powershell
# веднъж, от backend\src\Pero.Api — стойностите не се записват никъде другаде
dotnet user-secrets set "ConnectionStrings:PeroDb" "<връзка към базата>"
dotnet user-secrets set "Jwt:Key" "<поне 32 байта>"
dotnet user-secrets set "Seed:AdminPassword" "<парола>"
dotnet user-secrets set "Seed:DemoCatalog" "true"      # по желание: 53 демо продукта
dotnet dev-certs https --trust

# веднъж, във frontend\storefront и frontend\admin
npm install

# всеки път, от D:\Diplomna Kod
.\tools\start.ps1
```

| Адрес | Какво |
| --- | --- |
| `http://localhost:5173` | витрината |
| `http://localhost:5174` | панелът |
| `https://localhost:7114/swagger` | документация на API |
| `https://localhost:7114/health` | проверка, че API и базата работят |
| `https://localhost:7114/hangfire` | фонови задачи (иска токен на администратор) |

Профили за разработка: `admin@pero.bg`, `upravitel@pero.bg`, `redaktor@pero.bg`, с паролата от `Seed:AdminPassword`.

---

## 15. Документите в проекта

Общо 53 документа, без този файл.

| Група | Брой | Роля |
| --- | ---: | --- |
| `claude/План_за_кода_указател.md` | 1 | **чете се пръв**: състояние, решения, поуки, дългове |
| `claude/План_Етап_01…14.md` | 14 | подробният план на всеки етап |
| `Функционалности на Дипломна работа.docx` | 1 | изискванията |
| `KontekstZaDiplomna/UI/` | 14 | **крайните** макети (11 HTML) и цвят/шрифт (3 docx) |
| `KontekstZaDiplomna/Група_от_страници/` | 23 | структурни макети (13 HTML) и проучвания за начална, категорийна и продуктова страница (10 docx) |

**Кои макети са меродавни:** тези в `UI/`. Файловете в `Група_от_страници/` са по-ранната структурна фаза и носят друга, сива палитра (напр. фон `#E9E7E2`). Там има и две копия: `Начална страница – десктоп - Copy.html` и `Любими – десктоп.html` в папката на категорийната страница.

**Има макет, но още няма екран:** Любими, AR преглед. (Блогът и статията — задача „Блог“, макетите в `Claude outputs/blog/maketi/`.)
**Няма макет:** количка, вход и регистрация, профил, сравнение, страница на марка, статични страници, целият панел.

---

## 16. Функционалности: готово и оставащо

| Точка | Състояние | Етап |
| --- | --- | --- |
| 1.1 Потребители, роли, сигурност, дневник | ✅ | 1 |
| 1.2 Продукти и съдържание | ✅ | 5 |
| 1.3 Медийна библиотека | ✅ само снимки | 2 |
| 1.4 SEO настройки | ✅ | 6 |
| 1.5 AI SEO | 🔶 има schema.org, HTML без JS и редактируем robots; липсват `llms.txt` и правила за AI ботове | 22 |
| 1.6 Страници и блог | 🔶 блогът ✅ (задача „Блог“ и довършването: публикации със статус „Лична“ и шаблон „Стандартен“/„Широк“, категории, етикети, коментари, редактор с блокове — търсене в „+“, „/“, местене с мишка, размер и място на снимка, таблица, въпрос с отговор); статичните страници — ⬜; SEO на статиите — за накрая | 15 |
| 1.7 Навигация, настройки, табло | 🔶 настройки има; таблото е в 14, редакторът на менюто и логото в 15 | 14–15 |
| 2.1 Каталог, атрибути, вариации, цени | ✅ | 3–5 |
| 2.2 Склад | ✅ | 13 |
| 2.3 Поръчки | ✅ | 13 |
| 2.4 Клиенти | 🔄 започнато | 14 |
| 2.6 Доставка | ✅ картите на Спиди и Еконт в чекаута (без профил и API на куриер, Р314), резервен списък с демо офиси, класове за доставка (Р318) | 11, задача „Доставка с карта, данъци и печалба“ |
| 2.7 Плащания | ✅ картата е симулация | 11–12 |
| 2.8 Данъци и отчети | ✅ ДДС и регистрацията, данъчните години в „Настройки → Данъци“; седемте справки в „Анализи“, „Печалба“ с ориентировъчния данък (Р325–Р329) | 11, 14 |
| 2.9 Разглеждане и търсене | ✅ началната е частична | 7 |
| 2.10 Продуктова страница | 🔶 без ревюта | 8, 16 |
| 2.11 Количка и поръчка | ✅ вж. т. 18, И1 | 10–12 |
| 2.12 Моят акаунт | ✅ | 9 |
| III.А Любими, сравнение, наскоро гледани, втора снимка | ⬜ (филтри без презареждане и подсказки вече има) | 17 |
| III.Б Разширения на продуктовата страница, AR | 🔶 залепен бутон, страници на марки и дата на доставка има | 18 |
| III.В Маркетинг | 🔶 само лентата за безплатна доставка | 19 |
| III.Г Банер за бисквитки | ⬜ | 24 |
| IV Лоялна програма | ⬜ | 20 |
| V Продуктови фийдове | ⬜ | 21 |
| VI Бързина, сигурност, адаптивност | 🔶 върви във всеки етап; финалът е отделен | 23 |

**Ако времето не стигне:** задължителни са етапи 0–16 и 20–24. Режат се първо етапи 17–19.
Раздели IV, V и т. 1.5 не се режат: те отличават дипломната.

---

## 17. Ключови решения

Пълният списък с причините: Р1–Р158 в указателя, Р159–Р170 в плана на Етап 14. Тук са онези, които определят кода.

| Тема | Решение |
| --- | --- |
| Архитектура | 4 слоя (Р2) · два React проекта (Р3) · сървърен HTML без Node (Р1, Р67) · витрина без router (Р73) |
| Пари | евро в базата, лев само за показване (Р5, Р48) · цена с ДДС, данък от общата сума (Р110, Р112) |
| Каталог | дърво с път (Р19) · четири отделни оси: категория, серия, таг, атрибут · филтрите се наследяват от родителя (Р37) |
| Варианти | цена, SKU и наличност само там (Р40) · избор в адреса `?variant=` (Р75) · **засега спрени**: един включен на продукт (Р211) |
| Цена | зачертана е най-ниската от последните 30 дни (Р78) |
| Публикуване | отказ с изброени липси, включително GPSR полетата (Р42) |
| Количка | на сървъра (Р94) · цената не се замразява (Р96) · наличност не се резервира (Р97) |
| Поръчка | снимка (Р122) · ключ срещу двойно пращане (Р137) · гостът чете с токен (Р141) |
| Доставка | конкретна дата по празници и час (Р108) · без API на куриер (Р107) |
| Плащане | зад `IPaymentProvider` (Р120) · полета за карта няма нарочно (Р143) |
| Склад | сбор + книга на движенията (Р144–Р146) · брои се рафтът, запазеното го вади сървърът (Р205) · едно място сменя бройките (Р206) · без следене решава статусът (Р207) |
| Клиент | четвърта роля извън служебните (Р84) · гост-поръчките се връзват при потвърден имейл (Р155) |
| Отчети | приход е всичко без отказани и върнати, по дата на поръчката (Р160) · сравнение с равен предходен период (Р162) · графики със свой SVG (Р163) · CSV с BOM и `;` (Р168) |
| Анализи | заменят `/otcheti` (Р254) · „Чисти продажби“ без ДДС, доставка и след купона (Р253) · без поръчките в кошчето (Р256) · денят по Europe/Sofia, периодът на сървъра (Р257) · „Предходен период“ календарен или „Предходна година“, по подразбиране „Този месец“ срещу „Предходна година“ (Р258) · отстъпката по редовете, най-голям остатък (Р259) · „ново“ вместо процент от нула (Р260) · политика `Orders` (Р261) · по продукт, не по вариант (Р262) · „Приходи“, не „Възвръщаемост“ (Р255) |
| Анализи → Приходи | върнатата поръчка в деня на поръчката, не на връщането (Р264) · върнати = състояние „Върната“ (Р265) · без отказаните и кошчето (Р266) · всичко без ДДС освен „ДДС“ и „Общо продажби“ (Р267) · „Поръчки“ без върнатите (Р268) · една заявка за цялата страница (Р269) · общо изтегляне: три формата, колони, всички редове, „Общо“, на сървъра (Р270) · ред в дневника (Р271) · политика `Orders` (Р272) |
| Анализи → От началото | „От началото“ от деня на първата поръчка (по правилото на „Приходи“, с поне един ред) до днес, едно начало за всички справки (Р273) · без сравнение: карти без процент, една линия (Р274) · таван 10 години (3660 дни) за „Персонален“, „От началото“ без таван (Р275) · видът на реда във файла се избира в прозореца, не следва графиката, по подразбиране като на екрана, при „От началото“ ден, не се помни (Р276) · непозволен вид ред за файла е отказ `report.unknown_group`, на екрана тихата замяна остава (Р277) · поле за страница и „Редове на страница“ под таблицата само в „Анализи“ (Р278) · името на файла казва вида на реда, когато не е ден (Р279) |
| Анализи → четири справки | „Тип на клиента“ към деня на поръчката: коя поред е за имейла си, праговете на Р234, по-късна поръчка не мени по-ранна; „Купувал“ остава към днес (Р280) · в броенето влизат поръчките на Р234: без отказаните и кошчето, с върнатите (Р281) · средните — общото, делено на броя поръчки, и за всяка точка; процентът от незакръглените (Р282) · вариация е продукт, член на група; групите към днес (Р283) · продажбата — във всяка категория на продукта и във всичките им родители, всяка веднъж; „Общо“ веднъж; категориите към днес (Р284) · изтрит продукт — в „Без категория“ (Р285) · кодовете по купона, без него по текста; преименуван — един ред с днешното име (Р286) · „Намаление“ без ДДС и с върнатите = „Отстъпки от купони“; „Поръчки“ без върнатите, те са в „Върнати“ (Р287) · име, имейл и телефон на клиента не излизат (Р288) · имената и числата в новите таблици са текст, без връзки (Р289) · политика `Orders` (Р290) |
| Блог | менюто „Блог публикации“ под „Табло“, без „Съдържание“ (Р291) · политика `Content` (Р292) · отделни категории и етикети от каталога (Р293) · статусите като при продукта (Р294) · TipTap с блокове само за блога (Р295) · `CleanBlog` пази само изхода на редактора (Р296) · цената в блока „Продукт“ се чете при показване (Р297) · видео само от YouTube/Vimeo, при цъкане (Р298) · кратко име: наставка, 409, 301 (Р299) · автор с публикации не се трие (Р300) · изтриването на термин минава винаги (Р301) · коментира само влязъл, всичко чака преглед, едно ниво (Р302) · чужд коментар не се редактира (Р303) · имейл, потребителско име и ид не излизат (Р304) · без SEO полета и разметка (Р305) |
| Блог — довършване | „Лична“ е нов статус, само в панела (Р306) · шаблоните „Стандартен“ и „Широк“ (Р307) · писането никога не трие блок (Р308) · новото в редактора е само за статията (Р309) · местенето с мишка е добавка към стрелките (Р310) · таблицата е проста, с `@tiptap/pm/tables` (Р311) · „Въпрос с отговор“ е `<details>` (Р312) · без обтичане на снимка (Р313) |
| Доставка с карта, данъци и печалба | картата е на куриера, в `<iframe>`; `CourierOffices` е резервен списък (Р314) · картата се зарежда чак след избора на куриер (Р315) · офисът от картата се пази в поръчката като стойности (Р316) · „До автомат“ е за двата куриера, без наложен платеж (Р317) · класове за доставка (Р318) · една надбавка — най-високата, при равни по-ранното име (Р319) · безплатната доставка е без надбавка (Р320) · цените са крайни, без регистрация ДДС 0 (Р321) · старите поръчки пазят ставката, данъкът е по години (Р322) · без запис — най-близката по-ранна година, иначе фирма 10%/5% (Р323) · проценти на екрана, дроби в базата (Р324) · печалба = чисти с доставна цена + доставка − себестойност − куриер (Р325) · продажбата без доставна цена е отделно (Р326) · една средна доставна цена на вариант, преписана в реда (Р327) · данъкът е за целия период по календарни години, загуба — 0 (Р328) · без наем и заплати, „ориентировъчен“ (Р329) · доставна цена, куриер и печалба само с `Orders` (Р330) |

---

## 18. Находки: дефекти и разминавания

Намерени при този преглед. **При него нищо не е поправяно**; поправеното по-късно е отбелязано с ✅. „Код“ значи установено с четене; „на живо“ — потвърдено срещу работещото приложение.

### Дефекти

**Д1. Поръчката не е в една транзакция** · висока · код · ✅ **поправено на 27.12.2026** (Р206)
В целия backend няма нито една изрична транзакция. В `OrderService.CreateAsync` редът е: плащане (ред 210) → `ExecuteUpdateAsync` сваля наличността веднага и окончателно (639) → `ClearAsync` прави свой `SaveChanges` (340) → писмото и дневникът се записват отделно (364). Документацията и коментарите твърдят „една транзакция“.
- При два продукта, ако вторият е изчерпан, първият остава със свалена наличност без поръчка и без ред в складовата книга.
- Картата вече е таксувана, когато се открие, че няма наличност.
- Няма тест за `order.out_of_stock`.
- *Посока:* обща транзакция около стъпка 6 и тест с два реда, единият недостатъчен.

**Д2. Датата на доставка се смята по UTC** · висока · код · ✅ **поправено на 30.12.2026** (задача „Доставка“, Р242)
`DeliveryDate.Prozorec` иска **местно** време, а `OrderService` (197) и `CheckoutOptionsService` (169) подават `_clock.Now`, което е `UtcNow`. Часът на приключване 16:00 реално важи до 18:00 българско време през зимата и до 19:00 през лятото, тоест клиентът получава по-ранна дата от възможната. След полунощ денят също е грешен.
- *Важно за Етап 14:* групирането на продажбите по ден ще има същия проблем.
- *Посока:* едно място, което превръща в `Europe/Sofia`.
- *Поправка:* `Prozorec` превръща момента сам, през `ShopTime.DateOf` и новия `ShopTime.HourOf`, за да не може повикващ да го забрави; дванайсет контролни дати с UTC моменти (зимно и лятно време) са единични тестове. Заедно с това влязоха и преместените почивни дни (Р243).

**Д3. Формата на варианта заобикаля складовата книга** · висока · код · ✅ **поправено на 27.12.2026** (Р206, Р208)
`ProductVariantService.UpdateAsync` (206) записва `variant.Stock = request.Stock` без ред в `StockMovements`. Това нарушава Р144–Р146. Освен това стара отворена форма връща стара наличност и заличава продажби.
- *Посока:* наличността да се сменя само от `/sklad`, а началната при създаване да пише движение.

**Д4. React не е вързан към сървърните страници** · висока за предаването · на живо
`https://localhost:7114/` връща HTML без нито един скрипт и стил. В `Shell.cshtml` (91) стои само коментар „тук влиза бандълът“, а в `Program.cs` няма раздаване на статични файлове. Приложението работи само през двата Vite сървъра. Освен това `main.tsx` ползва `createRoot`, тоест заменя сървърния HTML, вместо да го поеме.

**Д5. Връзките от писма към панела не се отварят** · средна · на живо
`Urls:AdminBase` е `https://localhost:5174`, а панелът върви на `http`. Писмата за ниска наличност от 24.12 и 25.12 вече носят грешната връзка `https://localhost:5174/sklad`. Същата основа ползват поканите и новата парола за служител.

**Д6. „Фонови задачи“ в панела не стига до Hangfire** · ниска · на живо
Връзката е `/hangfire` на порт 5174, където Vite връща самия панел. На 7114 адресът дава 401, защото иска токен.

**Д7. Дневните задачи са по UTC** · ниска · код
Hangfire без изрична зона ползва UTC. „7:20 сутринта“ е 9:20 българско време през зимата.

**Д8. Ръчната корекция на склада може да заличи едновременна продажба** · средна · код · ✅ **поправено на 27.12.2026** (Р206)
`StockService` и `OrderAdminService` четат наличността, смятат и записват без `rowversion` или условие.

**Д9. Връзки към несъществуващи страници** · ниска · на живо
Хедърът, футърът и плащането сочат към `/lyubimi`, `/kontakti`, `/obshti-usloviya`, `/stranica/…` и други, които дават 404 до Етапи 15 и 17. Условията, които клиентът приема при поръчка, също ги няма. В `MobileDrawer.tsx` (200) има печатна грешка `/profil/frakturirane`, а в `Header.tsx` (105) броят „2 продукта“ в Любими е вписан на ръка.

### Разминавания с изискванията

| # | Изискване | Реално | Какво трябва |
| --- | --- | --- | --- |
| И1 | 2.11: вход или регистрация **преди** плащане | поръчката като гост е подразбиране; указателят на едно място казва, че изискването „се изпълнява“ | **твое решение**: да се смени изискването или кодът |
| И2 | Раздел VII: JavaScript | TypeScript | ред в дипломната |
| И3 | Начална страница с 9 секции (финална структура) | 3 блока: категории, нови, марки, плюс лента условия | да се планира; част от секциите искат Етапи 15 и 19 |
| И4 | Финалната структура: „магазинът не предлага гравиране“ | гравирането е изградено изцяло, по по-късното проучване на продуктовата страница | да се избере една версия |
| И5 | Проучване за шрифтовете: собствени файлове заради GDPR | `tokens.css` (8) ги тегли от Google | да влезе в Етап 23–24 |
| И6 | V.А: GTIN във фийдовете | ✅ поправено на 27.12.2026: GTIN и MPN са на варианта и излизат в данните за Google (Р210) | фийдовете са Етап 21 |
| И7 | Проучване: подаръчният режим е критичен пропуск | няма полета за подарък в поръчката | да се реши дали влиза |

**Д54. Филтърът по дата в „Поръчки“ брои деня по UTC** · средна · код · ✅ **поправено на 30.12.2026** (задача „Анализи“, Р263)
`OrderAdminService.ListAsync` режеше в полунощ UTC: поръчка от 01:00 на 2 декември излизаше под 1 декември, а „Анализи“ я брои под 2 декември. Сега границите са `ShopTime.StartOfDay(от)` до `ShopTime.StartOfDay(до + 1)`; тест `Filtarat_po_period_broi_balgarskiya_den`.

**Д55. Тест за фактурата е вързан за 2026 г.** · ниска · на живо (01.01.2027) · ✅ **поправено на 02.01.2027** (задача „Доставка с карта, данъци и печалба“, Етап 1: тестът сравнява с годината на поръчката)
`OrdersAdminTests.Fakturata_se_izdava_sled_priemane` търси „2026“ в страницата на фактурата, а номерът на фактурата е по годината на поръчката — от 01.01.2027 тестът пада при всяко пускане (пуснат и сам). Кодът е верен; поправката е тестът да сравнява с годината на поръчката (`DateTimeOffset.UtcNow.Year` или годината от номера). Не е поправян: извън задача „Анализи → четири справки“.

**Д56. Категорийната страница на витрината е по-широка от екрана на 420 px** · средна · на живо (02.01.2027, задача „Блог“)
На `/kategoriya/pishtashti-sredstva` при прозорец 420 px документът е широк 783 px (страницата се плъзга настрани); търсенето и продуктовата страница са в екрана. Има го и в сглобката отпреди задачата — каталогът не е пипан (0 различни пиксела преди и след). Препоръка: да се намери елементът с фиксирана ширина в `Katalog.css` (вероятно лентата с контролите или филтрите) и да се провери с `document.documentElement.scrollWidth` на 420 px. Не е поправян: извън задача „Блог“.

**Д57. Всяка страница на витрината пише 401 в конзолата за анонимен посетител** · ниска · на живо (02.01.2027, задача „Блог“)
При зареждане `VhodatProvider` пита `POST /api/auth/refresh` без бисквитка и браузърът отбелязва отговора 401 като грешка в конзолата. Поведението е вярно (така витрината разбира, че никой не е влязъл), но конзолата не е чиста на нито една страница, и преди блога. Препоръка: `refresh` без бисквитка да отговаря 204 без тяло или витрината да пита само ако има знак за сесия. Не е поправян: извън задача „Блог“.

**Д58. „Масови действия“ в „Категории“ на каталога е разкривено** · ниска · на живо (02.01.2027, задача „Блог“)
`KategoriiPage` слага `ProduktiMenyu` без обвивката `prod-menyuta`, а мерките на полето (`--otlyavo`, `--otdyasno`) живеят в нея: надписът е едър, стрелката е вляво. Блоговите „Категории“ и „Етикети“ са с обвивката и изглеждат като продуктите. Препоръка: същата обвивка и в `KategoriiPage` (и в другите таксономии, ако я нямат). Не е поправян: извън задача „Блог“.

**Д59. В описанието на продукта писане при избрана снимка я изтрива** · средна · на живо (02.01.2027, довършване на блога)
Снимка между два абзаца в описанието, клик върху нея и „я“ (и от клавиатура, и вмъкнат текст) дават `<p>Първи</p><p>яВтори</p>`: снимката изчезва, а съседните абзаци се сливат. Същата грешка беше в статията (1.1) и там е поправена с плъгина `PisaneSledBloka`; редакторът на продукта не се пипа по решение 4 (Р309). Препоръка: същият плъгин и в списъка на продукта, с проверка, че схемата и изходът му остават същите. Не е поправян: извън задачата.

**Д60. След купон под прага методът в чекаута пише „Безплатна“** · ниска · на живо (02.01.2027, задача „Доставка с карта, данъци и печалба“)
`GET /api/checkout/options` смята безплатната доставка по сумата на количката и не знае за купона. Купон, който сваля сумата под прага, прави доставката платена — резюмето, бутонът и поръчката казват вярната сума (напр. 4,99 € с надбавката), а редът на метода още пише „Безплатна“ и зачертаната цена. Така е и преди задачата (без надбавка — 1,99 €).
- *Посока:* редът на метода да взима доставката от отговора на `POST /api/orders/coupon`, когато има приложен купон.

**Д61. Шаблонът за SEO описание казва „с ДДС“ и без регистрация** · ниска · код (02.01.2027, задача „Доставка с карта, данъци и печалба“)
Подразбиращото се описание на продукт (`Pero.Domain/Seo/SeoTemplate.cs`, 61) е „{{name}} от {{brand}}. {{price}} с ДДС, доставка в цялата страна.“ При „не е регистрирана по ДДС“ (Р321) „с ДДС“ не е вярно. Не е пипано: заданието сменя текстовете на витрината, писмото и фактурата, а SEO шаблоните са отделна тема и собственикът може да ги замени в „Настройки → SEO“.
- *Посока:* условие в шаблона или текст без „с ДДС“.

### Остаряла документация

- **`README.md`** спира до Етап 3: три роли вместо четири, скриптове само до 03, стар брой таблици.
- **`docs/erd.md`** спира до Етап 5. Липсват 15 таблици: адреси, количка, доставка, поръчки, купони, склад.
- **`docs/plan.md`** дава 1013 теста за Етап 11, указателят — 1026.
- Указателят нарича таблото „последната заглушка“, а те са **три**: `/`, `/klienti`, `/sadarzhanie`.
- Пълният план е само зад връзка в Claude, не е в git.

### Рискове

- Работата по Етап 14 няма копие в GitHub.
- Макетите и проучванията не са в хранилището.
- Няма `CLAUDE.md`, тоест Claude Code тръгва без правилата на проекта.
- Няма CI: никой не пуска тестовете автоматично.

---

## 19. Отворени дългове

Записани в указателя и още незатворени:

- **Каталог:** търсенето е `LIKE` без пълнотекстов индекс; `%` и `_` се четат като шаблон; демо продуктите нямат снимки; увеличението в галерията е без лупа.
- **Медия:** няма чистене на осиротели файлове.
- **Панел:** потребители, дневник и медия са с фиксирана подредба; няма масови действия; пренасочванията ги вижда само администраторът.
- **Фронтенд:** двата `api/client.ts` са почти еднакви и чакат обединяване в `shared`.
- **Поръчки:** няма частично връщане, връщане на пари през доставчик и добавяне към вече платена поръчка; гостът няма връзка към фактурата на екрана „Готово“.
- **Склад:** получената стока е движение с доставна цена и доставчик (Р209), не отделен документ; печалба и стойност на склада няма.
- **Доставка:** офисите нямат екран и синхронизация.
- **Правило за Етап 24:** банерът за бисквитки да не се показва при плащане (Р142).

---

## 20. Какво да влезе в следващите промптове

Бележки за трите промпта, които предстоят. Не са готови промптове.

**Встъпителен промпт за новия проект**
- Т. 1–5 и 12 от този файл.
- Кои документи да се качат: указателят, 14-те плана, функционалностите, папката `UI/` и този файл. `Група_от_страници/` може да влезе само с проучванията (docx), за да не се бъркат старите макети с крайните.
- Кой източник печели при противоречие. Предложение: код → указател → план на етапа → проучвания → стари макети.

**Промпт „как работи проектът“**
- Процесът от т. 12, с изричното правило „без потвърждение не се пише код“.
- Кое обновява сесията след всяка подстъпка и къде.
- Решенията, които чакат теб: И1, И3, И4 и И7 от т. 18, и кога се поправят Д1–Д4.

**Промпт за Claude Code**
- Да стане файл `CLAUDE.md` в корена: командите от т. 13–14, таблицата от т. 5, забраните от т. 5.3, езиковата конвенция.
- Капаните: спиране на API преди билд, чиста латиница в `.ps1`, UTF-8 байтове при заявки.
- Какво не бива да прави сам: сливане в `main`, качване в GitHub, триене на база, показване на тайни.

---

## 21. Речник на имената в кода

| В кода | Значи | В кода | Значи |
| --- | --- | --- | --- |
| `porachka`, `poracha` | поръчка, поръчване | `kolichka` | количка |
| `sklad`, `nalichnost` | склад, наличност | `dvizhenie` | движение в склада |
| `sastoyanie`, `prehod` | състояние, преход | `belezhka` | бележка |
| `kupon`, `otstapka` | купон, отстъпка | `smetka`, `obshto` | сметка, общо |
| `dostavka`, `plashtane` | доставка, плащане | `tovaritelnica` | товарителница |
| `otkaz`, `otkazhi` | отказ, откажи | `prichina` | причина |
| `kategoriya`, `marka`, `seriya` | категория, марка, серия | `atribut`, `os` | атрибут, ос на вариант |
| `mostra` | цветова мостра | `troha`, `trohi` | навигационна пътека |
| `spisak`, `red`, `redove` | списък, ред, редове | `stranica` | страница |
| `tarsene`, `igla` | търсене, търсен низ | `podredba` | подредба |
| `filtar`, `faset` | филтър | `plochka`, `karta` | плочка, карта |
| `zayavka`, `otgovor` | заявка, отговор | `greshka` | грешка |
| `nastroyki`, `klyuch` | настройки, ключ | `pismo`, `imeyl` | писмо, имейл |
| `dnevnik` | дневник на действията | `potrebitel`, `klient` | служител, клиент |
| `vhod`, `parola` | вход, парола | `sega`, `kogato` | сега, когато |
| `zapishi`, `iztriy`, `vzemi` | запиши, изтрий, вземи | `sazday`, `redaktiray` | създай, редактирай |
| `zarezhda`, `prazno` | зарежда, празно | `gotovo` | готово |
| `etap`, `proverka`, `scena` | етап, проверка, тестова сцена | `vitrina`, `panel` | витрина, панел |

---

## 22. Как е направен прегледът

**Прочетено изцяло:** указателят, планът на Етап 14, функционалностите, `README.md`, `plan.md`, `erd.md`, всички `.csproj`, `package.json` и конфигурации, `Program.cs`, двата `DependencyInjection.cs`, `PeroDbContext`, `SeoController`, `SeoPageFactory`, `OrdersController`, услугата, контролерът и екранът на склада, моделът и състоянията на поръчката, сеедовете, незаписаните файлове от Етап 14, двата `App.tsx` и `client.ts`, стиловете в `shared`, документите за цвят, шрифтове, финална начална структура и маркетинговата проверка на продуктовата страница.

**Прочетено частично или изброено автоматично:** маршрутите и политиките на всички контролери, методите на всички интерфейси, кодовете за грешки, таблиците от снимката на модела, `OrderService`, `dnevnik.md` (части от етапи 0, 12 и 13), заглавията на `api.md`.

**Не е четено ред по ред:** останалите услуги и екрани, тестовете, HTML макетите, плановете на Етапи 1–13 (ползван е указателят, който ги обобщава) и девет от тринайсетте проучвания.

**Проверено на живо, само с четене:** `/health`, начална страница, каталог, меню, sitemap, OpenAPI и шест адреса на витрината, плюс връзките в записаните `.eml` писма.
