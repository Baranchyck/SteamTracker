using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Moq;
using SteamTracker.UI.Logging;

namespace SteamTracker.Tests.Logging;

// #90: необроблені винятки потрапляють у лог; некритичні в UI-потоці не закривають застосунок
public class GlobalExceptionHandlerTests
{
    private readonly Mock<ILogger> _logger = new();
    private readonly List<(string Title, string Message)> _shownErrors = new();

    private GlobalExceptionHandler CreateHandler() =>
        new(() => _logger.Object, (title, message) => _shownErrors.Add((title, message)));

    private void VerifyLogged(LogLevel level, Exception? exception, Times times) =>
        _logger.Verify(l => l.Log(
                level,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                exception,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);

    private void VerifyLogged(LogLevel level, Times times) =>
        _logger.Verify(l => l.Log(
                level,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);

    // ---------- UI-потік ----------

    [Fact]
    public void Dispatcher_RegularException_LoggedAsErrorAndApplicationKeepsRunning()
    {
        var exception = new InvalidOperationException("кнопка зламалась");

        var handled = CreateHandler().HandleDispatcherException(exception);

        Assert.True(handled);
        VerifyLogged(LogLevel.Error, exception, Times.Once());
        Assert.Equal(GlobalExceptionHandler.ErrorTitle, Assert.Single(_shownErrors).Title);
    }

    [Fact]
    public void Dispatcher_CriticalException_LoggedAsCriticalAndNotHandled()
    {
        var exception = new OutOfMemoryException();

        var handled = CreateHandler().HandleDispatcherException(exception);

        // Після нестачі пам'яті стан процесу ненадійний — краще закритися, ніж працювати далі
        Assert.False(handled);
        VerifyLogged(LogLevel.Critical, exception, Times.Once());
        Assert.Empty(_shownErrors);
    }

    [Fact]
    public void Dispatcher_ShowingErrorWindowFails_StillHandledAndBothLogged()
    {
        var exception = new InvalidOperationException("перша");
        var handler = new GlobalExceptionHandler(
            () => _logger.Object,
            (_, _) => throw new InvalidOperationException("вікно не відкрилось"));

        var handled = handler.HandleDispatcherException(exception);

        // Вікно помилки само не стає новою необробленою помилкою
        Assert.True(handled);
        VerifyLogged(LogLevel.Error, exception, Times.Once());
        VerifyLogged(LogLevel.Error, Times.Exactly(2));
    }

    [Fact]
    public void Dispatcher_LoggerTakenAtMomentOfError()
    {
        // Основний логер створюється пізніше за обробники (після вікна з ключем)
        ILogger? current = null;
        var handler = new GlobalExceptionHandler(() => current!, (_, _) => { });
        current = _logger.Object;

        handler.HandleDispatcherException(new InvalidOperationException());

        VerifyLogged(LogLevel.Error, Times.Once());
    }

    [Theory]
    [MemberData(nameof(CriticalExceptions))]
    public void IsCritical_ProcessStateExceptions_True(Exception exception) =>
        Assert.True(GlobalExceptionHandler.IsCritical(exception));

    [Theory]
    [MemberData(nameof(RegularExceptions))]
    public void IsCritical_RegularExceptions_False(Exception exception) =>
        Assert.False(GlobalExceptionHandler.IsCritical(exception));

    public static TheoryData<Exception> CriticalExceptions => new()
    {
        new OutOfMemoryException(),
        new InsufficientExecutionStackException(),
        new AccessViolationException(),
        new SEHException()
    };

    public static TheoryData<Exception> RegularExceptions => new()
    {
        new InvalidOperationException(),
        new NullReferenceException(),
        new HttpRequestException(),
        new System.Windows.Markup.XamlParseException()
    };

    // ---------- інші потоки ----------

    [Fact]
    public void Domain_Exception_LoggedAsCritical()
    {
        var exception = new InvalidOperationException("фоновий потік");

        CreateHandler().HandleDomainException(exception, isTerminating: true);

        VerifyLogged(LogLevel.Critical, exception, Times.Once());
    }

    [Fact]
    public void Domain_NonExceptionObject_LoggedWithoutThrowing()
    {
        // Теоретично інша мова .NET може кинути будь-який об'єкт, не лише Exception
        CreateHandler().HandleDomainException("не виняток", isTerminating: true);

        VerifyLogged(LogLevel.Critical, null, Times.Once());
    }

    [Fact]
    public void Domain_SameCriticalAsDispatcher_NotLoggedTwice()
    {
        // Критичний виняток з UI-потоку потім ще раз приходить в AppDomain.UnhandledException
        var exception = new OutOfMemoryException();
        var handler = CreateHandler();

        handler.HandleDispatcherException(exception);
        handler.HandleDomainException(exception, isTerminating: true);

        VerifyLogged(LogLevel.Critical, Times.Once());
    }

    // ---------- фонові задачі ----------

    [Fact]
    public void UnobservedTask_LoggedAsErrorWithException()
    {
        var exception = new AggregateException(new TimeoutException("задача"));

        CreateHandler().HandleUnobservedTaskException(exception);

        VerifyLogged(LogLevel.Error, exception, Times.Once());
    }
}
