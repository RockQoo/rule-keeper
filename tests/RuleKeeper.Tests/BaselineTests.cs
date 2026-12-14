using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;

namespace RuleKeeper.Tests;

[TestClass]
public sealed class BaselineTests
{
    [TestMethod]
    public void FingerprintIgnoresLineNumberAndSpacing()
    {
        var first = Fingerprint.Compute("RKCS005", "a.cs", Fingerprint.NormalizeLine("    var x = 42;  "));
        var second = Fingerprint.Compute("RKCS005", "a.cs", Fingerprint.NormalizeLine("var   x = 42;"));
        Assert.AreEqual(first, second);
        Assert.AreNotEqual(first, Fingerprint.Compute("RKCS002", "a.cs", "var x = 42;"));
        Assert.AreNotEqual(first, Fingerprint.Compute("RKCS005", "b.cs", "var x = 42;"));
        Assert.AreNotEqual(first, Fingerprint.Compute("RKCS005", "a.cs", "var x = 43;"));
    }

    [TestMethod]
    public void ShiftedLinesStayKnownAndExtraCopiesAreNew()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write("a.cs", "var x = 42;\n");
        var reader = new SourceLineReader(repo.Root);
        var baseline = BaselineMatcher.Create([Make(1)], reader);
        Assert.AreEqual(1, baseline.Entries.Count);
        Assert.AreEqual(1, baseline.Entries[0].Count);

        repo.Write("a.cs", "// 위에 줄을 더했다\n\nvar x = 42;\nvar x = 42;\n");
        var marks = BaselineMatcher.FindNew([Make(4), Make(3)], baseline, new SourceLineReader(repo.Root));
        CollectionAssert.AreEqual(new[] { true, false }, marks.ToArray());
    }

    // 여러 줄 [assembly: SuppressMessage( 는 첫 줄이 모두 같다. 끈 규칙이 다르면 다른 끄기로 알아봐야 한다.
    [TestMethod]
    public void MultiLineSuppressionsAreToldApartByRule()
    {
        const string Head = "[assembly: SuppressMessage(\n";
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write("G.cs", Head + "\"Naming\", \"RKCS002\")]\n" + Head + "\"Naming\", \"RKCS003\")]\n");
        var baseline = BaselineMatcher.Create(
            [Suppress(1, "RKCS002"), Suppress(3, "RKCS003")],
            new SourceLineReader(repo.Root));

        repo.Write("G.cs", Head + "\"Naming\", \"RKCS002\")]\n" + Head + "\"Naming\", \"RKCS005\")]\n" + Head +
            "\"Naming\", \"RKCS003\")]\n");
        var marks = BaselineMatcher.FindNew(
            [Suppress(1, "RKCS002"), Suppress(3, "RKCS005"), Suppress(5, "RKCS003")],
            baseline,
            new SourceLineReader(repo.Root));
        CollectionAssert.AreEqual(new[] { false, true, false }, marks.ToArray());
    }

    private static Violation Suppress(Int32 line, string ruleId)
    {
        return new Suppression("G.cs", line, [ruleId], "이유", "[assembly: SuppressMessage]", "csharp")
            .ToFingerprintViolation();
    }

    [TestMethod]
    public void SavedBaselineLoadsBack()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write("a.cs", "var x = 42;\nvar x = 42;\n");
        var baseline = BaselineMatcher.Create([Make(1), Make(2)], new SourceLineReader(repo.Root));
        baseline.Save(repo.Root);
        var loaded = BaselineFile.Load(repo.Root);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(2, loaded.Entries.Single().Count);
        Assert.IsNull(BaselineFile.Load(Path.Combine(repo.Root, "none")));

        repo.Write(BaselineFile.FileName, "{ broken");
        Assert.ThrowsExactly<InvalidDataException>(() => BaselineFile.Load(repo.Root));
    }

    private static Violation Make(Int32 line)
    {
        return new Violation("RKCS005", Severity.Warning, "a.cs", line, 1, "magic", "csharp");
    }
}
