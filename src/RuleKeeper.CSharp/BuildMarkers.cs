using System.Text;

namespace RuleKeeper.CSharp;

// targets가 남긴 .started(프로젝트, TFM, SARIF 경로)와 .completed 표시.
internal sealed record BuildMarker(string Project, string Framework, string SarifPath, bool IsCompiled)
{
    private const Int32 StartedLineCount = 3;

    public string Unit => $"{System.IO.Path.GetFileName(Project)} ({Framework})";

    public static IReadOnlyList<BuildMarker> ReadAll(string resultsRoot)
    {
        if (!Directory.Exists(resultsRoot))
        {
            return [];
        }

        var markers = new List<BuildMarker>();
        foreach (var file in Directory.EnumerateFiles(resultsRoot, "*.started").Order(StringComparer.Ordinal))
        {
            var lines = File.ReadAllLines(file, Encoding.UTF8);
            if (lines.Length >= StartedLineCount)
            {
                var isCompiled = File.Exists(System.IO.Path.ChangeExtension(file, ".completed"));
                markers.Add(new BuildMarker(lines[0], lines[1], lines[2], isCompiled));
            }
        }

        return markers;
    }
}
