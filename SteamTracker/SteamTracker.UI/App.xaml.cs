using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SteamTracker.DataAccess;
using SteamTracker.Domain.Abstractions;
using SteamTracker.Domain.Exceptions;
using SteamTracker.Domain.Models;
using SteamTracker.Integrations.SteamApi;
using SteamTracker.Services.Configuration;
using SteamTracker.UI.Logging;
using SteamTracker.UI.Security;
using SteamTracker.UI.Windows;

namespace SteamTracker.UI;

public partial class App : Application
{
    private const string SetupHelpUrl = "https://github.com/Baranchyck/SteamTracker#запуск-зі-справжнім-steam";

    private ServiceProvider? _provider;
    private ILoggerFactory? _loggerFactory;
    private ILogger? _logger;

    public IServiceProvider Services => _provider
        ?? throw new InvalidOperationException("Контейнер ще не ініціалізовано.");

    private IAuthService Auth => Services.GetRequiredService<IAuthService>();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Першим ділом: помилка може статися де завгодно далі, навіть у вікні з ключем
        SubscribeToUnhandledExceptions();

        IConfiguration configuration;
        try
        {
            configuration = BuildConfiguration();
        }
        catch (Exception ex)
        {
            _loggerFactory = LoggingSetup.CreateLoggerFactory(new ConfigurationBuilder().Build());
            _logger = _loggerFactory.CreateLogger<App>();
            // Лише тип: текст винятку може містити шматок файлу, а ключ, який треба замаскувати, ще не прочитано
            _logger.LogError("Не вдалося прочитати appsettings.json: {Error}", ex.GetType().Name);
            Fail("Не вдалося прочитати налаштування",
                "У файлі appsettings.json помилка. Перевір лапки, коми й дужки або заново скопіюй appsettings.example.json.",
                SetupHelpUrl);
            return;
        }

        if (NeedsApiKey(configuration))
        {
            var completed = AddApiKey(configuration);
            if (completed is null)
            {
                // Вікно з ключем просто закрили
                Shutdown();
                return;
            }

            configuration = completed;
        }

        // Після ключа: логер маскує його в записах, тож має його знати.
        // Тимчасовий логер (якщо помилка сталася ще до цього місця) більше не потрібен
        _loggerFactory?.Dispose();
        _loggerFactory = LoggingSetup.CreateLoggerFactory(configuration);
        var logger = _logger = _loggerFactory.CreateLogger<App>();

        try
        {
            logger.LogInformation("SteamTracker запущено (fakes: {UseFakes})",
                configuration.GetValue<bool>(ServiceCollectionExtensions.UseFakesKey));

            _provider = new ServiceCollection()
                .AddAppLogging(_loggerFactory)
                .AddSteamTracker(configuration)
                .BuildServiceProvider(new ServiceProviderOptions
                {
                    // Невирішена залежність падає тут, а не при першому кліку в UI.
                    ValidateOnBuild = true,
                    ValidateScopes = true
                });
        }
        catch (ConfigurationMissingException ex)
        {
            // Очікуваний збій налаштування (немає ключа), а не баг — стек не потрібен
            logger.LogWarning("Конфігурація неповна: {Message}", ex.Message);
            Fail("Потрібен ключ Steam API", "Додай ключ за інструкцією і запусти застосунок знову.", SetupHelpUrl);
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не вдалося зібрати контейнер залежностей");
            Fail("Не вдалося запустити застосунок", "Перевір значення в appsettings.json.\n\n" + ErrorWindow.LogHint);
            return;
        }

        try
        {
            _provider.GetRequiredService<DatabaseInitializer>().Initialize();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не вдалося ініціалізувати базу даних");
            Fail("Не вдалося відкрити базу даних",
                "Перевір, чи є місце на диску і чи не запущено застосунок двічі.\n\n" + ErrorWindow.LogHint);
            return;
        }

        Auth.CurrentUserChanged += Auth_CurrentUserChanged;

        // Стартовий флоу: збережена сесія -> головне вікно, інакше -> вхід
        SteamProfile? user = null;
        try
        {
            user = await Auth.TryRestoreSessionAsync();
        }
        catch (Exception ex)
        {
            // Не критично: користувач просто увійде ще раз
            logger.LogError(ex, "Не вдалося відновити сесію");
        }

        if (user is null)
        {
            ShowLoginWindow();
        }
        else
        {
            ShowMainWindow();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logger?.LogInformation("SteamTracker завершено (код {ExitCode})", e.ApplicationExitCode);
        _provider?.Dispose(); // закриває і singleton-и, і HttpClient
        _loggerFactory?.Dispose(); // останнім: під час Dispose сервіси ще можуть писати в лог
        base.OnExit(e);
    }

    // Необроблені винятки — у лог (#90); що бачить користувач — ErrorWindow (#102)
    private void SubscribeToUnhandledExceptions()
    {
        var handler = new GlobalExceptionHandler(
            GetLogger,
            (title, message) => ErrorWindow.Show(title, message + "\n\n" + ErrorWindow.LogHint));

        DispatcherUnhandledException += (_, args) => args.Handled = handler.HandleDispatcherException(args.Exception);

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            handler.HandleDomainException(args.ExceptionObject, args.IsTerminating);

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            handler.HandleUnobservedTaskException(args.Exception);
            // Інакше виняток вважається "загубленим"; у лог він уже записаний
            args.SetObserved();
        };
    }

    // Помилка може статися ще до основного логера (наприклад, у вікні з ключем) — тоді пишемо тимчасовим.
    // Ключ у запитах до Steam він теж маскує: LogRedactor ховає key= у будь-якому URL
    private ILogger GetLogger() =>
        _logger ??= (_loggerFactory ??= LoggingSetup.CreateLoggerFactory(new ConfigurationBuilder().Build()))
            .CreateLogger<App>();

    private void ShowLoginWindow()
    {
        var login = Services.GetRequiredService<LoginWindow>();
        login.LoggedIn += (_, _) =>
        {
            // Спершу відкриваємо головне вікно, потім закриваємо вікно входу,
            // інакше застосунок завершиться, бо закрилося останнє вікно
            ShowMainWindow();
            login.Close();
        };
        login.Show();
    }

    private void ShowMainWindow()
    {
        MainWindow = Services.GetRequiredService<SteamTracker.UI.Windows.MainWindow>();
        MainWindow.Show();
    }

    // Подія може прийти не з UI-потоку, тому роботу з вікнами передаємо в UI-потік через Dispatcher
    private void Auth_CurrentUserChanged(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            // Користувач вийшов, поки відкрите головне вікно: повертаємось на екран входу
            if (Auth.CurrentUser is null && MainWindow is SteamTracker.UI.Windows.MainWindow main)
            {
                ShowLoginWindow();
                main.Close();
            }
        });
    }

    private void Fail(string title, string message, string? helpUrl = null)
    {
        // Інакше закриття вікна помилки саме завершить застосунок з кодом 0, ніби все гаразд
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        ErrorWindow.Show(title, message, helpUrl);
        Shutdown(1);
    }

    private static bool NeedsApiKey(IConfiguration configuration)
    {
        // Некоректне значення UseFakes тут пропускаємо: про нього скаже збирання контейнера нижче
        var useFakes = configuration[ServiceCollectionExtensions.UseFakesKey];
        var isRealMode = string.IsNullOrEmpty(useFakes) || (bool.TryParse(useFakes, out var value) && !value);
        return isRealMode && !SteamOptions.HasApiKey(configuration);
    }

    /// <summary>Доповнює конфігурацію збереженим або щойно введеним ключем чи демо-режимом; null — користувач відмовився.</summary>
    private IConfiguration? AddApiKey(IConfiguration configuration)
    {
        var store = new ApiKeyStore(ApiKeyStore.GetDefaultPath());
        if (store.Load() is { } saved)
        {
            return Override(configuration, SteamOptions.ApiKeyPath, saved);
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var window = new ApiKeyWindow(key => new SteamApiClient(http, key));

        // Інших вікон ще немає: без цього закриття вікна з ключем завершило б застосунок
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var confirmed = window.ShowDialog() == true;
        ShutdownMode = ShutdownMode.OnLastWindowClose;

        if (!confirmed)
        {
            return null;
        }

        if (window.ApiKey is not { } entered)
        {
            return Override(configuration, ServiceCollectionExtensions.UseFakesKey, "true");
        }

        try
        {
            store.Save(entered);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            // Не збереглося: зараз ключ працює, а наступного разу доведеться ввести його знову
        }

        return Override(configuration, SteamOptions.ApiKeyPath, entered);
    }

    private static IConfiguration Override(IConfiguration configuration, string key, string value) =>
        new ConfigurationBuilder()
            .AddConfiguration(configuration)
            .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })
            .Build();

    // user-secrets додаються останніми, тож на машині розробника перекривають appsettings.json.
    // У зібраному .exe user-secrets немає, і ключ береться з appsettings.json поруч із ним.
    private static IConfiguration BuildConfiguration() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddUserSecrets<App>(optional: true)
            .Build();
}
