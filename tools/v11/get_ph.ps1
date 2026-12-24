# v0.11 Poly Haven(CC0) 텍스처 2K 내려받기: 색(Diffuse)·노멀(nor_gl, 유니티는 OpenGL 방식)·거칠기(Rough)
$ProgressPreference = 'SilentlyContinue'
$D = "$env:USERPROFILE\Documents\Mukyoung\downloads\polyhaven"; New-Item -ItemType Directory -Force $D | Out-Null
$ids = @('painted_plaster_wall','plastered_wall_02','grey_plaster','beige_wall_001','red_brick_03','rectangular_facade_tiles','concrete_tile_facade','peeling_painted_wall',
         'concrete_wall_008','rough_concrete','painted_metal_shutter','rusted_shutter','concrete_floor_painted','asphalt_02','road_damaged','interlocking_concrete_pavers',
         'cracked_concrete','rusty_metal_02','metal_plate')
$log = @()
foreach ($id in $ids) {
  try {
    $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id" -TimeoutSec 60
    foreach ($m in @('Diffuse','nor_gl','Rough')) {
      $u = $f.$m.'2k'.jpg.url
      if (-not $u) { $log += "$id $m MISSING"; continue }
      $out = "$D\${id}_$m.jpg"
      if (-not (Test-Path $out)) { Invoke-WebRequest $u -OutFile $out -TimeoutSec 180 }
      $log += "$id $m $([int]((Get-Item $out).Length/1KB))KB"
    }
  } catch { $log += "$id ERROR $($_.Exception.Message)" }
}
$log | Out-File "$env:USERPROFILE\Documents\Mukyoung\logs\ph_get.txt" -Encoding UTF8
"PH_DONE"; $s = (Get-ChildItem $D -File | measure Length -Sum); "files $($s.Count) MB $([int]($s.Sum/1MB))"
