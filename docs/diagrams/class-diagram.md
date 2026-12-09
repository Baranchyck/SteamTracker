# Діаграми класів

Фінальний стан коду в `main`. Показано інтерфейси з `SteamTracker.Domain/Abstractions`, їхні реалізації та залежності. Логер (`ILogger<T>`) є в конструкторі кожного сервісу, на діаграмах його не показано.

## 1. Сервіси та їхні залежності

Кожен сервіс залежить лише від інтерфейсів із `Domain`. Конкретні класи з `Integrations` і `DataAccess` підставляє DI-контейнер у `UI` (`ServiceCollectionExtensions`).

```mermaid
classDiagram
    direction LR

    class IAuthService {
        <<interface>>
        +SteamProfile? CurrentUser
        +event CurrentUserChanged
        +TryRestoreSessionAsync(ct) Task~SteamProfile?~
        +LoginAsync(ct) Task~SteamProfile~
        +LogoutAsync() Task
    }
    class ILibraryService {
        <<interface>>
        +GetMyLibraryAsync(filter, ct) Task~ServiceResult~IReadOnlyList~OwnedGame~~~
    }
    class IAchievementService {
        <<interface>>
        +GetGamesInProgressAsync(ct) Task~ServiceResult~IReadOnlyList~AchievementGameProgress~~~
        +GetPlanAsync(appId, ct) Task~ServiceResult~AchievementPlan~~
        +BuildRoadmap(plan, targetPointsUp) RoadmapResult
    }
    class IComparisonService {
        <<interface>>
        +GetComparisonAsync(appId, ct) Task~ServiceResult~GameComparison~~
    }
    class IFriendsRadarService {
        <<interface>>
        +GetFriendsAsync(filter, ct) Task~ServiceResult~IReadOnlyList~PlayerPresence~~~
    }
    class IMatchmakerService {
        <<interface>>
        +MinParticipants = 2$
        +MaxParticipants = 8$
        +FindCommonGamesAsync(inputs, ct) Task~ServiceResult~MatchResult~~
    }
    class IPriceAnalyzerService {
        <<interface>>
        +GetAnalysisAsync(ct) Task~ServiceResult~PriceAnalysis~~
    }
    class IProfileStatusService {
        <<interface>>
        +GetCurrentStatusAsync(ct) Task~PlayerPresence?~
    }
    class ISteamIdResolver {
        <<interface>>
        +ResolveAsync(input, ct) Task~SteamIdResolveResult~
    }

    class AuthService
    class LibraryService {
        -MemoryCache _cache
    }
    class AchievementService {
        +MaxParallelRequests = 4$
        -MemoryCache _cache
    }
    class ComparisonService {
        +MaxParallelRequests = 4$
        -MemoryCache _cache
    }
    class FriendsRadarService
    class MatchmakerService {
        +MaxParallelRequests = 4$
        +MaxInputs = 16$
    }
    class PriceAnalyzerService {
        +TopSize = 5$
        -MemoryCache _cache
    }
    class ProfileStatusService
    class SteamIdResolver

    IAuthService <|.. AuthService
    ILibraryService <|.. LibraryService
    IAchievementService <|.. AchievementService
    IComparisonService <|.. ComparisonService
    IFriendsRadarService <|.. FriendsRadarService
    IMatchmakerService <|.. MatchmakerService
    IPriceAnalyzerService <|.. PriceAnalyzerService
    IProfileStatusService <|.. ProfileStatusService
    ISteamIdResolver <|.. SteamIdResolver

    class ISteamApiClient {
        <<interface>>
    }
    class IStoreClient {
        <<interface>>
    }
    class ISteamOpenIdAuthenticator {
        <<interface>>
    }
    class IUserRepository {
        <<interface>>
    }
    class ISettingsRepository {
        <<interface>>
    }

    AuthService --> ISteamOpenIdAuthenticator
    AuthService --> ISteamApiClient
    AuthService --> IUserRepository
    AuthService --> ISettingsRepository
    LibraryService --> ISteamApiClient
    LibraryService --> IAuthService
    AchievementService --> ISteamApiClient
    AchievementService --> IAuthService
    ComparisonService --> ISteamApiClient
    ComparisonService --> IAuthService
    FriendsRadarService --> ISteamApiClient
    FriendsRadarService --> IAuthService
    MatchmakerService --> ISteamApiClient
    MatchmakerService --> IAuthService
    MatchmakerService --> ISteamIdResolver
    PriceAnalyzerService --> ILibraryService
    PriceAnalyzerService --> IStoreClient
    ProfileStatusService --> ISteamApiClient
    ProfileStatusService --> IAuthService
    SteamIdResolver --> ISteamApiClient
```

`IAuthService.CurrentUser` — джерело SteamID поточного користувача для всіх інших сервісів; без входу вони повертають `Error` («Спочатку увійдіть через Steam»), не звертаючись до Steam.

## 2. Інтеграції та доступ до даних

```mermaid
classDiagram
    direction TB

    class ISteamApiClient {
        <<interface>>
        +GetPlayerSummaryAsync(steamId, ct) Task~SteamProfile?~
        +GetOwnedGamesAsync(steamId, ct) Task~IReadOnlyList~OwnedGame~?~
        +GetFriendIdsAsync(steamId, ct) Task~IReadOnlyList~string~?~
        +GetPlayerSummariesAsync(steamIds, ct) Task~IReadOnlyList~PlayerPresence~~
        +GetPlayerAchievementsAsync(steamId, appId, ct) Task~IReadOnlyList~PlayerAchievement~?~
        +GetGlobalAchievementPercentagesAsync(appId, ct) Task~IReadOnlyDictionary~string,double~~
        +ResolveVanityUrlAsync(vanity, ct) Task~string?~
    }
    class IStoreClient {
        <<interface>>
        +GetPricesAsync(appIds, ct) Task~IReadOnlyList~GamePrice~~
    }
    class ISteamOpenIdAuthenticator {
        <<interface>>
        +AuthenticateAsync(ct) Task~string~
    }
    class IUserRepository {
        <<interface>>
        +UpsertAsync(profile) Task
        +GetAsync(steamId) Task~SteamProfile?~
    }
    class ISettingsRepository {
        <<interface>>
        +GetAsync(key) Task~string?~
        +SetAsync(key, value) Task
        +DeleteAsync(key) Task
    }
    class IDbConnectionFactory {
        <<interface>>
        +CreateConnection() IDbConnection
    }

    class SteamApiClient {
        -HttpClient _httpClient
        -string _apiKey
    }
    class StoreClient {
        +BatchSize = 50$
        -HttpClient _httpClient
        -string _countryCode
    }
    class SteamOpenIdAuthenticator {
        -HttpClient _http
        -LoginTimeout = 3 хв$
    }
    class LocalCallbackListener {
        +Start()
        +WaitForCallbackAsync(ct) Task~IReadOnlyDictionary~string,string~~
        +Dispose()
    }
    class SteamOpenIdVerifier {
        +VerifyAsync(parameters, ct) Task
    }
    class SteamOpenIdValidator {
        <<static>>
        +ExtractSteamId(parameters, returnTo) string
    }
    class SqliteConnectionFactory {
        +GetDefaultPath() string$
    }
    class DatabaseInitializer {
        +Initialize()
    }
    class SqliteUserRepository
    class SqliteSettingsRepository

    ISteamApiClient <|.. SteamApiClient
    IStoreClient <|.. StoreClient
    ISteamOpenIdAuthenticator <|.. SteamOpenIdAuthenticator
    IUserRepository <|.. SqliteUserRepository
    ISettingsRepository <|.. SqliteSettingsRepository
    IDbConnectionFactory <|.. SqliteConnectionFactory

    SteamOpenIdAuthenticator ..> LocalCallbackListener : створює
    SteamOpenIdAuthenticator ..> SteamOpenIdValidator
    SteamOpenIdAuthenticator ..> SteamOpenIdVerifier
    SqliteUserRepository --> IDbConnectionFactory
    SqliteSettingsRepository --> IDbConnectionFactory
    DatabaseInitializer --> IDbConnectionFactory
```

Контракти про `null`: `null` від `ISteamApiClient` означає «приховано налаштуваннями приватності», порожній список — «даних немає». Мережевий збій — `SteamApiException`. `IStoreClient` винятків не кидає взагалі: appid без ціни просто відсутній у результаті.

## 3. Результат сервісу

```mermaid
classDiagram
    class ServiceResult~T~ {
        <<record>>
        +T? Value
        +DataStatus Status
        +string? Message
    }
    class DataStatus {
        <<enumeration>>
        Available
        Private
        Error
    }
    ServiceResult~T~ --> DataStatus
```

| `Status` | Коли | Що показує UI |
| --- | --- | --- |
| `Available` | дані отримано (зокрема порожній список) | дані або «порожньо»; якщо є `Message` — частковий фолбек (немає цін, немає глобальних %) |
| `Private` | профіль, бібліотека, список друзів чи статистика приховані | пояснення, що змінити в налаштуваннях приватності Steam |
| `Error` | немає входу, некоректний ввід, Steam недоступний | `Message` для користувача; деталі — у журналі |

## 4. UI: екрани й сервіси

```mermaid
classDiagram
    direction LR
    class MainWindow
    class LoginWindow
    class ViewFactory
    class HomeView
    class LibraryView
    class AchievementPlannerView
    class ComparisonView
    class FriendsRadarView
    class MatchmakerView

    MainWindow --> IAuthService
    MainWindow --> IProfileStatusService
    MainWindow --> ViewFactory
    LoginWindow --> IAuthService
    ViewFactory ..> HomeView : за Tag
    ViewFactory ..> LibraryView
    ViewFactory ..> AchievementPlannerView
    ViewFactory ..> ComparisonView
    ViewFactory ..> FriendsRadarView
    ViewFactory ..> MatchmakerView

    HomeView --> ILibraryService
    HomeView --> IAuthService
    HomeView --> IFriendsRadarService
    LibraryView --> ILibraryService
    AchievementPlannerView --> IAchievementService
    ComparisonView --> ILibraryService
    ComparisonView --> IComparisonService
    FriendsRadarView --> IFriendsRadarService
    MatchmakerView --> IMatchmakerService
    MatchmakerView --> IFriendsRadarService
    MatchmakerView --> IAuthService
```

Екрани залежать тільки від інтерфейсів сервісів. У режимі `UseFakes` ті самі інтерфейси реалізують класи з `UI/Fakes` (`FakeLibraryService`, `FakeMatchmakerService`, …), тому екрани про режим не знають.
