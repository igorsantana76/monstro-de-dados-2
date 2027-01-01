using System.Text.Json;

namespace Game.Core;

/// <summary>Options, progress and changed settings together, as text the person can keep or take to another device.</summary>
public sealed class Backup
{
    private const string ThisGame = "monstro-de-dados-2";

    public string Game { get; set; } = "";
    public Profile? Save { get; set; }
    /// <summary>The changes made in Ajustes, as <see cref="ContentStore.Export"/> writes them.</summary>
    public string Changes { get; set; } = "";

    public static string Write(Profile save, string changes) =>
        JsonSerializer.Serialize(new Backup { Game = ThisGame, Save = save, Changes = changes }, ProfileJson.Default.Backup);

    /// <summary>Null when the text is not a whole backup of this game.</summary>
    public static Backup? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            string body = text.Trim().TrimStart('\uFEFF');
            bool hadAccount = Profile.HasAccountVersion(body);
            Backup? b = JsonSerializer.Deserialize(body, ProfileJson.Default.Backup);
            if (b is not { Game: ThisGame, Save: not null } || !b.Save.Usable(hadAccount)) return null;
            b.Changes ??= "";
            return b;
        }
        catch (JsonException) { return null; }
    }
}
