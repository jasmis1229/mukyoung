param([string]$Tag = "v09a", [int]$Wait = 900, [int]$QuitAt = -1, [switch]$Continue, [switch]$Shop, [int]$StartStep = -1)
# v0.9a 의뢰 진행 봇: Build\Mukyoung.exe -world -storybot → logs\sb_<Tag>\
#   -QuitAt N  : N단계에 오면 저장하고 종료(세이브 검사 1단계)
#   -Continue  : 세이브를 지우지 않고 이어서(세이브 검사 2단계)
$M = "C:\Users\USER\Documents\Mukyoung"
$d = "$M\logs\sb_$Tag"; Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $d | Out-Null
$a = @('-world', '-storybot', '-shotdir', "`"$d`"", '-screen-width', '1280', '-screen-height', '720', '-logFile', "`"$d\player.log`"")
if (-not $Continue) { $a += '-newworld' }
if ($Shop) { $a += '-sbshop' }
if ($StartStep -ge 0) { $a += @('-startstep', "$StartStep") }   # 개발용: N단계부터
if ($QuitAt -ge 0) { $a += @('-sbquitat', "$QuitAt") }
$p = Start-Process "$M\MukyoungUnity\Build\Mukyoung.exe" -ArgumentList $a -PassThru
if (-not $p.WaitForExit($Wait * 1000)) { $p.Kill(); "KILLED (timeout)" }
Get-Content "$d\storybot.txt" -ErrorAction SilentlyContinue | Select-String -NotMatch "SB_STAT"
Select-String -Path "$d\player.log" -Pattern "Exception|STORY_|SAVE_|WORLD_TRAVEL|WORLD_SHOP|BOSS_|DRUM_|DEV_|WORLD_POTION|WORLD_ARRIVE|MAP_MISSING|SFX_MISSING" | Select -First 40 | % { $_.Line.Substring(0, [Math]::Min(200, $_.Line.Length)) }
"SB_END"
