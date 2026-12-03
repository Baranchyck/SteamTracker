using SteamTracker.UI.Views.Achievements;

namespace SteamTracker.Tests.UI;

public class GoalInputTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("30", 30)]     // рівно максимум
    [InlineData(" 10 ", 10)]   // пробіли навколо не заважають
    public void TryParse_WithinRange_GivesNumber(string text, int expected)
    {
        Assert.True(GoalInput.TryParse(text, maxPoints: 30, out var points));
        Assert.Equal(expected, points);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("31")]         // більше за максимум
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("1,5")]
    [InlineData("1 0")]
    [InlineData("abc")]        // вставлено з буфера
    [InlineData("99999999999")] // не влазить в int
    public void TryParse_BadInput_IsRejected(string text) =>
        Assert.False(GoalInput.TryParse(text, maxPoints: 30, out _));
}
