namespace RuleKeeper.Core.SourceText;

// 글자 위치를 줄·칸(1부터)으로 바꾼다. 줄은 '\n'으로 나눈다.
public sealed class LineMap
{
    private readonly List<Int32> _lineStarts = [0];

    public LineMap(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\n')
            {
                _lineStarts.Add(index + 1);
            }
        }
    }

    public Int32 LineCount => _lineStarts.Count;

    public Int32 GetLine(Int32 position)
    {
        var found = _lineStarts.BinarySearch(position);
        return found >= 0 ? found + 1 : ~found;
    }

    public Int32 GetColumn(Int32 position)
    {
        return position - _lineStarts[GetLine(position) - 1] + 1;
    }

    public Int32 GetLineStart(Int32 line)
    {
        return _lineStarts[line - 1];
    }
}
