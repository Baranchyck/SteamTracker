using System.Text;
using SteamTracker.UI.Security;

namespace SteamTracker.Tests.Configuration;

public sealed class ApiKeyStoreTests : IDisposable
{
    private const string Key = "0123456789ABCDEF0123456789ABCDEF";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "SteamTrackerTests", Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "key.bin");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Save_ThenLoad_ReturnsSameKey()
    {
        new ApiKeyStore(FilePath).Save(Key);

        Assert.Equal(Key, new ApiKeyStore(FilePath).Load());
    }

    [Fact]
    public void Save_DoesNotWriteKeyAsPlainText()
    {
        new ApiKeyStore(FilePath).Save(Key);

        Assert.DoesNotContain(Key, Encoding.Latin1.GetString(File.ReadAllBytes(FilePath)));
    }

    [Fact]
    public void Load_NoFile_ReturnsNull() => Assert.Null(new ApiKeyStore(FilePath).Load());

    [Fact]
    public void Load_CorruptedFile_ReturnsNull()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FilePath, "not encrypted");

        Assert.Null(new ApiKeyStore(FilePath).Load());
    }
}
