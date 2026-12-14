namespace RuleKeeper.Core.SourceText;

public enum SourceTokenKind
{
    Identifier,
    Number,
    StringLiteral,
    CharacterLiteral,
    LineComment,
    BlockComment,
    Punctuation,
}

// C 계열 소스의 토큰 하나. Start·End는 글자 위치(End는 포함하지 않는다), Line·Column은 1부터 센다.
// IsInDirective는 전처리 지시문 줄(#include, #pragma, #define 등)에 든 토큰이다.
public sealed record SourceToken(
    SourceTokenKind Kind,
    Int32 Start,
    Int32 End,
    Int32 Line,
    Int32 Column,
    Int32 EndLine,
    bool IsInDirective)
{
    public bool IsComment => Kind is SourceTokenKind.LineComment or SourceTokenKind.BlockComment;

    public string GetText(string text)
    {
        return text[Start..End];
    }
}
