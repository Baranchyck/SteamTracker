-- SteamTracker — SQLite DDL
-- Файл вбудований у збірку SteamTracker.DataAccess як ресурс (EmbeddedResource, LogicalName="schema.sql")
-- і виконується DatabaseInitializer.Initialize() при КОЖНОМУ запуску застосунку.
-- Тому всі CREATE TABLE — з IF NOT EXISTS, а колонки, додані пізніше, доводить
-- DatabaseInitializer.EnsureColumn() (наприклад, Users.TimeCreated).
--
-- Файл БД: %LocalAppData%\SteamTracker\steamtracker.db
--
-- Зовнішні ключі вмикає SqliteConnectionFactory на кожному з'єднанні (ForeignKeys = true
-- у рядку підключення); PRAGMA нижче — для запуску скрипта вручну, у схемі він не зберігається.
--
-- Застосунок читає й пише лише таблиці Users і Settings (кінець файлу).
-- Таблиці Player ... Friendship — початковий проєкт кешу даних Steam у БД. Від нього
-- відмовились на користь кешу в пам'яті (MemoryCache у сервісах), тож ці таблиці
-- створюються, але код до них не звертається. Див. docs/db-model.md.

PRAGMA foreign_keys = ON;

-- ===== Зарезервовано (кеш Steam у БД, код не використовує) =====

CREATE TABLE IF NOT EXISTS Player (
    SteamId64        INTEGER PRIMARY KEY,
    PersonaName      TEXT    NOT NULL,
    AvatarUrl        TEXT    NOT NULL,
    VisibilityState  INTEGER NOT NULL,
    TimeCreated      INTEGER,                 -- nullable: відсутнє для приватних профілів
    IsLocalUser      INTEGER NOT NULL DEFAULT 0, -- 0/1, SQLite не має рідного BOOL
    LastFetchedAt    TEXT    NOT NULL,         -- ISO-8601, TTL кешу профілю
    CHECK (VisibilityState IN (1, 3))
);

CREATE TABLE IF NOT EXISTS Game (
    AppId             INTEGER PRIMARY KEY,
    Title             TEXT    NOT NULL,
    CurrentPriceCents INTEGER,                -- nullable: appdetails неофіційний, може бути недоступний
    Currency          TEXT,                   -- nullable: разом з CurrentPriceCents
    PriceFetchedAt    TEXT                    -- nullable: NULL, доки ціну жодного разу не стягнуто
);

CREATE TABLE IF NOT EXISTS OwnedGame (
    PlayerId             INTEGER NOT NULL,
    AppId                INTEGER NOT NULL,
    PlayTimeForever      INTEGER NOT NULL DEFAULT 0,
    PlayTimeLastTwoWeeks INTEGER,             -- nullable: Steam не повертає, якщо не грали останні 2 тижні
    LastPlayed           INTEGER,             -- nullable: unix timestamp, відсутнє якщо не грали ніколи
    FetchedAt            TEXT    NOT NULL,    -- ISO-8601, TTL кешу playtime
    PRIMARY KEY (PlayerId, AppId),
    FOREIGN KEY (PlayerId) REFERENCES Player (SteamId64) ON DELETE CASCADE,
    FOREIGN KEY (AppId)    REFERENCES Game   (AppId)     ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS Achievement (
    AchievementId    INTEGER PRIMARY KEY,     -- сурогат: rowid-аліас, автоінкремент "з коробки"
    AppId            INTEGER NOT NULL,
    ApiName          TEXT    NOT NULL,        -- натуральний ідентифікатор ачівки в межах гри
    DisplayName      TEXT    NOT NULL,
    GlobalPercent    REAL,                    -- nullable: приховані ачівки / невдалий фетч
    PercentFetchedAt TEXT,                    -- nullable
    FOREIGN KEY (AppId) REFERENCES Game (AppId) ON DELETE CASCADE,
    UNIQUE (AppId, ApiName)                   -- для upsert: ON CONFLICT (AppId, ApiName) DO UPDATE ...
);

CREATE TABLE IF NOT EXISTS PlayerAchievement (
    PlayerId      INTEGER NOT NULL,
    AchievementId INTEGER NOT NULL,
    Achieved      INTEGER NOT NULL DEFAULT 0, -- 0/1
    UnlockTime    INTEGER,                    -- nullable: заповнюється лише коли Achieved = 1
    PRIMARY KEY (PlayerId, AchievementId),
    FOREIGN KEY (PlayerId)      REFERENCES Player      (SteamId64)     ON DELETE CASCADE,
    FOREIGN KEY (AchievementId) REFERENCES Achievement (AchievementId) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS Friendship (
    OwnerId  INTEGER NOT NULL,
    FriendId INTEGER NOT NULL,
    PRIMARY KEY (OwnerId, FriendId),
    FOREIGN KEY (OwnerId)  REFERENCES Player (SteamId64) ON DELETE CASCADE,
    FOREIGN KEY (FriendId) REFERENCES Player (SteamId64) ON DELETE CASCADE,
    CHECK (FriendId != OwnerId)
);

-- ===== Використовується застосунком =====

-- Поточний користувач застосунку + локальний кеш його профілю (авто-логін, офлайн).
CREATE TABLE IF NOT EXISTS Users (
    SteamId      TEXT    PRIMARY KEY,
    PersonaName  TEXT    NOT NULL,
    AvatarUrl    TEXT    NOT NULL,
    Visibility   INTEGER NOT NULL,          -- ProfileVisibility (enum) як int
    UpdatedAt    TEXT    NOT NULL,          -- ISO-8601 UTC
    TimeCreated  INTEGER                    -- nullable: unix-час реєстрації акаунту, відсутній для приватних профілів
);

-- Налаштування застосунку key-value (напр. Settings["CurrentSteamId"]).
CREATE TABLE IF NOT EXISTS Settings (
    Key    TEXT PRIMARY KEY,
    Value  TEXT NOT NULL
);