using System.Text;
using System.Text.Json;

namespace Game.Core;

public enum SettingKind : byte { Number, Text }

/// <summary>One editable value of a content file, with the comment that explains it.</summary>
/// <param name="Path">Stable address inside the file, such as "tank.hp" or "sectorSeconds.0".</param>
/// <param name="Value">The value as written in the file (strings keep their quotes; an empty stat is null).</param>
/// <param name="Start">Where the value sits in the file, in UTF-8 bytes.</param>
public sealed record Setting(string Path, string Group, string Key, SettingKind Kind, string Value, string Comment, int Start, int Length);

/// <summary>Reads and rewrites single values of the commented JSON files without disturbing anything else.</summary>
public static class Settings
{
    private sealed class Frame
    {
        public required string Name { get; set; }
        public required bool Array { get; init; }
        public int Next;
    }

    public static List<Setting> Parse(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var found = new List<Setting>();
        var frames = new List<Frame>();
        string property = "";
        while (reader.Read())
        {
            Frame? parent = frames.Count > 0 ? frames[^1] : null;
            switch (reader.TokenType)
            {
                case JsonTokenType.PropertyName:
                    property = reader.GetString()!;
                    break;
                case JsonTokenType.StartObject or JsonTokenType.StartArray:
                    string name = parent is null ? "" : parent.Array ? (parent.Next++).ToString() : property;
                    frames.Add(new Frame { Name = name, Array = reader.TokenType == JsonTokenType.StartArray });
                    break;
                case JsonTokenType.EndObject or JsonTokenType.EndArray:
                    frames.RemoveAt(frames.Count - 1);
                    break;
                default:
                    bool element = parent is { Array: true };
                    string key = element ? (parent!.Next++).ToString() : property;
                    // An entry of a top-level list is addressed by its identifier, which comes first in it.
                    if (frames.Count == 2 && frames[0].Array && !element && key is "id" or "stat" && reader.TokenType == JsonTokenType.String
                        && int.TryParse(frames[1].Name, out _))
                        frames[1].Name = reader.GetString()!;
                    int start = (int)reader.TokenStartIndex;
                    int length = (int)reader.BytesConsumed - start;
                    var names = frames.Skip(1).Select(f => f.Name).ToList();
                    string group = names.Count > 0 && frames[0].Array ? names[0] : "";
                    string rest = string.Join('.', names.Skip(group == "" ? 0 : 1).Append(key));
                    found.Add(new Setting(group == "" ? rest : group + "." + rest, group, rest,
                        reader.TokenType == JsonTokenType.String ? SettingKind.Text : SettingKind.Number,
                        Encoding.UTF8.GetString(bytes, start, length), Comment(bytes, start + length), start, length));
                    break;
            }
        }
        return found;
    }

    /// <summary>The text after "//" on the rest of the line.</summary>
    private static string Comment(byte[] bytes, int from)
    {
        bool quoted = false;
        for (int i = from; i + 1 < bytes.Length && bytes[i] != '\n'; i++)
        {
            if (quoted && bytes[i] == '\\') i++;
            else if (bytes[i] == '"') quoted = !quoted;
            else if (!quoted && bytes[i] == '/' && bytes[i + 1] == '/')
            {
                int end = System.Array.IndexOf(bytes, (byte)'\n', i);
                if (end < 0) end = bytes.Length;
                return Encoding.UTF8.GetString(bytes, i + 2, end - i - 2).Trim();
            }
        }
        return "";
    }

    /// <summary>The same file with new values; paths that no longer exist are ignored.</summary>
    public static string Apply(string text, IReadOnlyDictionary<string, string> values)
    {
        if (values.Count == 0) return text;
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        var result = new List<byte>(bytes.Length);
        int copied = 0;
        foreach (Setting s in Parse(text))
        {
            if (!values.TryGetValue(s.Path, out string? value)) continue;
            result.AddRange(bytes.AsSpan(copied, s.Start - copied));
            result.AddRange(Encoding.UTF8.GetBytes(value));
            copied = s.Start + s.Length;
        }
        result.AddRange(bytes.AsSpan(copied));
        return Encoding.UTF8.GetString(result.ToArray());
    }

    /// <summary>A string as a JSON literal.</summary>
    public static string Quote(string value) => "\"" + JsonEncodedText.Encode(value, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"";

    public static string Unquote(string literal)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(literal));
        return reader.Read() && reader.TokenType == JsonTokenType.String ? reader.GetString()! : "";
    }
}

/// <summary>
/// The content files plus the changes made inside the game. A change is only kept when the whole content
/// still loads with it.
/// </summary>
public sealed class ContentStore
{
    private readonly Func<string, string> _read;
    private readonly Action<string, string>? _write;
    private readonly Dictionary<string, Dictionary<string, string>> _changes = [];

    /// <param name="read">Returns the text of a content file.</param>
    /// <param name="write">When given, changes go straight into the files; otherwise they are kept apart.</param>
    public ContentStore(Func<string, string> read, Action<string, string>? write = null)
    {
        _read = read;
        _write = write;
    }

    public string Base(string file) => _read(file);

    public string Text(string file) => _changes.TryGetValue(file, out var values) ? Settings.Apply(_read(file), values) : _read(file);

    public Content Load() => Content.Load(Text);

    public int ChangeCount => _changes.Values.Sum(v => v.Count);

    public bool Changed(string file, string path) => _changes.TryGetValue(file, out var values) && values.ContainsKey(path);

    /// <summary>Writes one value. Returns the reloaded content, or throws and leaves everything as it was.</summary>
    public Content Set(string file, string path, string literal)
    {
        if (_write is not null)
        {
            string before = _read(file);
            _write(file, Settings.Apply(before, new Dictionary<string, string> { [path] = literal }));
            try { return Load(); }
            catch { _write(file, before); throw; }
        }

        Dictionary<string, string> values = _changes.TryGetValue(file, out var existing) ? existing : _changes[file] = [];
        bool had = values.TryGetValue(path, out string? previous);
        string? original = Settings.Parse(_read(file)).FirstOrDefault(s => s.Path == path)?.Value;
        if (literal == original) values.Remove(path);
        else values[path] = literal;
        try { return Load(); }
        catch
        {
            if (had) values[path] = previous!;
            else values.Remove(path);
            throw;
        }
    }

    public Content Reset(string file, string path) => Forget(file, p => p == path);

    /// <summary>Puts a whole file back, or only one entry of its list. Returns the reloaded content, or throws and leaves everything as it was.</summary>
    public Content ResetSection(string file, string? group) => Forget(file, p => InGroup(p, group));

    public int ChangesIn(string file, string? group) => _changes.TryGetValue(file, out var values) ? values.Keys.Count(p => InGroup(p, group)) : 0;

    private static bool InGroup(string path, string? group) => group is null || path.StartsWith(group + ".", StringComparison.Ordinal);

    private Content Forget(string file, Func<string, bool> which)
    {
        if (!_changes.TryGetValue(file, out var values)) return Load();
        _changes[file] = values.Where(v => !which(v.Key)).ToDictionary();
        // What is left may only have made sense together with what went away.
        try { return Load(); }
        catch { _changes[file] = values; throw; }
    }

    public void ResetAll() => _changes.Clear();

    /// <summary>One change per line: file, path and value, separated by tabs.</summary>
    public string Export() => string.Join('\n', _changes.SelectMany(f => f.Value.Select(v => $"{f.Key}\t{v.Key}\t{v.Value}")));

    /// <summary>Files that belong to the person and not to the run: looks, texts, shop, network and controls.</summary>
    private static readonly string[] Personal = ["graphics.json", "quality.json", "themes.json", "audio.json", "sounds.json", "strings.json", "shop.json", "missions.json", "economy.json", "network.json", "controls.json"];

    /// <summary>The changes that alter a run, for the other players of a co-op room.</summary>
    public string ExportRules() => string.Join('\n', Export().Split('\n').Where(l => l != "" && !Personal.Contains(l.Split('\t')[0])));

    /// <summary>The content of someone else's run: their rules with this person's own looks.</summary>
    public Content LoadWith(string rules)
    {
        var mixed = new ContentStore(_read);
        IEnumerable<string> own = Export().Split('\n').Where(l => Personal.Contains(l.Split('\t')[0]));
        mixed.Import(string.Join('\n', own.Concat(rules.Split('\n').Where(l => !Personal.Contains(l.Split('\t')[0])))));
        return mixed.Load();
    }

    /// <summary>Tells whether two devices have the same version of the game: the code and the files that make the rules.</summary>
    public uint Fingerprint()
    {
        uint hash = 2166136261;
        void Mix(ReadOnlySpan<byte> bytes) { foreach (byte b in bytes) hash = (hash ^ b) * 16777619; }
        Mix(typeof(Simulation).Module.ModuleVersionId.ToByteArray());
        foreach (string file in Content.Files)
            if (!Personal.Contains(file)) Mix(Encoding.UTF8.GetBytes(_read(file)));
        return hash;
    }

    /// <summary>Replaces every change. Null, with everything as it was, when the content does not load with the new ones.</summary>
    public Content? TryImport(string changes)
    {
        string before = Export();
        Import(changes);
        try { return Load(); }
        catch (Exception) // whatever is wrong in someone's file, the changes in use must survive it
        {
            Import(before);
            return null;
        }
    }

    public void Import(string? text)
    {
        _changes.Clear();
        foreach (string line in (text ?? "").Split('\n'))
        {
            string[] parts = line.Split('\t');
            if (parts.Length != 3) continue;
            if (!_changes.TryGetValue(parts[0], out var values)) values = _changes[parts[0]] = [];
            values[parts[1]] = parts[2];
        }
    }
}
