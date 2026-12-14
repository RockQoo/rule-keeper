using System.Text.Json;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Processes;
using RuleKeeper.Core.SourceText;
using RuleKeeper.Cpp;
using RuleKeeper.Cpp.Ast;
using RuleKeeper.Cpp.Compilation;
using RuleKeeper.Cpp.Configuration;
using RuleKeeper.Cpp.Text;
using RuleKeeper.Cpp.Tidy;

namespace RuleKeeper.Tests;

// C++ 검사기의 부품 단위 테스트. LLVM이 없어도 돈다.
[TestClass]
public sealed class CppUnitTests
{
    [TestMethod]
    public void LexerKeepsRawStringsAndDirectives()
    {
        const string text = "#define A 1 // x\nauto s = R\"x(// not comment)x\"; // tail\nint n = 1'000;\n";
        var tokens = CFamilyLexer.Tokenize(text);
        var comments = tokens.Where(token => token.IsComment).ToList();
        Assert.HasCount(2, comments);
        Assert.IsTrue(comments[0].IsInDirective);
        Assert.AreEqual(2, comments[1].Line);
        Assert.IsTrue(tokens.Any(token => token.Kind == SourceTokenKind.StringLiteral && token.Line == 2));
        Assert.IsTrue(tokens.Any(token => token.Kind == SourceTokenKind.Number && token.GetText(text) == "1'000"));
    }

    [TestMethod]
    public void LayoutScannerFindsTrailingCommentsBlankLinesAndLongLines()
    {
        var text = "int a = 0; // tail\nint b = 0; // NOLINT\n\n\n\nint c = 0;\n" + new string('x', 30) + "\n";
        var tokens = CFamilyLexer.Tokenize(text);
        var issues = LayoutScanner.Scan(text, tokens, new LayoutOptions(20, ["NOLINT"]));
        Assert.IsTrue(issues.Any(issue => issue.Kind == LayoutIssueKind.TrailingComment && issue.Line == 1));
        Assert.IsFalse(issues.Any(issue => issue.Kind == LayoutIssueKind.TrailingComment && issue.Line == 2));
        Assert.IsTrue(issues.Any(issue => issue.Kind == LayoutIssueKind.ConsecutiveBlankLine));
        Assert.IsTrue(issues.Any(issue => issue.Kind == LayoutIssueKind.LongLine && issue.Line == 7));
    }

    [TestMethod]
    public void NolintMapHandlesNextLineAndBlocks()
    {
        const string text =
            "// NOLINTNEXTLINE(RKCPP011)\nint a;\n// NOLINTBEGIN(RKCPP0*)\nint b;\n// NOLINTEND\nint c;\n";
        var map = NolintMap.Parse(text, CFamilyLexer.Tokenize(text));
        Assert.IsTrue(map.IsSuppressed("RKCPP011", 2));
        Assert.IsFalse(map.IsSuppressed("RKCPP012", 2));
        Assert.IsTrue(map.IsSuppressed("RKCPP012", 4));
        Assert.IsFalse(map.IsSuppressed("RKCPP011", 6));
    }

    [TestMethod]
    public void NameFactsReadPrefixesAndPlurals()
    {
        Assert.AreEqual("count", NameFacts.StripPrefix("s_count"));
        Assert.AreEqual("MaxSize", NameFacts.StripPrefix("kMaxSize"));
        Assert.IsTrue(NameFacts.HasWordPrefix("isReady", ["is", "has"]));
        Assert.IsFalse(NameFacts.HasWordPrefix("island", ["is", "has"]));
        Assert.IsTrue(NameFacts.IsPlural("sessions"));
        Assert.IsTrue(NameFacts.IsPlural("children"));
        Assert.IsFalse(NameFacts.IsPlural("session"));
        Assert.IsTrue(NameFacts.IsInterfaceName("ISink"));
        Assert.IsFalse(NameFacts.IsInterfaceName("Item"));
    }

    [TestMethod]
    public void TidyConfigMergesChecksAndOptions()
    {
        const string text = "# comment\nChecks: >\n  -*,\n  modernize-use-override\nSystemHeaders: false\n" +
            "CheckOptions:\n  modernize-use-override.AllowOverrideAndFinal: 'false'\n";
        var config = TidyConfig.Parse(text);
        config.Apply("-modernize-use-override", new Dictionary<string, string> { ["a.b"] = "it's" });
        Assert.AreEqual("-*,modernize-use-override,-modernize-use-override", string.Join(',', config.Checks));
        Assert.AreEqual("false", config.Options["modernize-use-override.AllowOverrideAndFinal"]);
        var yaml = config.ToYaml();
        StringAssert.Contains(yaml, "SystemHeaders: false");
        StringAssert.Contains(yaml, "a.b: 'it''s'");
    }

    [TestMethod]
    public void TidyOutputParserReadsDiagnosticsAndToolErrors()
    {
        const string output = "C:\\repo\\a.cpp:3:5: warning: bad [readability-magic-numbers]\n" +
            "    int x = 7; // error here\n" +
            "C:\\repo\\a.cpp:9:1: error: unknown type name 'Foo' [clang-diagnostic-error]\n";
        var diagnostics = TidyOutputParser.ParseDiagnostics(output);
        Assert.HasCount(2, diagnostics);
        Assert.AreEqual("C:\\repo\\a.cpp", diagnostics[0].File);
        Assert.IsFalse(diagnostics[0].IsParseError);
        Assert.IsTrue(diagnostics[1].IsParseError);
        Assert.IsEmpty(TidyOutputParser.FindToolErrors("2 errors generated.\nError while processing a.cpp.\n"));
        Assert.HasCount(1, TidyOutputParser.FindToolErrors("error: unable to handle compilation\n"));
    }

    [TestMethod]
    public void CommandLineSplitterHonoursQuotes()
    {
        var parts = CommandLineSplitter.Split("cl.exe /c \"/IC:\\My Folder\" -DNAME=\\\"x\\\" a.cpp");
        string[] expectedParts = ["cl.exe", "/c", "/IC:\\My Folder", "-DNAME=\"x\"", "a.cpp"];
        CollectionAssert.AreEqual(expectedParts, parts.ToArray());
    }

    [TestMethod]
    public void HeaderBorrowsNearestSourceAndForcesPrecompiledHeader()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write("Game/pch.h", "#pragma once\n");
        repo.Write("Game/World.cpp", "// first\n#include \"pch.h\"\n#include \"World.h\"\n");
        repo.Write("Other/Other.cpp", "int x;\n");
        var world = Path.Combine(repo.Root, "Game", "World.cpp");
        var other = Path.Combine(repo.Root, "Other", "Other.cpp");
        CompileCommand[] sources =
        [
            new(repo.Root, other, ["clang-cl.exe", "/c", other]),
            ArgumentNormalizer.Normalize(new(repo.Root, world, ["clang-cl.exe", "/c", "/Yupch.h", world])),
        ];
        var header = Path.Combine(repo.Root, "Game", "Sub", "World.h");
        var command = new HeaderCommandFactory(sources, ["pch.h"]).Create(header, isHeader: true)!;
        Assert.AreEqual(header, command.File);
        CollectionAssert.Contains(command.Arguments.ToList(), "/TP");
        Assert.IsTrue(command.Arguments.Any(argument => argument.StartsWith("/FI", StringComparison.Ordinal)));
        Assert.IsFalse(command.Arguments.Any(argument => argument.StartsWith("/Yu", StringComparison.Ordinal)));
        var pchPath = Path.Combine(repo.Root, "Game", "pch.h");
        var pchCommand = new HeaderCommandFactory(sources, ["pch.h"]).Create(pchPath, isHeader: true)!;
        Assert.IsFalse(pchCommand.Arguments.Any(argument => argument.StartsWith("/FI", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void NormalizerMakesIncludeFoldersAbsolute()
    {
        var directory = Path.Combine(Path.GetTempPath(), "build");
        var file = Path.Combine(directory, "a.cpp");
        string[] originalArguments = ["clang++", "-Iinc", "-isystem", "ext", "-include", "pch.h", file];
        var command = new CompileCommand(directory, file, originalArguments);
        var arguments = ArgumentNormalizer.Normalize(command).Arguments.ToList();
        CollectionAssert.Contains(arguments, "-I" + Path.Combine(directory, "inc"));
        CollectionAssert.Contains(arguments, Path.Combine(directory, "ext"));
        CollectionAssert.Contains(arguments, "pch.h");
        CollectionAssert.Contains(arguments, "-w");
    }

    [TestMethod]
    public void VcxprojOutputBecomesClangClCommands()
    {
        const string json = """
            Some MSBuild banner
            {
              "Properties": { "IncludePath": "C:\\sdk\\include;%(IncludePath)" },
              "Items": { "ClCompile": [ {
                "FullPath": "C:\\repo\\Game\\World.cpp",
                "LanguageStandard": "stdcpp20",
                "PreprocessorDefinitions": "WIN32;_DEBUG;%(PreprocessorDefinitions)",
                "AdditionalIncludeDirectories": "C:\\repo\\Game;C:\\repo\\vcpkg_installed\\x64\\include",
                "PrecompiledHeader": "Use",
                "PrecompiledHeaderFile": "pch.h"
              } ] }
            }
            """;
        var source = VcxprojEvaluator.Parse(json, "C:\\repo\\Game").Single();
        var arguments = source.Command.Arguments;
        Assert.AreEqual("pch.h", source.PrecompiledHeader);
        Assert.IsTrue(source.Command.IsClMode);
        CollectionAssert.Contains(arguments.ToList(), "/std:c++20");
        CollectionAssert.Contains(arguments.ToList(), "/D_DEBUG");
        CollectionAssert.Contains(arguments.ToList(), "/IC:\\repo\\Game");
        CollectionAssert.Contains(arguments.ToList(), "/imsvcC:\\repo\\vcpkg_installed\\x64\\include");
        CollectionAssert.Contains(arguments.ToList(), "/imsvcC:\\sdk\\include");
        Assert.IsFalse(arguments.Any(argument => argument.Contains('%', StringComparison.Ordinal)));
    }

    [TestMethod]
    public void CrashedClangTidyIsFailure()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        var file = Path.Combine(repo.Root, "a.cpp");
        var settings = CppSettings.Load(Path.Combine(AppContext.BaseDirectory, "rules"), null);
        var scope = new SourceScope(repo.Root, [], [], null);
        var collector = new FindingCollector();
        var runner = new TidyRunner("clang-tidy", repo.Root, "x.yaml", scope, new FindingFactory(settings), collector);
        const Int32 accessViolation = -1073741819;
        const string StackDump = "Stack dump:\n0. Program arguments: x\n";
        var crashed = new ProcessResult(accessViolation, string.Empty, StackDump, IsTimedOut: false, IsStarted: true);
        runner.Collect(new CompileCommand(repo.Root, file, ["clang++", file]), crashed);
        Assert.HasCount(1, collector.GetFailures());
    }

    [TestMethod]
    public void SourcesExcludedFromBuildAreSkipped()
    {
        const string json = """
            {
              "Properties": { "IncludePath": "" },
              "Items": { "ClCompile": [
                { "FullPath": "C:\\repo\\Game\\World.cpp", "ExcludedFromBuild": "" },
                { "FullPath": "C:\\repo\\Game\\Linux.cpp", "ExcludedFromBuild": "true" }
              ] }
            }
            """;
        var sources = VcxprojEvaluator.Parse(json, "C:\\repo\\Game");
        Assert.AreEqual("C:\\repo\\Game\\World.cpp", sources.Single().Command.File);
    }

    [TestMethod]
    public void SettingsMergeProjectOverrides()
    {
        using var document = JsonDocument.Parse("""
            { "severity": { "RKCPP011": "none", "RKCPP002": "error" }, "functionLines": { "warning": 40, "error": 80 } }
            """);
        var settings = CppSettings.Load(Path.Combine(AppContext.BaseDirectory, "rules"), document.RootElement);
        Assert.IsNull(settings.GetSeverity("RKCPP011", Severity.Warning));
        Assert.AreEqual(Severity.Error, settings.GetSeverity("RKCPP002", Severity.Warning));
        Assert.AreEqual(Severity.Error, settings.GetSeverity("RKCPP001", Severity.Warning));
        Assert.AreEqual(new LineLimits(40, 80), settings.FunctionLines);
        Assert.AreEqual(new LineLimits(300, 500), settings.TypeLines);
    }

    [TestMethod]
    public void OptionsRejectUnknownKeys()
    {
        using var good = JsonDocument.Parse("""{ "vcxproj": "Src/**/*.vcxproj", "jobs": 4 }""");
        var options = CppOptions.Parse(good.RootElement);
        CollectionAssert.AreEqual(new[] { "Src/**/*.vcxproj" }, options.VcxprojPatterns.ToArray());
        Assert.AreEqual(4, options.Jobs);
        using var bad = JsonDocument.Parse("""{ "compileComands": "x" }""");
        Assert.Throws<ConfigException>(() => CppOptions.Parse(bad.RootElement));
    }
}
