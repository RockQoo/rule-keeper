# 개발

rule-keeper의 구조와 빌드, 자기 검사 방법이다.

## 구조

```
rule-keeper (명령 하나)
 ├─ RuleKeeper.Core               대상 저장소 찾기, 바뀐 파일, 설정, baseline, 보고서, 종료 코드, Stop 훅
 ├─ RuleKeeper.CSharp             C# 검사기: 대상을 한 번 빌드하며 분석기와 .NET 내장 검사를 붙인다
 ├─ RuleKeeper.CSharp.Analyzers   Roslyn 분석기(규칙 RKCS###)
 ├─ RuleKeeper.Cpp                C++ 검사기: clang-tidy + libclang 자작 규칙(RKCPP###) + 텍스트 규칙
 └─ RuleKeeper.Cli                rule-keeper 명령
rules/csharp.globalconfig         C# 규칙 기본값(한 벌만 둔다)
rules/cpp.clang-tidy, cpp.json    C++ 규칙 기본값(clang-tidy 설정, 자작 규칙 설정)
samples/SampleApp                 C# 규칙을 지킨 코드와 어긴 코드 예제
samples/CppSample                 C++ 규칙 예제(줄마다 기대하는 위반을 표시했다)
```

C# 검사기는 대상 프로젝트 파일을 고치지 않는다. 검사 빌드 한 번에만 분석기, 규칙 설정, 결과 기록 target을 붙이고, 빌드 결과(SARIF)를 읽어 위반을 모은다.
검사 빌드의 출력(bin, obj)은 `<대상>/.rule-keeper/csharp-build`에 따로 두므로 대상의 bin, obj를 지우거나 덮어쓰지 않는다. 대상 앱이 실행 중이어도 검사할 수 있다.
진단이 0개라는 것만으로 통과라고 하지 않는다. 프로젝트마다 분석기가 실제로 돌았는지 확인하고, 돌지 않은 프로젝트가 있으면 실행하지 못한 것(종료 코드 2)으로 본다.

C++ 검사기는 `compile_commands.json`(없으면 vcxproj를 MSBuild로 평가해 만든다)의 컴파일 단위마다 clang-tidy와 libclang을 동시에 돌리고, 파일마다 텍스트 규칙을 본다.
대상 저장소의 `.clang-tidy`는 읽지 않고 rule-keeper의 설정 파일을 넘긴다. 컴파일 오류가 있으면 실행하지 못한 것(종료 코드 2)으로 본다.
LLVM(clang-tidy, libclang)이 필요하다. 자세한 것은 [rules-cpp.md](rules-cpp.md)에 적었다.

## 빌드

.NET 10 SDK가 필요하다. C++ 검사기 테스트는 LLVM(clang-tidy, libclang)이 없으면 건너뛴다.

```powershell
dotnet build RuleKeeper.slnx
dotnet test RuleKeeper.slnx
```

실행 파일은 다음 명령으로 `dist/rule-keeper/`에 만든다. 이 폴더에는 `rule-keeper.exe`와 함께 `analyzers/`, `rules/`, `build/`가 들어간다.

```powershell
powershell -File tools/publish.ps1
```

## 자기 검사

rule-keeper 자신의 C# 코드도 같은 규칙을 지킨다. 저장소 최상위의 `rule-keeper.json`이 자기 솔루션을 대상으로 하고, `samples/`는 뺀다(C++ 예제는 테스트가 따로 검사한다).

```powershell
dotnet run --project src/RuleKeeper.Cli -- check --repo .
```
