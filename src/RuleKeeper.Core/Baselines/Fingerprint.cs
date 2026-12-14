using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RuleKeeper.Core.Baselines;

// 위반의 지문: 규칙 ID + 파일(저장소 기준, '/') + 그 줄의 내용. 줄 번호는 넣지 않는다.
// 줄이 위아래로 밀려도 같은 위반으로 알아본다. 줄 내용은 앞뒤 공백을 빼고 안쪽 공백을 하나로 줄인다.
public static partial class Fingerprint
{
    private const Int32 HexLength = 32;

    public static string NormalizeLine(string line)
    {
        return WhitespaceRegex().Replace(line.Trim(), " ");
    }

    public static string Compute(string ruleId, string path, string normalizedLine)
    {
        var text = string.Join('\n', ruleId, path.Replace('\\', '/'), normalizedLine);
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexStringLower(hashBytes)[..HexLength];
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
