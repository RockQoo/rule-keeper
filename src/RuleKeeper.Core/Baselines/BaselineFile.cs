using System.Text.Json;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Baselines;

// 대상 저장소의 rule-keeper-baseline.json(커밋한다). 기존 위반을 적어 두고 새 위반에만 실패하게 한다.
// 같은 지문이 여러 번 나오면 Count로 센다. 그보다 많아진 만큼이 새 위반이다.
public sealed class BaselineFile
{
    public const string FileName = "rule-keeper-baseline.json";
    public const Int32 CurrentVersion = 1;

    public Int32 Version { get; init; } = CurrentVersion;

    public List<BaselineEntry> Entries { get; init; } = [];

    public static string GetPath(string repoRoot)
    {
        return Path.Combine(repoRoot, FileName);
    }

    public static BaselineFile? Load(string repoRoot)
    {
        var path = GetPath(repoRoot);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<BaselineFile>(File.ReadAllText(path), JsonFiles.Options)
                ?? throw new InvalidDataException($"{FileName}이 비어 있다");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{FileName}을 읽지 못했다: {exception.Message}", exception);
        }
    }

    public void Save(string repoRoot)
    {
        JsonFiles.Write(GetPath(repoRoot), this);
    }
}

public sealed record BaselineEntry(string Fingerprint, string RuleId, string Path, string Text, Int32 Count);
