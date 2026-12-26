# v0.13: ambientCG(CC0) 지형 텍스처 후보 받기 → downloads\ambientcg\<id>\
param([string[]]$Ids = @('Grass001','Grass004','Grass005','Ground037','Ground003','Rock023','Rock030','Rock035','Ground054','Gravel022'))
$D = "C:\Users\USER\Documents\Mukyoung\downloads\ambientcg"; New-Item -ItemType Directory $D -Force | Out-Null
foreach ($id in $Ids) {
  $z = "$D\$id.zip"; $o = "$D\$id"
  if (Test-Path "$o\*Color.jpg") { "have $id"; continue }
  try { Invoke-WebRequest "https://ambientcg.com/get?file=${id}_2K-JPG.zip" -OutFile $z -UseBasicParsing -UserAgent "Mozilla/5.0"; Expand-Archive $z $o -Force; Remove-Item $z; "ok $id" } catch { "fail $id $($_.Exception.Message)" }
}
