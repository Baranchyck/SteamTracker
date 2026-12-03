using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SteamTracker.Domain.Abstractions;
using SteamTracker.Domain.Exceptions;
using SteamTracker.Domain.Models;

namespace SteamTracker.Services.Profile;

public class ProfileStatusService : IProfileStatusService
{
    private readonly ISteamApiClient _steamApi;
    private readonly IAuthService _auth;
    private readonly ILogger<ProfileStatusService> _logger;

    // Логер необов'язковий: у тестах сервіс створюється без нього (NullLogger), DI підставляє справжній
    public ProfileStatusService(ISteamApiClient steamApi, IAuthService auth, ILogger<ProfileStatusService>? logger = null)
    {
        _steamApi = steamApi;
        _auth = auth;
        _logger = logger ?? NullLogger<ProfileStatusService>.Instance;
    }

    public async Task<PlayerPresence?> GetCurrentStatusAsync(CancellationToken ct = default)
    {
        var user = _auth.CurrentUser;
        if (user is null)
            return null;

        try
        {
            // GetPlayerSummaries віддає personastate і поточну гру; GetPlayerSummary (SteamProfile) — ні
            var summaries = await _steamApi.GetPlayerSummariesAsync(new[] { user.SteamId }, ct);
            return summaries.FirstOrDefault(p => p.SteamId == user.SteamId);
        }
        catch (SteamApiException ex)
        {
            // Статус — не критична інформація: картка покаже запасний текст, а наступне оновлення спробує знову.
            // Тому Warning, а не Error (#90)
            _logger.LogWarning(ex, "ProfileStatus: не вдалося оновити статус профілю, показано запасний текст");
            return null;
        }
    }
}
