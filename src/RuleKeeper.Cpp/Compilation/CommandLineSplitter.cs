using System.Text;

namespace RuleKeeper.Cpp.Compilation;

// 셸 한 줄을 인자 목록으로 나눈다. 큰따옴표·작은따옴표로 묶은 공백과 '\"'(따옴표 그대로)를 안다.
// Windows 경로의 '\'는 그대로 둔다.
internal sealed class CommandLineSplitter
{
    private readonly List<string> _arguments = [];
    private readonly StringBuilder _current = new();
    private char _quote;
    private bool _hasToken;

    public static IReadOnlyList<string> Split(string commandLine)
    {
        var splitter = new CommandLineSplitter();
        for (var index = 0; index < commandLine.Length; index++)
        {
            var isEscapedQuote = commandLine[index] == '\\' &&
                index + 1 < commandLine.Length &&
                commandLine[index + 1] == '"';
            if (isEscapedQuote)
            {
                splitter.Append('"');
                index++;
                continue;
            }

            splitter.Accept(commandLine[index]);
        }

        splitter.Flush();
        return splitter._arguments;
    }

    private void Accept(char character)
    {
        if (_quote != '\0')
        {
            if (character == _quote)
            {
                _quote = '\0';
                return;
            }

            Append(character);
        }
        else if (character is '"' or '\'')
        {
            _quote = character;
            _hasToken = true;
        }
        else if (char.IsWhiteSpace(character))
        {
            Flush();
        }
        else
        {
            Append(character);
        }
    }

    private void Append(char character)
    {
        _current.Append(character);
        _hasToken = true;
    }

    private void Flush()
    {
        if (_hasToken)
        {
            _arguments.Add(_current.ToString());
            _current.Clear();
        }

        _hasToken = false;
    }
}
