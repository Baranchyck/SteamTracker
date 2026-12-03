using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SteamTracker.Domain.Abstractions;
using SteamTracker.Domain.Exceptions;
using SteamTracker.Domain.Models;

namespace SteamTracker.Services.SteamIds;

public class SteamIdResolver : ISteamIdResolver
{
    public const int MaxInputLength = SteamIdInput.MaxLength;

    private readonly ISteamApiClient _steamApi;
    private readonly ILogger<SteamIdResolver> _logger;

    // Логер необов'язковий: у тестах сервіс створюється без нього (NullLogger), DI підставляє справжній
    public SteamIdResolver(ISteamApiClient steamApi, ILogger<SteamIdResolver>? logger = null)
    {
        _steamApi = steamApi;
        _logger = logger ?? NullLogger<SteamIdResolver>.Instance;
    }

    public async Task<SteamIdResolveResult> ResolveAsync(string input, CancellationToken ct = default)
    {
        var original = input ?? string.Empty;

        var parsed = SteamIdInput.Parse(original);
        if (parsed.Error is { } error)
            return SteamIdResolveResult.Fail(original, error, parsed.Message!);

        if (parsed.SteamId is not null)
            return SteamIdResolveResult.Ok(original, parsed.SteamId);

        string? steamId;
        try
        {
            // Екранування — у клієнті (Uri.EscapeDataString), а SteamIdInput уже відсік зайве
            steamId = await _steamApi.ResolveVanityUrlAsync(parsed.Vanity!, ct);
        }
        catch (SteamApiException ex)
        {
            // Сам нік не пишемо — це введені користувачем дані
            _logger.LogError(ex, "SteamIdResolver: ResolveVanityURL не відповів");
            return SteamIdResolveResult.Fail(original, SteamIdResolveError.SteamUnavailable,
                "Steam не відповідає, спробуйте пізніше.");
        }

        if (steamId is null)
            return SteamIdResolveResult.Fail(original, SteamIdResolveError.NotFound,
                $"Профіль з ніком \"{parsed.Vanity}\" не знайдено.");

        // Не довіряємо відповіді наосліп: далі цей id піде в інші запити
        if (!IsSteamId64(steamId))
        {
            _logger.LogWarning("SteamIdResolver: Steam повернув некоректний SteamID для vanity URL");
            return SteamIdResolveResult.Fail(original, SteamIdResolveError.SteamUnavailable,
                "Steam повернув некоректний SteamID.");
        }

        return SteamIdResolveResult.Ok(original, steamId);
    }

    public static bool IsSteamId64(string value) => SteamIdInput.IsSteamId64(value);
}
