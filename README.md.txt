# Магазин „Перо“ — дипломна работа

Онлайн магазин за писалки и аксесоари за писане. Backend на ASP.NET Core Web API,
витрина и административен панел на React, база Microsoft SQL Server.

## Структура

- `docs/` — план, ERD, описание на API, дневник на работата
- `tools/` — скриптове за проверка, по един на етап
- `backend/` — `Pero.sln`: Domain · Application · Infrastructure · Api + тестове
- `frontend/` — `shared` · `storefront` · `admin`

## Какво трябва да е налично

- .NET SDK 10.0.403
- Node.js 22.13 или по-нов
- Microsoft SQL Server (Developer Edition) и SSMS
- Git

## Пускане от нула

Попълва се в хода на Етап 0.

## Тайни

Връзката към базата и ключът за подписване на JWT не се пазят в хранилището.
Държат се в `dotnet user-secrets` на проекта `Pero.Api`.