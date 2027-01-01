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

    /// <summary>How many of the changes in a text written by <see cref="Export"/> there are.</summary>
    public static int CountIn(string changes) => changes.Split('\n').Count(l => l.Split('\t').Length == 3);

    /// <summary>The same changes, in whatever order they were made.</summary>
    public static bool Same(string a, string b) => a.Split('\n').ToHashSet().SetEquals(b.Split('\n'));

    private const string ThisGame = "monstro-de-dados-2-ajustes";

    /// <summary>The changes and, when asked for, every value of every file, as plain JSON for other programs.</summary>
    public string ExportJson(bool everything)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteString("game", ThisGame);
            json.WriteStartObject("changes");
            foreach ((string file, var values) in _changes.Where(c => c.Value.Count > 0))
            {
                json.WriteStartObject(file);
                foreach ((string path, string literal) in values) { json.WritePropertyName(path); json.WriteRawValue(literal); }
                json.WriteEndObject();
            }
            json.WriteEndObject();
            if (everything)
            {
                json.WriteStartObject("values");
                foreach (string file in Content.Files)
                {
                    json.WritePropertyName(file);
                    using JsonDocument text = JsonDocument.Parse(Text(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                    text.RootElement.WriteTo(json);
                }
                json.WriteEndObject();
            }
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// The changes in a text written by <see cref="ExportJson"/>, perhaps edited since: what differs from the files of this version.
    /// Values the game does not know are left out. Null when it is something else.
    /// </summary>
    public string? ReadJson(string text)
    {
        try
        {
            using JsonDocument json = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            JsonElement root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("game", out JsonElement game) || game.ValueKind != JsonValueKind.String || game.GetString() != ThisGame) return null;
            bool whole = root.TryGetProperty("values", out JsonElement files);
            if (!whole && !root.TryGetProperty("changes", out files) || files.ValueKind != JsonValueKind.Object) return null;
            var lines = new List<string>();
            foreach (JsonProperty file in files.EnumerateObject())
            {
                if (!Content.Files.Contains(file.Name)) continue;
                // The whole file has the shape of the real one; the changes are a flat list of addresses.
                Dictionary<string, string> found = whole
                    ? Settings.Parse(file.Value.GetRawText()).GroupBy(s => s.Path).ToDictionary(g => g.Key, g => g.Last().Value)
                    : file.Value.EnumerateObject().Where(v => v.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)).GroupBy(v => v.Name).ToDictionary(g => g.Key, g => g.Last().Value.GetRawText());
                foreach (Setting s in Settings.Parse(_read(file.Name)))
                    if (found.TryGetValue(s.Path, out string? value) && !SameValue(value, s.Value)) lines.Add($"{file.Name}\t{s.Path}\t{value}");
            }
            return string.Join('\n', lines);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>The same value may be written in two ways, such as 0.5 and 0.50.</summary>
    private static bool SameValue(string a, string b) => a == b
        || a.StartsWith('"') && b.StartsWith('"') && Settings.Unquote(a) == Settings.Unquote(b)
        || double.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x)
            && double.TryParse(b, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double y) && x == y;

    /// <summary>Files that belong to the person and not to the run: looks, texts, shop, network, controls and vibration.</summary>
    private static readonly string[] Personal = ["graphics.json", "view.json", "tools.json", "quality.json", "themes.json", "starts.json", "audio.json", "sounds.json", "strings.json", "shop.json", "missions.json", "account.json", "comics.json", "cosmetics.json", "pets.json", "economy.json", "network.json", "controls.json", "vibration.json"];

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

    /// <summary>The files that make the rules and the rules code version, shared by every build of the same game version.</summary>
    public uint RulesFingerprint()
    {
        uint hash = 2166136261;
        void Mix(ReadOnlySpan<byte> bytes) { foreach (byte b in bytes) hash = (hash ^ b) * 16777619; }
        Mix(BitConverter.GetBytes(Simulation.RulesVersion));
        foreach (string file in Content.Files)
            if (!Personal.Contains(file)) Mix(Encoding.UTF8.GetBytes(_read(file)));
        return hash;
    }

    /// <summary>Tells whether two devices have the same version of the game: the code and the files that make the rules.</summary>
    public uint Fingerprint()
    {
        uint hash = RulesFingerprint();
        void Mix(ReadOnlySpan<byte> bytes) { foreach (byte b in bytes) hash = (hash ^ b) * 16777619; }
        Mix(typeof(Simulation).Module.ModuleVersionId.ToByteArray());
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
