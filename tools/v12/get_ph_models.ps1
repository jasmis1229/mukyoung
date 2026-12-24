# v0.12 Poly Haven(CC0) 모델 내려받기(glTF 2K, 텍스처 포함) + 잎·풀의 알파 맵, 나무 잎·껍질 텍스처만
$ProgressPreference = 'SilentlyContinue'
$D = "$env:USERPROFILE\Documents\Mukyoung\downloads\polyhaven_models"; New-Item -ItemType Directory -Force $D | Out-Null
$models = @('covered_car','grass_bermuda_01','weed_plant_02','shrub_04','shrub_03','fern_02','nettle_plant','old_tyre','rusted_wheel_rim_01',
            'concrete_road_barrier_02','metal_trash_can','utility_box_01','water_manhole_cover','dandelion_01','grass_medium_02')
$log = @()
foreach ($id in $models) {
  try {
    $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id" -TimeoutSec 60
    $g = $f.gltf.'2k'.gltf; $md = "$D\$id"; New-Item -ItemType Directory -Force $md | Out-Null
    Invoke-WebRequest $g.url -OutFile "$md\$id.gltf" -TimeoutSec 120
    foreach ($p in $g.include.PSObject.Properties) {
      $out = Join-Path $md $p.Name; New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
      if (-not (Test-Path $out)) { Invoke-WebRequest $p.Value.url -OutFile $out -TimeoutSec 300 }
    }
    if ($f.Alpha) { $a = $f.Alpha.'2k'.png.url; if (-not $a) { $a = $f.Alpha.'2k'.jpg.url }; if ($a) { Invoke-WebRequest $a -OutFile "$md\textures\${id}_alpha_2k$([IO.Path]::GetExtension($a))" -TimeoutSec 120 } }
    $s = (Get-ChildItem $md -Recurse -File | measure Length -Sum).Sum
    $log += "$id OK $([int]($s/1KB))KB alpha=$([bool]$f.Alpha)"
  } catch { $log += "$id ERROR $($_.Exception.Message)" }
}
# 나무: 모델 본체(수백 MB)는 받지 않고 잎·가지·껍질 텍스처만
foreach ($id in @('tree_small_02','jacaranda_tree')) {
  $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id"; $md = "$D\$id"; New-Item -ItemType Directory -Force "$md\textures" | Out-Null
  foreach ($p in $f.gltf.'2k'.gltf.include.PSObject.Properties) { if ($p.Name -like 'textures/*') { $out = Join-Path $md $p.Name; if (-not (Test-Path $out)) { Invoke-WebRequest $p.Value.url -OutFile $out -TimeoutSec 300 } } }
  if ($f.Alpha) { foreach ($q in $f.Alpha.PSObject.Properties) { } ; $f.Alpha | ConvertTo-Json -Depth 5 | Out-File "$md\alpha_info.json" }
  $log += "$id textures $([int]((Get-ChildItem $md -Recurse -File | measure Length -Sum).Sum/1KB))KB"
}
$log | Out-File "$env:USERPROFILE\Documents\Mukyoung\logs\ph_models_get.txt" -Encoding UTF8
"DONE"; $log
