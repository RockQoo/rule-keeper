using RuleKeeper.Core.Checking;
using RuleKeeper.Cpp.Configuration;

namespace RuleKeeper.Cpp;

// 규칙 ID와 위치로 Violation을 만든다. 심각도는 설정(cpp.rules.severity)을 따르고 "none"이면 만들지 않는다.
internal sealed class FindingFactory
{
    private readonly CppSettings _settings;

    public FindingFactory(CppSettings settings)
    {
        _settings = settings;
    }

    public CppSettings Settings => _settings;

    public Violation? Create(string ruleId, string path, Int32 line, Int32 column, string message)
    {
        var severity = _settings.GetSeverity(ruleId, Severity.Warning);
        return severity is null ? null : Build(ruleId, severity.Value, path, line, column, message);
    }

    public Violation? CreateTidy(string checkName, string path, Int32 line, Int32 column, string message)
    {
        var severity = _settings.GetSeverity(checkName, _settings.DefaultTidySeverity);
        return severity is null ? null : Build(checkName, severity.Value, path, line, column, message);
    }

    // 길이 규칙: 기준을 넘은 정도로 warning·error를 고른다. 설정이 none이면 끄고 info면 info로 낮춘다.
    public Violation? CreateLength(string ruleId, LineLimits limits, Int32 lineCount, Location location, string what)
    {
        if (lineCount <= limits.Warning)
        {
            return null;
        }

        var severity = lineCount > limits.Error ? Severity.Error : Severity.Warning;
        var limit = severity == Severity.Error ? limits.Error : limits.Warning;
        if (_settings.Severities.TryGetValue(ruleId, out var configured))
        {
            if (configured is null)
            {
                return null;
            }

            severity = configured == Severity.Info ? Severity.Info : severity;
        }

        var message = $"{what}: {lineCount}줄({limit}줄 초과)";
        return Build(ruleId, severity, location.Path, location.Line, location.Column, message);
    }

    private static Violation Build(
        string ruleId,
        Severity severity,
        string path,
        Int32 line,
        Int32 column,
        string message)
    {
        return new Violation(ruleId, severity, path, line, column, message, CppChecker.LanguageName)
        {
            FixHint = CppRuleIds.GetFixHint(ruleId),
        };
    }
}

internal readonly record struct Location(string Path, Int32 Line, Int32 Column);
