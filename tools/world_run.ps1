param([string]$Tag = "v08b", [int]$Wait = 900)
# 오픈월드 순회 봇 실행: Build\Mukyoung.exe -world -worldtour → logs\wt_<Tag>\
$M = "C:\Users\USER\Documents\Mukyoung"
$d = "$M\logs\wt_$Tag"; Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $d | Out-Null
$p = Start-Process "$M\MukyoungUnity\Build\Mukyoung.exe" -ArgumentList @('-world', '-worldtour', '-shotdir', "`"$d`"", '-screen-width', '1280', '-screen-height', '720', '-logFile', "`"$d\player.log`"") -PassThru
if (-not $p.WaitForExit($Wait * 1000)) { $p.Kill(); "KILLED (timeout)" }
Get-Content "$d\worldtour.txt" -ErrorAction SilentlyContinue
Select-String -Path "$d\player.log" -Pattern "Exception|STREAM_FAIL|WORLD_READY" | Select -First 10 | % { $_.Line.Substring(0, [Math]::Min(300, $_.Line.Length)) }
"WT_END"
