# Магазин „Перо“ — дипломна работа

Онлайн магазин за писалки и аксесоари за писане. Backend на ASP.NET Core Web API,
витрина и административен панел на React, база Microsoft SQL Server.

## Структура

- `docs/` — план, ERD, описание на API, дневник на работата
- `tools/` — скриптове за билд, пускане и проверка
- `backend/` — `Pero.slnx`: Domain · Application · Infrastructure · Api + тестове
- `frontend/` — `shared` · `storefront` · `admin`

## Какво трябва да е налично

- .NET SDK 10.0.403 или по-нов
- Node.js 22.13 или по-нов
- Microsoft SQL Server (Developer Edition) и SSMS
- Git
- Инструментът за миграции:

  ```powershell
  dotnet tool install --global dotnet-ef --version 10.0.15
  ```

## Пускане от нула

### 1. Клониране

```powershell
git clone <адрес-на-хранилището> "D:\Diplomna Kod"
Set-Location 'D:\Diplomna Kod'
```

### 2. Тайни

Трите тайни не са в хранилището и се задават веднъж на машина. Изпълнява се
от `backend\src\Pero.Api`:

```powershell
Set-Location 'D:\Diplomna Kod\backend\src\Pero.Api'

dotnet user-secrets set "ConnectionStrings:PeroDb" "Server=(localdb)\MSSQLLocalDB;Database=PeroDb;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:Key" "<ключ от стъпката долу>"
dotnet user-secrets set "Seed:AdminPassword" "<парола от стъпката долу>"
```

**Ключът за JWT** трябва да е поне 32 байта, иначе приложението отказва да
тръгне. Генерира се така:

```powershell
$bytes = New-Object 'byte[]' 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

**Паролата на администратора** е поне 10 знака и съдържа цифра, главна буква,
малка буква и знак, който не е буква или цифра. Проверката на Identity за
главна и малка буква е само по латиница — парола на кирилица не минава, дори
да изглежда правилна.

Изходът на `dotnet user-secrets list` съдържа истинските стойности. Не се
копира в чат, в документ или в комит.

### 3. База

```powershell
Set-Location 'D:\Diplomna Kod\backend'
dotnet ef database update --project src\Pero.Infrastructure --startup-project src\Pero.Api
```

Създава таблиците на приложението — осемнайсет след Етап 3. Схемата `hangfire`
се създава сама при първото пускане.

### 4. Сертификат за разработка

```powershell
dotnet dev-certs https --trust
```

Без него браузърът отказва връзката към `https://localhost:7114`.

### 5. Зависимости на фронтенда

```powershell
Set-Location 'D:\Diplomna Kod\frontend\storefront'; npm install
Set-Location 'D:\Diplomna Kod\frontend\admin'; npm install
```

### 6. Пускане

```powershell
Set-Location 'D:\Diplomna Kod'
.\tools\start.ps1
```

Отваря три прозореца — по един на процес. Вече работещите се прескачат.

При първото пускане в режим Development се засяват трите роли
(Администратор, Управител, Редактор) и три профила с паролата от
`Seed:AdminPassword`: `admin@pero.bg`, `upravitel@pero.bg` и
`redaktor@pero.bg`.

Другите два съществуват заради скриптовете за проверка на етапите — те влизат
с тях, за да проверят правата по политики. В продукция сеедът не върви и
профилите се създават с покана, при която всеки си задава своя парола.

## Адреси

| Адрес | Какво е |
|---|---|
| `https://localhost:7114` | API и сървърно изрисуваните страници на витрината |
| `https://localhost:7114/swagger` | Swagger UI с бутон Authorize |
| `https://localhost:7114/health` | Проверка на живост, включително базата |
| `https://localhost:7114/hangfire` | Табло на фоновите задачи, само за администратор |
| `http://localhost:5173` | Витрината в режим разработка |
| `http://localhost:5174` | Административният панел |

Витрината и панелът препращат `/api` към `https://localhost:7114`, за да е
еднакво с продукцията, където всичко е на един адрес.

## Скриптове

| Скрипт | Какво прави |
|---|---|
| `tools\bild.ps1` | Спира заключващите процеси и билдва решението |
| `tools\start.ps1` | Пуска липсващите от трите процеса |
| `tools\migraciya.ps1` | Прави и прилага миграция на базата |
| `tools\proverka-etap-00.ps1` | Проверява критериите за готовност на Етап 0 |
| `tools\proverka-etap-01.ps1` | Етап 1 — потребители, роли, сигурност (12 проверки) |
| `tools\proverka-etap-02.ps1` | Етап 2 — медийна библиотека (22 проверки) |
| `tools\proverka-etap-03.ps1` | Етап 3 — таксономия (25 проверки) |

Скриптовете за етапите **не** дублират интеграционните тестове — тях ги пуска
`dotnet test`. Там всяко правило е проверено срещу `TestServer`; в скриптовете
стои онова, което `TestServer` не може: истински адрес на връзката, тавани на
Kestrel, заглавки по истински HTTP, билд, типове и азбуки в изходния код.

Всеки от тях иска паролата на тестовите профили и очаква API-то вече да върви
(`tools\start.ps1`).

## Хранилище за файлове

Файловете живеят в `backend/src/Pero.Api/storage/`, **извън** `wwwroot`, в две
отделни папки. И двете са в `.gitignore`: съдържанието им е данни, не код.

| Папка | Какво има в нея | Кой я вижда | Настройка |
| --- | --- | --- | --- |
| `storage/media/2026/12/` | качените снимки и техните версии | всеки, през `/media/{id}` | `Media:Root` |
| `storage/orders/2026/12/PERO-2026-000123/` | документите към поръчките | никой отвън: публичен адрес няма | `OrderDocuments:Root` |

Документът носи име, телефон и адрес, затова двете папки не бива да се
застъпват. Ако настройките ги сложат една в друга или едната е празна, API-то
отказва да тръгне и казва защо. Относителният път се смята спрямо папката, от
която върви API-то.

## Тайни

Връзката към базата, ключът за подписване на JWT и паролата на администратора
се държат в `dotnet user-secrets` на проекта `Pero.Api`. В `.gitignore` са
изключени `appsettings.Development.json`, `.env`, `logs/`, `node_modules/` и
`dist/`.

## Дневник

`docs/dnevnik.md` съдържа какво е направено на всеки етап, какви решения са
взети и защо. `docs/plan.md` е планът, `docs/erd.md` — моделът на данните,
`docs/api.md` — описанието на крайните точки.