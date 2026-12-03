using System.Text.RegularExpressions;
using SteamTracker.Domain.Models;

namespace SteamTracker.Services.SteamIds;

/// <summary>
/// Перевірка формату того, що ввів користувач: SteamID64, посилання на профіль або нік. Без запитів у мережу,
/// тож екран відхиляє поганий ввід одразу, а SteamIdResolver за тими самими правилами — перед запитом у Steam.
/// </summary>
/// <param name="SteamId">Готовий SteamID64; null — введено нік або ввід некоректний.</param>
/// <param name="Vanity">Нік, який ще треба перетворити на SteamID через Steam.</param>
/// <param name="Error">null — ввід коректний.</param>
public sealed record SteamIdInput(string? SteamId, string? Vanity, SteamIdResolveError? Error, string? Message)
{
    // Найдовше легітимне: https://www.steamcommunity.com/id/<32 символи>/ — близько 70.
    // Усе, що значно довше, — сміття, у Steam його не відправляємо.
    public const int MaxLength = 200;

    // Індивідуальні акаунти: universe 1, type 1 → SteamID64 = 7656119xxxxxxxxxx
    private const string IndividualPrefix = "7656119";
    private const int SteamId64Length = 17;

    private const string CommunityHost = "steamcommunity.com";

    private const string ExpectedUrl =
        "Очікується посилання виду steamcommunity.com/profiles/<id> або steamcommunity.com/id/<нік>.";

    // Custom URL у Steam: латиниця, цифри, '_' і '-', до 32 символів.
    // \z, а не $: $ пропускає перенос рядка в кінці
    private static readonly Regex VanityPattern = new(@"^[A-Za-z0-9_-]{2,32}\z", RegexOptions.Compiled);

    public bool IsValid => Error is null;

    public static SteamIdInput Parse(string? input)
    {
        var text = (input ?? string.Empty).Trim();

        if (text.Length == 0)
            return Fail(SteamIdResolveError.Empty, "Введіть SteamID, посилання на профіль або нік.");

        if (text.Length > MaxLength)
            return Fail(SteamIdResolveError.TooLong, "Занадто довгий ввід.");

        if (LooksLikeUrl(text))
            return ParseUrl(text);

        return text.All(char.IsAsciiDigit) ? ParseSteamId64(text) : ParseVanity(text);
    }

    public static bool IsSteamId64(string value) =>
        value.Length == SteamId64Length
        && value.StartsWith(IndividualPrefix, StringComparison.Ordinal)
        && value.All(char.IsAsciiDigit);

    private static SteamIdInput ParseUrl(string url)
    {
        var rest = StripPrefix(url, "https://") ?? StripPrefix(url, "http://") ?? url;
        if (rest.Contains("://", StringComparison.Ordinal))
            return Fail(SteamIdResolveError.InvalidFormat, "Непідтримуване посилання.");

        rest = StripPrefix(rest, "www.") ?? rest;

        // Query і fragment для профілю нічого не значать: ?l=ukrainian, #comments
        var tail = rest.IndexOfAny(new[] { '?', '#' });
        if (tail >= 0)
            rest = rest[..tail];

        var slash = rest.IndexOf('/');
        var host = slash >= 0 ? rest[..slash] : rest;
        if (!host.Equals(CommunityHost, StringComparison.OrdinalIgnoreCase))
            return Fail(SteamIdResolveError.ForeignHost, "Посилання має вести на steamcommunity.com.");

        var segments = slash >= 0
            ? rest[(slash + 1)..].Split('/', StringSplitOptions.RemoveEmptyEntries)
            : Array.Empty<string>();

        if (segments.Length != 2)
            return Fail(SteamIdResolveError.InvalidFormat, ExpectedUrl);

        return segments[0].ToLowerInvariant() switch
        {
            "profiles" => ParseSteamId64(segments[1]),
            "id" => ParseVanity(segments[1]),
            _ => Fail(SteamIdResolveError.InvalidFormat, ExpectedUrl)
        };
    }

    private static SteamIdInput ParseSteamId64(string id) => IsSteamId64(id)
        ? new(id, null, null, null)
        : Fail(SteamIdResolveError.InvalidSteamId,
            $"SteamID64 має складатися з {SteamId64Length} цифр і починатися з {IndividualPrefix}.");

    private static SteamIdInput ParseVanity(string vanity) => VanityPattern.IsMatch(vanity)
        ? new(null, vanity, null, null)
        : Fail(SteamIdResolveError.InvalidFormat,
            "Нік може містити лише латиницю, цифри, '_' і '-' (2–32 символи).");

    private static SteamIdInput Fail(SteamIdResolveError error, string message) => new(null, null, error, message);

    private static bool LooksLikeUrl(string text) =>
        text.Contains('/') || text.Contains("://", StringComparison.Ordinal) || text.Contains('.');

    private static string? StripPrefix(string text, string prefix) =>
        text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? text[prefix.Length..] : null;
}
