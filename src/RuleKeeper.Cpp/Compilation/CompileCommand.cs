namespace RuleKeeper.Cpp.Compilation;

// compile_commands.json의 항목 하나: 파일 하나를 어떤 명령으로 컴파일하는가. File은 절대 경로다.
// Arguments[0]은 컴파일러(cl.exe, clang-cl.exe, clang++ 등)이고 나머지는 그 인자다.
internal sealed record CompileCommand(string Directory, string File, IReadOnlyList<string> Arguments)
{
    private const string ClDriverMode = "--driver-mode=cl";

    // MSVC 모양 인자(/I, /D)를 쓰는가. 컴파일러 이름이 cl·clang-cl이거나 --driver-mode=cl이 있으면 그렇다.
    public bool IsClMode
    {
        get
        {
            var compiler = Path.GetFileNameWithoutExtension(Arguments.Count > 0 ? Arguments[0] : string.Empty);
            return compiler.Equals("cl", StringComparison.OrdinalIgnoreCase) ||
                compiler.Equals("clang-cl", StringComparison.OrdinalIgnoreCase) ||
                Arguments.Contains(ClDriverMode, StringComparer.Ordinal);
        }
    }

    public CompileCommand WithFile(string file)
    {
        var replacedArguments = Arguments
            .Select((argument, index) => IsSourceArgument(index) ? file : argument)
            .ToList();
        return new CompileCommand(Directory, file, replacedArguments);
    }

    // 원본 파일을 뺀 인자(컴파일러 이름 포함). libclang은 파일을 따로 받는다.
    public IReadOnlyList<string> GetArgumentsWithoutFile()
    {
        return [.. Arguments.Where((_, index) => !IsSourceArgument(index))];
    }

    // 원본 파일을 가리키는 인자인가. 강제 include 값(-include x)은 같은 파일을 가리켜도 원본이 아니다.
    private bool IsSourceArgument(Int32 index)
    {
        return !ArgumentNormalizer.IsForcedIncludeValue(Arguments, index) && IsSameFile(Arguments[index]);
    }

    private bool IsSameFile(string argument)
    {
        if (string.Equals(argument, File, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (argument.StartsWith('-') || (IsClMode && argument.StartsWith('/')))
        {
            return false;
        }

        try
        {
            var fullPath = Path.GetFullPath(Path.Combine(Directory, argument));
            return string.Equals(fullPath, File, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception)
            when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
