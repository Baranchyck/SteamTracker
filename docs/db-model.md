# Модель даних

Локальна база SQLite (`%LocalAppData%\SteamTracker\steamtracker.db`), доступ через ADO.NET (`Microsoft.Data.Sqlite`). SQL-схема — [schema.sql](schema.sql): той самий файл вбудований у збірку `SteamTracker.DataAccess` і виконується `DatabaseInitializer` при кожному запуску.

## 1. Таблиці, з якими працює застосунок

База зберігає лише **сесію та налаштування** — щоб після перезапуску не входити знову, навіть без мережі. Дані Steam (бібліотеки, ачівки, ціни) у базу не пишуться: їх кешують сервіси в пам'яті (`MemoryCache`, див. [architecture.md](architecture.md#5-сервіси-кешування-й-паралельні-запити)).

```mermaid
erDiagram
  USERS {
    text SteamId PK "SteamID64 як рядок"
    text PersonaName "NOT NULL"
    text AvatarUrl "NOT NULL"
    int Visibility "ProfileVisibility як int"
    text UpdatedAt "ISO-8601 UTC"
    int TimeCreated "nullable, unix-час реєстрації"
  }
  SETTINGS {
    text Key PK
    text Value "NOT NULL"
  }
  SETTINGS ||..o| USERS : "CurrentSteamId → SteamId (логічний зв'язок, без FK)"
```

| Таблиця | Репозиторій | Хто використовує |
| --- | --- | --- |
| `Users` | `SqliteUserRepository` (`IUserRepository`): `UpsertAsync`, `GetAsync` | `AuthService`: після входу зберігає профіль, при старті відновлює сесію |
| `Settings` | `SqliteSettingsRepository` (`ISettingsRepository`): `GetAsync`, `SetAsync`, `DeleteAsync` | `AuthService`: ключ `CurrentSteamId` (константа `SettingsKeys.CurrentSteamId`) — хто увійшов; вихід його видаляє |

**Як це працює:**

- **Вхід** → `Users` upsert (`INSERT … ON CONFLICT (SteamId) DO UPDATE`) + `Settings["CurrentSteamId"] = SteamId`.
- **Запуск** → є `CurrentSteamId` і рядок у `Users` → сесія відновлена без запиту в Steam; рядка немає → вікно входу.
- **Вихід** → видаляється лише `CurrentSteamId`; профіль у `Users` лишається і оновиться при наступному вході.

## 2. Ключові рішення

- **`Users.SteamId` — `TEXT`**, бо в коді SteamID64 — рядок (`SteamProfile.SteamId`) (так його повертає й JSON Steam API), тож запис і читання обходяться без конвертацій.
- **`Settings` — key-value**, а не таблиця з колонкою на кожне налаштування: нове налаштування не потребує міграції.
- **Зв'язок `Settings → Users` без зовнішнього ключа**: `Settings` зберігає довільні значення, і FK на одне конкретне значення не має сенсу. Розсинхрон (SteamID є, профілю немає) оброблено в `AuthService.TryRestoreSessionAsync` — тоді просто потрібен повторний вхід.
- **Nullable `TimeCreated`**: Steam не віддає дату реєстрації для приватних профілів.
- **Міграції**: `CREATE TABLE IF NOT EXISTS` не змінює таблицю, створену старшою версією, тому колонку `Users.TimeCreated` (додано пізніше) доводить `DatabaseInitializer.EnsureColumn` через `ALTER TABLE … ADD COLUMN`.
- **Параметризовані запити** (`$steamId`, `$key`) — захист від SQL-ін'єкцій ([security.md](security.md)).
- **Зовнішні ключі** вмикаються на кожному з'єднанні (`ForeignKeys = true` у рядку підключення `SqliteConnectionFactory`).

## 3. Зарезервовані таблиці (не використовуються кодом)

На етапі проєктування планувався кеш відповідей Steam у базі з міткою часу для TTL. У реалізації від нього відмовились: для одного процесу кеш у пам'яті простіший, а дані Steam після перезапуску однаково треба оновлювати. Таблиці лишились у `schema.sql` і створюються при запуску, але жоден репозиторій до них не звертається.

```mermaid
erDiagram
  PLAYER ||--o{ OWNED_GAME : owns
  GAME ||--o{ OWNED_GAME : owned_as
  GAME ||--o{ ACHIEVEMENT : defines
  PLAYER ||--o{ PLAYER_ACHIEVEMENT : unlocks
  ACHIEVEMENT ||--o{ PLAYER_ACHIEVEMENT : tracked_by
  PLAYER ||--o{ FRIENDSHIP : owner_side
  PLAYER ||--o{ FRIENDSHIP : friend_side

  PLAYER {
    int SteamId64 PK
    text PersonaName
    text AvatarUrl
    int VisibilityState "CHECK IN (1,3)"
    int TimeCreated "nullable"
    int IsLocalUser "0/1"
    text LastFetchedAt
  }
  GAME {
    int AppId PK
    text Title
    int CurrentPriceCents "nullable"
    text Currency "nullable"
    text PriceFetchedAt "nullable"
  }
  OWNED_GAME {
    int PlayerId PK, FK
    int AppId PK, FK
    int PlayTimeForever
    int PlayTimeLastTwoWeeks "nullable"
    int LastPlayed "nullable"
    text FetchedAt
  }
  ACHIEVEMENT {
    int AchievementId PK
    int AppId FK
    text ApiName "UNIQUE з AppId"
    text DisplayName
    real GlobalPercent "nullable"
    text PercentFetchedAt "nullable"
  }
  PLAYER_ACHIEVEMENT {
    int PlayerId PK, FK
    int AchievementId PK, FK
    int Achieved "0/1"
    int UnlockTime "nullable"
  }
  FRIENDSHIP {
    int OwnerId PK, FK
    int FriendId PK, FK "CHECK != OwnerId"
  }
```

Ці таблиці — заготовка для фіч Phase 2, яким потрібна історія між запусками (Steam Wrapped, Burnout Alert). Видалити їх чи перейменувати — окреме рішення, воно не змінює роботу застосунку.
