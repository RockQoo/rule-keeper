using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// RKCPP016: 스마트 포인터 별칭. 저장소 안에서 정의한 class·struct X를 std::shared_ptr<X>·weak_ptr<X>·unique_ptr<X>로
// 직접 쓰면 X::SPtr·X::WPtr·X::UPtr를 쓰라고 한다. 인자가 이름 하나일 때만 본다: const 대상, 커스텀 deleter,
// 템플릿 인자, 표준·외부 타입은 별칭을 둘 수 없어 보지 않는다. 별칭을 정의하는 줄(using SPtr = ...)과
// "// alias-ok: 이유"가 붙은 줄도 보지 않는다.
internal static class SmartPointerRule
{
    private const Int32 PatternLength = 4;

    private static readonly Dictionary<string, string> s_aliases = new(StringComparer.Ordinal)
    {
        ["shared_ptr"] = "SPtr",
        ["weak_ptr"] = "WPtr",
        ["unique_ptr"] = "UPtr",
    };

    public static void Check(
        AstContext context,
        IReadOnlyList<ClangToken> tokens,
        IReadOnlySet<Int32> skippedLines,
        string path)
    {
        var aliasLines = FindAliasDefinitionLines(tokens);
        for (var index = 0; index + PatternLength < tokens.Count; index++)
        {
            var isStart = tokens[index].Text == "std" &&
                tokens[index + 1].Text == "::" &&
                s_aliases.ContainsKey(tokens[index + 2].Text) &&
                tokens[index + PatternLength - 1].Text == "<";
            var line = tokens[index].Line;
            if (!isStart || skippedLines.Contains(line) || aliasLines.Contains(line))
            {
                continue;
            }

            CheckArgument(context, tokens, index, path);
        }
    }

    // "std :: shared_ptr < [Ns ::]* X >" 에서 X가 저장소 안 class·struct면 위반이다.
    private static void CheckArgument(AstContext context, IReadOnlyList<ClangToken> tokens, Int32 start, string path)
    {
        var index = start + PatternLength;
        var qualifier = string.Empty;
        while (index + 2 < tokens.Count && tokens[index].Kind == CXTokenKind.CXToken_Identifier &&
            tokens[index + 1].Text == "::")
        {
            qualifier += tokens[index].Text + "::";
            index += 2;
        }

        var isSingleName = index + 1 < tokens.Count &&
            tokens[index].Kind == CXTokenKind.CXToken_Identifier &&
            tokens[index + 1].Text.StartsWith('>');
        var isStdType = qualifier.StartsWith("std::", StringComparison.Ordinal);
        if (!isSingleName || isStdType || !IsOurType(context, tokens[index].Cursor))
        {
            return;
        }

        var kind = tokens[start + 2].Text;
        var name = tokens[index].Text;
        var message = $"std::{kind}<{qualifier}{name}> 대신 {qualifier}{name}::{s_aliases[kind]}를 쓴다" +
            "(클래스 안에 별칭을 두고 밖에서는 별칭만)";
        var first = tokens[start];
        var violation = context.Factory.Create(CppRuleIds.SmartPointerAlias, path, first.Line, first.Column, message);
        context.Collector.Add(violation);
    }

    private static bool IsOurType(AstContext context, CXCursor cursor)
    {
        var declaration = clang.getCursorReferenced(cursor);
        var kind = clang.getCursorKind(declaration);
        if (kind is not (CXCursorKind.CXCursor_ClassDecl or CXCursorKind.CXCursor_StructDecl))
        {
            return false;
        }

        var location = clang.getCursorLocation(declaration);
        var file = ClangApi.GetFileName(ClangApi.GetExpansion(location).File);
        var relative = ClangApi.IsInSystemHeader(location) ? null : context.Scope.ToRelative(file);
        return relative is not null && !context.Scope.IsExcluded(relative);
    }

    private static HashSet<Int32> FindAliasDefinitionLines(IReadOnlyList<ClangToken> tokens)
    {
        var lines = new HashSet<Int32>();
        for (var index = 0; index + 2 < tokens.Count; index++)
        {
            var isAlias = tokens[index].Text == "using" &&
                tokens[index + 1].Text is "SPtr" or "WPtr" or "UPtr" &&
                tokens[index + 2].Text == "=";
            if (isAlias)
            {
                lines.Add(tokens[index].Line);
            }
        }

        return lines;
    }
}
