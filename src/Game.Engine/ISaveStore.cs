namespace Game.Engine;

/// <summary>Where the platform keeps the save text. Both calls must never throw.</summary>
public interface ISaveStore
{
    string? Load();
    void Save(string text);
    /// <summary>Puts aside, on the device, a save whose progress is about to start over. The first one kept stays.</summary>
    void Keep(string old) { }
}

public sealed class FileSaveStore(string path) : ISaveStore
{
    public string? Load()
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public void Keep(string old)
    {
        try { if (!File.Exists(path + ".before-0.2.0")) File.WriteAllText(path + ".before-0.2.0", old); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"old save not kept: {e.Message}"); }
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
