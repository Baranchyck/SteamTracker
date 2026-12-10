using System.Globalization;

namespace SteamTracker.UI.Views.Achievements;

/// <summary>Перевірка числа в калькуляторі цілі: ціле від 1 до максимуму, без знаків, ком і букв.</summary>
internal static class GoalInput
{
    /// <summary>Більше 100 пунктів підняти не можна за жодного прогресу; усе, що доводить до 100%, — це всі незакриті.</summary>
    public const int MaxPoints = 100;

    public static bool TryParse(string text, int maxPoints, out int points) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out points)
        && points >= 1
        && points <= maxPoints;
}
