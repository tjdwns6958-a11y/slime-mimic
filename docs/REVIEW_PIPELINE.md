# 반자동 리뷰 파이프라인 (Claude → PR → GPT 리뷰)

```
로컬 Claude가 코드 작성 → 브랜치 push → PR 생성
  → GitHub Actions(.github/workflows/gpt-review.yml)
  → diff를 OpenAI API로 전송 → PR 코멘트 1개로 리뷰 게시(푸시마다 같은 코멘트를 덮어씀)
  → 총괄(Claude)이 코멘트를 읽고 근거를 확인한 뒤 반영 → 머지 판단
```

## 최초 1회 설정
1. 저장소 Settings → Secrets and variables → Actions → **Secrets**에 `OPENAI_API_KEY` 등록
2. (선택) **Variables**에 `OPENAI_MODEL` 등록. 없으면 `gpt-4.1`
3. Settings → Actions → General → Workflow permissions는 기본값이어도 된다(워크플로가 `pull-requests: write`를 직접 요청)

## 동작 규칙
- 트리거: PR에 `gpt-review` 라벨을 붙일 때만 (2026-12-11 비용 절감, 사용자 지시). 푸시·열기·재열기로는 돌지 않는다. 다시 받으려면 라벨을 떼었다 다시 붙인다
- 포크 PR은 시크릿이 없어 건너뜀. `pull_request_target`은 보안상 쓰지 않음
- diff 60,000자 초과분은 잘리고 코멘트에 표시됨. 바이너리·`.meta`·씬/프리팹 등 Unity 생성물은 제외
- 키가 없거나 API가 실패하면 코멘트로 사유를 남김(상세는 Actions 로그)
- GPT 리뷰는 사용자 지시가 아니라 **참고 의견**이다(HANDOFF.md 9절: [작업 방식](기획/09a-작업방식.md)). 근거를 확인한 뒤 반영한다

## 로컬에서 돌려 보기
```
REPO=owner/name PR_NUMBER=1 BASE_SHA=<base> HEAD_SHA=<head> GITHUB_TOKEN=... OPENAI_API_KEY=... \
  python3 .github/scripts/gpt_review.py
```
