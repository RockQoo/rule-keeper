using System;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

internal static class RuleOptions
{
    internal const string Prefix = "rule_keeper.";
    internal const string MaxLineLength = "max_line_length";
    internal const Int32 DefaultMaxLineLength = 120;
    internal const string AnalyzeTestProjects = "analyze_test_projects";
    internal const string AllowMagicNumbers = "allow_magic_numbers";
    internal const string PublicFieldAllowedAttributes = "public_field_allowed_attributes";
    internal const string TypeLengthExcludedSuffixes = "type_length_excluded_suffixes";

    private const Int32 MethodWarning = 30;
    private const Int32 MethodError = 100;
    private const Int32 TypeWarning = 300;
    private const Int32 TypeError = 500;
    private const Int32 FileWarning = 500;
    private const Int32 FileError = 1000;

    internal static readonly LimitOption s_methodLines =
        new("method_lines_warning", "method_lines_error", new LineLimits(MethodWarning, MethodError));

    internal static readonly LimitOption s_typeLines =
        new("type_lines_warning", "type_lines_error", new LineLimits(TypeWarning, TypeError));

    internal static readonly LimitOption s_fileLines =
        new("file_lines_warning", "file_lines_error", new LineLimits(FileWarning, FileError));

    internal static readonly LimitOption[] s_limitOptions = { s_methodLines, s_typeLines, s_fileLines };
}

internal sealed class LimitOption
{
    public LimitOption(string warningName, string errorName, LineLimits defaults)
    {
        WarningName = warningName;
        ErrorName = errorName;
        Defaults = defaults;
    }

    public string WarningName { get; }

    public string ErrorName { get; }

    public LineLimits Defaults { get; }
}
