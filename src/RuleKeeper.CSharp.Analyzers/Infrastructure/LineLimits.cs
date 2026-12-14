using System;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

internal readonly struct LineLimits
{
    public LineLimits(Int32 warning, Int32 error)
    {
        Warning = warning;
        Error = error;
    }

    public Int32 Warning { get; }

    public Int32 Error { get; }
}
