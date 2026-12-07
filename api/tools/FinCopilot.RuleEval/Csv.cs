using System.Text;

namespace FinCopilot.RuleEval;

/// <summary>RFC 4180 CSV: virgül ayraç, çift tırnaklı alan, alan içinde "" kaçışı ve satır sonu. İlk satır başlık.</summary>
internal static class Csv
{
    public static List<Dictionary<string, string>> Read(TextReader reader)
    {
        var records = Parse(reader.ReadToEnd());
        if (records.Count == 0) return [];
        var header = records[0];
        var rows = new List<Dictionary<string, string>>(records.Count - 1);
        foreach (var fields in records.Skip(1))
        {
            if (fields is [""]) continue; // boş satır
            if (fields.Count != header.Count)
                throw new FormatException($"{rows.Count + 2}. satırda {fields.Count} alan var, başlıkta {header.Count}.");
            rows.Add(header.Zip(fields).ToDictionary(p => p.First, p => p.Second, StringComparer.Ordinal));
        }
        return rows;
    }

    public static void Write(TextWriter writer, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string?>> rows)
    {
        writer.Write(string.Join(',', header.Select(Quote)));
        writer.Write('\n');
        foreach (var row in rows)
        {
            writer.Write(string.Join(',', row.Select(Quote)));
            writer.Write('\n');
        }
    }

    private static string Quote(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private static List<List<string>> Parse(string text)
    {
        var records = new List<List<string>>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"') field.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else quoted = false;
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; break;
                case ',': fields.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n':
                    fields.Add(field.ToString()); field.Clear();
                    records.Add(fields); fields = [];
                    break;
                default: field.Append(c); break;
            }
        }
        if (quoted) throw new FormatException("Kapanmamış tırnak.");
        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add(fields);
        }
        return records;
    }
}
