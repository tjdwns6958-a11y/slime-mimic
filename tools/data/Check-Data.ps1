<#
.SYNOPSIS
  수치 데이터 파일(Game/Assets/StreamingAssets/Data/*.json)을 검증한다. 오류가 있으면 종료 코드 1.

.DESCRIPTION
  원본은 데이터 파일이고 문서의 표는 읽기 쉽게 둔 사본이라, 둘이 어긋나지 않는지 확인한다 (docs/기획/05-개발방식.md 2단계).
  1) 여섯 파일이 있고 JSON으로 파싱되는가 (오류)
  2) 반응표 프로토타입 12칸이 모두 채워졌는가, 모방 칸 0~3, 슬라임 칸은 같은 행 모방 칸 최댓값보다 크고 4 이하 (AC-14, 오류)
  3) 값 범위 (음수 금지, 임계값 순서, 배율 증가 순서 등, 오류)
  4) docs/기획/04b 반응표 12칸 값과 reactions.json 일치 (오류)
  5) 기획 문서 설명 속 핵심 수치(임계값 30/60/100, 시간값, 소음, 해제 반경 등)가 데이터와 어긋나면 경고
  Game/Assets/StreamingAssets/Data 폴더가 없으면 건너뛴다 (종료 코드 0).
  Sync-Github.ps1 -Mode Push 가 올리기 전에 항상 실행한다 (-SkipUnity와 별개).

.EXAMPLE
  .\tools\data\Check-Data.ps1
  .\tools\data\Check-Data.ps1 -DataDir C:\temp\data -DocsDir C:\temp\docs
#>
[CmdletBinding()]
param(
  [string]$Root,
  [string]$DataDir,
  [string]$DocsDir
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
if (-not $DataDir) { $DataDir = Join-Path $Root 'Game\Assets\StreamingAssets\Data' }
if (-not $DocsDir) { $DocsDir = Join-Path $Root 'docs\기획' }
$utf8 = New-Object Text.UTF8Encoding($false)

if (-not (Test-Path $DataDir)) { Write-Host "데이터 폴더가 없어 데이터 검사를 건너뜁니다: $DataDir"; exit 0 }

$errors = New-Object System.Collections.Generic.List[string]
$warns = New-Object System.Collections.Generic.List[string]
function Err($m) { $errors.Add($m) }
function Warn($m) { $warns.Add($m) }

# ---- 1) 존재와 파싱 ----
$names = 'reactions', 'multipliers', 'noise', 'thresholds', 'understanding', 'tuning'
$d = @{}
foreach ($n in $names) {
  $p = Join-Path $DataDir "$n.json"
  if (-not (Test-Path $p)) { Err "$n.json 이 없습니다."; continue }
  try { $d[$n] = [IO.File]::ReadAllText($p, $utf8) | ConvertFrom-Json }
  catch { Err "$n.json 파싱 실패: $(($_.Exception.Message -split "`n")[0].Trim())" }
}

function Num($o, [string]$f, [string]$file, [double]$min = 0, [double]$max = [double]::MaxValue, [bool]$minExclusive = $false) {
  if ($null -eq $o -or $null -eq $o.PSObject.Properties[$f]) { Err "${file}: '$f' 필드가 없습니다."; return $null }
  $v = $o.$f
  if ($v -isnot [int] -and $v -isnot [long] -and $v -isnot [double] -and $v -isnot [decimal]) { Err "${file}: '$f' 가 숫자가 아닙니다 ($v)."; return $null }
  $v = [double]$v
  if ($v -lt $min -or ($minExclusive -and $v -le $min) -or $v -gt $max) { Err "${file}: '$f'=$v 가 범위를 벗어났습니다 ($min~$max$(if ($minExclusive) {', 최솟값 제외'}))."; return $null }
  return $v
}

# 반응표 값은 정수여야 한다 (반올림하지 않는다). 숫자가 아니거나 소수면 $null
function IntOf($x) {
  if ($x -is [int] -or $x -is [long]) { return [int]$x }
  if (($x -is [double] -or $x -is [decimal]) -and $x -eq [math]::Floor([double]$x)) { return [int]$x }
  return $null
}

# ---- 2) 반응표 ----
$protoObservers = 'mushroom', 'duck', 'bear'
$protoForms = 'mushroom', 'duck', 'bear'
$cell = @{}   # "observer|form" -> value, form 'slime' 포함
if ($d.reactions) {
  $r = $d.reactions
  $forms = @($r.forms)
  if ($forms.Count -eq 0) { Err 'reactions.json: forms 가 비었습니다.' }
  foreach ($f in $protoForms) { if ($forms -notcontains $f) { Err "reactions.json: forms 에 '$f' 가 없습니다." } }
  $seen = @{}
  foreach ($row in @($r.rows)) {
    $obs = [string]$row.observer
    if ($seen.ContainsKey($obs)) { Err "reactions.json: 행 '$obs' 가 중복입니다." }
    $seen[$obs] = $true
    $vals = @($row.values)
    if ($vals.Count -ne $forms.Count) { Err "reactions.json: 행 '$obs' 의 values 길이($($vals.Count))가 forms 길이($($forms.Count))와 다릅니다."; continue }
    $maxMimic = -1
    for ($i = 0; $i -lt $forms.Count; $i++) {
      $v = IntOf $vals[$i]
      if ($null -eq $v) { Err "reactions.json: 행 '$obs' 의 칸 '$($forms[$i])' 값 '$($vals[$i])' 는 정수여야 합니다 (반올림하지 않음)."; continue }
      $cell["$obs|$($forms[$i])"] = $v
      $isProto = ($protoObservers -contains $obs) -and ($protoForms -contains $forms[$i])
      if ($v -lt 0) { if ($isProto) { Err "reactions.json: 프로토타입 칸 '$obs' x '$($forms[$i])' 가 비어 있습니다." }; continue }
      if ($v -gt 3) { Err "reactions.json: 모방 칸 '$obs' x '$($forms[$i])'=$v 는 0~3이어야 합니다 (AC-14)." }
      if ($v -gt $maxMimic) { $maxMimic = $v }
    }
    $s = IntOf $row.slime
    if ($null -eq $s) { Err "reactions.json: 행 '$obs' 의 slime 값 '$($row.slime)' 는 정수여야 합니다 (반올림하지 않음)."; continue }
    $cell["$obs|slime"] = $s
    if ($s -lt 0) { if ($protoObservers -contains $obs) { Err "reactions.json: 프로토타입 칸 '$obs' x 슬라임 이 비어 있습니다." } }
    else {
      if ($s -gt 4) { Err "reactions.json: 슬라임 칸 '$obs'=$s 는 4 이하여야 합니다 (AC-14)." }
      if ($s -le $maxMimic) { Err "reactions.json: 슬라임 칸 '$obs'=$s 는 같은 행 모방 칸 최댓값($maxMimic)보다 커야 합니다 (AC-14)." }
    }
  }
  foreach ($o in $protoObservers) { if (-not $seen.ContainsKey($o)) { Err "reactions.json: 행 '$o' 가 없습니다." } }
}

# ---- 3) 값 범위 ----
if ($d.multipliers) {
  $lv = @($d.multipliers.levels)
  if ($lv.Count -lt 6) { Err "multipliers.json: levels 는 0~5 여섯 개가 필요합니다 ($($lv.Count)개)." }
  else {
    for ($i = 0; $i -lt $lv.Count; $i++) {
      if ([double]$lv[$i] -le 0) { Err "multipliers.json: levels[$i]=$($lv[$i]) 는 0보다 커야 합니다." }
      if ($i -gt 0 -and [double]$lv[$i] -le [double]$lv[$i - 1]) { Err "multipliers.json: levels 는 단계가 오를수록 커져야 합니다 (levels[$i])." }
    }
  }
}
if ($d.noise) {
  $nz = $d.noise
  $a = Num $nz 'none' 'noise.json' 0 100; $b = Num $nz 'small' 'noise.json' 0 100; $c = Num $nz 'medium' 'noise.json' 0 100; $e = Num $nz 'large' 'noise.json' 0 100
  if ($null -ne $a -and $null -ne $b -and $null -ne $c -and $null -ne $e -and -not ($a -le $b -and $b -le $c -and $c -le $e)) { Err 'noise.json: 소음 등급 값은 none<=small<=medium<=large 여야 합니다.' }
  Num $nz 'radius' 'noise.json' 0 1000 $true | Out-Null
  Num $nz 'instantMinSeconds' 'noise.json' 0 60 $true | Out-Null
}
if ($d.thresholds) {
  $t = $d.thresholds
  $s1 = Num $t 'suspicious' 'thresholds.json' 0 100 $true
  $s2 = Num $t 'alert' 'thresholds.json' 0 100 $true
  $s3 = Num $t 'hostile' 'thresholds.json' 0 100 $true
  if ($null -ne $s1 -and $null -ne $s2 -and $null -ne $s3 -and -not ($s1 -lt $s2 -and $s2 -lt $s3)) { Err 'thresholds.json: suspicious < alert < hostile 이어야 합니다.' }
  if ($null -ne $s3 -and $s3 -ne 100) { Err "thresholds.json: hostile 은 의심도 상한 100이어야 합니다 ($s3)." }
  foreach ($f in 'calmHoldSeconds', 'searchSeconds', 'alertConfirmSeconds', 'rediscoverBaseSeconds', 'sightNearDistance', 'sightFarDistance') { Num $t $f 'thresholds.json' 0 3600 $true | Out-Null }
  foreach ($f in 'naturalDecay', 'vigilanceBonus', 'loneBonus', 'releaseBlockedSightBonus', 'sightNearValue', 'witnessLevelBonus') { Num $t $f 'thresholds.json' 0 100 | Out-Null }
  Num $t 'searchStartSuspicion' 'thresholds.json' 0 100 | Out-Null
  Num $t 'sightAngleDegrees' 'thresholds.json' 0 360 $true | Out-Null
  if ($t.sightNearDistance -ge $t.sightFarDistance) { Err 'thresholds.json: sightNearDistance 는 sightFarDistance 보다 작아야 합니다.' }
  if ($null -ne $t.searchStartSuspicion -and $null -ne $s1 -and [double]$t.searchStartSuspicion -lt $s1) { Warn "thresholds.json: searchStartSuspicion($($t.searchStartSuspicion))이 의심 임계값($s1)보다 낮습니다." }
}
$skillNoise = 'none', 'small', 'medium', 'large'
if ($d.tuning) {
  $u = $d.tuning
  foreach ($f in 'maxHealth', 'duckDamage', 'bearDamage', 'bearAttackInterval', 'releaseRadius', 'clickDistance', 'mimicRange', 'mimicStartSeconds', 'observeSeconds', 'slimeSpeed', 'obstacleHealth', 'pawDamage') { Num $u $f 'tuning.json' 0 100000 $true | Out-Null }
  foreach ($f in 'observeGain', 'observePerIndividualMax', 'observePerSpeciesMax', 'clickGain') { Num $u $f 'tuning.json' 0 100 | Out-Null }
  Num $u 'mimicUnlockPercent' 'tuning.json' 0 100 | Out-Null
  # 3단계: 체력 회복, 버섯 포자 회복, 변신 연출, 적대 해제 (docs/기획/05-개발방식.md 3단계 착수 값)
  foreach ($f in 'sporeHealPerSecond', 'sporeHealSeconds', 'debugDamage', 'debugUnderstandingGain', 'hostileReleaseDistance', 'hostileReleaseSeconds') { Num $u $f 'tuning.json' 0 100000 $true | Out-Null }
  foreach ($f in 'slimeRegenPerSecond', 'regenDelaySeconds') { Num $u $f 'tuning.json' 0 100000 | Out-Null }
  Num $u 'sporeSpeedMultiplier' 'tuning.json' 0 1 | Out-Null
  Num $u 'transformSeconds' 'tuning.json' 0.5 1 | Out-Null
  # 4단계 오리: 울음 신호, 대화창, 접촉 공격, 무리 따라가기
  foreach ($f in 'callSignalSeconds', 'callSignalRadius', 'dialogueReadDistance', 'duckContactRange', 'duckAttackInterval', 'flockLeaderRadius', 'flockFollowMin', 'flockFollowMax') { Num $u $f 'tuning.json' 0 100000 $true | Out-Null }
  Num $u 'callSignalCooldown' 'tuning.json' 0 100000 | Out-Null
  Num $u 'callSignalGainScale' 'tuning.json' 0 1 | Out-Null
  if ($u.flockFollowMin -ge $u.flockFollowMax) { Err 'tuning.json: flockFollowMin 은 flockFollowMax 보다 작아야 합니다.' }
  # 4단계 후속: 오리 행동 값 (코드에서 옮김)
  foreach ($f in 'duckPatrolSpeedScale', 'duckLeaderSpeedScale', 'duckSearchSpeedScale', 'duckAlertStopDistance', 'duckSearchRadius') { Num $u $f 'tuning.json' 0 100000 $true | Out-Null }
  foreach ($f in 'duckPatrolPauseSeconds', 'duckWanderPauseMin', 'duckWanderPauseMax') { Num $u $f 'tuning.json' 0 100000 | Out-Null }
  if ($u.duckWanderPauseMin -gt $u.duckWanderPauseMax) { Err 'tuning.json: duckWanderPauseMin 은 duckWanderPauseMax 보다 클 수 없습니다.' }
  # 5단계 곰과 장애물: 접촉 거리, 앞발(반경, 소음 시간, 재사용), 곰 행동 값
  foreach ($f in 'bearContactRange', 'pawRadius', 'pawNoiseSeconds', 'bearSearchRadius', 'bearSearchSpeedScale', 'bearAlertStopDistance') { Num $u $f 'tuning.json' 0 100000 $true | Out-Null }
  foreach ($f in 'pawCooldown', 'bearPauseSeconds') { Num $u $f 'tuning.json' 0 100000 | Out-Null }
  if ($null -ne $u.bearAlertStopDistance -and $null -ne $u.bearContactRange -and $u.bearAlertStopDistance -le $u.bearContactRange) { Err 'tuning.json: bearAlertStopDistance 는 bearContactRange 보다 커야 합니다 (경계 접근은 접촉 거리 밖에서 멈춘다).' }
  $w = Num $u 'warnHealthRatio' 'tuning.json' 0 1 $true
  $fr = Num $u 'forceReleaseHealthRatio' 'tuning.json' 0 1 $true
  if ($null -ne $w -and $null -ne $fr -and $fr -ge $w) { Err 'tuning.json: forceReleaseHealthRatio 는 warnHealthRatio 보다 작아야 합니다.' }
  $ids = @{}
  $tableIds = @(); if ($d.understanding) { $tableIds = @($d.understanding.tables | ForEach-Object { $_.id }) }
  foreach ($sp in @($u.species)) {
    $id = [string]$sp.id
    if (-not $id) { Err 'tuning.json: id 가 없는 종이 있습니다.'; continue }
    if ($ids.ContainsKey($id)) { Err "tuning.json: 종 '$id' 가 중복입니다." }
    $ids[$id] = $true
    foreach ($f in 'moveSpeed', 'patrolSpeed', 'vigilanceRadius', 'sightDistance') { Num $sp $f "tuning.json(species $id)" 0 1000 | Out-Null }
    Num $sp 'sightAngle' "tuning.json(species $id)" 0 360 $true | Out-Null
    # 감지는 종 값(sightAngle, sightDistance)을 우선 쓰고 thresholds 값은 기본값이다. 둘이 다르면 알린다.
    if ($d.thresholds) {
      if ([double]$sp.sightAngle -ne [double]$d.thresholds.sightAngleDegrees) { Warn "tuning.json(species $id): sightAngle($($sp.sightAngle))이 thresholds.sightAngleDegrees($($d.thresholds.sightAngleDegrees))와 다릅니다. 감지는 종 값을 씁니다." }
      if ([double]$sp.sightDistance -ne [double]$d.thresholds.sightFarDistance) { Warn "tuning.json(species $id): sightDistance($($sp.sightDistance))가 thresholds.sightFarDistance($($d.thresholds.sightFarDistance))와 다릅니다. 감지는 종 값을 씁니다 (의심도 거리 요인은 thresholds)." }
    }
    Num $sp 'calmHoldOverride' "tuning.json(species $id)" -1 3600 | Out-Null
    Num $sp 'searchOverride' "tuning.json(species $id)" -1 3600 | Out-Null
    foreach ($f in 'sendsPropagation', 'receivesPropagation', 'canMove', 'socialInfiltration', 'nocturnal', 'loneSuspicionWeight', 'unmimickable') { if ($sp.$f -isnot [bool]) { Err "tuning.json(species $id): '$f' 는 true/false 여야 합니다." } }
    foreach ($ns in @($sp.noiseSkills)) { if ($skillNoise -notcontains [string]$ns.noise) { Err "tuning.json(species $id): 스킬 '$($ns.skillId)' 의 소음 등급 '$($ns.noise)' 는 none/small/medium/large 중 하나여야 합니다." } }
    if ($d.understanding -and $tableIds -notcontains [string]$sp.understandingTableId) { Err "tuning.json(species $id): understandingTableId '$($sp.understandingTableId)' 가 understanding.json 에 없습니다." }
    if ($d.reactions -and $protoObservers -contains $id -and -not $seen.ContainsKey($id)) { Err "tuning.json: 종 '$id' 의 반응표 행이 없습니다." }
  }
  foreach ($o in $protoObservers) { if (-not $ids.ContainsKey($o)) { Err "tuning.json: 종 '$o' 가 species 에 없습니다." } }
}
if ($d.understanding) {
  foreach ($tb in @($d.understanding.tables)) {
    $prev = -1
    foreach ($en in @($tb.entries)) {
      $p = [double]$en.percent
      if ($p -lt 0 -or $p -gt 100) { Err "understanding.json: 표 '$($tb.id)' 의 percent=$p 는 0~100이어야 합니다." }
      if ($p -lt $prev) { Err "understanding.json: 표 '$($tb.id)' 는 percent 오름차순이어야 합니다 ($p)." }
      $prev = $p
      if (-not $en.unlock) { Err "understanding.json: 표 '$($tb.id)' 의 percent=$p 해금 이름이 비었습니다." }
    }
  }
}

# ---- 4) 04b 반응표 12칸과 일치 ----
$doc04b = Join-Path $DocsDir '04b-종별반응표.md'
if ($d.reactions -and (Test-Path $doc04b)) {
  $lines = [IO.File]::ReadAllLines($doc04b, $utf8)
  $kor = @{ '슬라임' = 'slime'; '버섯' = 'mushroom'; '식물' = 'plant'; '토끼' = 'rabbit'; '오리' = 'duck'; '곰' = 'bear'; '올빼미' = 'owl' }
  $rowKor = @{ '버섯' = 'mushroom'; '오리' = 'duck'; '곰' = 'bear' }
  $hi = -1
  for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^\|\s*보는 쪽') { $hi = $i; break } }
  if ($hi -lt 0) { Err '04b 문서에서 반응표 머리글 줄을 찾지 못했습니다.' }
  else {
    $cols = @($lines[$hi].Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim() })
    $colId = @{}
    for ($i = 1; $i -lt $cols.Count; $i++) { if ($kor.ContainsKey($cols[$i])) { $colId[$i] = $kor[$cols[$i]] } }
    $compared = 0
    for ($i = $hi + 2; $i -lt $lines.Count -and $lines[$i] -match '^\|'; $i++) {
      $cs = @($lines[$i].Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim() })
      if (-not $rowKor.ContainsKey($cs[0])) { continue }
      $obs = $rowKor[$cs[0]]
      for ($c = 1; $c -lt $cs.Count -and $c -lt $cols.Count; $c++) {
        if (-not $colId.ContainsKey($c)) { continue }
        $form = $colId[$c]
        if ($cs[$c] -eq '') { continue }
        $docVal = [int]$cs[$c]
        $key = "$obs|$form"
        $isProto = ($protoForms + 'slime') -contains $form
        if (-not $cell.ContainsKey($key)) { if ($isProto) { Err "04b 반응표의 '$obs' x '$form'=$docVal 이 reactions.json 에 없습니다." }; continue }
        $compared++
        if ($cell[$key] -ne $docVal) { Err "반응표 불일치: '$obs' x '$form' 문서=$docVal 데이터=$($cell[$key])" }
      }
    }
    # 프로토타입 12칸(버섯·오리·곰 x 슬라임·버섯·오리·곰)을 모두 비교해야 한다.
    if ($compared -lt 12) { Err "04b 반응표와 비교한 칸이 $compared 개입니다 (프로토타입 12칸이 필요)." }
  }
}
elseif ($d.reactions) { Warn "04b 문서를 찾지 못해 반응표 비교를 건너뜁니다: $doc04b" }

# ---- 5) 문서 설명 속 핵심 수치 (경고) ----
function DocText([string]$name) { $p = Join-Path $DocsDir $name; if (Test-Path $p) { [IO.File]::ReadAllText($p, $utf8) } else { $null } }
$d02 = DocText '02-핵심규칙.md'; $d04b = DocText '04b-종별반응표.md'; $d04c = DocText '04c-프로토타입몬스터.md'
$t = $d.thresholds; $nz = $d.noise; $u = $d.tuning
function DocCheck($text, [string]$docName, [string]$pattern, $expected, [string]$label, [int]$group = 1) {
  if ($null -eq $text -or $null -eq $expected) { return }
  $m = [regex]::Match($text, $pattern)
  if (-not $m.Success) { Warn "문서 수치 확인 불가: $docName 에서 '$label' 문장을 찾지 못했습니다 (문서 표현이 바뀌었는지 확인)."; return }
  $docVal = [double]$m.Groups[$group].Value
  if ($docVal -ne [double]$expected) { Warn "문서 수치 불일치: $docName '$label' 문서=$docVal 데이터=$expected" }
}
if ($t) {
  DocCheck $d02 '02' '\|\s*평온\s*\|\s*의심\s*\|\s*의심도\s*≥\s*(\d+)' $t.suspicious '평온→의심 임계값(30)'
  DocCheck $d02 '02' '\|\s*의심\s*\|\s*경계\s*\|\s*의심도\s*≥\s*(\d+)' $t.alert '의심→경계 임계값(60)'
  DocCheck $d02 '02' '\|\s*경계\s*\|\s*적대\s*\|\s*의심도\s*(\d+)' $t.hostile '경계→적대 임계값(100)'
  DocCheck $d02 '02' '30 미만이\s*\*\*(\d+)초\*\*' $t.calmHoldSeconds '의심→평온 유지 시간(3초)'
  DocCheck $d02 '02' '주변을\s*\*\*(\d+)초\*\*\s*탐색' $t.searchSeconds '수색 시간(10초)'
  DocCheck $d02 '02' '의심도를\s*(\d+)(로|으로)\s*내림' $t.searchStartSuspicion '수색 시작 의심도(55)'
  DocCheck $d02 '02' '\|\s*자연 감소\s*\|\s*[−-](\d+)' $t.naturalDecay '자연 감소(3)'
  DocCheck $d02 '02' '\|\s*감시 반경 가산\s*\|\s*\+(\d+)' $t.vigilanceBonus '감시 반경 가산(5)'
  DocCheck $d02 '02' '\|\s*단독 가중 가산\s*\|\s*\+(\d+)' $t.loneBonus '단독 가중 가산(5)'
  DocCheck $d02 '02' '3m 이내 \+(\d+)' $t.sightNearValue '시야 요인 근거리 값(10)'
  DocCheck $d02 '02' '3m 이내 \+\d+, (\d+)~8m' $t.sightNearDistance '시야 요인 근거리 경계(3m)'
  DocCheck $d02 '02' '(\d+)m 밖은 0' $t.sightFarDistance '시야 요인 원거리 경계(8m)'
  DocCheck $d02 '02' 'T0 = (\d+)초' $t.rediscoverBaseSeconds '재발견 기준 시간 T0(1초)'
  DocCheck $d02 '02' '시야각\(정면 기준\)\s*(\d+)도' $t.sightAngleDegrees '시야각(120도)'
  DocCheck $d02 '02' '의심도가 증가하지 않고\s*(\d+)초' $t.alertConfirmSeconds '경계 이상 없음 확인 시간(2초)'
  DocCheck $d02 '02' '시야가 막힌 몬스터는 의심도\s*\+(\d+)' $t.releaseBlockedSightBonus '시야 막힌 해제 가산(+40)'
}
if ($nz) {
  DocCheck $d02 '02' '소음 요인\s*\|\s*없음 0, 작음 \+(\d+)' $nz.small '소음 작음(+3)'
  DocCheck $d02 '02' '소음 요인\s*\|\s*없음 0, 작음 \+\d+, 중간 \+(\d+)' $nz.medium '소음 중간(+6)'
  DocCheck $d02 '02' '소음 요인\s*\|\s*없음 0, 작음 \+\d+, 중간 \+\d+, 큼 \+(\d+)' $nz.large '소음 큼(+10)'
  DocCheck $d02 '02' '소음 반경\s*(\d+)m' $nz.radius '소음 반경(6m)'
}
if ($u) {
  DocCheck $d02 '02' '임시:\s*해제 반경\s*(\d+)m' $u.releaseRadius '해제 반경(8m)'
  DocCheck $d02 '02' '임시:\s*모방 가능 범위\s*(\d+)m' $u.mimicRange '모방 가능 범위(4m)'
  DocCheck $d02 '02' '시작 동작 약\s*(\d+)초' $u.mimicStartSeconds '모방 시작 동작(1초)'
  DocCheck $d02 '02' '체력\s*(\d+)%\s*미만이면 강제 해제' ($u.forceReleaseHealthRatio * 100) '강제 해제 체력(30%)'
  DocCheck $d02 '02' '체력\s*(\d+)%\s*미만부터' ($u.warnHealthRatio * 100) '경고 시작 체력(50%)'
  DocCheck $d02 '02' '해당 몬스터의 이해도가\s*(\d+)%\s*이상' $u.mimicUnlockPercent '모방 해금 이해도(10%)'
  DocCheck $d02 '02' '4초 연속 관찰하면 이해도\s*\+(\d+)%' $u.observeGain '관찰 이해도 증가(+5%)'
  DocCheck $d02 '02' '개체 하나당 합계 최대\s*\+(\d+)%' $u.observePerIndividualMax '개체당 관찰 상한(20%)'
  DocCheck $d02 '02' '한 종의 관찰 이해도 합계는 최대\s*(\d+)%' $u.observePerSpeciesMax '종당 관찰 상한(40%)'
  DocCheck $d04c '04c' '클릭 가능 거리는\s*\*\*(\d+)m\*\*' $u.clickDistance '클릭 거리(10m)'
  DocCheck $d04c '04c' '곰\s*(\d+)m,\s*오리\s*\d+m,\s*버섯\s*\d+' (@($u.species | Where-Object { $_.id -eq 'bear' })[0].vigilanceRadius) '곰 감시 반경(8m)'
  DocCheck $d04c '04c' '곰\s*\d+m,\s*오리\s*(\d+)m,\s*버섯\s*\d+' (@($u.species | Where-Object { $_.id -eq 'duck' })[0].vigilanceRadius) '오리 감시 반경(6m)'
  DocCheck $d04c '04c' '곰\s*\d+m,\s*오리\s*\d+m,\s*버섯\s*(\d+)' (@($u.species | Where-Object { $_.id -eq 'mushroom' })[0].vigilanceRadius) '버섯 감시 반경(0)'
  DocCheck $d04c '04c' '이동 속도 (\d+)m/초,\s*버섯\s*\d+m/초' $u.slimeSpeed '슬라임 이동 속도(3m/초)'
  DocCheck $d04c '04c' '버섯\s*(\d+)m/초,\s*곰 순찰' (@($u.species | Where-Object { $_.id -eq 'mushroom' })[0].moveSpeed) '버섯 이동 속도(1m/초)'
  DocCheck $d04c '04c' '곰 순찰 속도\s*(\d+)m/초' (@($u.species | Where-Object { $_.id -eq 'bear' })[0].patrolSpeed) '곰 순찰 속도(2m/초)'
}
# 배율 표 (04b)
if ($d.multipliers -and $d04b) {
  $lv = @($d.multipliers.levels)
  foreach ($m in [regex]::Matches($d04b, '(?m)^\|\s*\(?(\d)\)?\s*\|[^|]*\|\s*×([0-9.]+)\s*\|')) {
    $i = [int]$m.Groups[1].Value; $docVal = [double]::Parse($m.Groups[2].Value, [Globalization.CultureInfo]::InvariantCulture)
    if ($i -lt $lv.Count -and [double]$lv[$i] -ne $docVal) { Warn "문서 수치 불일치: 04b 배율 표 값 $i 문서=×$docVal 데이터=×$($lv[$i])" }
  }
}

# ---- 결과 ----
foreach ($w in $warns) { Write-Host "경고: $w" }
foreach ($e in $errors) { Write-Host "오류: $e" }
if ($errors.Count -gt 0) { Write-Host "데이터 검증 실패: 오류 $($errors.Count)개, 경고 $($warns.Count)개"; exit 1 }
Write-Host "데이터 검증 통과 (파일 $($names.Count)개, 반응표 12칸 문서 일치, 오류 0, 경고 $($warns.Count)개)"
exit 0
