# TourneyHub

![CI](https://github.com/<github-user>/TourneyHub/actions/workflows/ci.yml/badge.svg)

Платформа для проведения турниров 1×1 (шахматы, киберспорт). Организатор создаёт турнир, игроки регистрируются, система генерирует сетку (олимпийская, круговая, швейцарская), игроки вносят результаты матчей, рейтинг Эло пересчитывается автоматически, а лента событий обновляется в реальном времени.

## Технологический стек

- .NET 10, ASP.NET Core Web API
- Blazor (веб-клиент)
- PostgreSQL, EF Core + миграции
- RabbitMQ + MassTransit (события, Saga, Outbox)
- Redis (кэш таблицы лидеров)
- YARP (API Gateway), SignalR
- Serilog, health checks, Swagger / OpenAPI
- xUnit, k6 (нагрузочный тест)
- Docker Compose, GitHub Actions

## Архитектура

```
Blazor WASM ──► Gateway (YARP) ──► Identity | Tournaments | Matches | Rating | Feed
                                        │            │          │        │
                                        └────── RabbitMQ (события, Saga) ┘
PostgreSQL (БД на сервис) · Redis (лидерборд) · SignalR (лента в реальном времени)
```

Подробно: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

## Быстрый старт

Требования: .NET SDK 10, Docker.

```bash
git clone https://github.com/trablyour/Torneyhub.git
cd Torneyhub
docker compose up --build
```

Файл `.env` не обязателен: без него используются dev-значения. Свои значения — `cp .env.example .env`.

| Сервис | Адрес |
|---|---|
| Веб-клиент | http://localhost:5080 |
| API Gateway | http://localhost:5050 |
| Identity / Tournaments / Matches / Rating / Feed | http://localhost:5001–5005/swagger |
| RabbitMQ Management | http://localhost:15672 (tourney / tourney_dev) |

Тестовые учётные записи (только для демонстрации) — появятся на этапе 4.

## Тесты и CI

```bash
dotnet test
```

CI (GitHub Actions) на каждый push в `main` и Pull Request собирает решение, запускает тесты и собирает Docker-образы.

## Структура репозитория

```
src/BuildingBlocks/   общие библиотеки (ServiceDefaults: логи, JWT, health checks, Swagger)
src/Services/         микросервисы Identity, Tournaments, Matches, Rating, Feed
src/Gateway/          API Gateway (YARP)
src/Web/              клиент Blazor WebAssembly
tests/                тестовые проекты
deploy/               Dockerfile, nginx, init-скрипт PostgreSQL
docs/                 план, архитектура, контракты API
```

## План работ

[docs/PLAN.md](docs/PLAN.md)

## Использование ИИ

*Заполнить по факту: для каких задач использовался ИИ-ассистент.*

## Ограничения и планы развития

- Турниры только 1×1, команды как участники — в планах развития.