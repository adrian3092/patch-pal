using System.Text;
using PatchPal.Core.Models;

namespace PatchPal.Core.Export;

/// <summary>CSV report, same columns as v1 Export-CsvReport.</summary>
public static class CsvExporter
{
    public static string Render(IReadOnlyList<ReportRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Name,Publisher,Current,Available,Status,PackageId,PackageSource");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(',',
                new[] { r.Name, r.Publisher ?? "", r.Current, r.Available, r.Status, r.PackageId, r.PackageSource }
                    .Select(Quote)));
        }
        return sb.ToString();
    }

    public static void Write(IReadOnlyList<ReportRow> rows, string path)
        => File.WriteAllText(path, Render(rows), Encoding.UTF8);

    private static string Quote(string field)
    {
        field = Neutralise(field);
        return field.Contains(',') || field.Contains('"') || field.Contains('\n') || field.Contains('\r')
            ? $"\"{field.Replace("\"", "\"\"")}\""
            : field;
    }

    // Names come from any program's registry entry. A cell a spreadsheet would read as a formula
    // gets a leading apostrophe, so opening the report can't run it (OWASP CSV injection).
    private static string Neutralise(string field)
        => field.Length > 0 && FormulaStarts.Contains(field[0]) ? "'" + field : field;

    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];
}
