namespace SteamTracker.UI.Views;

/// <summary>
/// Куди йти в Steam, щоб відкрити приховані дані. Одне місце для всіх екранів, щоб підказки не розходились;
/// назви пунктів — як в українському інтерфейсі Steam.
/// </summary>
internal static class PrivacyHint
{
    private const string Path = "Відкрий у Steam: Профіль → Редагувати профіль → Налаштування приватності";

    public const string GameDetails = Path + " → «Ігрові подробиці» → для всіх.";

    public const string FriendsList = Path + " → «Список друзів» → для всіх.";
}
