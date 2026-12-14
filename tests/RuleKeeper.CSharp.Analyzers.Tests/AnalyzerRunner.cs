using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace RuleKeeper.CSharp.Analyzers.Tests;

// 분석기 하나를 메모리 안의 컴파일에 붙여 진단을 얻는다.
internal static class AnalyzerRunner
{
    private static readonly ImmutableArray<MetadataReference> s_references = CreateReferences();

    public static async Task<IReadOnlyList<Diagnostic>> RunAsync(
        DiagnosticAnalyzer analyzer,
        string source,
        IReadOnlyDictionary<string, string>? options = null,
        string assemblyName = "Production",
        OutputKind outputKind = OutputKind.DynamicallyLinkedLibrary)
    {
        var compilation = Compile(source, assemblyName, outputKind);
        var optionsProvider = new TestOptionsProvider(options ?? new Dictionary<string, string>());
        var analyzerOptions = new AnalyzerOptions([], optionsProvider);
        var diagnostics = await compilation
            .WithAnalyzers([analyzer], analyzerOptions)
            .GetAnalyzerDiagnosticsAsync();
        return
        [
            .. diagnostics
                .OrderBy(item => item.Location.SourceSpan.Start)
                .ThenBy(item => item.Id, StringComparer.Ordinal),
        ];
    }

    // 예제가 컴파일되지 않으면 분석 결과를 믿을 수 없으므로 바로 실패한다.
    private static CSharpCompilation Compile(string source, string assemblyName, OutputKind outputKind)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var tree = CSharpSyntaxTree.ParseText(SourceText.From(source), parseOptions, "Test.cs");
        var compilationOptions = new CSharpCompilationOptions(
            outputKind,
            nullableContextOptions: NullableContextOptions.Enable);
        var compilation = CSharpCompilation.Create(assemblyName, [tree], s_references, compilationOptions);
        var errors = compilation.GetDiagnostics().Where(item => item.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("예제 코드가 컴파일되지 않는다: " + string.Join("; ", errors));
        }

        return compilation;
    }

    // "RKCS001:6,RKCS014:7"처럼 규칙 ID와 줄 번호(1부터)를 이어 붙인다.
    public static string Describe(IEnumerable<Diagnostic> diagnostics)
    {
        return string.Join(",", diagnostics.Select(item =>
            $"{item.Id}:{item.Location.GetLineSpan().StartLinePosition.Line + 1}"));
    }

    private static ImmutableArray<MetadataReference> CreateReferences()
    {
        var trustedAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return [.. trustedAssemblies
            .Split(Path.PathSeparator)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path))];
    }

    private sealed class TestOptionsProvider : AnalyzerConfigOptionsProvider
    {
        private readonly TestOptions _options;

        public TestOptionsProvider(IReadOnlyDictionary<string, string> values)
        {
            _options = new TestOptions(values);
        }

        public override AnalyzerConfigOptions GlobalOptions => _options;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return _options;
        }

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return _options;
        }
    }

    private sealed class TestOptions : AnalyzerConfigOptions
    {
        private readonly IReadOnlyDictionary<string, string> _values;

        public TestOptions(IReadOnlyDictionary<string, string> values)
        {
            _values = values;
        }

        public override bool TryGetValue(string key, out string value)
        {
            var isFound = _values.TryGetValue(key, out var found);
            value = found ?? string.Empty;
            return isFound;
        }
    }
}
