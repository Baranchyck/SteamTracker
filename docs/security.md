# Безпека Steam Tracker

Базова перевірка безпеки (етап 9): які ризики є в застосунку, як вони закриті й де це в коді.

## Зміст

1. [Що захищаємо](#1-що-захищаємо)
2. [Ризик → захід → де в коді](#2-ризик--захід--де-в-коді)
3. [Перевірка історії git на витік ключа](#3-перевірка-історії-git-на-витік-ключа)
4. [Перевірка DataAccess на SQL-ін'єкції](#4-перевірка-dataaccess-на-sql-інєкції)
5. [Секрет-скан у CI](#5-секрет-скан-у-ci)

---

## 1. Що захищаємо

- **Ключ Steam Web API.** Головний секрет: з ним будь-хто може робити запити від імені власника ключа. Репозиторій публічний, тож ключ не повинен потрапити ні в код, ні в історію git, ні в журнал, ні в зібраний `.exe`.
- **Вхід користувача.** Застосунок має бути певен, що SteamID справді належить тому, хто увійшов через Steam.
- **Локальні дані.** Профіль і налаштування в SQLite, журнал — у `%LocalAppData%\SteamTracker`, поза репозиторієм.
- **Стабільність.** Некоректний ввід і збої зовнішніх сервісів не повинні валити застосунок.

---

## 2. Ризик → захід → де в коді

### Ключ Steam API

| Ризик | Захід | Де в коді |
|---|---|---|
| Ключ потрапить у репозиторій | `appsettings.json` і `appsettings.*.json` у `.gitignore` (у репозиторії лише `appsettings.example.json` із заглушкою); на машині розробника ключ у user-secrets, поза репозиторієм | [`.gitignore`](../.gitignore), [`App.xaml.cs`](../SteamTracker/SteamTracker.UI/App.xaml.cs) (`BuildConfiguration`) |
| Ключ, введений у застосунку, лежить відкритим текстом | Шифрується DPAPI (`ProtectedData`, `DataProtectionScope.CurrentUser`): розшифрувати може лише той самий користувач Windows | [`ApiKeyStore.cs`](../SteamTracker/SteamTracker.UI/Security/ApiKeyStore.cs) (#102) |
| Ключ уже потрапив в історію git | Перевірено всю історію — витоку немає ([розділ 3](#3-перевірка-історії-git-на-витік-ключа)); gitleaks у CI на кожен PR і push у `main` | [`secret-scan.yml`](../.github/workflows/secret-scan.yml), [`.gitleaks.toml`](../.gitleaks.toml) |
| Ключ потрапить у зібраний `.exe` | CI перевіряє, що в результаті `publish` немає `appsettings.json` | [`ci.yml`](../.github/workflows/ci.yml), крок «Check publish has no appsettings.json» (#101) |
| Ключ потрапить у журнал | `LogRedactor` маскує сам ключ і будь-яке `key=…` в URL перед записом у файл; логер отримує ключ як секрет; помилка читання `appsettings.json` пишеться лише з типом винятку | [`LogRedactor.cs`](../SteamTracker/SteamTracker.UI/Logging/LogRedactor.cs), [`LoggingSetup.cs`](../SteamTracker/SteamTracker.UI/Logging/LoggingSetup.cs) (#40, #90); тести `LogRedactorTests`, `FileLoggerProviderTests` |

### Вхід через Steam (OpenID)

| Ризик | Захід | Де в коді |
|---|---|---|
| Підроблена відповідь OpenID (чужий SteamID) | Перевірка параметрів: `op_endpoint` — лише Steam, `return_to` — саме наша адреса, `claimed_id` — лише `https://steamcommunity.com/openid/id/<17 цифр>`; потім підпис підтверджує сам Steam запитом `check_authentication`, без `is_valid:true` вхід не проходить | [`SteamOpenIdValidator.cs`](../SteamTracker/SteamTracker.Integrations/Auth/SteamOpenIdValidator.cs), [`SteamOpenIdVerifier.cs`](../SteamTracker/SteamTracker.Integrations/Auth/SteamOpenIdVerifier.cs); тести `SteamOpenIdValidatorTests`, `SteamOpenIdVerifierTests` |
| Порт для callback зайнятий | Вільний порт підбирається щоразу (`TcpListener` на `Loopback`, порт 0), тимчасовий слухач закривається в `finally` | [`LocalPort.cs`](../SteamTracker/SteamTracker.Integrations/Auth/LocalPort.cs) |
| Callback-сервер доступний ззовні або не закривається | `HttpListener` слухає лише `http://localhost:<порт>/callback/`; закривається через `using`/`Dispose`; вхід скасовується через 3 хв очікування | [`LocalCallbackListener.cs`](../SteamTracker/SteamTracker.Integrations/Auth/LocalCallbackListener.cs), [`SteamOpenIdAuthenticator.cs`](../SteamTracker/SteamTracker.Integrations/Auth/SteamOpenIdAuthenticator.cs); тест `LocalCallbackListenerTests` |
| Застосунок бачить пароль Steam | Вхід лише в браузері на сторінці Steam; застосунок отримує тільки SteamID | `SteamOpenIdAuthenticator.cs`, `BrowserLauncher.cs` |

### Введення користувача і дані

| Ризик | Захід | Де в коді |
|---|---|---|
| Невалідний ввід SteamID / посилання / ніка | Перевірка до будь-якого запиту: довжина до 200, посилання лише на `steamcommunity.com` (чужий домен — `ForeignHost`), SteamID64 — 17 цифр з префіксом `7656119`, нік — `[A-Za-z0-9_-]{2,32}` (`\z`, щоб не пропустити перенос рядка) | [`SteamIdInput.cs`](../SteamTracker/SteamTracker.Services/SteamIds/SteamIdInput.cs), [`SteamIdResolver.cs`](../SteamTracker/SteamTracker.Services/SteamIds/SteamIdResolver.cs) (#86, #160); тести `SteamIdInputTests`, `SteamIdResolverTests` |
| Забагато вводів → сотні запитів у Steam | Матчмейкер обмежує кількість вводів і учасників ще до запитів | `MatchmakerService.cs` (`MaxInputs`, `MaxParticipants`) |
| SQL-ін'єкції | Усі запити з даними — параметризовані (`$key`, `$steamId` + `AddParameter`) ([розділ 4](#4-перевірка-dataaccess-на-sql-інєкції)) | [`SqliteUserRepository.cs`](../SteamTracker/SteamTracker.DataAccess/SqliteUserRepository.cs), [`SqliteSettingsRepository.cs`](../SteamTracker/SteamTracker.DataAccess/SqliteSettingsRepository.cs), [`DbCommandExtensions.cs`](../SteamTracker/SteamTracker.DataAccess/DbCommandExtensions.cs) |
| Персональні дані в журналі | SteamID і ніки в повідомлення не пишуться | сервіси й екрани (#40, #159); тести `ServiceLoggingTests` |
| База даних або журнал у репозиторії | `*.db`, `*.db-shm`, `*.db-wal` у `.gitignore`; файли лежать у `%LocalAppData%\SteamTracker` | `.gitignore`, `SqliteConnectionFactory.cs`, `FileLoggerProvider.cs` |

### Зовнішні сервіси й залежності

| Ризик | Захід | Де в коді |
|---|---|---|
| Неофіційний `appdetails` (Store) недоступний, змінив формат або обмежив запити | Клієнт ніколи не кидає винятків: пачки по 50, зупинка на 429, повертає вже отримане; екран показує лише час гри з банером | [`StoreClient.cs`](../SteamTracker/SteamTracker.Integrations/Store/StoreClient.cs), [`PriceAnalyzerService.cs`](../SteamTracker/SteamTracker.Services/PricePerHour/PriceAnalyzerService.cs); тести `StoreClientTests`, `PriceAnalyzerServiceTests` |
| Блокування за перевищення лімітів Steam API | Не більше 4 паралельних запитів, кеш бібліотек і цін | `ComparisonService.cs`, `AchievementService.cs`, `MatchmakerService.cs` (`MaxParallelRequests`) |
| Вразливі NuGet-пакети | CI перевіряє прямі й транзитивні пакети; High і Critical валять збірку | [`check-vulnerable-packages.ps1`](../.github/scripts/check-vulnerable-packages.ps1), [`ci.yml`](../.github/workflows/ci.yml) |
| Збій, що закриває застосунок без сліду | Глобальні обробники пишуть необроблені винятки в журнал | [`GlobalExceptionHandler.cs`](../SteamTracker/SteamTracker.UI/Logging/GlobalExceptionHandler.cs) (#90); див. [обробку помилок](error-handling.md) |

---

## 3. Перевірка історії git на витік ключа

Перевірено всю історію всіх гілок (279 комітів на момент перевірки), без виведення знайдених значень на екран:

1. Справжній ключ розробника з локального `appsettings.json` шукали через `git log --all -S"<ключ>"` і в усіх змінах (`git log --all -p`) — **0 збігів**.
2. Шукали всі рядки формату ключа Steam API (32 символи `0–9`, `A–F`) — знайдено лише два **фейкові тестові значення**:
   - `ABCDEF0123456789ABCDEF0123456789` — `FileLoggerProviderTests`, `LogRedactorTests`;
   - `0123456789ABCDEF0123456789ABCDEF` — `ApiKeyStoreTests`.
3. Шукали `key=<значення>` у URL — **0 збігів**.
4. Прогнали gitleaks 8.30.1 по всіх гілках (`gitleaks git --log-opts="--all"`, 154 коміти зі змінами):
   - з винятками з `.gitleaks.toml` — **no leaks found**;
   - без винятків — рівно 3 знахідки `generic-api-key`, і всі три — ті самі фейкові ключі в тестах (`ApiKeyStoreTests`, `LogRedactorTests`, `FileLoggerProviderTests`). Тобто винятки потрібні й нічого зайвого не ховають.

**Висновок:** витоку немає, відкликати ключ у Steam не потрібно. Фейкові значення внесено у винятки `.gitleaks.toml`.

**Якщо ключ колись потрапить у репозиторій:** одразу відкликати його на https://steamcommunity.com/dev/apikey (кнопка **Revoke**) і згенерувати новий. Видалення з коду не допомагає — ключ лишається в історії git.

---

## 4. Перевірка DataAccess на SQL-ін'єкції

Переглянуто всі `CommandText` у `SteamTracker.DataAccess`:

| Файл | Запит | Висновок |
|---|---|---|
| `SqliteSettingsRepository.cs` | `SELECT`, `INSERT … ON CONFLICT`, `DELETE` за ключем | параметри `$key`, `$value` ✅ |
| `SqliteUserRepository.cs` | `INSERT … ON CONFLICT`, `SELECT` за SteamID | параметри `$steamId`, `$personaName`, … ✅ |
| `DatabaseInitializer.cs` → `Initialize` | схема з вбудованого ресурсу `schema.sql` | дані користувача відсутні ✅ |
| `DatabaseInitializer.cs` → `EnsureColumn` | `pragma_table_info` і `ALTER TABLE` з інтерполяцією `{table}`, `{column}`, `{type}` | ✅ **свідомий виняток:** метод приватний і викликається лише з константами в коді (`"Users"`, `"TimeCreated"`, `"INTEGER"`); назви таблиць і колонок SQLite не приймає як параметри |

Жоден запит не збирається з даних, що прийшли від користувача або зі Steam.

---

## 5. Секрет-скан у CI

Окремий workflow [`secret-scan.yml`](../.github/workflows/secret-scan.yml) на кожен PR і push у `main`:

1. забирає **всю** історію (`fetch-depth: 0`) — щоб знайти ключ, навіть якщо його закомітили й видалили давно;
2. ставить [gitleaks](https://github.com/gitleaks/gitleaks) фіксованої версії;
3. сканує історію стандартними правилами gitleaks з винятками з [`.gitleaks.toml`](../.gitleaks.toml); знайдений секрет валить перевірку, а його значення в лозі приховане (`--redact`), бо репозиторій публічний.

Перевірку **Secret scan / gitleaks** видно в кожному PR поруч із **CI / build-and-test**.

**Запустити локально** (потрібен gitleaks: https://github.com/gitleaks/gitleaks/releases), з кореня репозиторію:

```bash
gitleaks git --redact --verbose .
```

**Якщо перевірка впала на фейковому значенні в тестах** — додай його точний рядок у `regexes` у `.gitleaks.toml`. **Якщо на справжньому ключі** — відклич його в Steam (див. [розділ 3](#3-перевірка-історії-git-на-витік-ключа)).
