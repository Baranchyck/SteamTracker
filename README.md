# SteamTracker
[![CI](https://github.com/Baranchyck/SteamTracker/actions/workflows/ci.yml/badge.svg)](https://github.com/Baranchyck/SteamTracker/actions/workflows/ci.yml)

Настільний застосунок для Windows, який перетворює дані Steam-акаунту на просту аналітику: які досягнення закрити далі, у що зіграти з друзями і як використовується власна бібліотека.

---

## Проблема і цільові користувачі

Steam зберігає багато даних про гравця, але показує їх сирими списками. Щоб зрозуміти, яке досягнення закрити першим, з ким із друзів зіграти чи які куплені ігри так і не запускались, доводиться порівнювати все вручну.

**Цільові користувачі:**
- гравці зі Steam-бібліотекою, які хочуть бачити, як вони її використовують;
- ачівмент-хантери, яким потрібен пріоритет невиконаних досягнень;
- гравці, які шукають, у що зіграти разом із друзями.

**Мета:** дати простий шар аналітики поверх даних Steam Web API, який відповідає на три питання: у що грати далі, які досягнення взяти наступними і з ким сьогодні зіграти.

---

## Можливості

| Модуль | Що робить |
|---|---|
| Вхід через Steam | вхід на офіційній сторінці Steam у браузері, пароль застосунок не бачить; сесія зберігається між запусками |
| Головна | вік акаунту, загальний час, хто з друзів зараз у Steam, нещодавні ігри |
| Бібліотека | усі ігри з часом гри, сортування, фільтр «ніколи не запускались», ігри майже без запуску |
| Досягнення | незакриті досягнення від найпоширеніших; калькулятор: що закрити, щоб підняти прогрес на N пунктів |
| Час гри з друзями | рейтинг друзів за часом у вибраній грі, хто грав останні 2 тижні |
| Друзі-радар | хто онлайн і в що грає, фільтр «Вільні зараз» |
| Co-op Matchmaker | ігри, які є в усіх вибраних гравців, від найпопулярнішої в компанії |

### Скриншоти

Знято на тестових даних (`"UseFakes": true`).

| | |
|---|---|
| ![Головна](docs/screenshots/home.png) Головна | ![Бібліотека](docs/screenshots/library.png) Бібліотека |
| ![Досягнення](docs/screenshots/achievements.png) Досягнення | ![Час гри з друзями](docs/screenshots/comparison.png) Час гри з друзями |
| ![Друзі-радар](docs/screenshots/friends-radar.png) Друзі-радар | ![Co-op Matchmaker](docs/screenshots/matchmaker.png) Co-op Matchmaker |
| ![Вхід](docs/screenshots/login.png) Вхід | ![Перший запуск без ключа](docs/screenshots/api-key.png) Перший запуск без ключа |

Детальніше: [специфікація MVP](docs/steam-tracker-doc.md).

---

## Команда

| Учасник | Зона відповідальності |
|---|---|
| [@Baranchyck](https://github.com/Baranchyck) | бекенд: сервіси (`AuthService`, `LibraryService`), Steam OpenID, DI-контейнер, дошка задач |
| [@Yulian-Karpiak](https://github.com/Yulian-Karpiak) | дані й інфраструктура: репозиторії SQLite, конфігурація Steam API ключа, CI, екран бібліотеки |
| [@paaarl](https://github.com/paaarl) | UI: каркас вікна і навігація, вхід, картка профілю, фейкові сервіси; документація архітектури |

---

## Технології

| Шар | Технологія |
|---|---|
| Мова і платформа | C#, .NET 8 |
| Інтерфейс | WPF (XAML) |
| Дані | SQLite, ADO.NET (`Microsoft.Data.Sqlite`) |
| Steam | Steam Web API через `HttpClient`, вхід через Steam OpenID |
| Залежності | `Microsoft.Extensions.DependencyInjection` |
| Кеш | `MemoryCache` (бібліотека ігор, 5 хв), щоб не перевищувати ліміти Steam API |
| Тести | xUnit, Moq |
| CI | GitHub Actions: збірка, тести й publish на кожен push і PR у `main`; артефакт зі збіркою на push у `main` |

---

## Запуск

Застосунок запускається без жодних налаштувань у файлах: ключ Steam вводиться прямо у вікні при першому запуску, а вхід — через сторінку Steam у браузері.

### 1. Запусти застосунок

**Готова збірка (без SDK і клонування).** Кожен push у `main` після успішних тестів публікує `.exe`:

1. Відкрий [запуски CI на `main`](https://github.com/Baranchyck/SteamTracker/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush) і вибери останній успішний.
2. Внизу сторінки, в розділі **Artifacts**, завантаж `SteamTracker-win-x64` (потрібен вхід у GitHub; артефакти зберігаються ~90 днів).
3. Розпакуй архів і запусти `SteamTracker.UI.exe`. Потрібен [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0).

**Або з коду.** Потрібні Windows 10/11 і [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```bash
git clone https://github.com/Baranchyck/SteamTracker.git
cd SteamTracker
dotnet run --project SteamTracker/SteamTracker.UI
```

### 2. Підключи Steam (лише перший раз)

Відкриється вікно «Підключи Steam»:

1. Натисни «Отримати ключ на сайті Steam →» — відкриється https://steamcommunity.com/dev/apikey. Увійди в Steam, у полі «Domain» напиши `localhost` і скопіюй ключ.
2. Встав ключ і натисни «Зберегти». Застосунок перевірить його у Steam і збереже зашифрованим (DPAPI) у `%LocalAppData%\SteamTracker\steam-api-key.bin`. Більше вводити не треба.

Немає ключа або інтернету — натисни «Подивитися без ключа»: усі екрани відкриються на тестових даних (`test_player`).

### 3. Увійди через Steam

У вікні входу натисни «Увійти через Steam». У браузері відкриється сторінка Steam — увійди там своїм акаунтом (пароль бачить лише Steam, застосунок отримує тільки SteamID). Після цього відкриється головне вікно з твоїми іграми й друзями.

Наступні запуски відкривають застосунок одразу, без входу, доки не натиснеш «Вийти».

> Деякі дані видно, лише якщо в налаштуваннях приватності Steam відкриті «Ігрові подробиці» і «Список друзів». Інакше застосунок покаже підказку, що саме відкрити.

### Для розробників

- **Змінити ключ** — видали `%LocalAppData%\SteamTracker\steam-api-key.bin` і запусти застосунок знову.
- **Ключ через user-secrets** (тоді вікно ключа не з'являється). З папки `SteamTracker/`:

  ```bash
  dotnet user-secrets set "Steam:ApiKey" "<твій ключ>" --project SteamTracker.UI
  ```

  Секрет зберігається поза репозиторієм, у `%APPDATA%\Microsoft\UserSecrets\`. **Ключ ніколи не комітимо.**
- **Ключ через `appsettings.json`.** Скопіюй `SteamTracker.UI/appsettings.example.json` в `appsettings.json` (поруч із `.exe` або в `SteamTracker.UI/` перед `dotnet build`), впиши ключ і постав `"UseFakes": false`. Файл є в `.gitignore`, а `dotnet publish` його навмисно не копіює. Якщо ключ задано в обох місцях, user-secrets мають пріоритет.
- **Одразу тестові дані, без вікна ключа** — `{ "UseFakes": true }` в `appsettings.json`. Додаткові прапорці (шаблон — [appsettings.example.json](SteamTracker/SteamTracker.UI/appsettings.example.json)):

  | Ключ | Що робить |
  |---|---|
  | `Fakes:HasSavedSession` | `true` — при старті користувач уже залогінений |
  | `Fakes:SimulateFailure` | `true` — вхід завершується помилкою |

### Логи

Застосунок пише журнал у `%LocalAppData%\SteamTracker\logs\steamtracker-yyyyMMdd.log` (новий файл щодня, поза репозиторієм). Рівні:

- `Information` — старт/завершення застосунку, вхід, вихід, відновлення сесії;
- `Warning` — очікувані збої: приватний профіль або бібліотека, `appdetails` не повернув ціни, неповна конфігурація;
- `Error` — винятки (Steam API недоступний, помилка ініціалізації БД чи DI-контейнера, непередбачена помилка на екрані) разом зі стеком.

Ключ Steam API і параметр `key=` в URL маскуються як `***`; SteamID і ніки в лог не пишуться.

### Збірка

```bash
dotnet build SteamTracker/SteamTracker.sln
```

---

## Тестування

```bash
dotnet test SteamTracker/SteamTracker.sln
```

- **Модульні тести** (xUnit) перевіряють бізнес-логіку сервісів (`AuthService`, `LibraryService`), розбір відповідей Steam OpenID і конфігурацію. Залежності (`ISteamApiClient`, репозиторії) підмінюються через Moq, тож тести не ходять у мережу.
- **Інтеграційні тести** репозиторіїв працюють зі справжньою SQLite у тимчасовому файлі.
- **CI** ([ci.yml](.github/workflows/ci.yml)) збирає рішення і проганяє всі тести на `windows-latest` для кожного push і PR у `main`. Steam API ключ для тестів не потрібен.
- **UI** перевіряється вручну на фейкових сервісах (`"UseFakes": true`), де можна відтворити всі стани: успішний вхід, скасування, помилку, збережену сесію.

Детальніше: [стратегія тестування](docs/testing.md) — рівні тестів, що не тестуємо автоматично і чому, обов'язкові крайові ситуації, правила для PR.

---

## Архітектура

Шарова архітектура (Clean/Onion): UI не звертається до Steam API чи бази напряму, а лише через сервіси; шари спілкуються через інтерфейси з `Domain`.

```text
┌──────────────────────────────────────────────────────────┐
│                     SteamTracker.UI                      │
│      (WPF / XAML, DI-контейнер, вікна, екрани, фейки)    │
└────────────────────────────┬─────────────────────────────┘
                             │ calls
                             ▼
┌──────────────────────────────────────────────────────────┐
│                  SteamTracker.Services                   │
│        (бізнес-логіка, кеш у пам'яті, конфігурація)      │
└──────────────┬─────────────────────────────┬─────────────┘
               │ uses                        │ uses
               ▼                             ▼
┌─────────────────────────────┐ ┌──────────────────────────┐
│   SteamTracker.DataAccess   │ │ SteamTracker.Integrations│
│   (ADO.NET, репозиторії)    │ │ (Web API, Store, OpenID) │
└──────────────┬──────────────┘ └────────────┬─────────────┘
               │ references                  │ references
               ▼                             ▼
┌──────────────────────────────────────────────────────────┐
│                   SteamTracker.Domain                    │
│          (моделі, інтерфейси, винятки)                   │
└──────────────────────────────────────────────────────────┘
```

Детальніше: [документ архітектури](docs/architecture.md) — правила залежностей, режим `UseFakes`, кешування, ключові рішення; [діаграми класів](docs/diagrams/class-diagram.md); [діаграми послідовності](docs/diagrams/sequence-diagrams.md); [модель даних](docs/db-model.md).

### Структура репозиторію

```text
SteamTracker/
├── .github/workflows/            # CI: збірка, тести, перевірки якості й безпеки, публікація збірки
├── docs/                         # документація проєкту, скриншоти (docs/screenshots)
├── README.md
└── SteamTracker/
    ├── SteamTracker.sln
    ├── SteamTracker.Domain/          # моделі, інтерфейси, винятки
    ├── SteamTracker.Services/        # бізнес-логіка: сервіс на кожен модуль, кеш у пам'яті
    ├── SteamTracker.Integrations/    # Steam Web API, Steam Store (ціни), Steam OpenID
    ├── SteamTracker.DataAccess/      # SQLite через ADO.NET, репозиторії
    ├── SteamTracker.UI/              # WPF-клієнт
    │   ├── Windows/                  #   вікна: вхід, головне, ключ Steam, помилка
    │   ├── Views/                    #   екрани модулів усередині головного вікна
    │   ├── Styles/                   #   кольори, текст, контроли
    │   ├── Fakes/                    #   фейкові сервіси і тестові дані
    │   ├── Logging/                  #   журнал у файл, глобальний обробник помилок
    │   ├── Security/                 #   зашифроване зберігання ключа Steam
    │   └── ServiceCollectionExtensions.cs  # реєстрація залежностей (DI)
    └── SteamTracker.Tests/           # xUnit + Moq
```

---

## Документація

| Документ | Що всередині |
|---|---|
| [Специфікація MVP](docs/steam-tracker-doc.md) | стек, MVP, функціональні та нефункціональні вимоги, ризики |
| [Історії користувача](docs/steam-tracker-user-stories.md) | сценарії й критерії приймання |
| [Use Case діаграма](docs/diagrams/use-case-diagram.md) | сценарії використання |
| [Діаграми класів](docs/diagrams/class-diagram.md) | сервіси, інтерфейси, інтеграції, репозиторії, екрани |
| [Sequence діаграми](docs/diagrams/sequence-diagrams.md) | вхід і сесія, Achievement Planner, Matchmaker, ціна за годину з фолбеком |
| [UI Flow](docs/UI_FLOW.md) | стани вікон і переходи між ними |
| [Архітектура](docs/architecture.md) | 6 проєктів і правила залежностей, composition root, `UseFakes`, кешування, ключові рішення |
| [Модель даних](docs/db-model.md) | таблиці `Users` і `Settings`, ER-діаграми; [SQL-схема](docs/schema.sql) |
| [Стратегія тестування](docs/testing.md) | рівні тестів, крайові ситуації, правила для PR, запуск тестів і CI |
| [Перевірка станів екранів](docs/ui-states-check.md) | стани «дані / порожньо / приватний / помилка» кожного екрана |
| [Фінальне тестування](docs/final-testing.md) | критерії приймання на справжньому акаунті, знайдені баги й розбіжності |
| [Обробка помилок і журналювання](docs/error-handling.md) | що бачить користувач і що потрапляє в журнал при кожному збої; глобальні обробники |
| [Безпека](docs/security.md) | ризики й заходи, перевірка історії git на витік ключа, SQL-ін'єкції, секрет-скан у CI |
| [Презентація](docs/Steam_Tracker.pptx) | проблема, ідея, конкуренти |

## Дизайн

[Макет у Figma](https://www.figma.com/design/6Z4XOLw3wlAcGxuiU5hB24/Steam-Tracker-%E2%80%94-MVP-UI?node-id=0-1&t=vKiXKCWZm9q1LLVx-1)
