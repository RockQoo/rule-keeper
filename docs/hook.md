# 명령과 훅

rule-keeper 명령, 종료 코드, Stop 훅이 하는 일이다.

## 명령

| 명령 | 하는 일 |
|---|---|
| `rule-keeper check [--repo <경로>] [--changed-only]` | 검사한다. `--changed-only`면 git에서 바뀐 파일의 위반만 막는다 |
| `rule-keeper baseline [--repo <경로>]` | 지금 있는 warning 이상 위반을 `rule-keeper-baseline.json`에 적는다 |
| `rule-keeper hook` | Claude Code Stop 훅. stdin으로 훅 JSON을 받고 stdout으로 답 JSON을 쓴다 |
| `rule-keeper doctor [--repo <경로>]` | 설치 파일, git, dotnet SDK, LLVM, 대상 설정을 확인한다 |
| `rule-keeper version` | 버전을 쓴다 |

`--repo`가 없으면 지금 폴더에서 위로 올라가며 `rule-keeper.json`이 있는 첫 폴더를 쓴다.
결과는 `<대상>/.rule-keeper/report.md`와 `report.json`에 쓴다. 이 폴더에는 `*`만 든 `.gitignore`를 함께 만든다.

## 종료 코드

| 코드 | 뜻 |
|---|---|
| `0` | 통과. 검사가 끝까지 돌았고 막을 위반이 없다 |
| `1` | 위반. warning 이상의 새 위반이 있다 |
| `2` | 실행하지 못함. 설정 오류, 도구 없음, 빌드 실패, 컴파일 오류, 시간 초과 등 |

`hook` 명령은 언제나 0으로 끝나고, 막을지 여부는 답 JSON으로 알린다.

## 훅 설정

사용자 전역 `~/.claude/settings.json`에 Stop 훅 하나만 건다. 훅은 어느 세션에서나 불리므로 할 일이 없으면 곧바로 끝난다.

```json
{
  "hooks": {
    "Stop": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "<rule-keeper 경로>/rule-keeper.exe hook",
            "timeout": 900
          }
        ]
      }
    ]
  }
}
```

훅이 하는 일은 다음과 같다.

1. 환경 변수 `RULE_KEEPER_DISABLE=1`이면 아무것도 하지 않는다(비상 스위치).
2. 세션 위치(`cwd`)가 git 저장소 안이면 그 저장소를 본다. 저장소가 아닌 작업 공간이면 아래 두 단계까지의 하위 저장소를 찾는다.
3. `rule-keeper.json`이 없는 저장소와 코드 파일이 바뀌지 않은 저장소는 건너뛴다.
   다만 훅 상태(`<대상>/.rule-keeper/hook-state.json`)는 남았는데 `rule-keeper.json`이 없어진 저장소는 검사하지 않고 막지도 않지만,
   "검사 설정이 없어졌다"를 저장소 경로와 함께 사람에게 한 번 알린다(`systemMessage`). 파일이 있는지만 보고 git은 부르지 않는다.
   같은 상황은 다시 알리지 않고, `rule-keeper.json`이 다시 생기면 기억을 지워 또 없어지면 다시 알린다. 작업 공간에서 연 세션도 하위 저장소마다 같다.
   바뀐 파일은 작업 트리의 변경과, 마지막으로 확인한 커밋(없으면 push하지 않은 커밋의 시작점) 뒤에 커밋된 변경이다.
   마지막으로 확인한 커밋이 amend나 rebase로 HEAD의 조상이 아니게 됐으면 두 커밋이 갈라진 곳부터 본다.
4. 마지막으로 통과한 뒤 바뀐 것이 없으면 다시 검사하지 않는다. 도구 버전, 규칙 파일, HEAD, 설정, baseline, 바뀐 파일 내용,
   검사기가 읽는 설정 파일(`.editorconfig`, 프로젝트 파일, `.clang-tidy` 등 git이 아는 것)을 묶은 지문으로 판단한다.
5. 바뀐 파일의 위반 중 baseline에 없는 warning 이상 위반이 있으면 막고 목록과 고치는 법을 돌려준다.
6. 같은 세션에서 연속 3번 막은 뒤에는 더 막지 않고, 남은 위반을 사람에게 알린다(`systemMessage`). 횟수는 세션마다 따로 센다.
7. 이유를 적고 규칙을 끈 곳([규칙 끄기](config.md#규칙-끄기))이 이번 작업에서 새로 생겼거나, 설정 파일로 규칙을 끄거나 낮춘 변경이 있으면 막지 않고 사람에게 알린다(`systemMessage`).
8. 검사를 끝내지 못하면(종료 코드 2에 해당) 막지 않고 사람에게만 알린다. 일부 언어 검사만 끝까지 돈 경우에는 끝까지 돈 언어의 위반만 막는다.
   baseline 파일을 읽지 못한 경우처럼 core가 실패했으면 아무것도 막지 않는다.
9. 같은 저장소의 검사(훅, `check`, `baseline`)는 `<대상>/.rule-keeper/check.lock`으로 하나씩 돈다. 훅은 다른 검사를 60초까지 기다리고, 그래도 끝나지 않으면 막지 않고 알린다.

훅 상태는 `<대상>/.rule-keeper/hook-state.json`에 남는다. 검사 빌드가 오래 걸리는 저장소는 `timeout`을 넉넉하게 둔다.
