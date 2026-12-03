using System.Reflection;
using System.Text;

namespace PharmaStock.Shared.Utilities;

/// <summary>
/// Generic RFC-4180-safe CSV exporter and lightweight importer for flat DTOs.
/// </summary>
public static class CsvSerializer
{
    public static string Export<T>(IEnumerable<T> items)
    {
        var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", props.Select(p => Escape(p.Name))));

        foreach (var item in items)
        {
            var values = props.Select(p => Escape(p.GetValue(item)?.ToString() ?? string.Empty));
            sb.AppendLine(string.Join(",", values));
        }

        return sb.ToString();
    }

    public static IReadOnlyList<Dictionary<string, string>> ParseWithHeaders(string csvContent)
    {
        var rows = new List<Dictionary<string, string>>();
        using var reader = new StringReader(csvContent);

        string? headerLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            return rows;
        }

        var headers = SplitCsvLine(headerLine);

        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = SplitCsvLine(line);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Count && i < fields.Count; i++)
            {
                row[headers[i].Trim()] = fields[i].Trim();
            }
            rows.Add(row);
        }

        return rows;
    }

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        result.Add(current.ToString());
        return result;
    }
}
