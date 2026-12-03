using SteamTracker.Domain.Models;
using SteamTracker.Services.SteamIds;

namespace SteamTracker.Tests.SteamIds;

// Посилання, довжина й некоректні SteamID докладно перевірені в SteamIdResolverTests: правила там ті самі
public class SteamIdInputTests
{
    private const string ValidId = "76561197960287930";

    [Theory]
    [InlineData(ValidId)]
    [InlineData("  " + ValidId + " ")]
    [InlineData("https://steamcommunity.com/profiles/" + ValidId + "/")]
    public void Parse_SteamIdOrProfileUrl_GivesSameSteamId(string input)
    {
        var parsed = SteamIdInput.Parse(input);

        Assert.True(parsed.IsValid);
        Assert.Equal(ValidId, parsed.SteamId);
        Assert.Null(parsed.Vanity);
    }

    [Theory]
    [InlineData("gabelogannewell", "gabelogannewell")]
    [InlineData("https://steamcommunity.com/id/gabelogannewell", "gabelogannewell")]
    [InlineData("https://steamcommunity.com/id/12345", "12345")]   // нік із самих цифр — це нік, а не SteamID
    public void Parse_Nickname_GivesVanityWithoutSteamId(string input, string expected)
    {
        var parsed = SteamIdInput.Parse(input);

        Assert.True(parsed.IsValid);
        Assert.Equal(expected, parsed.Vanity);
        Assert.Null(parsed.SteamId);
    }

    [Theory]
    [InlineData(null, SteamIdResolveError.Empty)]
    [InlineData("a", SteamIdResolveError.InvalidFormat)]
    [InlineData("Невідомий гравець", SteamIdResolveError.InvalidFormat)]
    [InlineData("<script>", SteamIdResolveError.InvalidFormat)]
    [InlineData("steamcommunity.com/id/abc\n?x", SteamIdResolveError.InvalidFormat)]   // перенос рядка всередині
    [InlineData("12345", SteamIdResolveError.InvalidSteamId)]
    [InlineData("https://evil.com/id/abc", SteamIdResolveError.ForeignHost)]
    public void Parse_BadInput_GivesErrorWithMessage(string? input, SteamIdResolveError expected)
    {
        var parsed = SteamIdInput.Parse(input);

        Assert.False(parsed.IsValid);
        Assert.Equal(expected, parsed.Error);
        Assert.False(string.IsNullOrWhiteSpace(parsed.Message));
    }
}
