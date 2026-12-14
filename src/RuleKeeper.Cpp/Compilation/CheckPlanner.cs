namespace RuleKeeper.Cpp.Compilation;

// 검사할 것: 컴파일 단위(clang-tidy와 libclang이 읽을 파일과 명령)와, 컴파일하지 못해 텍스트 규칙만 볼 파일.
internal sealed record CheckPlan(
    IReadOnlyList<CompileCommand> Units,
    IReadOnlyList<string> TextOnlyFiles,
    IReadOnlyList<string> Notices);

// 저장소 전체를 볼 때는 compile_commands.json의 소스를 모두 읽는다(헤더는 그 소스가 include한 것을 본다).
// 바뀐 파일만 볼 때는 바뀐 소스는 그 명령으로, 바뀐 헤더와 명령이 없는 새 소스는 가까운 소스의 명령을 빌려 따로 읽는다.
internal static class CheckPlanner
{
    private static readonly IReadOnlySet<string> s_headerExtensions =
        new HashSet<string>([".h", ".hh", ".hpp", ".hxx", ".h++"], StringComparer.OrdinalIgnoreCase);

    // 헤더 확장자를 git pathspec으로("*.h"). 어느 소스도 include하지 않은 헤더를 찾을 때 쓴다.
    public static IReadOnlyList<string> HeaderPatterns { get; } = [.. s_headerExtensions.Select(item => "*" + item)];

    private static readonly IReadOnlySet<string> s_fragmentExtensions =
        new HashSet<string>([".inl", ".ipp", ".tpp"], StringComparer.OrdinalIgnoreCase);

    public static CheckPlan Create(
        SourceScope scope,
        IReadOnlyList<CompileCommand> databaseCommands,
        IEnumerable<string> precompiledHeaders,
        IReadOnlySet<string>? changedFiles)
    {
        var commands = databaseCommands
            .Where(command => IsSourceInScope(scope, command.File))
            .DistinctBy(command => command.File, StringComparer.OrdinalIgnoreCase)
            .Select(ArgumentNormalizer.Normalize)
            .ToList();
        if (changedFiles is null)
        {
            return new CheckPlan(commands, [], []);
        }

        var factory = new HeaderCommandFactory(commands, precompiledHeaders);
        return PlanChanged(scope, commands, factory, changedFiles);
    }

    // 저장소 전체를 볼 때 어느 소스도 include하지 않은 헤더: 가까운 소스의 명령을 빌려 따로 읽는다.
    public static IReadOnlyList<CompileCommand> CreateHeaderUnits(
        SourceScope scope,
        IReadOnlyList<CompileCommand> units,
        IEnumerable<string> precompiledHeaders,
        IEnumerable<string> headers)
    {
        var factory = new HeaderCommandFactory(units, precompiledHeaders);
        var systemFolders = GetSystemFolders(units);
        return [.. headers
            .Where(header => IsHeader(header) && !scope.IsExcluded(header))
            .Select(scope.ToFullPath)
            .Where(header => !IsUnderAny(header, systemFolders))
            .Select(header => factory.Create(header, isHeader: true))
            .OfType<CompileCommand>()];
    }

    private static List<string> GetSystemFolders(IReadOnlyList<CompileCommand> units)
    {
        return [.. units
            .SelectMany(unit => ArgumentNormalizer.GetSystemIncludeFolders(unit)
                .Select(folder => Path.GetFullPath(folder, unit.Directory)))
            .Select(folder => Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static bool IsUnderAny(string path, IReadOnlyList<string> folders)
    {
        return folders.Any(folder => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsHeader(string path)
    {
        return s_headerExtensions.Contains(Path.GetExtension(path));
    }

    private static CheckPlan PlanChanged(
        SourceScope scope,
        IReadOnlyList<CompileCommand> commands,
        HeaderCommandFactory factory,
        IReadOnlySet<string> changedFiles)
    {
        var fileCommands = commands.ToDictionary(command => command.File, StringComparer.OrdinalIgnoreCase);
        var units = new List<CompileCommand>();
        var textOnlyFiles = new List<string>();
        var notices = new List<string>();
        foreach (var relativePath in changedFiles.Where(file => !scope.IsExcluded(file)).Order(StringComparer.Ordinal))
        {
            var fullPath = scope.ToFullPath(relativePath);
            var command = fileCommands.GetValueOrDefault(fullPath) ?? CreateCommand(factory, fullPath);
            if (command is not null)
            {
                units.Add(command);
                continue;
            }

            textOnlyFiles.Add(relativePath);
            if (!s_fragmentExtensions.Contains(Path.GetExtension(relativePath)))
            {
                notices.Add($"{relativePath}: 빌려 쓸 컴파일 명령이 없어 텍스트 규칙만 봤다");
            }
        }

        return new CheckPlan(units, textOnlyFiles, notices);
    }

    // .inl 같은 조각 파일은 따로 컴파일할 수 없어 텍스트 규칙만 본다(헤더를 통해 전체 검사 때 같이 본다).
    private static CompileCommand? CreateCommand(HeaderCommandFactory factory, string fullPath)
    {
        if (s_fragmentExtensions.Contains(Path.GetExtension(fullPath)))
        {
            return null;
        }

        return factory.Create(fullPath, IsHeader(fullPath));
    }

    private static bool IsSourceInScope(SourceScope scope, string file)
    {
        var relative = scope.ToRelative(file);
        return relative is not null && !scope.IsExcluded(relative) && !IsHeader(file);
    }
}
