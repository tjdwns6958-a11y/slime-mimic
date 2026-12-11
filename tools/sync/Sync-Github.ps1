<#
.SYNOPSIS
  PC의 로컬 저장소(Obsidian 보관소)가 원본, GitHub가 서브(원격)인 구조에서 둘을 맞춘다.

.DESCRIPTION
  원칙: 원본은 PC. GitHub는 백업/공유용이고, 모든 변경은 PR로 올린다 (직접 main 푸시 금지).
  - Status : 원격과 비교한 상태 (앞섬/뒤처짐, 아직 커밋 안 한 파일)를 보여 준다.
  - Push   : 변경을 커밋하고 `pc/sync-<날짜시각>` 브랜치로 올린 뒤 PR을 만든다. 로컬 브랜치와 작업 파일은 그대로 둔다
             (Obsidian이 열려 있어도 파일이 사라지지 않는다).
  - Pull   : PR이 머지된 뒤 로컬 main을 원격과 맞춘다 (fast-forward 만 허용, 충돌 가능성이 있으면 중단).

  PR은 `gh pr merge <번호> --merge --delete-branch` 로 머지한다. squash 가 아니라 merge commit 이어야
  로컬 커밋이 원격 이력에 그대로 들어가서 Pull 이 fast-forward 로 끝난다.

.EXAMPLE
  .\tools\sync\Sync-Github.ps1 -Mode Status
  .\tools\sync\Sync-Github.ps1 -Mode Push -Message "기획서 수정" -Title "HANDOFF 수정"
  .\tools\sync\Sync-Github.ps1 -Mode Pull
#>
[CmdletBinding()]
param(
  [ValidateSet('Status', 'Push', 'Pull')][string]$Mode = 'Status',
  [string]$Message,            # 커밋 메시지 (변경이 있을 때 필수)
  [string]$Title,              # PR 제목 (기본: 커밋 메시지)
  [string]$Body = '',          # PR 본문 (변경 이유와 점검 결과)
  [string]$Trailer,            # 커밋 메시지 끝에 붙일 줄 (예: Co-Authored-By: ...)
  [string]$RepoPath,
  [switch]$SkipUnity           # Push 때 Unity 컴파일/테스트 관문을 생략
)

$ErrorActionPreference = 'Stop'
foreach ($p in 'C:\Program Files\Git\cmd', 'C:\Program Files\GitHub CLI') { if (Test-Path $p) { $env:Path += ";$p" } }
if (-not $RepoPath) { $RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
Set-Location $RepoPath
$env:GIT_TERMINAL_PROMPT = '0'

function GitOk { $ErrorActionPreference = 'Continue'; $o = & git @args 2>&1; if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') 실패: $($o -join ' ')" }; ($o | ForEach-Object { "$_" }) }

if (-not (Test-Path '.git')) { throw "git 저장소가 아닙니다: $RepoPath" }
if (-not (& git config user.name) -or -not (& git config user.email)) { throw '이 저장소에 git 작성자 정보가 없습니다. git config user.name / user.email 을 먼저 설정하세요 (GitHub 계정 이름과 noreply 이메일 권장).' }
GitOk fetch origin | Out-Null
$branch = (GitOk rev-parse --abbrev-ref HEAD | Select-Object -First 1).Trim()
$ahead = [int](GitOk rev-list --count "origin/main..HEAD" | Select-Object -First 1)
$behind = [int](GitOk rev-list --count "HEAD..origin/main" | Select-Object -First 1)
$dirty = @(GitOk status --porcelain | Where-Object { $_ })

function Show-State {
  Write-Host "브랜치: $branch   원격(origin/main) 대비: 앞섬 $ahead, 뒤처짐 $behind"
  if ($dirty.Count) { Write-Host "커밋 안 한 변경 $($dirty.Count)개:"; $dirty | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" } }
  else { Write-Host '커밋 안 한 변경: 없음' }
}

switch ($Mode) {
  'Status' { Show-State }

  'Push' {
    Show-State
    if ($branch -ne 'main') { throw "main 브랜치에서 실행하세요 (현재: $branch)." }
    if ($behind -gt 0) { throw "원격이 앞서 있습니다 (뒤처짐 $behind). 먼저 -Mode Pull 로 맞추세요." }
    # 올리기 전에 문서 구조(링크, 색인, 제목)를 점검한다. 오류가 있으면 중단.
    $chk = Join-Path $PSScriptRoot '..\docs\Check-Docs.ps1'
    if (Test-Path $chk) { & $chk -Root $RepoPath; if ($LASTEXITCODE -ne 0) { throw '문서 점검에서 오류가 났습니다. 위 내용을 고친 뒤 다시 실행하세요.' } }
    # 수치 데이터 파일(Game/Assets/StreamingAssets/Data)이 있으면 항상 검증한다 (-SkipUnity와 별개). 없으면 건너뛴다.
    $dataChk = Join-Path $PSScriptRoot '..\data\Check-Data.ps1'
    if (Test-Path $dataChk) { & powershell -NoProfile -ExecutionPolicy Bypass -File $dataChk -Root $RepoPath; if ($LASTEXITCODE -ne 0) { throw '수치 데이터 검증에서 오류가 났습니다. 위 내용을 고친 뒤 다시 실행하세요.' } }
    # Unity 프로젝트(Game/)가 있으면 컴파일과 테스트 관문을 통과해야 올린다. 없으면 건너뛴다. -SkipUnity 로 생략 가능.
    $gate = Join-Path $PSScriptRoot '..\unity\Run-UnityGate.ps1'
    if (-not $SkipUnity -and (Test-Path $gate)) { & $gate -RepoPath $RepoPath; if ($LASTEXITCODE -ne 0) { throw 'Unity 컴파일/테스트 관문에서 실패했습니다. 위 내용을 고친 뒤 다시 실행하세요.' } }
    if ($dirty.Count -gt 0) {
      if (-not $Message) { throw '-Message (커밋 메시지)가 필요합니다.' }
      GitOk add -A | Out-Null
      $full = if ($Trailer) { "$Message`n`n$Trailer" } else { $Message }
      $tmp = New-TemporaryFile; [IO.File]::WriteAllText($tmp, $full, (New-Object Text.UTF8Encoding($false)))
      GitOk commit -q -F $tmp | Out-Null; Remove-Item $tmp -Force
      $ahead = [int](GitOk rev-list --count "origin/main..HEAD" | Select-Object -First 1)
    }
    if ($ahead -eq 0) { Write-Host '올릴 변경이 없습니다.'; return }
    $remoteBranch = 'pc/sync-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
    GitOk push origin "HEAD:refs/heads/$remoteBranch" | Out-Null
    $prTitle = if ($Title) { $Title } elseif ($Message) { $Message } else { (GitOk log -1 --format=%s | Select-Object -First 1) }
    $prBody = if ($Body) { $Body } else { "PC 원본의 변경 $ahead 커밋을 서브(GitHub)로 올립니다." }
    $bf = New-TemporaryFile; [IO.File]::WriteAllText($bf, $prBody, (New-Object Text.UTF8Encoding($false)))
    $url = & gh pr create --base main --head $remoteBranch --title $prTitle --body-file $bf 2>$null | Select-Object -First 1
    Remove-Item $bf -Force
    if (-not $url) { throw "PR 생성 실패. 브랜치 $remoteBranch 는 올라가 있습니다." }
    Write-Host "PR: $url"
    Write-Host "머지: gh pr merge <번호> --merge --delete-branch   (그 뒤 -Mode Pull)"
  }

  'Pull' {
    Show-State
    if ($branch -ne 'main') { throw "main 브랜치에서 실행하세요 (현재: $branch)." }
    if ($behind -eq 0) { Write-Host '이미 최신입니다.'; return }
    if ($dirty.Count -gt 0 -and $ahead -gt 0) { throw '로컬 변경과 커밋이 있어 자동으로 맞추지 않습니다. 먼저 -Mode Push 로 올리세요.' }
    GitOk merge --ff-only origin/main | Out-Null
    Write-Host '로컬 main 을 원격과 맞췄습니다 (fast-forward).'
    Show-State
  }
}
