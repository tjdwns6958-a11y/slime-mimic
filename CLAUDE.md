# 작업 규칙

- **메인 저장소는 사용자 PC의 이 폴더(`C:\Users\sr\Desktop\slime`, Obsidian 보관소)이고, 서브 저장소는 GitHub다.** 원본은 항상 PC에 있다. PR을 머지해도 PC 파일은 자동으로 바뀌지 않으므로 `tools/sync/Sync-Github.ps1`의 `-Mode Pull`로 맞추고, PC에서 고친 내용은 `-Mode Push`로 올린다 ([저장소와 실행환경](docs/기획/09b-저장소와실행환경.md)).
- 대화를 시작하면 가장 먼저 [PLUGINS.md](PLUGINS.md)를 기준으로 "켜져있는 플러그인"과 "꺼져있는 플러그인"을 나누어 보고한다.
- 플러그인/스킬 상태를 바꾸면 `.claude/settings.json`(skillOverrides)과 PLUGINS.md를 함께 수정한다.
- 새 스킬이 필요하면 [스킬 확보 규칙](docs/기획/09a-작업방식.md)을 따른다. 기존 스킬을 먼저 확인하고, 허용 출처(연결된 마켓플레이스, Anthropic 공식, 라이선스가 있는 GitHub 저장소)에서만 받으며, 켜기 전에 SKILL.md와 스크립트를 전부 읽고, 출처와 점검 결과를 PLUGINS.md에 기록해 PR로 올린다. 허용 출처 밖은 사용자에게 알리고 허락받는다. 플러그인 설치와 스킬 폴더 쓰기는 `.claude/settings.json`의 `permissions.ask`로 사용자 승인이 걸려 있으니 이 설정을 풀거나 우회하지 않는다.
- 오픈소스 에셋은 `tools/assets/Get-Asset.ps1`로 받아 `ASSETS.md`에 출처를 기록한다 (규칙은 `docs/ASSET_POLICY.md`). 파일 다운로드는 이름, 출처, 크기를 사용자에게 알리고 허락받은 뒤에 한다.
- **이 게임의 구현은 Unity(PC)다. 모바일 환경이 아니고, 웹(Three.js 등)으로 만들지 않는다.** 기획·코드·도구를 정할 때 항상 이 전제를 따른다.
- 사용자는 마지막에 실제 게임을 평가한다. 중간에 선택지를 묻지 않고, 개발 총괄이 AI·에이전트·스킬·플러그인 등 쓸 수 있는 수단을 자유롭게 활용해 개발한다 (자세한 방식은 HANDOFF.md 9절: [작업 방식](docs/기획/09a-작업방식.md), [저장소와 실행환경](docs/기획/09b-저장소와실행환경.md)). 모든 변경은 PR로 기록하고 머지는 개발 총괄이 판단한다. 점검 규칙도 총괄이 스스로 만든다. 되돌리기 어려운 작업은 예외로 확인한다.
- Unity 컴파일 검사·테스트·스크린샷·빌드는 `tools/unity/Invoke-Unity.ps1`로 실행한다 (사용법은 `tools/unity/README.md`). 코드를 고친 뒤에는 `-Mode Compile`로 오류가 없는지 확인한다.
- **구현은 한 번에 전부 하지 않고 반드시 단계별로 한다** (단계는 HANDOFF.md 5절: [개발 방식](docs/기획/05-개발방식.md)). 에이전트 역할 분담에는 PM이 있다. 대화가 길어지면 개발 총괄이 HANDOFF.md를 최신으로 고친 뒤 다음 세션으로 넘긴다.
