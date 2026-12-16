namespace RuleKeeper.Cpp.Ast;

// 이름 모양 도우미. 접두사(_, s_, t_, g_, k)를 떼고 "낱말로 시작하는가", "복수형인가"를 본다.
internal static class NameFacts
{
    private static readonly string[] s_variablePrefixes = ["s_", "t_", "g_", "_"];

    // 변환 함수: 이 앞말로 시작하고 Bool·Boolean으로 끝난다(2026-12-16 사용자 결정, C# RKCS002와 같다).
    private static readonly string[] s_conversionPrefixes = ["to", "read", "write", "parse", "opt"];
    private static readonly string[] s_conversionSuffixes = ["Bool", "Boolean"];

    private static readonly string[] s_irregularPluralSuffixes =
        ["children", "criteria", "data", "indices", "matrices", "men", "people", "women"];

    // "_isReady" → "isReady", "s_hasItems" → "hasItems", "kIsEnabled" → "IsEnabled".
    public static string StripPrefix(string name)
    {
        foreach (var prefix in s_variablePrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name.Length > prefix.Length)
            {
                return name[prefix.Length..];
            }
        }

        var isConstant = name.Length > 1 && name[0] == 'k' && char.IsAsciiLetterUpper(name[1]);
        return isConstant ? name[1..] : name;
    }

    // prefixes는 소문자로 적는다. "isReady"·"IsReady"·"is"는 "is"로 시작하지만 "island"는 아니다.
    public static bool HasWordPrefix(string name, IReadOnlyList<string> prefixes)
    {
        return prefixes.Any(prefix => IsWordStart(name, prefix));
    }

    // ReadBool·WriteBool·ToBoolean·OptBool: 읽은 값이 bool이라는 뜻이지 "읽었는가"를 묻는 이름이 아니다.
    public static bool IsConversionName(string name)
    {
        return HasWordPrefix(name, s_conversionPrefixes) &&
            s_conversionSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));
    }

    public static bool IsPlural(string name)
    {
        return name.EndsWith('s') ||
            name.EndsWith('S') ||
            s_irregularPluralSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    // 이름이 밑줄뿐인 버림 이름(_, __). C#의 RKCS003과 같이 컬렉션 이름 규칙을 보지 않는다.
    public static bool IsDiscardName(string name)
    {
        return name.Length > 0 && name.All(character => character == '_');
    }

    public static bool IsInterfaceName(string name)
    {
        return name.Length > 1 && name[0] == 'I' && char.IsAsciiLetterUpper(name[1]);
    }

    private static bool IsWordStart(string name, string prefix)
    {
        if (name.Length < prefix.Length || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (name.Length == prefix.Length)
        {
            return true;
        }

        var next = name[prefix.Length];
        return char.IsAsciiLetterUpper(next) || char.IsAsciiDigit(next) || next == '_';
    }
}
