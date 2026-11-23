# Дневник на разработката

Формат на записа: дата · етап · какво е направено · на какво се забих · как го решихме.

## 23.11.2026 — Етап 0.1: скелет на хранилището

**Какво е направено.** Инициализирано git хранилище с клон `main`. Създадена
структурата `docs/ tools/ backend/ frontend/`. Solution `Pero` с четири проекта
(Domain, Application, Infrastructure, Api) и два тестови (UnitTests,
IntegrationTests). Общите настройки на компилатора са изнесени в
`backend/Directory.Build.props`.

**Решения.** Посоката на зависимостите е фиксирана още тук:
`Api → Application → Domain` и `Infrastructure → Application → Domain`.
`Api` сочи и към `Infrastructure`, но само за да регистрира услугите при
стартиране — бизнес логика не минава оттам.

**Проблеми.** —