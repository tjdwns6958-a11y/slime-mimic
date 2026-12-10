# 플러그인 상태 기록 (2026-12-06)

보고 규칙: 대화 시작 시 "켜져있는 플러그인"과 "꺼져있는 플러그인"을 나누어 먼저 보고한다.
(끄기는 플러그인 단위가 아니라 .claude/settings.json 의 skillOverrides 로 스킬 단위 처리. PR #2)

## 켜져있음 (기획용)
- product-management: brainstorm, product-brainstorming, write-spec, roadmap-update, sprint-planning, competitive-brief, synthesize-research, stakeholder-update, metrics-review
  - MCP 인증 필요: amplitude, amplitude-eu, atlassian, clickup, figma, fireflies, intercom, linear, monday, notion, pendo, similarweb, slack
  - MCP 연결 실패: asana (dynamic client registration 미지원)
- mindmap: mindmap
- anthropic-skills: docs

## 꺼져있음
- superpowers (전체 15개): brainstorming, diagnosing-superpowers, dispatching-parallel-agents, executing-plans, finishing-a-development-branch, receiving-code-review, requesting-code-review, subagent-driven-development, systematic-debugging, test-driven-development, using-git-worktrees, using-superpowers, verification-before-completion, writing-plans, writing-skills
- design (전체 7개): accessibility-review, design-critique, design-handoff, design-system, research-synthesis, user-research, ux-copy
- frontend-design: frontend-design
- mindmap: mindmap-zh
- anthropic-skills (12개): artifact-emulator, built-in-browser, chrome-browser, computer-use, deep-research, docx, google-workspace, import-memory, pdf, pptx, skill-creator, xlsx

## 참고
- ListPlugins(claude.ai 계정 활성 플러그인) 결과는 빈 목록
- 세션 SessionStart 훅으로 superpowers 컨텍스트가 주입될 수 있음(스킬은 off)
- 이 설정은 기획 단계 기준이다. 구현 단계에서는 개발 총괄이 필요한 스킬을 켜고 이 문서와 `.claude/settings.json`을 함께 고친다 (HANDOFF.md 9절: [작업 방식](docs/기획/09a-작업방식.md)).
