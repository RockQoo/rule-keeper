namespace RuleKeeper.Cpp.Compilation;

// 컴파일 명령을 clang 도구가 읽기 좋게 고친다. 미리 컴파일된 헤더 사용 인자(/Yu, /Fp 등)는 MSVC가 만든 .pch를
// clang이 읽지 못하므로 뺀다(소스의 #include "pch.h"를 그대로 읽는다). 경고는 끈다(컴파일 경고는 빌드가 본다).
internal static class ArgumentNormalizer
{
    private const string VectorAlgorithmsDefine = "/D_USE_STD_VECTOR_ALGORITHMS=0";

    private static readonly string[] s_clPchPrefixes = ["/Yu", "/Yc", "/Fp", "-Yu", "-Yc", "-Fp"];
    private static readonly string[] s_clIncludePrefixes = ["/I", "-I"];
    private static readonly string[] s_gccIncludePrefixes = ["-I", "-isystem", "-iquote"];
    private static readonly string[] s_clSystemPrefixes = ["/imsvc", "-imsvc", "/external:I", "-external:I"];
    private static readonly string[] s_gccSystemPrefixes = ["-isystem", "-idirafter"];
    private static readonly string[] s_clFolderPrefixes =
        ["/I", "-I", "/imsvc", "-imsvc", "/external:I", "-external:I"];
    private static readonly string[] s_gccFolderPrefixes = ["-I", "-isystem", "-iquote", "-idirafter"];
    private static readonly string[] s_clForcedIncludePrefixes = ["/FI", "-FI"];
    private static readonly string[] s_gccForcedIncludePrefixes = ["-include", "-imacros"];

    public static CompileCommand Normalize(CompileCommand command)
    {
        var keptArguments = command.Arguments.Where(argument => !IsPchArgument(command, argument));
        var arguments = ToAbsoluteForcedIncludes(command, ToAbsoluteFolders(command, keptArguments));
        if (command.IsClMode)
        {
            AddMissing(arguments, "/w");
            AddMissing(arguments, VectorAlgorithmsDefine);
        }
        else
        {
            AddMissing(arguments, "-w");
        }

        return command with { Arguments = arguments };
    }

    // 헤더를 C++ 소스처럼 읽게 하고, 필요하면 미리 컴파일된 헤더를 강제 include로 붙인다.
    public static CompileCommand AsHeader(CompileCommand command, string? forcedInclude)
    {
        var arguments = command.Arguments.ToList();
        var position = Math.Min(1, arguments.Count);
        if (command.IsClMode)
        {
            arguments.Insert(position, "/TP");
            if (forcedInclude is not null)
            {
                arguments.Insert(position + 1, "/FI" + forcedInclude);
            }
        }
        else
        {
            arguments.InsertRange(position, ["-x", "c++"]);
            if (forcedInclude is not null)
            {
                arguments.InsertRange(position + 2, ["-include", forcedInclude]);
            }
        }

        return command with { Arguments = arguments };
    }

    // /I, -I, -isystem 등으로 준 include 폴더. 붙여 쓴 것(/Ifoo)과 띄어 쓴 것(-I foo)을 모두 읽는다.
    public static IReadOnlyList<string> GetIncludeFolders(CompileCommand command)
    {
        return FindFolders(command, command.IsClMode ? s_clIncludePrefixes : s_gccIncludePrefixes);
    }

    // 시스템 헤더로 읽히는 폴더(-isystem, /imsvc 등). 이 아래 헤더는 저장소 안에 있어도 검사하지 않는다.
    public static IReadOnlyList<string> GetSystemIncludeFolders(CompileCommand command)
    {
        return FindFolders(command, command.IsClMode ? s_clSystemPrefixes : s_gccSystemPrefixes);
    }

    private static List<string> FindFolders(CompileCommand command, string[] prefixes)
    {
        var folders = new List<string>();
        for (var index = 0; index < command.Arguments.Count; index++)
        {
            var argument = command.Arguments[index];
            var prefix = prefixes.FirstOrDefault(item => argument.StartsWith(item, StringComparison.Ordinal));
            if (prefix is null)
            {
                continue;
            }

            var isSeparate = argument.Length == prefix.Length && index + 1 < command.Arguments.Count;
            folders.Add(isSeparate ? command.Arguments[++index] : argument[prefix.Length..]);
        }

        return folders;
    }

    // 상대 경로 include 폴더를 명령의 Directory 기준 절대 경로로 바꾼다. libclang은 이 프로세스의 현재 폴더 기준으로 읽는다.
    private static List<string> ToAbsoluteFolders(CompileCommand command, IEnumerable<string> sourceArguments)
    {
        var prefixes = command.IsClMode ? s_clFolderPrefixes : s_gccFolderPrefixes;
        var arguments = sourceArguments.ToList();
        var convertedArguments = new List<string>(arguments.Count);
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var prefix = prefixes
                .Where(item => argument.StartsWith(item, StringComparison.Ordinal))
                .MaxBy(item => item.Length);
            if (prefix is null || (argument.Length == prefix.Length && index + 1 >= arguments.Count))
            {
                convertedArguments.Add(argument);
            }
            else if (argument.Length == prefix.Length)
            {
                convertedArguments.AddRange([argument, ToAbsolute(command.Directory, arguments[++index])]);
            }
            else
            {
                convertedArguments.Add(prefix + ToAbsolute(command.Directory, argument[prefix.Length..]));
            }
        }

        return convertedArguments;
    }

    // 강제 include(/FI, -include)는 컴파일러가 먼저 작업 폴더(명령의 Directory)에서, 없으면 include 경로에서 찾는다.
    // libclang은 작업 폴더가 이 프로세스의 현재 폴더라서, Directory 기준으로 있는 파일만 절대 경로로 바꾼다.
    private static List<string> ToAbsoluteForcedIncludes(CompileCommand command, List<string> arguments)
    {
        var prefixes = command.IsClMode ? s_clForcedIncludePrefixes : s_gccForcedIncludePrefixes;
        var convertedArguments = new List<string>(arguments.Count);
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var prefix = prefixes.FirstOrDefault(item => argument.StartsWith(item, StringComparison.Ordinal));
            if (prefix is null || (argument.Length == prefix.Length && index + 1 >= arguments.Count))
            {
                convertedArguments.Add(argument);
            }
            else if (argument.Length == prefix.Length)
            {
                convertedArguments.AddRange([argument, ToExistingAbsolute(command.Directory, arguments[++index])]);
            }
            else
            {
                convertedArguments.Add(prefix + ToExistingAbsolute(command.Directory, argument[prefix.Length..]));
            }
        }

        return convertedArguments;
    }

    private static string ToExistingAbsolute(string directory, string file)
    {
        var absolute = ToAbsolute(directory, file);
        return File.Exists(absolute) ? absolute : file;
    }

    // 강제 include의 값인가(-include 다음 인자). 이 값은 컴파일할 원본 파일이 아니다.
    public static bool IsForcedIncludeValue(IReadOnlyList<string> arguments, Int32 index)
    {
        return index > 0 && (s_gccForcedIncludePrefixes.Contains(arguments[index - 1], StringComparer.Ordinal) ||
            s_clForcedIncludePrefixes.Contains(arguments[index - 1], StringComparer.Ordinal));
    }

    private static string ToAbsolute(string directory, string folder)
    {
        return folder.Length == 0 || Path.IsPathRooted(folder) ? folder : Path.GetFullPath(folder, directory);
    }

    private static bool IsPchArgument(CompileCommand command, string argument)
    {
        return command.IsClMode && s_clPchPrefixes.Any(prefix => argument.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static void AddMissing(List<string> arguments, string argument)
    {
        if (!arguments.Contains(argument, StringComparer.Ordinal))
        {
            arguments.Insert(Math.Min(1, arguments.Count), argument);
        }
    }
}
