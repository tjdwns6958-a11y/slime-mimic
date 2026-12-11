#!/usr/bin/env python3
"""PR diff를 OpenAI로 리뷰해 PR 코멘트 하나(마커로 식별)를 만들거나 갱신한다. 표준 라이브러리만 사용."""
import json
import os
import subprocess
import sys
import urllib.error
import urllib.request

MARKER = "<!-- gpt-review -->"
MAX_DIFF_CHARS = 200000
SKIP_PATHS = [":(exclude)*.lock", ":(exclude)*.meta", ":(exclude)*.png", ":(exclude)*.jpg",
              ":(exclude)*.fbx", ":(exclude)*.asset", ":(exclude)*.unity", ":(exclude)*.prefab"]

env = os.environ
REPO, PR = env["REPO"], env["PR_NUMBER"]
GH_HEADERS = {"Authorization": f"Bearer {env['GITHUB_TOKEN']}",
              "Accept": "application/vnd.github+json", "User-Agent": "gpt-review"}


def http(url, data=None, headers=None, method=None):
    req = urllib.request.Request(url, data=json.dumps(data).encode() if data is not None else None,
                                 headers=headers or {}, method=method)
    if data is not None:
        req.add_header("Content-Type", "application/json")
    with urllib.request.urlopen(req, timeout=180) as r:
        return json.load(r)


def upsert_comment(body):
    base = f"https://api.github.com/repos/{REPO}/issues/{PR}/comments"
    existing = http(base + "?per_page=100", headers=GH_HEADERS)
    mine = next((c for c in existing if MARKER in c["body"]), None)
    if mine:
        http(mine["url"], {"body": body}, GH_HEADERS, "PATCH")
    else:
        http(base, {"body": body}, GH_HEADERS, "POST")


def read(path, limit=6000):
    try:
        return open(path, encoding="utf-8").read()[:limit]
    except OSError:
        return ""


def main():
    if not env.get("OPENAI_API_KEY"):
        upsert_comment(f"{MARKER}\n⚠️ `OPENAI_API_KEY` 시크릿이 없어 GPT 리뷰를 건너뛰었습니다. "
                       "Settings → Secrets and variables → Actions에서 등록하세요.")
        return 0

    try:
        diff = subprocess.run(["git", "diff", f"{env['BASE_SHA']}...{env['HEAD_SHA']}", "--", ".", *SKIP_PATHS],
                              capture_output=True, text=True, check=True).stdout
    except subprocess.CalledProcessError as e:
        print(e.stderr, file=sys.stderr)
        upsert_comment(f"{MARKER}\n⚠️ diff를 만들지 못해 리뷰를 건너뛰었습니다 (git 종료 코드 {e.returncode}). Actions 로그를 확인하세요.")
        return 1
    if not diff.strip():
        upsert_comment(f"{MARKER}\n리뷰할 텍스트 변경이 없습니다.")
        return 0
    truncated = len(diff) > MAX_DIFF_CHARS
    diff = diff[:MAX_DIFF_CHARS]

    rules = read("CLAUDE.md")
    system = (
        "당신은 꼼꼼한 문서 감사관이다. 한국어로 답한다. 이번 일은 코드 리뷰가 아니라 기록 검증이다.\n"
        "diff에 추가된 docs/검증요청.md 하나만 본다(.github 변경은 무시). 그 안에 검증 대상 (가) new game.md, (나) 차기게임구상.md와 "
        "원본 기록 (다) HANDOFF.md, (라) 09a, (마) 09b, (바) 09e가 들어 있다.\n"
        "검증할 것:\n"
        "1. 누락: 원본 기록에 있는 '다음 게임에 반영할 규칙'과 '이번 작품(slime-mimic)의 오류·실패(재미 실패, 토큰·시간 소모, 과정 비용, 환경 함정, 세션·머지 사고 등)' 중 (가)(나)에 빠진 것.\n"
        "2. 오기: (가)(나)의 수치·이름·날짜·PR 번호·사실이 원본과 다르거나 서로 모순되는 것.\n"
        "3. 낡은 내용: 이미 바뀐 결정(예: 차기작 선정, 종료 상태)과 어긋난 문장.\n"
        "원본에 근거가 없는 추측은 하지 않는다. 사소한 문체 지적은 하지 않는다.\n"
        "출력 형식(마크다운):\n"
        "### 판정 (완벽함 / 보완 필요)\n### 누락\n### 오기·모순\n### 낡은 내용\n"
        "각 항목은 대상 파일, 원본 근거(파일과 문장), 고칠 문장 제안을 적는다. 해당 없으면 '없음'."
    )
    user = (f"PR 제목: {env.get('PR_TITLE', '')}\n\nPR 설명:\n{env.get('PR_BODY') or '(없음)'}\n\n"
            f"diff{' (길이 제한으로 잘림)' if truncated else ''}:\n```diff\n{diff}\n```")

    model = env.get("OPENAI_MODEL") or "gpt-4.1"
    try:
        res = http("https://api.openai.com/v1/chat/completions",
                   {"model": model, "messages": [{"role": "system", "content": system},
                                                 {"role": "user", "content": user}]},
                   {"Authorization": f"Bearer {env['OPENAI_API_KEY']}"})
        review = res["choices"][0]["message"]["content"]
    except urllib.error.HTTPError as e:
        # 상세 응답은 로그에만 남기고 코멘트에는 상태 코드만 적는다(키·내부 정보 노출 방지)
        raw = e.read().decode(errors="replace")
        print(raw, file=sys.stderr)
        try:  # 원인 구분용 코드·타입만 노출한다(메시지에는 키 일부가 들어갈 수 있어 제외)
            err = json.loads(raw).get("error", {})
            detail = f" / code=`{err.get('code')}` type=`{err.get('type')}`"
        except (ValueError, AttributeError):
            detail = ""
        hint = {"insufficient_quota": " → OpenAI 결제 크레딧을 충전하세요.",
                "credit_balance_exhausted": " → OpenAI 결제 크레딧을 충전하세요.",
                "rate_limit_exceeded": " → 잠시 뒤 다시 실행하세요.",
                "invalid_api_key": " → OPENAI_API_KEY 시크릿을 확인하세요.",
                "model_not_found": " → OPENAI_MODEL 변수의 모델명을 확인하세요."}.get(
            err.get("code") if detail else None, "")
        upsert_comment(f"{MARKER}\n⚠️ GPT 리뷰 호출 실패 (HTTP {e.code}, 모델 `{model}`{detail}).{hint} 상세는 Actions 로그를 확인하세요.")
        return 1

    note = "\n\n> ⚠️ diff가 커서 앞부분만 리뷰했습니다." if truncated else ""
    short = env["HEAD_SHA"][:7]
    upsert_comment(f"{MARKER}\n## 🤖 GPT 리뷰 (`{model}`, `{short}`)\n\n{review}{note}\n\n"
                   "---\n_자동 리뷰는 참고용입니다. 근거를 확인한 뒤 반영하세요._")
    return 0


if __name__ == "__main__":
    sys.exit(main())
