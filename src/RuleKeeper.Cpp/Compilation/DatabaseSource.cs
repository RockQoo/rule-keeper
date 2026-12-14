using RuleKeeper.Cpp.Configuration;

namespace RuleKeeper.Cpp.Compilation;

// 컴파일 명령을 어디서 얻을지 정한다.
// 1. cpp.compileCommands: compile_commands.json 파일이나 그 파일이 든 폴더(CMake 빌드 폴더).
// 2. cpp.vcxproj: vcxproj를 MSBuild로 평가해 만든다.
// 3. 둘 다 없으면 저장소 최상위와 build/ 아래의 compile_commands.json을 찾는다.
internal static class DatabaseSource
{
    private static readonly string[] s_defaultFolders =
        [".", "build", "out", "cmake-build-debug", "cmake-build-release"];

    public static async Task<DatabaseResult> LoadAsync(
        string repoRoot,
        string workFolder,
        CppOptions options,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        if (options.CompileCommands is not null)
        {
            return LoadFile(ResolveDatabasePath(Path.Combine(repoRoot, options.CompileCommands)));
        }

        if (options.VcxprojPatterns.Count > 0)
        {
            var database = new VcxprojDatabase(repoRoot, workFolder);
            return await database.LoadOrCreateAsync(options, options.Jobs, deadline, token);
        }

        var found = s_defaultFolders
            .Select(folder => Path.Combine(repoRoot, folder, CompileDatabase.FileName))
            .FirstOrDefault(File.Exists);
        return found is null
            ? DatabaseResult.Failed(
                "C++ 컴파일 명령이 없다. rule-keeper.json의 cpp.compileCommands(compile_commands.json 또는 그 폴더)나 " +
                "cpp.vcxproj(vcxproj 패턴)를 적는다")
            : LoadFile(found);
    }

    private static string ResolveDatabasePath(string path)
    {
        return Directory.Exists(path) ? Path.Combine(path, CompileDatabase.FileName) : path;
    }

    private static DatabaseResult LoadFile(string path)
    {
        if (!File.Exists(path))
        {
            return DatabaseResult.Failed($"compile_commands.json이 없다: {path}");
        }

        try
        {
            return new DatabaseResult(CompileDatabase.Load(path), [], null);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidDataException)
        {
            return DatabaseResult.Failed($"compile_commands.json을 읽지 못했다({path}): {exception.Message}");
        }
    }
}
