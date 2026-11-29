# 세이브·이어하기 검사: 계약 직후 저장 → 이어하기 → 본체 앞 저장 → 이어하기 → 엔딩
$M = "$env:USERPROFILE\Documents\Mukyoung"
function Run($name, $args2) {
  $d = "$M\logs\save_$name"; Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $d | Out-Null
  $p = Start-Process "$M\MukyoungUnity\Build\Mukyoung.exe" -ArgumentList (@('-autoplay', '-shotdir', "`"$d`"", '-screen-width', '1280', '-screen-height', '720', '-logFile', "`"$d\player.log`"") + $args2) -PassThru
  if (-not $p.WaitForExit(400000)) { $p.Kill(); "KILLED $name" }
  "== $name"; Get-Content "$d\autoplay.txt" | Select-String "AP_PHASE|AP_CONTINUE|AP_QUITAT|AP_DONE|AP_STUCK|AP_FPS" | % Line
}
Run "1_new_to_fight1" @('-apquitat', 'Fight1')
Run "2_cont_fight1" @('-apcontinue', '-apquitat', 'ToBoss')
Run "3_cont_boss" @('-apcontinue')
