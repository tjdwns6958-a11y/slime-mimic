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
- 에디터 창을 띄워 눈으로 확인하는 것은 못 한다. 대신 `Screenshot` 모드로 렌더링 결과를 PNG로 본다.
- 스크린샷은 **카메라 렌더링**이다. 에디터 창의 패널(Inspector 등)은 담기지 않는다.
- Unity 라이선스(Hub 로그인)가 풀리면 모든 모드가 `No valid Unity Editor license` 로 실패한다. Hub에서 다시 로그인한다.
