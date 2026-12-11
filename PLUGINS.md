# 플러그인 상태 기록 (2026-12-06, 구현용 스킬 절 추가 2026-12-11)

보고 규칙: 대화 시작 시 "켜져있는 플러그인"과 "꺼져있는 플러그인"을 나누어 먼저 보고한다.
(끄기는 플러그인 단위가 아니라 .claude/settings.json 의 skillOverrides 로 스킬 단위 처리. PR #2)
**주의 (2026-12-10 확인): 아래 "꺼져있음"은 설정에 적은 의도이고, 실제로 막힌 것이 아니다.** 이 세션에서 `"off"`인 superpowers, design 등의 스킬이 스킬 목록에 그대로 나타났다. 보고된 이슈들도 skillOverrides가 플러그인 스킬에 적용되지 않는다고 한다 ([#56494](https://github.com/anthropics/claude-code/issues/56494), [#76156](https://claudeissues.com/issue/76156-skilloverrides-silently-ignored-for-plugin-provided-skills-runtime-hard-codes-so), 2차 출처). 그래서 스킬이 규칙과 부딪치면 [9a](docs/기획/09a-작업방식.md)의 "프로젝트 규칙 우선"으로 처리한다.

## 켜져있음 (기획용)
- product-management: brainstorm, product-brainstorming, write-spec, roadmap-update, sprint-planning, competitive-brief, synthesize-research, stakeholder-update, metrics-review
  - MCP 인증 필요: amplitude, amplitude-eu, atlassian, clickup, figma, fireflies, intercom, linear, monday, notion, pendo, similarweb, slack
  - MCP 연결 실패: asana (dynamic client registration 미지원)
- mindmap: mindmap
- anthropic-skills: docs

## 꺼져있음
> 이 목록은 기획 단계 기준이다. **구현 단계에서 쓰기로 한 스킬은 아래 "구현용 스킬" 절이 우선**하고, 대화 시작 보고에서는 그 스킬들을 "켜져있음(구현)"으로 나누어 보고한다. (설정의 `"off"`는 어차피 막지 못한다.)
- superpowers (전체 15개): brainstorming, diagnosing-superpowers, dispatching-parallel-agents, executing-plans, finishing-a-development-branch, receiving-code-review, requesting-code-review, subagent-driven-development, systematic-debugging, test-driven-development, using-git-worktrees, using-superpowers, verification-before-completion, writing-plans, writing-skills
- design (전체 7개): accessibility-review, design-critique, design-handoff, design-system, research-synthesis, user-research, ux-copy
- frontend-design: frontend-design
- mindmap: mindmap-zh
- anthropic-skills (12개): artifact-emulator, built-in-browser, chrome-browser, computer-use, deep-research, docx, google-workspace, import-memory, pdf, pptx, skill-creator, xlsx

## 스킬 사용 기준 (구현 단계, 2026-12-10 점검)
출처: `obra/superpowers` (MIT, 보관 중단 아님, 마지막 푸시 2026-12-10). 플러그인 디렉터리의 검토된 커밋 `22f0b463e7a5e579904dd6211a520321035526f7`에서 SKILL.md를 `gh api`로 읽기만 했고(내려받아 설치하지 않음), 설치된 버전이 이 커밋과 같은지는 확인하지 못했다. 본문을 끝까지 읽은 것은 없고, 아래 "점검 범위"만큼만 읽거나 검색했다. 점검하지 않은 스킬은 처음 쓰기 전에 본문을 읽고 이 표를 고친다.

| 스킬 | 판단 | 이유 | 점검 범위 |
|---|---|---|---|
| verification-before-completion | 쓴다 | 완료를 말하기 전에 명령을 실행해 확인하라는 내용으로 [9a 품질 확인](docs/기획/09a-작업방식.md)과 같은 방향 | 앞부분 40줄 |
| requesting-code-review | 조건부 | (GPT 리뷰 경로는 2026-12-11 차단.) 큰 단계(2, 4, 6단계)가 끝날 때만 ([9d](docs/기획/09d-스킬운용.md) 배정과 같다). 예시가 `docs/superpowers/plans/`를 가리키지만 우리는 만들지 않는다 | 키워드 검색 |
| writing-plans | 조건부 | 계획을 `docs/superpowers/plans/`에 저장하라고 한다. 보관소에 별도 파일이 생겨 9a의 "별도 결정·이력 파일을 만들지 않는다"와 충돌하므로 저장하지 않고 대화나 PR 본문에 둔다 | 키워드 검색 |
| test-driven-development, systematic-debugging, receiving-code-review, executing-plans, subagent-driven-development, dispatching-parallel-agents | 후보 (미점검, [9d](docs/기획/09d-스킬운용.md)에서 단계에 배정. 처음 쓰기 전에 본문을 읽고 판단을 확정) | 구현 단계에서 쓸 만하지만 충돌 여부를 아직 읽지 않았다 | 내려받기만 함 |
| brainstorming | 쓰지 않는다 | 사용자에게 질문을 이어 가고 설계 문서를 `docs/superpowers/specs/`에 커밋하라고 한다. "선택지를 묻지 않는다"와 충돌 | 키워드 검색 |
| finishing-a-development-branch | 쓰지 않는다 | 로컬 머지, PR, 폐기 중 고르는 메뉴를 사용자에게 보여 주고 답을 기다린다. "PR 후 총괄이 머지"와 충돌 | 키워드 검색 |
| using-git-worktrees | 쓰지 않는다 | 사용자 동의를 묻고 프로젝트 루트의 `.worktrees/`에 만든다(보관소 안). [9b 작업 요령](docs/기획/09b-저장소와실행환경.md)의 임시 폴더 worktree를 따른다 | 키워드 검색 |
| using-superpowers | 쓰지 않는다 | 1%라도 해당하면 모든 응답 전에 스킬 호출을 강제한다. 프로젝트 규칙 우선과 충돌 | 키워드 검색 |
| diagnosing-superpowers, writing-skills | 쓰지 않는다 | 이 프로젝트에 해당 없음 | 읽지 않음 |

- 이 스킬들은 이미 설치된 superpowers 플러그인의 것이라 [스킬 확보 규칙](docs/기획/09a-작업방식.md)의 새로 받는 경우가 아니다. 위 판단은 "쓸지 말지"이고, 막는 장치는 아니다 (위 주의 참고).
- Unity 공식 플러그인은 이 PC에 설치돼 있어 아래 "구현용 스킬"에 기록했다 (2026-12-10).

## 구현용 스킬 (2026-12-10, 단계별 배정은 [9d](docs/기획/09d-스킬운용.md))
게임 개발은 스킬을 적극 활용한다 (사용자 지시). 배정과 대체 항목은 9d가 원본이고, 여기에는 상태와 점검 범위만 둔다.

| 스킬 | 상태 | 점검 범위 |
|---|---|---|
| unity:using-unity (색인) | 쓴다 | 본문 전체 |
| unity:new-unity-project | 참고용만 (절차는 따르지 않음) | 본문과 SECURITY.md를 읽었다 (2026-12-11). `unity-cli`로 에디터 설치, 클라우드 연결 프로젝트 생성, 약관 동의, 프로젝트 CLAUDE.md에 줄 추가, 공개 게시를 하는 절차라 이 프로젝트의 `Invoke-Unity.ps1` 방식과 맞지 않는다. 기본값(URP 템플릿, 렌더 파이프라인 패키지를 얹지 않기, Cinemachine 추가)만 5절 착수 값의 근거로 참고한다 |
| unity:unity-package-management | 쓴다. 단 `unity` 명령 대신 본문의 C# Client API 대체 경로(에디터를 배치로 실행)로 | 앞부분과 대체 경로 절을 읽었다 (2026-12-11) |
| unity:new-unity-project, initialize-ai-navigation, fix-3d-physics-collisions, ui, ui-uitk, ui-ugui, localize-unity-project, optimize-text-mesh-pro, craft-game-floors, urp-postprocessing, audio-setup-mixers, optimize-audio, generate-editor-search-query | 쓴다 (9d의 단계에서) | 본문 안 읽음. 처음 쓰기 전에 읽고 이 표를 고친다 |
| unity:unity-cli, unity-pipeline | 쓰지 않는다 | `unity-cli`가 `curl`과 `irm`으로 내려받아 바로 실행하는 설치(파이프로 sh, iex에 넘김)를 안내해 [SKILL_POLICY](docs/SKILL_POLICY.md)의 쓰지 않는 것에 걸림. 컴파일 등은 `tools/unity/Invoke-Unity.ps1` |
| unity:build-gtk | 쓰지 않는다 | 상태 머신 빌더는 에디터 6000.7 이상 필요, 이 PC는 6000.6.11f1 (`build-gtk` 앞부분 읽음) |
| unity: 2D, XR, 멀티플레이, 결제, 광고, 웹, BIRP 이전, 셰이더 노드 등 나머지 | 쓰지 않는다 | 범위 밖. 목록은 9d |
| superpowers: test-driven-development, systematic-debugging, verification-before-completion, requesting-code-review, dispatching-parallel-agents | 쓴다 (9d의 단계에서). requesting-code-review는 큰 단계(2, 4, 6단계) 종료 때만. 처음 쓸 때 본문 점검 | 위 "스킬 사용 기준" 표 참고 |
| product-management: write-spec, sprint-planning, roadmap-update, stakeholder-update | 쓴다 (PM 역할) | 본문 안 읽음 |
| design: ux-copy, design-critique, accessibility-review | 쓴다 (UI 문구와 스크린샷 검토) | 본문 안 읽음 |
| anthropic-skills: deep-research, skill-creator | 쓴다 (조사와 프로젝트 스킬 제작) | 본문 안 읽음 |
| frontend-design | 쓰지 않는다 | 웹 UI용. 이 게임은 Unity PC |

**Unity 공식 플러그인** (`unity:*`): 버전 0.1.10-beta, 저장소 `Unity-Technologies/unity-agent-plugin`, 라이선스 Unity Companion License (SKILL_POLICY 허용 목록 밖). **사용자가 설치했음을 확인했다 (2026-12-11, 대화에서 직접)**: 이 플러그인은 정책 예외로 허용하고 `unity:*` 스킬 사용 제한을 풀었다. 플러그인 폴더에 `hooks/`가 없고 `scripts/`는 메타데이터 JSON과 tsconfig뿐이며 실행 파일이 없음을 확인했다. 스킬 본문은 위 표의 "점검 범위"만큼만 읽었으므로 스킬마다 처음 쓰기 전에 본문을 읽는다. 예외는 이 플러그인에만 적용한다.

## 참고
- ListPlugins(claude.ai 계정 활성 플러그인) 결과는 빈 목록
- 세션 SessionStart 훅으로 superpowers 컨텍스트가 주입될 수 있음(스킬은 off)
- 이 설정은 기획 단계 기준이다. 구현 단계의 스킬 사용 기준은 위 "스킬 사용 기준" 표이고, 표를 고치는 변경은 PR로 기록한다 (HANDOFF.md 9절: [작업 방식](docs/기획/09a-작업방식.md)).
