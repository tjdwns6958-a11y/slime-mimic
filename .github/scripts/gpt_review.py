#!/usr/bin/env python3
"""PR diff를 OpenAI로 리뷰해 PR 코멘트 하나(마커로 식별)를 만들거나 갱신한다. 표준 라이브러리만 사용."""
import json
import os
import subprocess
import sys
import urllib.error
import urllib.request

MARKER = "<!-- gpt-review -->"
MAX_DIFF_CHARS = 60_000  # 이보다 크면 잘라서 보내고 코멘트에 명시한다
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
        "당신은 엄격하지만 건설적인 시니어 코드 리뷰어다. 한국어로 답한다.\n"
        "프로젝트 규칙(CLAUDE.md):\n" + rules + "\n\n"
        "리뷰 원칙:\n"
        "- 실제 버그, 논리 오류, 규칙 위반, 기획 문서 간 모순(수치·용어 불일치)을 우선 지적한다.\n"
        "- 이 게임은 Unity(PC)다. 모바일/웹(Three.js) 전제의 코드는 규칙 위반이다.\n"
        "- 취향·사소한 스타일 지적은 최소화하고, 근거 없는 추측은 하지 않는다.\n"
        "- diff에 없는 내용은 모른다고 말한다.\n"
        "출력 형식(마크다운):\n"
        "### 요약 (2~3줄)\n### 🔴 반드시 수정\n### 🟡 권장\n### 🟢 좋은 점\n"
        "각 항목은 `파일:줄` 또는 파일명과 이유, 수정 제안을 포함한다. 해당 없으면 '없음'."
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
