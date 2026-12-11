# Unity 자동화 도구 (Claude Code / CI용)

PC의 Unity 에디터를 **배치 모드**로 실행해서 컴파일 검사, 테스트, 스크린샷, 빌드를 자동으로 한다.
이 폴더의 도구는 2026-12-10에 Unity 6000.6.11f1에서 직접 시험했다.

## 사용법
`Invoke-Unity.ps1` 하나로 모든 모드를 실행한다. 프로젝트의 `ProjectSettings/ProjectVersion.txt` 에서 에디터 버전을 읽어 알맞은 `Unity.exe`를 찾는다.

| 모드 | 하는 일 | 예 |
|---|---|---|
| `Compile` | 스크립트 컴파일 검사. 오류가 있으면 종료 코드 1과 `error CS…` 줄을 보여 줌 | `-Mode Compile` |
| `Test` | EditMode / PlayMode 테스트 실행, 통과·실패 수 요약 | `-Mode Test -TestPlatform PlayMode` |
| `Screenshot` | 씬을 열어 카메라로 렌더링해 PNG 저장 (눈으로 확인용) | `-Mode Screenshot -Scene Assets/Scenes/Main.unity -Out shot.png` |
| `Execute` | 임의의 에디터 메서드 실행 (빌드, 씬 생성 등). 렌더링이 필요하면 `-Graphics` | `-Mode Execute -Method BuildScript.BuildWin` |

```powershell
.\tools\unity\Invoke-Unity.ps1 -ProjectPath C:\Work\SlimeMimic -Mode Compile
```

## 에디터 창이 열려 있을 때
같은 프로젝트를 에디터 창으로 열어 둔 상태에서는 배치 모드를 같이 돌릴 수 없다.
- 기본: 열려 있음을 감지해 **중단**하고 이유를 알려 준다 (죽은 잠금 파일은 무시한다).
- `-UseCopy`: 프로젝트를 임시 폴더로 복사해 그쪽에서 실행한다. **원본은 건드리지 않고**, 끝나면 복사본을 지운다. (`Library`, `Temp`, `Logs`는 복사하지 않아 첫 실행은 다시 가져오느라 느리다.)

## 추가 옵션
- `-ExtraArgs`: Unity에 그대로 넘길 추가 인자. 예: `-ExtraArgs "-captureOut","C:\shot.png"`
- `-Graphics`: `Execute` 모드에서 `-nographics`를 빼서 렌더링이 되게 한다. **`-nographics`로는 렌더링이 안 돼서 화면이 단색 회색으로 나온다.** (`Screenshot` 모드는 자동으로 그래픽을 켠다.)

## 스크린샷 준비
`Editor/SlimeCapture.cs`를 Unity 프로젝트의 `Assets/Editor/` 에 복사한다. 그래픽 장치가 필요해서 `-nographics`를 쓰지 않는다. 씬에 메인 카메라가 없으면 임시 카메라를 만든다. **Screen Space - Overlay UI(HUD 등)도 촬영하는 동안만 카메라 방식으로 바꿔 함께 담는다** (시험: 좌상단 HP 막대 확인). 새 `Library`(`-UseCopy`)에서도 셰이더를 동기로 컴파일해서 찍는다.

## 테스트 준비
EditMode / PlayMode 테스트용 `.asmdef`는 `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework.dll`을 참조하고 `UNITY_INCLUDE_TESTS` 조건을 둔다 (시험한 구성).

## 실제 프로젝트에 적용할 때 주의
- 에디터 버전은 프로젝트의 `ProjectVersion.txt` 기준이다. 해당 버전이 이 PC에 없으면 중단하니, Hub에서 같은 버전을 설치한다.
- `-ProjectPath`는 `Assets/`와 `ProjectSettings/`가 있는 폴더다. 경로에 공백이 있어도 되지만, 너무 긴 경로는 Windows 경로 길이 제한에 걸릴 수 있다.
- `-UseCopy`는 임시 폴더에 프로젝트를 복사하므로 디스크 여유가 필요하다 (`Library` 제외).

## 알려진 한계
- 스크린샷은 **카메라 렌더링**이다. 에디터 창의 패널(Inspector 등)은 담기지 않는다.

## 에디터 창을 직접 볼 때 (화면 제어)
에디터 창이 필요한 확인(플레이 모드 보기, 패널 확인)은 Claude의 화면 제어(computer-use)로 한다. 2026-12-10에 시험했다.
- 처음 한 번 **Unity Editor Software Terms 약관 동의**가 필요하다. 사용자가 직접 동의해야 한다 (Claude가 대신하지 않는다). 동의 직후 에디터가 한 번 종료될 수 있어 다시 실행한다.
- 창 내용을 읽는 것은 백그라운드로 된다 (사용자가 다른 앱을 써도 됨).
- 씬 열기, 플레이 버튼 같은 **클릭은 Unity가 실제 마우스 입력만 받아서 전체 화면 제어(request_full_control)가 필요하다.** 사용자의 승인을 받고, 끝나면 바로 돌려준다.
- 시험 결과: 프로젝트 패널에서 씬을 열고, Game 탭에서 Play를 눌러 HUD(HP 막대), 큐브, 바닥이 그려지는 것을 확인하고, Play를 멈췄다.
- 에디터 창이 열려 있는 동안의 배치 실행은 위의 `-UseCopy`로 한다 (실제 창으로 시험: 옵션 없이는 거부, `-UseCopy`는 EditMode 테스트 2개 통과).
- Unity 라이선스(Hub 로그인)가 풀리면 모든 모드가 `No valid Unity Editor license` 로 실패한다. Hub에서 다시 로그인한다.

## Push 관문 (2026-12-11)
`tools/unity/Run-UnityGate.ps1`가 `Game/`의 Compile, EditMode, PlayMode 테스트를 차례로 돌린다. `Sync-Github.ps1 -Mode Push`가 문서 점검 다음에 부르며, 실패하면 푸시가 중단된다 (`-SkipUnity`로 생략, `Game/`이 없으면 건너뜀). PowerShell 실행 정책 때문에 스크립트가 막히면 `powershell -ExecutionPolicy Bypass -File ...`로 부른다.
- URP 프로젝트에서 스크린샷의 첫 렌더가 모든 물체를 한 색으로 찍는 일이 있어 `SlimeCapture.cs`는 카메라를 두 번 그린다.
