<#
.SYNOPSIS
  기획 문서(Obsidian 보관소)의 구조를 점검한다. 오류가 있으면 종료 코드 1.

.DESCRIPTION
  절 번호 링크와 색인 표는 문서를 고치다 보면 어긋나기 쉬워서 자동으로 확인한다.
  1) 모든 마크다운 상대 링크가 실제 파일을 가리키는가 (오류)
  2) docs/기획/ 의 모든 문서가 HANDOFF.md 색인에 올라 있는가 (오류)
  3) docs/기획/ 문서가 제목(# )으로 시작하고, 3줄 안에 '> 상위 문서:' 링크가 있는가 (오류)
  4) 한 문서가 MaxChars(기본 8000자)를 넘는가 (경고. 나눌지 검토)
  Sync-Github.ps1 -Mode Push 가 올리기 전에 자동으로 실행한다.

.EXAMPLE
  .\tools\docs\Check-Docs.ps1
#>
[CmdletBinding()]
param(
  [string]$Root,
  [int]$MaxChars = 8000
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$utf8 = [Text.Encoding]::UTF8
$errors = New-Object System.Collections.Generic.List[string]
$warns = New-Object System.Collections.Generic.List[string]

function Rel($p) { $p.Substring($Root.Length).TrimStart('\') }

$skip = '\\(\.git|\.obsidian|\.claude|Game|Library|Temp|node_modules|_review)\\'
# 건너뛸 폴더는 저장소 기준 상대 경로로만 판단한다 (저장소가 Temp 같은 이름의 폴더 아래 있어도 동작하도록).
$md = @(Get-ChildItem $Root -Recurse -Filter *.md -File | Where-Object { ("\" + (Rel $_.FullName)) -notmatch $skip })

# 1) 링크
$linkCount = 0
foreach ($f in $md) {
  $text = [IO.File]::ReadAllText($f.FullName, $utf8)
  foreach ($m in [regex]::Matches($text, '\]\(([^)\s]+?)(#[^)]*)?\)')) {
    if ($m.Value.StartsWith('](#')) { continue }   # 같은 문서 안의 제목 링크는 건너뛴다
    $u = $m.Groups[1].Value
    if ($u -match '^(https?:|mailto:|obsidian:)') { continue }
    $linkCount++
    $target = [IO.Path]::GetFullPath((Join-Path $f.DirectoryName ([uri]::UnescapeDataString($u))))
    if (-not (Test-Path -LiteralPath $target)) { $errors.Add("깨진 링크: $(Rel $f.FullName) -> $u") }
  }
}

# 2), 3), 4) docs/기획
$planDir = Join-Path $Root 'docs\기획'
$hub = Join-Path $Root 'HANDOFF.md'
if (Test-Path $planDir) {
  $hubText = if (Test-Path $hub) { [IO.File]::ReadAllText($hub, $utf8) } else { '' }
  foreach ($f in Get-ChildItem $planDir -Filter *.md -File) {
    if (-not $hubText.Contains("docs/기획/$($f.Name)")) { $errors.Add("색인에 없음: $($f.Name) (HANDOFF.md 색인 표에 한 줄을 추가하세요)") }
    $lines = [IO.File]::ReadAllLines($f.FullName, $utf8)
    if ($lines.Count -eq 0 -or $lines[0] -notmatch '^# ') { $errors.Add("제목 없음: $($f.Name) (첫 줄이 '# 제목' 이어야 함)") }
    $head = @($lines | Select-Object -First 4)
    if (-not ($head | Where-Object { $_ -match '^> 상위 문서:' })) { $errors.Add("상위 문서 링크 없음: $($f.Name) (3줄 안에 '> 상위 문서: [HANDOFF](../../HANDOFF.md)')") }
    $chars = ([IO.File]::ReadAllText($f.FullName, $utf8)).Length
    if ($chars -gt $MaxChars) { $warns.Add("긴 문서: $($f.Name) $chars 자 (기준 $MaxChars 자). 나눌지 검토하세요") }
  }
}

Write-Host "문서 $($md.Count)개, 링크 $linkCount 개 점검"
foreach ($w in $warns) { Write-Host "경고: $w" }
foreach ($e in $errors) { Write-Host "오류: $e" }
if ($errors.Count -gt 0) { Write-Host "문서 점검 실패: 오류 $($errors.Count)개"; exit 1 }
Write-Host '문서 점검 통과'
exit 0
