# Архитектура системы TourneyHub

> Статус документа: проект (этап 2 «Проектирование»). Документ обновляется по ходу работы и описывает фактическое состояние системы.

## 1. Цель и контекст

TourneyHub — платформа для проведения турниров 1×1 (шахматы, киберспорт и т.п.).

**Пользователи и роли:**

| Роль | Что делает |
|------|-----------|
| Player | Регистрируется на турниры, вносит и подтверждает результаты своих матчей, оспаривает результат, смотрит рейтинг |
| Organizer | Создаёт турниры, запускает их, разрешает споры по результатам |
| Admin | Управляет пользователями и ролями, создаёт сезоны рейтинга |

**Основные сценарии:**

1. Игрок регистрируется в системе и получает стартовый рейтинг.
2. Организатор создаёт турнир (олимпийская, круговая или швейцарская система), игроки записываются.
3. Организатор запускает турнир — система рассевает участников по рейтингу и генерирует сетку.
4. Игрок вносит результат матча, соперник подтверждает или оспаривает его.
5. После подтверждения пересчитывается рейтинг Эло, победитель продвигается по сетке.
6. Все события турнира появляются в ленте в реальном времени.

## 2. Требования

### Функциональные

- Регистрация, вход по логину и паролю, JWT, роли Admin / Organizer / Player.
- CRUD турниров, регистрация участников, лимит участников.
- Генерация сеток трёх типов:
  - **олимпийская** (single elimination): размер сетки — ближайшая степень двойки, «пустые» места (bye) получают сильнейшие посеянные;
  - **круговая** (round robin): метод круга (таблицы Бергера), при нечётном числе участников — bye;
  - **швейцарская**: число туров ⌈log₂N⌉, пары внутри групп с одинаковыми очками, без повторных встреч, тай-брейк по Бухгольцу.
- Ввод результата, подтверждение соперником, оспаривание, разрешение спора организатором, автоподтверждение по таймауту.
- Рейтинг Эло: общий и сезонный, история изменений, таблица лидеров.
- Лента событий с обновлением в реальном времени.

### Нефункциональные

- Каждый сервис владеет своей БД; доступ к чужим данным — только через API или события.
- Повторная доставка сообщения не приводит к двойному эффекту (идемпотентность).
- Сообщения не теряются при падении сервиса между записью в БД и публикацией (Outbox).
- Таблица лидеров отдаётся из кэша; целевое время ответа — до 100 мс.
- Вся система поднимается одной командой `docker compose up --build`.
- Структурированные логи со сквозным Correlation ID, health checks, Swagger у каждого сервиса.

## 3. Общая схема

```mermaid
flowchart LR
    Web["Blazor WebAssembly<br/>(веб-клиент)"]
    GW["API Gateway<br/>(YARP)"]

    subgraph Services
        ID["Identity"]
        TR["Tournaments"]
        MT["Matches<br/>+ MatchResultSaga"]
        RT["Rating"]
        FD["Feed<br/>+ SignalR hub"]
    end

    MQ{{"RabbitMQ"}}
    RD[("Redis")]

    IDDB[("identity_db")]
    TRDB[("tournaments_db")]
    MTDB[("matches_db")]
    RTDB[("rating_db")]
    FDDB[("feed_db")]

    Web -->|HTTP + JWT| GW
    Web <-.->|WebSocket| GW
    GW --> ID & TR & MT & RT & FD

    TR -->|HTTP: рейтинги для посева| RT

    ID --- IDDB
    TR --- TRDB
    MT --- MTDB
    RT --- RTDB
    FD --- FDDB
    RT --- RD

    ID & TR & MT & RT -.->|события| MQ
    MQ -.-> TR & MT & RT & FD
```

Сплошные стрелки — синхронные HTTP-вызовы, пунктир — асинхронный обмен через RabbitMQ.

## 4. Описание сервисов

Полные контракты API (OpenAPI 3.0): [docs/api](api/). Swagger UI каждого сервиса доступен по `/swagger`.

### 4.1 Identity

**Ответственность:** учётные записи, аутентификация, выдача JWT, роли, публичные профили игроков.

| Метод | Путь | Доступ | Описание |
|-------|------|--------|----------|
| POST | `/api/auth/register` | все | Регистрация (роль Player) |
| POST | `/api/auth/login` | все | Вход, возвращает JWT |
| GET | `/api/users/me` | авторизованные | Текущий пользователь |
| GET | `/api/players` | авторизованные | Поиск игроков по имени |
| GET | `/api/players/{id}` | авторизованные | Профиль игрока |
| PUT | `/api/users/{id}/roles` | Admin | Изменение ролей |

**БД:** `identity_db` (таблицы ASP.NET Core Identity).
**Публикует:** `PlayerRegistered`.
**Потребляет:** —

### 4.2 Tournaments

**Ответственность:** турниры, регистрация участников, посев, генерация сеток, продвижение по сетке, турнирная таблица.

| Метод | Путь | Доступ | Описание |
|-------|------|--------|----------|
| GET | `/api/tournaments` | авторизованные | Список с фильтром по статусу |
| GET | `/api/tournaments/{id}` | авторизованные | Карточка турнира |
| POST | `/api/tournaments` | Organizer | Создание турнира |
| PUT | `/api/tournaments/{id}` | Organizer (владелец) | Изменение до старта |
| POST | `/api/tournaments/{id}/cancel` | Organizer (владелец) | Отмена |
| POST | `/api/tournaments/{id}/participants` | Player | Запись на турнир |
| DELETE | `/api/tournaments/{id}/participants/me` | Player | Отказ от участия до старта |
| POST | `/api/tournaments/{id}/start` | Organizer (владелец) | Посев и генерация сетки |
| GET | `/api/tournaments/{id}/bracket` | авторизованные | Сетка (туры и пары) |
| GET | `/api/tournaments/{id}/standings` | авторизованные | Турнирная таблица |

**БД:** `tournaments_db`.
**Публикует:** `TournamentStarted`, `RoundCreated`, `BracketAdvanced`, `BracketAdvanceFailed`, `TournamentCompleted`.
**Потребляет:** `AdvanceBracket` (команда от саги).
**Синхронно вызывает:** Rating `GET /api/ratings?playerIds=...` при старте турнира (посев). Если Rating недоступен — посев по порядку регистрации, в лог пишется предупреждение.

**Алгоритмы сеток** (чистые классы в `Domain/Brackets`, покрыты юнит-тестами):

- *Посев* — по рейтингу из Rating, при равенстве раньше записавшийся выше.
- *Олимпийская система* — размер сетки = ближайшая степень двойки, стандартная расстановка (1–8, 4–5, 2–7, 3–6), поэтому сильнейшие посеянные встречаются как можно позже, а bye достаются им. Генерируются все раунды сразу, у каждой пары есть ссылка на следующую (`NextPosition`, `NextSlot`).
- *Круговая система* — метод круга (таблицы Бергера): один участник неподвижен, остальные сдвигаются по кругу. При нечётном числе участников каждый один раз отдыхает.
- *Швейцарская система* — первый тур «верхняя половина против нижней», дальше игроки упорядочиваются по очкам и паруются перебором с возвратом без повторных встреч (если это невозможно — повтор допускается). Bye получает самый слабый по таблице из тех, у кого его ещё не было, и даёт 1 очко.
- *Турнирная таблица* — очки, затем коэффициент Бухгольца (сумма очков соперников), число побед, номер посева.
- Запись результата идемпотентна: повтор того же результата игнорируется, другой результат или изменение уже продвинутой сетки — ошибка (`BracketException`), которая станет событием `BracketAdvanceFailed` для саги.

### 4.3 Matches

**Ответственность:** матчи, ввод, подтверждение и оспаривание результата, оркестрация процесса фиксации результата (Saga).

| Метод | Путь | Доступ | Описание |
|-------|------|--------|----------|
| GET | `/api/matches?tournamentId=` | авторизованные | Матчи турнира |
| GET | `/api/matches/{id}` | авторизованные | Карточка матча |
| POST | `/api/matches/{id}/result` | участник матча | Внести результат |
| POST | `/api/matches/{id}/confirm` | соперник | Подтвердить результат |
| POST | `/api/matches/{id}/dispute` | соперник | Оспорить (с причиной) |
| POST | `/api/matches/{id}/resolve` | Organizer | Разрешить спор, указать итоговый счёт |

**БД:** `matches_db` (матчи, состояние саги, таблицы Outbox/Inbox MassTransit).
**Публикует:** `MatchResultReported`, `MatchDisputed`, `MatchResultConfirmed`, `MatchFinalized`, `MatchFinalizationFailed`; команды `ApplyRating`, `RevertRating`, `AdvanceBracket`.
**Потребляет:** `RoundCreated`, `RatingApplied`, `RatingReverted`, `BracketAdvanced`, `BracketAdvanceFailed`.
**Фоновая задача:** автоподтверждение результата, если соперник не ответил за `Matches__AutoConfirmAfter` (по умолчанию 24 ч, для демо — 2 мин).

### 4.4 Rating

**Ответственность:** расчёт рейтинга Эло (общего и сезонного), история изменений, таблица лидеров, сезоны.

| Метод | Путь | Доступ | Описание |
|-------|------|--------|----------|
| GET | `/api/ratings/leaderboard?seasonId=&top=` | авторизованные | Таблица лидеров (кэш Redis) |
| GET | `/api/ratings/players/{playerId}` | авторизованные | Рейтинг и история игрока |
| GET | `/api/ratings?playerIds=` | сервисы / авторизованные | Рейтинги списка игроков (для посева) |
| GET | `/api/seasons` | авторизованные | Список сезонов |
| POST | `/api/seasons` | Admin | Создание сезона |

**Правила Эло:**

- стартовый рейтинг — 1500;
- ожидаемый результат: `E_A = 1 / (1 + 10^((R_B − R_A) / 400))`;
- новый рейтинг: `R'_A = R_A + K · (S_A − E_A)`, где `S` = 1 / 0.5 / 0 (победа / ничья / поражение);
- K-фактор: 40 — меньше 30 сыгранных партий, 10 — рейтинг от 2400, иначе 20;
- изменение округляется до целого; каждый матч обновляет общий рейтинг и рейтинг текущего сезона.

**БД:** `rating_db`. **Кэш:** Redis, ключ `leaderboard:{seasonId|all}`, TTL 60 с, сброс при изменении рейтинга.
**Публикует:** `RatingApplied`, `RatingReverted`, `RatingChanged`.
**Потребляет:** `PlayerRegistered` (создание стартового рейтинга), `ApplyRating`, `RevertRating`.

### 4.5 Feed

**Ответственность:** лента событий турниров и рассылка обновлений клиентам в реальном времени.

| Метод | Путь | Доступ | Описание |
|-------|------|--------|----------|
| GET | `/api/feed?tournamentId=&before=&take=` | авторизованные | Лента с пагинацией |
| WS | `/hubs/feed` | авторизованные | SignalR-хаб; группы `global` и `tournament-{id}` |

**БД:** `feed_db`.
**Публикует:** —
**Потребляет:** `TournamentStarted`, `RoundCreated`, `MatchResultReported`, `MatchDisputed`, `MatchFinalized`, `RatingChanged`, `TournamentCompleted`.

### 4.6 API Gateway

YARP. Единая точка входа для клиента, маршрутизация по префиксу пути, проксирование WebSocket для SignalR, CORS для веб-клиента, добавление заголовка `X-Correlation-ID`. JWT проверяется в каждом сервисе (шлюз токен только пробрасывает).

| Префикс | Сервис |
|---------|--------|
| `/api/auth`, `/api/users`, `/api/players` | Identity |
| `/api/tournaments` | Tournaments |
| `/api/matches` | Matches |
| `/api/ratings`, `/api/seasons` | Rating |
| `/api/feed`, `/hubs/feed` | Feed |

## 5. Модель данных

Идентификаторы — `uuid`. Конкурентный доступ — оптимистичная блокировка по системному столбцу PostgreSQL `xmin`.

### identity_db

Стандартная схема ASP.NET Core Identity (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, …). В `AspNetUsers` добавлено поле `DisplayName`.

### tournaments_db

```mermaid
erDiagram
    TOURNAMENT ||--o{ PARTICIPANT : has
    TOURNAMENT ||--o{ ROUND : has
    ROUND ||--o{ PAIRING : has
    PAIRING |o--o| PAIRING : "winner goes to"

    TOURNAMENT {
        uuid Id PK
        string Name
        string Format "SingleElimination | RoundRobin | Swiss"
        string Status "Registration | InProgress | Completed | Cancelled"
        int MaxParticipants
        int SwissRounds "только для Swiss"
        uuid SeasonId
        uuid OrganizerId
        uuid WinnerId
        timestamptz CreatedAt
    }
    PARTICIPANT {
        uuid TournamentId PK
        uuid PlayerId PK
        string DisplayName
        int Seed
        int RatingAtStart
        timestamptz RegisteredAt
    }
    ROUND {
        uuid Id PK
        uuid TournamentId FK
        int Number
        string Status "Pending | InProgress | Completed"
    }
    PAIRING {
        uuid Id PK
        uuid RoundId FK
        int Position
        uuid PlayerAId
        uuid PlayerBId "null = bye"
        uuid WinnerId
        decimal ScoreA "очки для таблицы"
        decimal ScoreB
        uuid NextPairingId FK "только олимпийская система"
        string NextSlot "A | B"
        uuid MatchId
        string Status "Pending | Scheduled | Completed"
    }
```

### matches_db

```mermaid
erDiagram
    MATCH ||--o| MATCH_RESULT_SAGA : "orchestrated by"

    MATCH {
        uuid Id PK
        uuid TournamentId
        uuid PairingId UK
        uuid SeasonId
        int RoundNumber
        uuid PlayerAId
        uuid PlayerBId
        bool AllowDraws
        int ScoreA
        int ScoreB
        string Status "Scheduled | ResultReported | Disputed | Confirmed | Finalized | Failed"
        uuid ReportedBy
        timestamptz ReportedAt
        string DisputeReason
    }
    MATCH_RESULT_SAGA {
        uuid CorrelationId PK "= MatchId"
        string CurrentState
        int ScoreA
        int ScoreB
        timestamptz UpdatedAt
    }
```

Плюс служебные таблицы MassTransit: `OutboxMessage`, `OutboxState`, `InboxState`.

### rating_db

```mermaid
erDiagram
    SEASON ||--o{ PLAYER_RATING : has
    PLAYER_RATING ||--o{ RATING_CHANGE : history

    SEASON {
        uuid Id PK
        string Name
        date StartsOn
        date EndsOn
    }
    PLAYER_RATING {
        uuid PlayerId PK
        uuid SeasonId PK "Guid.Empty = общий рейтинг"
        string DisplayName
        int Value
        int GamesPlayed
        int Wins
        int Draws
        int Losses
    }
    RATING_CHANGE {
        uuid Id PK
        uuid MatchId
        uuid PlayerId
        uuid SeasonId
        int Before
        int After
        int Delta
        double Score "1 / 0.5 / 0 — для отката счётчиков"
        bool Reverted
        timestamptz CreatedAt
    }
```

Уникальный индекс `RATING_CHANGE (MatchId, PlayerId, SeasonId)` — защита от повторного применения одного матча.

### feed_db

```mermaid
erDiagram
    FEED_EVENT {
        uuid Id PK
        uuid SourceMessageId UK
        string Type
        uuid TournamentId
        string Text
        jsonb Payload
        timestamptz CreatedAt
    }
```

## 6. Взаимодействие сервисов

### 6.1 Сообщения

Контракты сообщений лежат в общей библиотеке `TourneyHub.Contracts`.

| Сообщение | Тип | Отправитель | Получатели |
|-----------|-----|-------------|------------|
| `PlayerRegistered` | событие | Identity | Rating |
| `TournamentStarted` | событие | Tournaments | Feed |
| `RoundCreated` | событие | Tournaments | Matches, Feed |
| `TournamentCompleted` | событие | Tournaments | Feed |
| `MatchResultReported` | событие | Matches | Saga, Feed |
| `MatchDisputed` | событие | Matches | Saga, Feed |
| `MatchResultConfirmed` | событие | Matches | Saga |
| `ApplyRating` | команда | Saga | Rating |
| `RatingApplied` | событие | Rating | Saga |
| `RatingChanged` | событие | Rating | Feed |
| `AdvanceBracket` | команда | Saga | Tournaments |
| `BracketAdvanced` | событие | Tournaments | Saga |
| `BracketAdvanceFailed` | событие | Tournaments | Saga |
| `RevertRating` | команда | Saga | Rating |
| `RatingReverted` | событие | Rating | Saga |
| `MatchFinalized` | событие | Saga | Feed |
| `MatchFinalizationFailed` | событие | Saga | Feed |

Все обработчики идемпотентны: дубликаты отсекаются Inbox-таблицей MassTransit и уникальными индексами в БД.

Команды (`ApplyRating`, `RevertRating`, `AdvanceBracket`) доставляются через Publish, у каждой ровно один потребитель. Имена очередей формируются из имени обработчика в kebab-case (`apply-rating`, `player-registered`).

Подключение к брокеру вынесено в общую библиотеку `TourneyHub.Messaging`: MassTransit 8, RabbitMQ, EF Core Outbox/Inbox на БД каждого сервиса, повторы обработки (100 мс → 5 с). Конфликты оптимистичной блокировки не обрабатываются внутри сервиса — исключение приводит к повторной обработке сообщения целиком.

### 6.2 Старт турнира

```mermaid
sequenceDiagram
    actor O as Organizer
    participant GW as Gateway
    participant TR as Tournaments
    participant RT as Rating
    participant MQ as RabbitMQ
    participant MT as Matches
    participant FD as Feed

    O->>GW: POST /api/tournaments/{id}/start
    GW->>TR: proxy + JWT
    TR->>RT: GET /api/ratings?playerIds=...
    RT-->>TR: рейтинги участников
    TR->>TR: посев, генерация сетки, сохранение + Outbox
    TR-->>O: 200 OK (сетка)
    TR-)MQ: TournamentStarted, RoundCreated
    MQ-)MT: RoundCreated → создание матчей
    MQ-)FD: TournamentStarted, RoundCreated
    FD-)O: SignalR: обновление ленты
```

### 6.3 Фиксация результата матча (Saga)

Процесс оркестрирует `MatchResultSaga` (MassTransit State Machine) в сервисе Matches. Шаги выполняются последовательно: сначала рейтинг, затем продвижение по сетке. Если продвижение не удалось, сага выполняет компенсацию — откатывает изменение рейтинга.

```mermaid
stateDiagram-v2
    [*] --> AwaitingConfirmation: MatchResultReported
    AwaitingConfirmation --> Disputed: MatchDisputed
    AwaitingConfirmation --> ApplyingRating: MatchResultConfirmed (соперник / таймаут)
    Disputed --> ApplyingRating: MatchResultConfirmed (организатор)
    ApplyingRating --> AdvancingBracket: RatingApplied
    AdvancingBracket --> Completed: BracketAdvanced
    AdvancingBracket --> CompensatingRating: BracketAdvanceFailed
    CompensatingRating --> Failed: RatingReverted
    Completed --> [*]
    Failed --> [*]
```

```mermaid
sequenceDiagram
    actor A as Игрок A
    actor B as Игрок B
    participant MT as Matches (Saga)
    participant RT as Rating
    participant TR as Tournaments
    participant FD as Feed

    A->>MT: POST /matches/{id}/result
    MT-)FD: MatchResultReported
    B->>MT: POST /matches/{id}/confirm
    MT->>MT: MatchResultConfirmed
    MT-)RT: ApplyRating
    RT->>RT: расчёт Эло, сохранение
    RT-)MT: RatingApplied
    RT-)FD: RatingChanged
    MT-)TR: AdvanceBracket
    alt продвижение успешно
        TR-)MT: BracketAdvanced
        MT-)FD: MatchFinalized
    else ошибка (турнир отменён, конфликт версий)
        TR-)MT: BracketAdvanceFailed
        MT-)RT: RevertRating
        RT-)MT: RatingReverted
        MT-)FD: MatchFinalizationFailed
    end
```

## 7. Безопасность

- Пароли хранятся только в виде хэшей (PasswordHasher из ASP.NET Core Identity, PBKDF2).
- JWT (HS256), срок жизни 60 минут; claims: `sub`, `name`, `role`. Ключ подписи передаётся через переменную окружения `Jwt__Key`, в репозиторий не попадает.
- Каждый сервис сам проверяет JWT и роли (политики `[Authorize(Roles = ...)]`), шлюзу не доверяем.
- Проверки владения на сервере: организатор управляет только своими турнирами, игрок вносит результат только своего матча, подтверждает только соперник.
- Входные данные валидируются, ошибки возвращаются в формате ProblemDetails.
- Секреты и строки подключения — в `.env` (в `.gitignore`), в репозитории только `.env.example`.

## 8. Развёртывание и конфигурация

Docker Compose поднимает всё одной командой: `docker compose up --build`.

| Контейнер | Порт на хосте | Назначение |
|-----------|---------------|------------|
| web | 5080 | Blazor WebAssembly (nginx) |
| gateway | 5000 | API Gateway |
| identity | 5001 | Swagger: `/swagger` |
| tournaments | 5002 | |
| matches | 5003 | |
| rating | 5004 | |
| feed | 5005 | |
| postgres | 5432 | одна инстанция, 5 отдельных БД и пользователей |
| rabbitmq | 5672, 15672 | брокер и веб-консоль |
| redis | 6379 | кэш |

Шлюз опубликован на порту 5050, а не 5000: на macOS порт 5000 занят системной службой AirPlay Receiver.

Основные переменные окружения:

| Переменная | Где | Пример |
|------------|-----|--------|
| `ConnectionStrings__Default` | все сервисы | `Host=postgres;Database=rating_db;...` |
| `RabbitMq__Host` | все сервисы | `rabbitmq` |
| `Redis__ConnectionString` | Rating | `redis:6379` |
| `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience` | все сервисы | из `.env` |
| `Services__Rating` | Tournaments | `http://rating:8080` |
| `Matches__AutoConfirmAfter` | Matches | `00:02:00` |

Health checks: `/health/live` (процесс жив) и `/health/ready` (БД, Redis, шина RabbitMQ). Compose ждёт готовности инфраструктуры по `healthcheck` у PostgreSQL, RabbitMQ и Redis, сервисы стартуют после неё. Миграции EF Core применяются при старте сервиса, тестовые данные (пользователи, сезон, рейтинги демо-игроков) — сидом.

Логи: Serilog, JSON в консоль, в каждой записи `CorrelationId` и имя сервиса. Correlation ID передаётся в HTTP-заголовке и в заголовках сообщений.

## 9. Принятые решения (ADR)

### ADR-001. Пять сервисов по границам предметной области

- **Решение:** Identity, Tournaments, Matches, Rating, Feed.
- **Альтернативы:** отдельный сервис Players; объединить Matches с Tournaments.
- **Причина:** у каждого сервиса своя причина изменений и своя модель данных. Профили игроков слишком тонкие для отдельного сервиса и живут в Identity. Matches отделён от Tournaments, потому что у результата матча свой жизненный цикл (подтверждение, спор, сага).

### ADR-002. Одна инстанция PostgreSQL, отдельная БД на сервис

- **Решение:** один контейнер PostgreSQL, пять баз и пять пользователей с доступом только к своей базе.
- **Альтернативы:** отдельный контейнер на каждую БД; разные СУБД.
- **Причина:** изоляция данных сохраняется (сервис физически не может читать чужую базу), а потребление памяти на учебной машине в разы меньше.

### ADR-003. MassTransit 8.x поверх RabbitMQ

- **Решение:** MassTransit, версия жёстко зафиксирована на 8.x.
- **Альтернативы:** «голый» RabbitMQ.Client; MassTransit 9.
- **Причина:** из коробки есть State Machine для саги, EF Core Outbox/Inbox, повторные попытки и тестовый harness. Версия 9 распространяется по коммерческой лицензии, версия 8 остаётся под Apache 2.0.

### ADR-004. Оркестрируемая сага вместо хореографии

- **Решение:** `MatchResultSaga` в сервисе Matches управляет шагами и компенсацией.
- **Альтернативы:** хореография (каждый сервис сам реагирует на события).
- **Причина:** процесс состоит из нескольких шагов с компенсацией и таймаутом. Состояние процесса видно в одной таблице, его проще тестировать и объяснять.

### ADR-005. Transactional Outbox

- **Решение:** EF Core Outbox MassTransit в сервисах, которые публикуют события после изменения БД.
- **Альтернативы:** публикация сразу после `SaveChanges`.
- **Причина:** без Outbox при падении между сохранением и публикацией событие теряется, и сетка или рейтинг расходятся с матчами.

### ADR-006. JWT с симметричным ключом

- **Решение:** HS256, общий ключ из переменной окружения, каждый сервис валидирует токен сам.
- **Альтернативы:** RS256 с JWKS; Keycloak или Duende IdentityServer.
- **Причина:** просто и достаточно для учебной системы. Компромисс: ключ знают все сервисы. Переход на RS256 описан в разделе 10.

### ADR-007. YARP как API Gateway

- **Решение:** YARP.
- **Альтернативы:** Ocelot.
- **Причина:** YARP активно развивается Microsoft, настраивается через `appsettings.json` и поддерживает WebSocket для SignalR без дополнительной настройки.

### ADR-008. Клиент на Blazor WebAssembly

- **Решение:** standalone Blazor WebAssembly, раздаётся nginx.
- **Альтернативы:** WPF; Blazor Server; React.
- **Причина:** весь стек на C#, клиент запускается в Docker вместе с системой, CI собирается на Linux. JWT и SignalR работают так же, как в обычном SPA.

### ADR-009. Автоподтверждение результата фоновой задачей

- **Решение:** `BackgroundService` в Matches раз в 30 с находит результаты старше `AutoConfirmAfter` и публикует `MatchResultConfirmed`.
- **Альтернативы:** отложенные сообщения MassTransit (нужен плагин RabbitMQ delayed exchange или Quartz).
- **Причина:** не нужен кастомный образ RabbitMQ, логика простая и тестируемая.

### ADR-010. Кэш таблицы лидеров в Redis (cache-aside)

- **Решение:** таблица лидеров кэшируется в Redis на 60 с, ключ сбрасывается при `RatingApplied` / `RatingReverted`.
- **Альтернативы:** in-memory кэш; без кэша.
- **Причина:** таблица лидеров — самый частый запрос. Redis переживает перезапуск сервиса и работает при нескольких экземплярах Rating.

### ADR-011. Оптимистичная блокировка

- **Решение:** токен конкурентности по `xmin` (Npgsql) для турниров, пар, матчей и рейтингов.
- **Альтернативы:** пессимистичные блокировки `SELECT ... FOR UPDATE`.
- **Причина:** конфликты редкие (два одновременных подтверждения, параллельные обновления рейтинга). При конфликте сервис перечитывает данные и повторяет операцию.

## 10. Ограничения и развитие

- Только турниры 1×1; команды как участники — в планах развития.
- Одна дисциплина на всю платформу, рейтинг не разделён по играм.
- Сезонный рейтинг каждого игрока стартует с 1500 независимо от общего.
- Откат матча вычитает его изменение рейтинга, но не пересчитывает матчи, сыгранные после него.
- JWT на симметричном ключе; развитие — RS256 и публикация JWKS сервисом Identity.
- Результат матча после финализации не пересматривается; развитие — отмена финализированного результата организатором через ту же сагу.
- Уведомления только в ленте; развитие — e-mail или Telegram.