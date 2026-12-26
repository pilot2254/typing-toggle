using System.Text;

namespace TypingToggle.Tests;

public sealed class TokenStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly string _path;
    private readonly TokenStore _store;

    public TokenStoreTests()
    {
        _path = Path.Combine(_folder, "token");
        _store = new TokenStore(_path);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    [Fact]
    public void SavesEncrypted()
    {
        _store.Save("fake-token");

        Assert.Equal("fake-token", _store.Load());
        Assert.DoesNotContain("fake-token", Encoding.UTF8.GetString(File.ReadAllBytes(_path)));
    }

    [Fact]
    public void DeleteRemovesToken()
    {
        _store.Delete();
        _store.Save("fake-token");
        _store.Delete();

        Assert.False(File.Exists(_path));
        Assert.Null(_store.Load());
    }

    [Fact]
    public void IgnoresUnreadableFile()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_path, "garbage");

        Assert.Null(_store.Load());
    }
}
