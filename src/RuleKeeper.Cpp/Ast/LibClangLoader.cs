using System.Reflection;
using System.Runtime.InteropServices;
using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// ClangSharp.Interop이 "libclang"을 찾을 때 설치된 LLVM의 libclang.dll을 쓰게 한다. NuGet 네이티브 패키지는 받지 않는다.
// 한 프로세스에서 한 번만 정할 수 있으므로 처음 정한 경로를 계속 쓴다.
internal static class LibClangLoader
{
    private const string LibraryName = "libclang";

    private static readonly Lock s_lock = new();
    private static string? s_loadedPath;

    public static string? Use(string libClangPath)
    {
        lock (s_lock)
        {
            if (s_loadedPath is not null)
            {
                return s_loadedPath == libClangPath ? null : $"libclang은 이미 {s_loadedPath}를 쓰고 있다";
            }

            if (!NativeLibrary.TryLoad(libClangPath, out _))
            {
                return $"libclang을 불러오지 못했다: {libClangPath}";
            }

            s_loadedPath = libClangPath;
            clang.ResolveLibrary += Resolve;
            return null;
        }
    }

    private static nint Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        var path = s_loadedPath;
        var isClang = libraryName.Equals(LibraryName, StringComparison.OrdinalIgnoreCase);
        return isClang && path is not null && NativeLibrary.TryLoad(path, out var handle) ? handle : 0;
    }
}
