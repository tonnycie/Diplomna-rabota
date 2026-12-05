# Модел на данните

Попълва се с всеки етап. Етап 0 добавя: `AppUser`, `AppRole`, `RefreshToken`,
`SiteSetting` плюс таблиците на Hangfire в схема `hangfire`.

## Етап 1 — потребители, роли и сигурност

Миграции: `M0002_AuditLog`, `M0003_EmailOutbox`.

### AppUser (допълнен)

Към `IdentityUser<Guid>` са добавени `FirstName`, `LastName`, `CreatedAt`,
`LastLoginAt` и `IsActive`. `FullName` е `[NotMapped]` — строи се от двете
имена и не се пази втори път в базата.

`IsActive` е отделно от заключването на Identity (`LockoutEnd`): заключването
е временно и автоматично след пет грешни опита, изключването е решение на
администратор и важи, докато той не го върне.

### RefreshTokens (допълнен)

`RevokedAt` и `ReplacedByTokenHash` носят разликата между две неща, които
изглеждат еднакво: токен, отменен **нарочно** (изход, смяна на парола,
изключен профил) и токен, който е бил **ротиран** и после подаден втори път.
Второто значи, че копие е у някой друг — пада цялата верига. Първото е
обикновен 401. Без това разграничение обещанието „текущата сесия остава при
смяна на парола“ е вярно само до първото подновяване от друго устройство.

### AuditLogs

Append-only. Нарочно **не** наследява `BaseEntity`: няма `UpdatedAt`, защото
няма update.

| Колона | Тип | Бележка |
| --- | --- | --- |
| `Id` | `uniqueidentifier` | Guid v7 — носи времето, затова е стабилен втори критерий при подредба |
| `OccurredAt` | `datetimeoffset` | |
| `UserId` | `uniqueidentifier?` | null за системно действие (сеед, фонова задача) |
| `UserEmail` | `nvarchar` | пази се като **стойност**, за да остане четим след изтриване на профила |
| `Action` | `nvarchar(64)` | `auth.login`, `user.created`, `user.role_changed`… |
| `EntityType` | `nvarchar?` | `user` |
| `EntityId` | `nvarchar?` | |
| `Changes` | `nvarchar(max)?` | JSON със старата и новата стойност по колони |
| `Ip` | `nvarchar?` | адресът на връзката |

Записът идва от две места: автоматично от `SaveChangesAsync` за ентити с
`IAuditable`, и изрично за действия без ентити (вход, изход, повторна употреба
на токен). Скрити колони (`PasswordHash`, `SecurityStamp`, `TokenHash`) никога
не влизат; когато **всичко** променено е скрито, записът се пропуска изцяло —
затова входът не оставя безсмислен `user.updated`.

### EmailOutbox

| Колона | Тип | Бележка |
| --- | --- | --- |
| `Id` | `uniqueidentifier` | Guid v7 |
| `To`, `Subject`, `HtmlBody`, `TextBody` | `nvarchar` | писмото, готово за изпращане |
| `Kind` | `nvarchar` | `password_reset`, `password_changed`, `invite` |
| `CreatedAt`, `SentAt` | `datetimeoffset` | |
| `Attempts` | `int` | спира след пет |
| `NextAttemptAt` | `datetimeoffset?` | нарастващо изчакване: 2^(опит−1) минути |
| `LastError` | `nvarchar?` | |

Писмото се записва в същата транзакция като действието, което го е породило.
Така „паролата е нулирана, но писмо не е тръгнало“ е невъзможно състояние.
Нарочно **не** е `IAuditable` — иначе дневникът на действията става пощенски
дневник.
