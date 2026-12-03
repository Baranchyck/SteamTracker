using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace SteamTracker.UI.Logging;

// Останній рубіж (#90): винятки, які ніхто не перехопив, не губляться мовчки, а потрапляють у лог.
// Логіка винесена з App, щоб її можна було покрити тестами без запуску WPF.
public sealed class GlobalExceptionHandler
{
    public const string ErrorTitle = "Щось пішло не так";

    public const string ErrorMessage =
        "Сталася непередбачена помилка, але застосунок працює далі. Якщо вона повториться, перезапусти застосунок.";

    // Логер створюється не одразу (після вікна з ключем), тому беремо його в момент помилки
    private readonly Func<ILogger> _logger;
    private readonly Action<string, string> _showError;

    // Критичний виняток з UI-потоку потім ще раз приходить в AppDomain.UnhandledException — двічі не пишемо
    private Exception? _lastCritical;

    /// <param name="showError">Показати користувачу повідомлення (заголовок, текст) — вікно з #102.</param>
    public GlobalExceptionHandler(Func<ILogger> logger, Action<string, string> showError)
    {
        _logger = logger;
        _showError = showError;
    }

    /// <summary>Виняток в UI-потоці (Application.DispatcherUnhandledException).</summary>
    /// <returns>true — оброблено, застосунок працює далі; false — дати йому впасти.</returns>
    public bool HandleDispatcherException(Exception exception)
    {
        if (IsCritical(exception))
        {
            _lastCritical = exception;
            _logger().LogCritical(exception, "Критична необроблена помилка в UI-потоці, застосунок буде закрито");
            return false;
        }

        _logger().LogError(exception, "Необроблена помилка в UI-потоці, застосунок працює далі");

        try
        {
            _showError(ErrorTitle, ErrorMessage);
        }
        catch (Exception showException)
        {
            // Вікно помилки само не повинно стати новою необробленою помилкою
            _logger().LogError(showException, "Не вдалося показати вікно помилки");
        }

        return true;
    }

    /// <summary>Виняток в іншому потоці (AppDomain.UnhandledException): врятувати застосунок уже не можна, лише записати причину.</summary>
    public void HandleDomainException(object exceptionObject, bool isTerminating)
    {
        if (ReferenceEquals(exceptionObject, _lastCritical))
            return;

        // ExceptionObject не завжди Exception (теоретично інша мова .NET може кинути будь-який об'єкт)
        var exception = exceptionObject as Exception;
        _logger().LogCritical(exception,
            "Необроблена помилка {Type} поза UI-потоком (застосунок завершується: {IsTerminating})",
            exceptionObject.GetType().Name, isTerminating);
    }

    /// <summary>Виняток у задачі, яку ніхто не дочекався (TaskScheduler.UnobservedTaskException).</summary>
    public void HandleUnobservedTaskException(AggregateException exception)
    {
        _logger().LogError(exception, "Необроблена помилка у фоновій задачі");
    }

    // Після цих винятків стан процесу ненадійний: продовжувати роботу небезпечніше, ніж закритися
    public static bool IsCritical(Exception exception) =>
        exception is OutOfMemoryException
            or InsufficientExecutionStackException
            or AccessViolationException
            or SEHException;
}
