using Game.Engine;

namespace Game.Screen.Tests;

public class SaveStoreTests
{
    /// <summary>On the Switch a file cannot be renamed over another: the old save goes away first, and what waits beside it is read when the console is turned off in between.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EverySaveReplacesTheOneBefore(bool renameReplaces)
    {
        string folder = Directory.CreateTempSubdirectory("save").FullName, path = Path.Combine(folder, "save.json");
        try
        {
            var store = new FileSaveStore(path, renameReplaces);
            Assert.Null(store.Load());
            store.Save("one");
            store.Save("two");
            Assert.Equal("two", store.Load());
            Assert.False(File.Exists(path + ".tmp"));
            File.Move(path, path + ".tmp");
            Assert.Equal(renameReplaces ? null : "two", store.Load());
        }
        finally { Directory.Delete(folder, true); }
    }
}
