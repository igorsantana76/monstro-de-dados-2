using System.Globalization;
using System.Net;
using System.Text;

namespace BalanceTool;

/// <summary>Turns the results CSV and its offer counts into one plain HTML page, with no dependencies.</summary>
public static class Report
{
    private sealed record Row(string[] Cells)
    {
        public string S(int i) => Cells[i];
        public int I(int i) => int.Parse(Cells[i], CultureInfo.InvariantCulture);
        public float F(int i) => float.Parse(Cells[i], CultureInfo.InvariantCulture);
        public bool B(int i) => Cells[i] == "1";
        public bool Has(string list, string id) => list.Split(';', StringSplitOptions.RemoveEmptyEntries).Any(x => x.Split(':')[0] == id);
        public int CountOf(string list, string id) => list.Split(';', StringSplitOptions.RemoveEmptyEntries).Count(x => x.Split(':')[0] == id);
        public float MaxLevel(string list, string id) => list.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Split(':')[0] == id)
            .Select(x => x.Split(':').Length > 1 ? float.Parse(x.Split(':')[1], CultureInfo.InvariantCulture) : 0)
            .DefaultIfEmpty(0).Max();
    }

    public static void Build(string csvPath, string htmlPath)
    {
        List<Row> rows = ParseCsv(File.ReadAllLines(csvPath)).Select(c => new Row(c)).ToList();
        Dictionary<string, (int Offered, int Picked)> offers = ReadOffers(Path.ChangeExtension(csvPath, ".offers.csv"));
        var html = new StringBuilder();
        html.AppendLine("<!doctype html><html lang='pt-BR'><head><meta charset='utf-8'><title>Balance lab</title><style>");
        html.AppendLine("body{font-family:system-ui,sans-serif;margin:24px;color:#1b1b1f;background:#fafafa}h1{margin:0 0 4px}h2{margin-top:28px}table{border-collapse:collapse;margin:8px 0 16px;font-size:14px}th,td{padding:5px 10px;border-bottom:1px solid #ddd;text-align:right;white-space:nowrap}th{background:#eee;position:sticky;top:0}td:first-child,th:first-child{text-align:left}.ok{background:#e4f5e4}.bad{background:#fbe6e6}.dim{color:#666;font-size:13px}code{background:#eee;padding:1px 4px;border-radius:3px}</style></head><body>");
        string scenario = rows.Count > 0 ? rows[0].S(0) : "vazio";
        html.AppendLine($"<h1>Balance lab — {Escape(scenario)}</h1>");
        int wins = rows.Count(r => r.B(6));
        html.AppendLine($"<p class='dim'>{rows.Count} partidas, {wins} vitórias ({100f * wins / Math.Max(1, rows.Count):0.0}%). Vitória = chefe derrotado (e objetivo cumprido). Nível aos 4:00, 5:00 e 6:00 do relógio da partida.</p>");

        html.AppendLine("<h2>Por herói</h2>");
        Table(html, ["herói", "partidas", "vitórias", "taxa", "tempo médio (s)", "nv 4:00", "nv 5:00", "nv 6:00", "evo 1 (s)", "evo 2 (s)", "dano", "tomado", "cura roubo de vida"],
        rows.GroupBy(r => r.S(1)).OrderBy(g => g.Key), g => g.Key, g => Aggregate(g), highlight: true);

        html.AppendLine("<h2>Armas</h2>");
        Table(html, ["arma", "partidas", "vitórias", "taxa", "nível final médio"], rows, 31);
        html.AppendLine("<h2>Protocolos</h2>");
        Table(html, ["protocolo", "partidas", "vitórias", "taxa", "nível final médio"], rows, 32);
        html.AppendLine("<h2>Módulos</h2>");
        Table(html, ["módulo", "partidas", "vitórias", "taxa", "cópias médias"], rows, 33);

        if (offers.Count > 0)
        {
            html.AppendLine("<h2>Cartas oferecidas e escolhidas</h2>");
            html.AppendLine("<table><tr><th>carta</th><th>oferecidas</th><th>escolhidas</th><th>taxa de escolha</th></tr>");
            foreach ((string key, (int offered, int picked)) in offers.OrderByDescending(kv => kv.Value.Offered).Take(80))
                html.AppendLine($"<tr><td>{Escape(key)}</td><td>{offered}</td><td>{picked}</td><td>{100f * picked / Math.Max(1, offered):0.0}%</td></tr>");
            html.AppendLine("</table>");
        }
        html.AppendLine("</body></html>");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(htmlPath))!);
        File.WriteAllText(htmlPath, html.ToString());
    }

    private static string[] Aggregate(IEnumerable<Row> group)
    {
        Row[] list = [.. group];
        int wins = list.Count(r => r.B(6));
        float Avg(Func<Row, float> f) => list.Average(f);
        float AvgLevel(int col)
        {
            float[] levels = [.. list.Select(r => r.F(col)).Where(v => v >= 0)];
            return levels.Length > 0 ? levels.Average() : -1;
        }
        float AvgPositive(Func<Row, float> value)
        {
            float[] values = [.. list.Select(value).Where(v => v >= 0)];
            return values.Length > 0 ? values.Average() : -1;
        }
        return
        [
            list.Length.ToString(CultureInfo.InvariantCulture),
            wins.ToString(CultureInfo.InvariantCulture),
            $"{100f * wins / list.Length:0.0}%",
            $"{Avg(r => r.F(10)):0}",
            $"{AvgLevel(20):0.0}",
            $"{AvgLevel(21):0.0}",
            $"{AvgLevel(22):0.0}",
            $"{AvgPositive(r => r.F(15)):0}",
            $"{AvgPositive(r => r.F(17)):0}",
            $"{Avg(r => r.F(26)):0}",
            $"{Avg(r => r.F(27)):0}",
            $"{Avg(r => r.F(28)):0}",
        ];
    }

    private static void Table(StringBuilder html, string[] headers, IEnumerable<IGrouping<string, Row>> groups, Func<IGrouping<string, Row>, string> key, Func<IGrouping<string, Row>, string[]> values, bool highlight = false)
        => Table(html, headers, groups.Select(g => (key(g), values(g))), highlight);

    private static void Table(StringBuilder html, string[] headers, IEnumerable<(string Key, string[] Values)> rows, bool highlight = false)
    {
        html.Append("<table><tr>");
        foreach (string h in headers) html.Append($"<th>{Escape(h)}</th>");
        html.AppendLine("</tr>");
        foreach ((string key, string[] values) in rows)
        {
            string cls = "";
            if (highlight && values.Length > 2 && values[2].EndsWith('%') && float.TryParse(values[2].TrimEnd('%'), CultureInfo.InvariantCulture, out float rate))
                cls = rate is >= 45 and <= 50 ? "ok" : "bad";
            html.Append($"<tr class='{cls}'><td>{Escape(key)}</td>");
            foreach (string v in values) html.Append($"<td>{Escape(v)}</td>");
            html.AppendLine("</tr>");
        }
        html.AppendLine("</table>");
    }

    private static void Table(StringBuilder html, string[] headers, List<Row> rows, int column)
    {
        var ids = rows.SelectMany(r => r.S(column).Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':')[0]))
            .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        html.Append("<table><tr>");
        foreach (string h in headers) html.Append($"<th>{Escape(h)}</th>");
        html.AppendLine("</tr>");
        foreach (string id in ids)
        {
            Row[] list = [.. rows.Where(r => r.Has(r.S(column), id))];
            int wins = list.Count(r => r.B(6));
            string avg = column == 33
                ? $"{list.Average(r => r.CountOf(r.S(column), id)):0.0}"
                : $"{list.Average(r => r.MaxLevel(r.S(column), id)):0.0}";
            html.AppendLine($"<tr><td>{Escape(id)}</td><td>{list.Length}</td><td>{wins}</td><td>{100f * wins / list.Length:0.0}%</td><td>{avg}</td></tr>");
        }
        html.AppendLine("</table>");
    }

    private static Dictionary<string, (int Offered, int Picked)> ReadOffers(string path)
    {
        var result = new Dictionary<string, (int, int)>();
        if (!File.Exists(path)) return result;
        string[] lines = File.ReadAllLines(path);
        foreach (string line in lines.Skip(1))
        {
            string[] cells = ParseCsvLine(line);
            if (cells.Length < 3) continue;
            result[cells[0]] = (int.Parse(cells[1], CultureInfo.InvariantCulture), int.Parse(cells[2], CultureInfo.InvariantCulture));
        }
        return result;
    }

    private static List<string[]> ParseCsv(string[] lines)
    {
        var rows = new List<string[]>();
        for (int i = 1; i < lines.Length; i++)
            if (lines[i].Length > 0) rows.Add(ParseCsvLine(lines[i]));
        return rows;
    }

    private static string[] ParseCsvLine(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(ch);
        }
        cells.Add(cell.ToString());
        return [.. cells];
    }

    private static string Escape(string text) => WebUtility.HtmlEncode(text);
}
