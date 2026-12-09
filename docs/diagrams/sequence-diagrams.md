# Діаграми послідовності

Фінальний стан коду в `main`. Усі виклики асинхронні й приймають `CancellationToken`; логування на діаграмах не показано.

1. [Вхід через Steam і відновлення сесії](#1-вхід-через-steam-і-відновлення-сесії)
2. [Achievement Planner](#2-achievement-planner)
3. [Co-op Matchmaker](#3-co-op-matchmaker)
4. [Ціна за годину з фолбеком](#4-ціна-за-годину-з-фолбеком)

---

## 1. Вхід через Steam і відновлення сесії

Застосунок не бачить пароль: вхід відбувається на сторінці Steam у системному браузері, а відповідь приходить на локальний `HttpListener`.

```mermaid
sequenceDiagram
    actor User as Користувач
    participant App as App (UI)
    participant Login as LoginWindow
    participant Auth as AuthService
    participant Settings as ISettingsRepository
    participant Users as IUserRepository
    participant OpenId as SteamOpenIdAuthenticator
    participant Browser as Браузер
    participant Steam as Steam (OpenID / Web API)

    App->>Auth: TryRestoreSessionAsync()
    Auth->>Settings: GetAsync("CurrentSteamId")
    alt є SteamID і профіль у таблиці Users
        Auth->>Users: GetAsync(steamId)
        Users-->>Auth: SteamProfile
        Auth-->>App: SteamProfile
        App->>App: показати MainWindow (без мережі)
    else сесії немає
        Auth-->>App: null
        App->>Login: показати LoginWindow
        User->>Login: «Увійти через Steam»
        Login->>Auth: LoginAsync()
        Auth->>OpenId: AuthenticateAsync()
        OpenId->>OpenId: LocalPort.FindFree(), listener.Start()<br/>http://localhost:{port}/callback
        OpenId->>Browser: відкрити steamcommunity.com/openid/login
        User->>Browser: вхід у Steam
        Browser->>OpenId: редирект на /callback з openid.*
        OpenId->>OpenId: SteamOpenIdValidator.ExtractSteamId()
        OpenId->>Steam: check_authentication (SteamOpenIdVerifier)
        Steam-->>OpenId: is_valid:true
        OpenId-->>Auth: SteamID64
        Auth->>Steam: GetPlayerSummaries (ISteamApiClient)
        Steam-->>Auth: SteamProfile
        Auth->>Users: UpsertAsync(profile)
        Auth->>Settings: SetAsync("CurrentSteamId", steamId)
        Auth-->>Login: SteamProfile (+ подія CurrentUserChanged)
        Login->>App: LoggedIn → MainWindow
    end
```

**Збої:**

- користувач скасував вхід або минуло 3 хв — `AuthCancelledException`, вікно входу просто повертається у звичайний стан;
- порт не вдалося слухати, підпис не пройшов перевірку, профіль не отримано — `AuthFailedException`, вікно входу показує «Не вдалося увійти через Steam»;
- listener закривається в будь-якому разі (`using`), тому повторний вхід не падає з «адреса вже використовується».

---

## 2. Achievement Planner

Два кроки: список ігор «у процесі» при відкритті екрана, потім план для обраної гри. Roadmap «+N пунктів» рахується без мережі по вже завантаженому плану.

```mermaid
sequenceDiagram
    actor User as Користувач
    participant View as AchievementPlannerView
    participant Svc as AchievementService
    participant Cache as MemoryCache
    participant Api as ISteamApiClient
    participant Steam as Steam Web API

    User->>View: відкрити «Досягнення»
    View->>Svc: GetGamesInProgressAsync()
    Svc->>Cache: games:{steamId}
    alt немає в кеші (TTL 5 хв)
        Svc->>Api: GetOwnedGamesAsync(steamId)
        Api->>Steam: IPlayerService/GetOwnedGames
        Steam-->>Api: games
        Api-->>Svc: OwnedGame[] або null (приватна)
        Svc->>Cache: зберегти
    end
    alt бібліотека прихована
        Svc-->>View: Private
    else
        Note over Svc: лише ігри з HasCommunityVisibleStats
        par до 4 запитів одночасно (SemaphoreSlim)
            Svc->>Api: GetPlayerAchievementsAsync(steamId, appId)
            Api->>Steam: ISteamUserStats/GetPlayerAchievements
            Steam-->>Api: achievements
            Api-->>Svc: PlayerAchievement[] або null
        end
        Svc->>Svc: 0 < отримано < всього, сортувати за % спадання
        Svc-->>View: Available(AchievementGameProgress[])
    end

    User->>View: обрати гру
    View->>Svc: GetPlanAsync(appId)
    Svc->>Cache: achievements:{steamId}:{appId} (TTL 5 хв)
    alt статистика прихована
        Svc-->>View: Private
    else
        Svc->>Cache: global:{appId}
        alt немає в кеші (TTL 1 год)
            Svc->>Api: GetGlobalAchievementPercentagesAsync(appId)
            Api->>Steam: ISteamUserStats/GetGlobalAchievementPercentagesForApp
            alt Steam відповів
                Steam-->>Api: percentages
                Api-->>Svc: ApiName → %
            else SteamApiException
                Api-->>Svc: виняток
                Note over Svc: фолбек: план без сортування,<br/>Message з поясненням
            end
        end
        Svc->>Svc: недосягнуті, найлегші (найбільший %) зверху
        Svc-->>View: Available(AchievementPlan, Message?)
    end

    User->>View: ціль «+N пунктів»
    View->>Svc: BuildRoadmap(plan, N)
    Svc-->>View: RoadmapResult (без мережі)
```

---

## 3. Co-op Matchmaker

Користувач вводить 1–7 інших учасників (SteamID64, посилання на профіль або нік). Запити в Steam — паралельні, але не більше 4 одночасно на всю операцію.

```mermaid
sequenceDiagram
    actor User as Користувач
    participant View as MatchmakerView
    participant Svc as MatchmakerService
    participant Res as ISteamIdResolver
    participant Api as ISteamApiClient
    participant Steam as Steam Web API

    User->>View: ввести учасників, «Знайти»
    View->>Svc: FindCommonGamesAsync(inputs)
    Svc->>Svc: прибрати порожні поля, більше 16 вводів → Error
    Svc->>Svc: throttle = new SemaphoreSlim(4)

    par кожен ввід, під throttle
        Svc->>Res: ResolveAsync(input)
        opt vanity-нік або /id/ посилання
            Res->>Api: ResolveVanityUrlAsync(vanity)
            Api->>Steam: ISteamUser/ResolveVanityURL
            Steam-->>Api: steamid або «не знайдено»
        end
        Res-->>Svc: SteamIdResolveResult (успіх або причина)
    end

    Svc->>Svc: ids = [поточний користувач] + унікальні успішні,<br/>невдалі → InvalidInputs
    Svc->>Api: GetPlayerSummariesAsync(ids)
    Api->>Steam: GetPlayerSummaries (пачка до 100)
    Steam-->>Api: profiles
    Api-->>Svc: PlayerPresence[]
    Svc->>Svc: кого Steam не повернув → InvalidInputs (NotFound)

    alt учасників < 2 або > 8
        Svc-->>View: Error з поясненням
    else
        par кожен учасник, під тим самим throttle
            Svc->>Api: GetOwnedGamesAsync(id)
            Api->>Steam: IPlayerService/GetOwnedGames
            Steam-->>Api: games
            Api-->>Svc: OwnedGame[] або null (прихована)
        end
        alt відкритих бібліотек < 2
            Svc-->>View: Available, CommonGames = [], Message
        else
            Svc->>Svc: перетин appid відкритих бібліотек,<br/>сортування за середнім часом гри
            Svc-->>View: Available(MatchResult)
        end
    end
    View-->>User: спільні ігри, невалідні вводи, учасники з прихованою бібліотекою
```

Будь-який `SteamApiException` усередині (`ServiceCall.RunAsync`) перетворюється на `Error` «Не вдалося отримати дані зі Steam» і пишеться в журнал.

---

## 4. Ціна за годину з фолбеком

`appdetails` — неофіційний ендпоінт Steam Store без SLA і з лімітом ~200 запитів за 5 хв. Його збій не ламає фічу: застосунок показує час гри без цін.

```mermaid
sequenceDiagram
    participant Caller as UI (екран ще не додано, #85)
    participant Svc as PriceAnalyzerService
    participant Lib as ILibraryService
    participant Cache as MemoryCache
    participant Store as StoreClient
    participant StoreApi as store.steampowered.com

    Caller->>Svc: GetAnalysisAsync()
    Svc->>Lib: GetMyLibraryAsync(сорт. за часом)
    Note over Lib: власний кеш 5 хв — без зайвого запиту в Steam
    Lib-->>Svc: ServiceResult<OwnedGame[]>
    alt не Available (приватна / помилка / немає входу)
        Svc-->>Caller: той самий Status і Message
    else
        Svc->>Cache: price:{appId} для кожної гри (TTL 24 год)
        Cache-->>Svc: знайдені ціни + список відсутніх
        opt є відсутні
            Svc->>Store: GetPricesAsync(missing)
            loop пачки по 50 appid
                Store->>StoreApi: /api/appdetails?appids=…&filters=price_overview&cc=ua
                alt 200 OK
                    StoreApi-->>Store: price_overview
                else 429 / мережа / таймаут / битий JSON
                    StoreApi-->>Store: збій
                    Note over Store: зупинитись, повернути вже отримане<br/>(винятків не кидає)
                end
            end
            Store-->>Svc: GamePrice[] (може бути неповний)
            Svc->>Cache: зберегти отримані ціни
        end
        Svc->>Svc: ціна / год для кожної гри,<br/>BestValue (≥ 1 год гри), ExpensiveBarelyPlayed (> медіани, < 2 год)
        alt ціни є не для всіх ігор
            Svc-->>Caller: Available(PriceAnalysis), Message «показано лише час гри»
        else
            Svc-->>Caller: Available(PriceAnalysis)
        end
    end
```

Ціна — поточна в Store (регіон `ua`), а не та, за яку гру купили: Steam API ціну покупки не віддає. Ігри без ціни мають `PriceUnavailable = true`, безкоштовні — `IsFree = true`; ні ті, ні інші не беруть участі в топах.
