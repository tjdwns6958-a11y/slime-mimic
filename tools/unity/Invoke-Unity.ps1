<#
.SYNOPSIS
  Unity 에디터를 배치 모드로 실행하는 래퍼 (Claude Code / CI용).

.DESCRIPTION
  - ProjectSettings/ProjectVersion.txt 에서 에디터 버전을 읽어 알맞은 Unity.exe 를 찾는다.
  - 같은 프로젝트가 에디터 창으로 열려 있으면 (Temp/UnityLockfile + 프로세스 확인) 중단하거나,
    -UseCopy 를 주면 프로젝트를 임시 폴더로 복사해서 그쪽에서 실행한다 (원본은 건드리지 않음).
  - 로그를 파일로 저장하고, 컴파일 오류와 종료 코드를 요약해서 출력한다.

.EXAMPLE
  # 컴파일 검사 (오류가 있으면 종료 코드 1)
  .\tools\unity\Invoke-Unity.ps1 -ProjectPath C:\Work\SlimeMimic -Mode Compile
  # EditMode 테스트
  .\tools\unity\Invoke-Unity.ps1 -ProjectPath C:\Work\SlimeMimic -Mode Test -TestPlatform EditMode
  # 씬 스크린샷 (그래픽 필요: -nographics 를 쓰지 않음)
  .\tools\unity\Invoke-Unity.ps1 -ProjectPath C:\Work\SlimeMimic -Mode Screenshot -Scene Assets/Scenes/Main.unity -Out C:\Work\shot.png
  # Windows 빌드
  .\tools\unity\Invoke-Unity.ps1 -ProjectPath C:\Work\SlimeMimic -Mode Execute -Method BuildScript.BuildWin
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory)][string]$ProjectPath,
  [ValidateSet('Compile', 'Test', 'Screenshot', 'Execute')][string]$Mode = 'Compile',
  [ValidateSet('EditMode', 'PlayMode')][string]$TestPlatform = 'EditMode',
  [string]$Method,              # Mode=Execute 일 때 "클래스.메서드"
  [string]$Scene,               # Mode=Screenshot 일 때 씬 경로 (프로젝트 기준)
  [string]$Out,                 # Mode=Screenshot 일 때 PNG 저장 경로
  [int]$Width = 1280,
  [int]$Height = 720,
  [string]$LogDir,
  [string[]]$ExtraArgs,        # Unity에 그대로 넘길 추가 인자 (예: -captureOut 경로)
  [switch]$Graphics,           # Mode=Execute 에서도 그래픽을 켠다 (렌더링이 필요한 메서드용, -nographics 생략)
  [switch]$UseCopy,             # 에디터가 열려 있어도 복사본에서 실행
  [int]$TimeoutMinutes = 30
)

$ErrorActionPreference = 'Stop'
$ProjectPath = (Resolve-Path $ProjectPath).Path
$verFile = Join-Path $ProjectPath 'ProjectSettings\ProjectVersion.txt'
if (-not (Test-Path $verFile)) { throw "Unity 프로젝트가 아닙니다 (ProjectVersion.txt 없음): $ProjectPath" }
$version = ((Get-Content $verFile | Select-String '^m_EditorVersion:\s*(\S+)').Matches[0].Groups[1].Value)

$candidates = @(
  "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe",
  "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe"
)
$unity = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $unity) { throw "에디터 $version 이 설치돼 있지 않습니다. Unity Hub에서 설치하세요." }

# 에디터가 이 프로젝트를 열고 있는지 확인
function Test-ProjectOpen([string]$path) {
  $lock = Join-Path $path 'Temp\UnityLockfile'
  if (-not (Test-Path $lock)) { return $false }
  # 잠금 파일이 남아 있어도 프로세스가 없으면 죽은 잠금이다
  $procs = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue
  foreach ($p in $procs) {
    if ($p.CommandLine -and $p.CommandLine.ToLower().Contains($path.ToLower())) { return $true }
  }
  # 에디터 창으로 연 경우 CommandLine 에 경로가 없을 수 있어, 잠금을 실제로 열어 본다
  try { $fs = [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $fs.Close(); return $false } catch { return $true }
}

$workPath = $ProjectPath
$cleanup = $null
if (Test-ProjectOpen $ProjectPath) {
  if (-not $UseCopy) {
    throw "에디터가 이 프로젝트를 열고 있습니다. 에디터를 닫거나 -UseCopy 로 복사본에서 실행하세요: $ProjectPath"
  }
  $workPath = Join-Path ([IO.Path]::GetTempPath()) ("unity-copy-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
  Write-Host "에디터가 열려 있어 복사본에서 실행합니다: $workPath"
  # Library/Temp/Logs 는 복사하지 않는다 (복사본에서 다시 만든다)
  robocopy $ProjectPath $workPath /E /XD Library Temp Logs obj Build /NFL /NDL /NJH /NJS /NP | Out-Null
  $cleanup = $workPath
}

if (-not $LogDir) { $LogDir = Join-Path ([IO.Path]::GetTempPath()) 'unity-logs' }
New-Item -ItemType Directory -Force $LogDir | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$log = Join-Path $LogDir "unity-$Mode-$stamp.log"

$args = @('-batchmode', '-projectPath', $workPath, '-logFile', $log)
switch ($Mode) {
  'Compile' { $args += @('-nographics', '-quit') }
  'Test' {
    $results = Join-Path $LogDir "tests-$TestPlatform-$stamp.xml"
    $args += @('-nographics', '-runTests', '-testPlatform', $TestPlatform, '-testResults', $results)
  }
  'Screenshot' {
    if (-not $Out) { throw '-Out (PNG 경로)가 필요합니다.' }
    $outFull = [IO.Path]::GetFullPath($Out)
    New-Item -ItemType Directory -Force (Split-Path $outFull) | Out-Null
    # 렌더링에 그래픽 장치가 필요하므로 -nographics 를 쓰지 않는다
    $args += @('-executeMethod', 'SlimeCapture.Run', '-captureOut', $outFull, '-captureWidth', $Width, '-captureHeight', $Height)
    if ($Scene) { $args += @('-captureScene', $Scene) }
    $args += '-quit'
  }
  'Execute' {
    if (-not $Method) { throw '-Method 가 필요합니다.' }
    if (-not $Graphics) { $args += '-nographics' }
    $args += @('-executeMethod', $Method, '-quit')
  }
}

if ($ExtraArgs) { $args += $ExtraArgs }
$proc = Start-Process -FilePath $unity -ArgumentList $args -PassThru
if (-not $proc.WaitForExit($TimeoutMinutes * 60 * 1000)) {
  Stop-Process -Id $proc.Id -Force
  throw "시간 초과 ($TimeoutMinutes 분). 로그: $log"
}
$code = $proc.ExitCode

Write-Host "종료 코드: $code"
Write-Host "로그: $log"
$errs = Select-String -Path $log -Pattern 'error CS\d+|Scripting.*error|Compilation failed|No valid Unity Editor license|Failed to resolve packages|Exception:' -ErrorAction SilentlyContinue | Select-Object -First 15
if ($errs) { Write-Host '--- 오류 ---'; $errs | ForEach-Object { Write-Host $_.Line } }

if ($Mode -eq 'Test' -and (Test-Path $results)) {
  [xml]$x = Get-Content $results
  $r = $x.'test-run'
  Write-Host ("테스트: 총 {0}, 통과 {1}, 실패 {2}, 건너뜀 {3}  ({4})" -f $r.total, $r.passed, $r.failed, $r.skipped, $results)
}
if ($Mode -eq 'Screenshot') {
  if (Test-Path $outFull) { Write-Host "스크린샷: $outFull ($((Get-Item $outFull).Length) bytes)" } else { Write-Host '스크린샷이 만들어지지 않았습니다.'; if ($code -eq 0) { $code = 2 } }
}
if ($cleanup) { Remove-Item -Recurse -Force $cleanup -ErrorAction SilentlyContinue }
exit $code
