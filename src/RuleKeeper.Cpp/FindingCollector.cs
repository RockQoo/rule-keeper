using RuleKeeper.Core.Checking;

namespace RuleKeeper.Cpp;

// 여러 스레드가 함께 쓰는 결과 모음: 위반, 이유를 적고 끈 곳, 실패(도구 오류·시간 초과), 파싱 오류, 본 파일.
internal sealed class FindingCollector
{
    private const Int32 MaxReportedParseErrors = 20;

    private readonly Lock _lock = new();
    private readonly List<Violation> _violations = [];
    private readonly List<Suppression> _suppressions = [];
    private readonly List<string> _failures = [];
    private readonly SortedSet<string> _parseErrors = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _seenFiles = new(StringComparer.Ordinal);

    public void Add(Violation? violation)
    {
        if (violation is null)
        {
            return;
        }

        lock (_lock)
        {
            _violations.Add(violation);
        }
    }

    public void AddSuppression(Suppression suppression)
    {
        lock (_lock)
        {
            _suppressions.Add(suppression);
        }
    }

    public IReadOnlyList<Suppression> GetSuppressions()
    {
        lock (_lock)
        {
            return [.. _suppressions];
        }
    }

    public void AddFailure(string failure)
    {
        lock (_lock)
        {
            _failures.Add(failure);
        }
    }

    public void AddParseError(string parseError)
    {
        lock (_lock)
        {
            _parseErrors.Add(parseError);
        }
    }

    public void AddSeenFile(string relativePath)
    {
        lock (_lock)
        {
            _seenFiles.Add(relativePath);
        }
    }

    public IReadOnlyList<Violation> GetViolations()
    {
        lock (_lock)
        {
            return [.. _violations];
        }
    }

    public IReadOnlyList<string> GetSeenFiles()
    {
        lock (_lock)
        {
            return [.. _seenFiles];
        }
    }

    public Int32 ParseErrorCount
    {
        get
        {
            lock (_lock)
            {
                return _parseErrors.Count;
            }
        }
    }

    // 파싱 오류는 한 실패 문구로 묶는다(앞 몇 개만 보인다).
    public IReadOnlyList<string> GetFailures()
    {
        lock (_lock)
        {
            var failures = new List<string>(_failures.Distinct(StringComparer.Ordinal));
            if (_parseErrors.Count > 0)
            {
                var shown = string.Join("\n  ", _parseErrors.Take(MaxReportedParseErrors));
                failures.Add($"clang이 C++ 코드를 읽지 못한 곳이 {_parseErrors.Count}개 있어 결과를 믿을 수 없다:\n  {shown}");
            }

            return failures;
        }
    }
}
