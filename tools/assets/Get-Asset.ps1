<#
.SYNOPSIS
  오픈소스 에셋을 내려받아 검증하고, 출처를 ASSETS.md 에 기록한다.

.DESCRIPTION
  - 파일이 이미 있으면 덮어쓰지 않는다 (-Force 로만 덮어씀).
  - -Md5 를 주면 내려받은 파일의 MD5 가 같은지 확인하고, 다르면 파일을 지우고 실패한다.
  - 크기와 SHA-256 을 계산해 ASSETS.md 표에 한 줄을 추가한다 (이름, 출처, 제작자, 라이선스, 사용 위치 포함).
  - 라이선스는 docs/ASSET_POLICY.md 의 허용 목록에 있어야 한다. 목록 밖이면 -AllowUnlisted 를 줘야 진행한다.

.EXAMPLE
  .\tools\assets\Get-Asset.ps1 -Name "Forest Floor (diffuse 1k)" `
    -Url https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/forest_floor/forest_floor_diff_1k.jpg `
    -Dest Assets\Textures\forest_floor_diff_1k.jpg -Source "Poly Haven" `
    -SourceUrl https://polyhaven.com/a/forest_floor -Author "eye-candy.xyz" `
    -License CC0-1.0 -LicenseUrl https://polyhaven.com/license -Use "숲 바닥 텍스처" -Md5 d67f308e4b8be6a65989e8dc76ec40fe
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory)][string]$Name,
  [Parameter(Mandatory)][string]$Url,
  [Parameter(Mandatory)][string]$Dest,
  [Parameter(Mandatory)][string]$Source,
  [Parameter(Mandatory)][string]$SourceUrl,
  [Parameter(Mandatory)][string]$Author,
  [Parameter(Mandatory)][string]$License,
  [Parameter(Mandatory)][string]$LicenseUrl,
  [Parameter(Mandatory)][string]$Use,
  [string]$Md5,
  [string]$RecordFile,
  [string]$Replace = '미정',          # 최종 단계에서 오리지널로 교체할지 (예 / 아니오 / 미정)
  [switch]$AllowUnlisted,
  [switch]$Force
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $RecordFile) { $RecordFile = Join-Path $repoRoot 'ASSETS.md' }
if (-not (Test-Path $RecordFile)) { throw "기록 파일이 없습니다: $RecordFile" }

# 허용 라이선스 (docs/ASSET_POLICY.md 와 같은 목록)
$allowed = @('CC0-1.0', 'CC-BY-4.0', 'CC-BY-3.0', 'MIT', 'Apache-2.0', 'BSD-3-Clause', 'Unlicense', 'OFL-1.1')
if ($allowed -notcontains $License -and -not $AllowUnlisted) {
  throw "라이선스 '$License' 는 허용 목록($($allowed -join ', '))에 없습니다. docs/ASSET_POLICY.md 를 확인하고, 허용할 때만 -AllowUnlisted 를 주세요."
}
if ($Url -notmatch '^https://') { throw 'https 주소만 받습니다.' }

$destFull = [IO.Path]::GetFullPath($Dest)
if ((Test-Path $destFull) -and -not $Force) { throw "이미 있는 파일입니다 (덮어쓰려면 -Force): $destFull" }
New-Item -ItemType Directory -Force (Split-Path $destFull) | Out-Null

Invoke-WebRequest -Uri $Url -OutFile $destFull -UseBasicParsing -TimeoutSec 300
$item = Get-Item $destFull
if ($item.Length -eq 0) { Remove-Item $destFull; throw '내려받은 파일이 비어 있습니다.' }

if ($Md5) {
  $actual = (Get-FileHash $destFull -Algorithm MD5).Hash.ToLower()
  if ($actual -ne $Md5.ToLower()) { Remove-Item $destFull; throw "MD5 불일치: 기대 $Md5, 실제 $actual. 파일을 지웠습니다." }
}
$sha = (Get-FileHash $destFull -Algorithm SHA256).Hash.ToLower()

# 저장소 안이면 상대 경로, 밖이면 시험용 표시
$rel = if ($destFull.StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) { $destFull.Substring($repoRoot.Length).TrimStart('\') } else { '(저장소 밖, 시험용)' }
$date = Get-Date -Format 'yyyy-MM-dd'
$sizeKb = [math]::Round($item.Length / 1KB, 1)
$cell = { param($t) ($t -replace '\|', '\|') }
$row = '| {0} | `{1}` | [{2}]({3}) | {4} | [{5}]({6}) | {7} | {8} KB<br>`{9}` | {10} | {11} |' -f `
  (& $cell $Name), (& $cell $rel), (& $cell $Source), $SourceUrl, (& $cell $Author), $License, $LicenseUrl, $date, $sizeKb, $sha.Substring(0, 16), (& $cell $Use), $Replace

$text = [IO.File]::ReadAllText($RecordFile, [Text.Encoding]::UTF8).TrimEnd("`r", "`n")
[IO.File]::WriteAllText($RecordFile, $text + "`n" + $row + "`n", (New-Object Text.UTF8Encoding($false)))

Write-Host "받음: $destFull ($sizeKb KB, SHA-256 $($sha.Substring(0,16))…)"
Write-Host "기록: $RecordFile"
