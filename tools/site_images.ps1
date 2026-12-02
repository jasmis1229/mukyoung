# 기록 사이트용 그림을 골라 JPEG(가로 최대 1600px)로 줄여 repo\docs\img 에 넣는다.
param([string]$Repo = "$env:USERPROFILE\Documents\Mukyoung\repo_mukyoung")
Add-Type -AssemblyName System.Drawing
$M = "$env:USERPROFILE\Documents\Mukyoung"
$out = "$Repo\docs\img"; New-Item -ItemType Directory -Force $out | Out-Null
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | ? MimeType -eq 'image/jpeg'
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1
$ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]84)
function Shrink($src, $name, $maxW = 1600) {
  if (-not (Test-Path $src)) { "MISSING $src"; return }
  $img = [System.Drawing.Image]::FromFile($src)
  $w = [Math]::Min($maxW, $img.Width); $h = [int]($img.Height * $w / $img.Width)
  $bmp = New-Object System.Drawing.Bitmap $w, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($img, 0, 0, $w, $h)
  $bmp.Save("$out\$name.jpg", $enc, $ep); $g.Dispose(); $bmp.Dispose(); $img.Dispose()
  "{0} {1}KB" -f $name, [int]((Get-Item "$out\$name.jpg").Length / 1kb)
}
# 콘셉트 아트
foreach ($c in '01_key_art','02_dongnae_coast','03_prologue_alley','04a_village_eroded','04b_village_restored','05a_ieummun','05b_erosion_props','06a_hero_head','07a_history_erosion','07b_history_awakeners','07c_capital_yeondo') { Shrink "$M\concept\$c.png" "concept_$c" }
# 캐릭터 시트·컷
foreach ($c in 'hero_v0','poss_v0','oni_v0','muk_small_v0','wolf_v0') { Shrink "$M\refs2\$c.png" "sheet_$c" 1200 }
foreach ($c in 'cut_possession','cut_memory_sky') { Shrink "$M\refs2\$c.png" $c }
# 버전별 게임 화면
$L = "$M\logs"
Shrink "$L\ap1\03_Store.png" 'v06_store'; Shrink "$L\ap1\06_Chase.png" 'v06_chase'; Shrink "$L\ap1\12_Boss.png" 'v06_boss'
Shrink "$L\ap_v20\04_talk_Store.png" 'v07_store_talk'; Shrink "$L\ap_v20\10_Chase.png" 'v07_chase'; Shrink "$L\ap_v20\22_Boss_8.png" 'v07_boss'
Shrink "$L\ap_v34\04_intro_1.png" 'v07b_intro1'; Shrink "$L\ap_v34\12_Walk.png" 'v07b_walk'
# v0.7g 보스전 끼임·검은 화면 전/후
Shrink "$L\ap_v49\42_stuck_Boss.png" 'v07g_black_before'; Shrink "$L\ap_v52\40_Boss_32.png" 'v07g_after'; Shrink "$L\ap_v55_fix\33_ult_beam2.png" 'v07g_fixcam'
$N = "$L\ap_v48"
foreach ($p in @(@('01_Title','now_title'),@('11_talk_Store','now_store'),@('12_Walk','now_walk'),@('16_talk_Alarm','now_alarm'),@('17_Chase','now_chase'),@('19_Shrine','now_shrine'),@('22_Fight1','now_fight1'),@('28_Boss','now_boss'),@('31_ult_cine_b','now_ult_charge'),@('32_ult_beam','now_ult_beam'),@('45_orb_b','now_orb'),@('37_Memory','now_memory'))) {
  $f = Get-ChildItem $N -Filter "*$($p[0].Substring(3)).png" | select -First 1
  if ($f) { Shrink $f.FullName $p[1] } else { "MISSING $($p[0])" }
}
# 빙의체 목 비교·Tripo 소품
Shrink "$M\shots_prev\neck_close.png" 'poss_neck' 1600
foreach ($c in 'prop_kr_bldg_d_0','prop_kr_bldg_e_0','prop_kr_shelf_0','prop_kr_torii_0','prop_kr_shrine_0','prop_kr_pocha_0') { Shrink "$M\blend_poss\$c.png" $c 600 }

