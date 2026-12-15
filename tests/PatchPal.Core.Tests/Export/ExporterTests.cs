using PatchPal.Core.Export;
using PatchPal.Core.Models;

namespace PatchPal.Core.Tests.Export;

public class ExporterTests
{
    private static readonly IReadOnlyList<ReportRow> Rows =
    [
        new("Git", "The Git \"Team\", Inc.", "2.44.0", "2.45.2", "Update available", "Git.Git", "winget"),
        new("<script>alert(1)</script>", "Evil, Corp", "1.0", "", "Not tracked", "", ""),
    ];

    [Fact]
    public void Csv_WritesHeaderAndQuotedFields()
    {
        var csv = CsvExporter.Render(Rows);
        var lines = csv.TrimEnd().Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Equal("Name,Publisher,Current,Available,Status,PackageId,PackageSource", lines[0]);
        Assert.Equal(3, lines.Length);
        // Comma-containing and quote-containing fields are quoted with doubled quotes:
        Assert.Contains("\"The Git \"\"Team\"\", Inc.\"", lines[1]);
        Assert.Contains("\"Evil, Corp\"", lines[2]);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")")]
    [InlineData("+cmd|' /C calc'!A0")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1)")]
    [InlineData("\tTabbed")]
    [InlineData("\rReturn")]
    public void Csv_NeutralisesCellsASpreadsheetWouldRunAsAFormula(string name)
    {
        // Program names come from any installer's registry entry, so a crafted one must not
        // become a live formula when the report is opened in Excel.
        var row = Rows[0] with { Name = name };

        var line = CsvExporter.Render([row]).Split('\n')[1];

        var cell = line.StartsWith('"') ? line[1..] : line;
        Assert.StartsWith("'" + name[..1], cell);
    }

    [Fact]
    public void Csv_LeavesOrdinaryValuesAlone()
    {
        var line = CsvExporter.Render([Rows[0] with { Name = "7-Zip" }]).Split('\n')[1];
        Assert.StartsWith("7-Zip,", line);
    }

    [Fact]
    public void Html_EncodesContentAndCountsUpdates()
    {
        var html = HtmlExporter.Render(Rows);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html); // encoded, not raw
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("<strong>1</strong> updates available", html);
        Assert.Contains("<strong>2</strong> programs scanned", html);
        Assert.Contains("prefers-color-scheme: dark", html);            // dark-aware report
    }

    [Fact]
    public void Files_AreWrittenUtf8()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var csvPath = Path.Combine(dir.FullName, "r.csv");
            var htmlPath = Path.Combine(dir.FullName, "r.html");
            CsvExporter.Write(Rows, csvPath);
            HtmlExporter.Write(Rows, htmlPath);
            Assert.Contains("Git.Git", File.ReadAllText(csvPath));
            Assert.Contains("Patch Pal Report", File.ReadAllText(htmlPath));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
