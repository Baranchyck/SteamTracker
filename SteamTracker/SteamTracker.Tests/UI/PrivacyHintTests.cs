using SteamTracker.UI.Views;

namespace SteamTracker.Tests.UI;

public class PrivacyHintTests
{
    // Назви пунктів як в українському Steam, без англійських «Game details → Public» (знайдено у фінальному тестуванні #95)
    [Theory]
    [InlineData(PrivacyHint.GameDetails, "«Ігрові подробиці»")]
    [InlineData(PrivacyHint.FriendsList, "«Список друзів»")]
    public void Hint_UsesUkrainianSteamNames(string hint, string item)
    {
        Assert.Contains("Налаштування приватності", hint);
        Assert.Contains(item, hint);
        Assert.DoesNotMatch("[A-Za-z]{2,}", hint.Replace("Steam", ""));
    }
}
