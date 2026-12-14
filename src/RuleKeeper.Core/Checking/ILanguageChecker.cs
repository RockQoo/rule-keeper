namespace RuleKeeper.Core.Checking;

// 언어 검사기 하나. core는 검사기 목록을 받아 설정, 바뀐 파일, baseline, 보고서, 종료 코드, 훅을 맡고
// 검사기는 자기 언어의 진단과 "검사가 끝까지 돌았는가"만 돌려준다. 새 언어는 이 인터페이스를 하나 더 구현한다.
public interface ILanguageChecker
{
    // rule-keeper.json의 언어 구역 이름이자 보고서의 언어 이름("csharp").
    string Language { get; }

    // 이 언어의 소스 파일 확장자(".cs"). 훅은 이 확장자의 파일이 바뀐 저장소만 검사한다.
    IReadOnlyList<string> FileExtensions { get; }

    // 생성 코드처럼 언제나 보고하지 않을 경로 패턴.
    IReadOnlyList<string> DefaultExcludes { get; }

    // 코드가 그대로여도 검사 결과를 바꾸는 대상 저장소의 설정 파일(git pathspec, "*.editorconfig").
    // 훅은 이 파일들의 내용도 통과 지문에 넣어, 바뀌면 다시 검사한다.
    IReadOnlyList<string> InputFilePatterns { get; }

    Task<CheckerResult> CheckAsync(CheckerRequest request, CancellationToken cancellationToken);

    // 바뀐 설정 파일에서 이 언어의 규칙을 끄거나 막지 않는 수준으로 낮춘 변경을 찾아 한 줄씩 설명한다.
    // 막지 않고 사람에게만 알린다. 관계없는 파일이면 빈 목록을 돌려준다.
    IReadOnlyList<string> FindConfigDisables(ConfigFileChange change)
    {
        return [];
    }

    Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken cancellationToken);
}
