namespace RuleKeeper.Core.SourceText;

// C·C++ 소스를 주석, 문자열, 문자, 숫자, 식별자, 기호 토큰으로 나눈다. 컴파일러만큼 정확할 필요는 없고
// "이 '//'가 주석인가 문자열 안인가"를 틀리지 않는 것이 목적이다. 원시 문자열(R"x(...)x"), 접두사 문자열(u8"", L''),
// 숫자 자릿수 구분(1'000), 줄 이음(\ + 줄바꿈)을 안다.
public sealed class CFamilyLexer
{
    private static readonly HashSet<string> s_literalPrefixes = new(StringComparer.Ordinal)
    {
        "L", "u", "U", "u8", "R", "LR", "uR", "UR", "u8R",
    };

    private readonly string _text;
    private readonly LineMap _lines;
    private readonly List<SourceToken> _tokens = [];
    private Int32 _position;
    private bool _isLineStart = true;
    private bool _isInDirective;

    private CFamilyLexer(string text)
    {
        _text = text;
        _lines = new LineMap(text);
    }

    public static IReadOnlyList<SourceToken> Tokenize(string text)
    {
        var lexer = new CFamilyLexer(text);
        while (lexer._position < text.Length)
        {
            lexer.ScanNext();
        }

        return lexer._tokens;
    }

    private char Peek(Int32 offset)
    {
        var index = _position + offset;
        return index < _text.Length ? _text[index] : '\0';
    }

    private void ScanNext()
    {
        var current = _text[_position];
        if (current == '\n')
        {
            _isLineStart = true;
            _isInDirective = false;
            _position++;
            return;
        }

        var continuationLength = GetLineContinuationLength(_position);
        if (continuationLength > 0 || char.IsWhiteSpace(current))
        {
            _position += Math.Max(continuationLength, 1);
            return;
        }

        AddToken(_position, ScanToken(current));
    }

    // '\' 뒤에 (공백 없이) 줄바꿈이 오면 줄 이음이다. 그 길이를 돌려준다.
    private Int32 GetLineContinuationLength(Int32 position)
    {
        if (_text[position] != '\\')
        {
            return 0;
        }

        var next = position + 1;
        if (next < _text.Length && _text[next] == '\r')
        {
            next++;
        }

        return next < _text.Length && _text[next] == '\n' ? next - position + 1 : 0;
    }

    private void AddToken(Int32 start, SourceTokenKind kind)
    {
        var isDirectiveStart = _isLineStart && kind == SourceTokenKind.Punctuation && _text[start] == '#';
        if (isDirectiveStart)
        {
            _isInDirective = true;
        }

        if (kind is not (SourceTokenKind.LineComment or SourceTokenKind.BlockComment))
        {
            _isLineStart = false;
        }

        var endLine = _lines.GetLine(Math.Max(start, _position - 1));
        _tokens.Add(new SourceToken(
            kind,
            start,
            _position,
            _lines.GetLine(start),
            _lines.GetColumn(start),
            endLine,
            _isInDirective));
    }

    private SourceTokenKind ScanToken(char current)
    {
        if (current == '/' && Peek(1) == '/')
        {
            return ScanLineComment();
        }

        if (current == '/' && Peek(1) == '*')
        {
            return ScanBlockComment();
        }

        if (current is '"' or '\'')
        {
            return ScanQuoted(current);
        }

        if (char.IsAsciiDigit(current) || (current == '.' && char.IsAsciiDigit(Peek(1))))
        {
            return ScanNumber();
        }

        if (IsIdentifierStart(current))
        {
            return ScanIdentifierOrLiteral();
        }

        _position++;
        return SourceTokenKind.Punctuation;
    }

    private SourceTokenKind ScanLineComment()
    {
        while (_position < _text.Length && _text[_position] != '\n')
        {
            var continuationLength = GetLineContinuationLength(_position);
            _position += Math.Max(continuationLength, 1);
        }

        return SourceTokenKind.LineComment;
    }

    private SourceTokenKind ScanBlockComment()
    {
        var end = _text.IndexOf("*/", _position + "/*".Length, StringComparison.Ordinal);
        _position = end < 0 ? _text.Length : end + "*/".Length;
        return SourceTokenKind.BlockComment;
    }

    // 따옴표 하나로 둘러싼 문자열이나 문자. 닫는 따옴표 없이 줄이 끝나면 거기서 멈춘다.
    private SourceTokenKind ScanQuoted(char quote)
    {
        _position++;
        while (_position < _text.Length && _text[_position] != quote && _text[_position] != '\n')
        {
            _position += _text[_position] == '\\' && _position + 1 < _text.Length ? 2 : 1;
        }

        if (_position < _text.Length && _text[_position] == quote)
        {
            _position++;
        }

        return quote == '"' ? SourceTokenKind.StringLiteral : SourceTokenKind.CharacterLiteral;
    }

    // 전처리 숫자: 숫자, 글자, '_', '.', 자릿수 구분 ''', 지수 부호(e+, p-).
    private SourceTokenKind ScanNumber()
    {
        _position++;
        while (_position < _text.Length)
        {
            var current = _text[_position];
            var previous = _text[_position - 1];
            var isExponentSign = current is '+' or '-' && previous is 'e' or 'E' or 'p' or 'P';
            var isSeparator = current == '\'' && char.IsAsciiLetterOrDigit(Peek(1));
            if (!(char.IsAsciiLetterOrDigit(current) || current is '_' or '.' || isExponentSign || isSeparator))
            {
                break;
            }

            _position++;
        }

        return SourceTokenKind.Number;
    }

    private SourceTokenKind ScanIdentifierOrLiteral()
    {
        var start = _position;
        while (_position < _text.Length && IsIdentifierPart(_text[_position]))
        {
            _position++;
        }

        var word = _text[start.._position];
        var next = _position < _text.Length ? _text[_position] : '\0';
        if (next is not ('"' or '\'') || !s_literalPrefixes.Contains(word))
        {
            return SourceTokenKind.Identifier;
        }

        var isRaw = word.EndsWith('R') && next == '"';
        return isRaw ? ScanRawString() : ScanQuoted(next);
    }

    // R"구분자( ... )구분자"
    private SourceTokenKind ScanRawString()
    {
        var open = _text.IndexOf('(', _position);
        if (open < 0)
        {
            return ScanQuoted('"');
        }

        var delimiter = _text[(_position + 1)..open];
        var closing = ")" + delimiter + "\"";
        var end = _text.IndexOf(closing, open + 1, StringComparison.Ordinal);
        _position = end < 0 ? _text.Length : end + closing.Length;
        return SourceTokenKind.StringLiteral;
    }

    private static bool IsIdentifierStart(char character)
    {
        return char.IsAsciiLetter(character) || character == '_' || character > '\u007f';
    }

    private static bool IsIdentifierPart(char character)
    {
        return IsIdentifierStart(character) || char.IsAsciiDigit(character);
    }
}
