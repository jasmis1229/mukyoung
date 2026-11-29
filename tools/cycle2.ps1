param([string]$Inbox, [string]$Tag, [string[]]$Check = @(), [switch]$NoPlay, [switch]$Naive, [switch]$SkipBuild)
# 한 번의 반복: 받은 파일 배치 → 새 코드 확인(이전 사본 방지) → 셋업+빌드 → 자동 플레이 → 결과 요약
$M = "$env:USERPROFILE\Documents\Mukyoung"; $U = "$M\MukyoungUnity\Assets"; $I = "$M\_inbox\$Inbox"
Get-ChildItem $I -File | % {
  $n = $_.Name
  if ($n -in 'MukSetup.cs','MukWorld.cs','MukPreview.cs') { $dst = "$U\Editor\$n" }
  elseif ($n -like '*.cs') { $dst = "$U\Scripts\$n" }
  elseif ($n -like '*.shader') { $dst = "$U\Shaders\$n" }
  elseif ($n -like '*.png') { $dst = "$U\UI\$n" }
  else { return }
  Copy-Item $_.FullName $dst -Force
}
foreach ($c in $Check) {
  $f, $pat = $c.Split('|', 2)
  $path = (Get-ChildItem $U -Recurse -Filter $f | Select -First 1).FullName
  if (-not (Select-String -Path $path -Pattern $pat -Quiet)) { "STALE $f ($pat)"; exit 1 }
}
"files ok"
if (-not $SkipBuild) { & "$M\unity_run.ps1" -Method MukSetup.RunAndBuild -Tag $Tag | Out-Null }
$log = "$M\logs\unity_$Tag.log"
Select-String -Path $log -Pattern "error CS|Shader error|BUILD_|SETUP_FAIL|Failed to write" | % { $_.Line.Substring(0, [Math]::Min(300, $_.Line.Length)) }
if (-not (Select-String -Path $log -Pattern "BUILD_Succeeded" -Quiet)) { "BUILD FAILED"; exit 2 }
if ($NoPlay) { exit 0 }
$d = "$M\logs\ap_$Tag"; Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $d | Out-Null
$extra = @(); if ($Naive) { $extra += '-apnaive'; $d = "$d`_naive"; Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $d | Out-Null }
$p = Start-Process "$M\MukyoungUnity\Build\Mukyoung.exe" -ArgumentList (@('-autoplay', '-shotdir', "`"$d`"", '-screen-width', '1280', '-screen-height', '720', '-logFile', "`"$d\player.log`"") + $extra) -PassThru
if (-not $p.WaitForExit(480000)) { $p.Kill(); "KILLED (timeout)" }
Get-Content "$d\autoplay.txt"
Select-String -Path "$d\player.log" -Pattern "Exception" | Select -First 5 | % { $_.Line.Substring(0, [Math]::Min(300, $_.Line.Length)) }
