namespace Game.Engine;

/// <summary>Where the platform keeps the save text. Both calls must never throw.</summary>
public interface ISaveStore
{
    string? Load();
    void Save(string text);
    /// <summary>Puts aside, on the device, a save whose progress is about to start over. The first one kept stays.</summary>
    void Keep(string old) { }
}

/// <param name="renameReplaces">Whether the system lets a file be renamed over another; the Switch does not, and every save after the first was lost.</param>
public sealed class FileSaveStore(string path, bool renameReplaces = true) : ISaveStore
{
    public string? Load()
    {
        try
        {
            if (File.Exists(path)) return File.ReadAllText(path);
            // Closed between taking the old one away and putting the new one in its place.
            return !renameReplaces && File.Exists(path + ".tmp") ? File.ReadAllText(path + ".tmp") : null;
        }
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
            if (!renameReplaces) File.Delete(path);
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"save failed: {e.Message}"); }
    }
}
