using System.Globalization;
using System.Text.RegularExpressions;

namespace RuleKeeper.Cpp.Tidy;

// clang-tidy 진단 한 줄: "파일:줄:칸: warning: 내용 [검사 이름]".
internal sealed record TidyDiagnostic(string File, Int32 Line, Int32 Column, bool IsError, string Message, string Check)
{
    // 파싱 오류: error 진단이나 clang-diagnostic-*(컴파일러 진단). 이것이 있으면 결과를 믿을 수 없다.
    public bool IsParseError => IsError || Check.StartsWith(CppRuleIds.ParseErrorPrefix, StringComparison.Ordinal);
}

internal static partial class TidyOutputParser
{
    public static IReadOnlyList<TidyDiagnostic> ParseDiagnostics(string output)
    {
        var diagnostics = new List<TidyDiagnostic>();
        foreach (var line in output.Split('\n'))
        {
            var match = DiagnosticPattern().Match(line.TrimEnd('\r'));
            if (!match.Success)
            {
                continue;
            }

            diagnostics.Add(new TidyDiagnostic(
                match.Groups["file"].Value,
                Int32.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture),
                Int32.Parse(match.Groups["column"].Value, CultureInfo.InvariantCulture),
                match.Groups["severity"].Value == "error",
                match.Groups["message"].Value,
                match.Groups["check"].Value));
        }

        return diagnostics;
    }

    // 표준 오류의 오류 줄(설정 오류, 컴파일 명령을 못 찾음 등). "Error while processing"은 진단이 이미 알린다.
    // 표준 출력은 보지 않는다: 진단 밑에 찍는 소스 줄에 "error"라는 글자가 들 수 있다.
    public static IReadOnlyList<string> FindToolErrors(string error)
    {
        return [.. error
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Contains("error", StringComparison.OrdinalIgnoreCase))
            .Where(line => !line.StartsWith("Error while processing", StringComparison.Ordinal))
            .Where(line => !DiagnosticPattern().IsMatch(line))
            .Where(line => !line.Contains("errors generated", StringComparison.Ordinal))
            .Where(line => !line.Contains("error generated", StringComparison.Ordinal))];
    }

    private const string DiagnosticLocation = @"^(?<file>.+?):(?<line>\d+):(?<column>\d+): ";
    private const string DiagnosticBody = @"(?<severity>warning|error): (?<message>.*?) \[(?<check>[^\]]+)\]\s*$";

    [GeneratedRegex(DiagnosticLocation + DiagnosticBody)]
    private static partial Regex DiagnosticPattern();
}
