<#
.SYNOPSIS
  Unity 컴파일과 테스트(EditMode, PlayMode) 관문. Sync-Github.ps1 -Mode Push 가 올리기 전에 부른다.
  Game/ (Unity 프로젝트)가 없으면 건너뛴다 (종료 코드 0). 하나라도 실패하면 종료 코드 1.
#>
[CmdletBinding()]
param([string]$RepoPath)

$ErrorActionPreference = 'Stop'
if (-not $RepoPath) { $RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$proj = Join-Path $RepoPath 'Game'
if (-not (Test-Path (Join-Path $proj 'ProjectSettings\ProjectVersion.txt'))) { Write-Host 'Unity 프로젝트(Game/)가 없어 관문을 건너뜁니다.'; exit 0 }
$inv = Join-Path $PSScriptRoot 'Invoke-Unity.ps1'
# 에디터 창이 이 프로젝트를 열고 있으면 복사본에서 돌린다.
$open = Test-Path (Join-Path $proj 'Temp\UnityLockfile')
foreach ($step in @(@{ M = 'Compile'; P = $null }, @{ M = 'Test'; P = 'EditMode' }, @{ M = 'Test'; P = 'PlayMode' })) {
  $a = @{ ProjectPath = $proj; Mode = $step.M; UseCopy = $open }
  if ($step.P) { $a.TestPlatform = $step.P }
  Write-Host "== Unity 관문: $($step.M) $($step.P)"
  & $inv @a
  if ($LASTEXITCODE -ne 0) { Write-Host "Unity 관문 실패: $($step.M) $($step.P)"; exit 1 }
}
Write-Host 'Unity 관문 통과 (Compile, EditMode, PlayMode)'
exit 0
