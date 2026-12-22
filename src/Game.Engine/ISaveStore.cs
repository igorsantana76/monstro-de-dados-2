namespace Game.Engine;

/// <summary>Where the platform keeps the save text. Both calls must never throw.</summary>
public interface ISaveStore
{
    string? Load();
    void Save(string text);
}

public sealed class FileSaveStore(string path) : ISaveStore
{
    public string? Load()
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public void Save(string text)
    {
        try
        {
            File.WriteAllText(path + ".tmp", text);
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"save failed: {e.Message}"); }
    }
}
