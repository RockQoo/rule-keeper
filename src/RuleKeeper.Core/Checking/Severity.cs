namespace RuleKeeper.Core.Checking;

// 진단의 심각도. 막는 기준은 Warning 이상이다.
public enum Severity
{
    Info,
    Warning,
    Error,
}
