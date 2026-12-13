# 묵영 기록 저장소 갱신: Unity 프로젝트·도구·사이트 그림 복사 → (있으면) 웹 빌드 복사 → 커밋·푸시
param([string]$Message = "update", [switch]$NoPush, [switch]$Web)
$M = "$env:USERPROFILE\Documents\Mukyoung"; $R = "$M\repo_mukyoung"
Set-Location $R
# 1) Unity 프로젝트 (Library·Build 등은 제외)
foreach ($d in 'Assets','Packages','ProjectSettings') { robocopy "$M\MukyoungUnity\$d" "$R\unity\$d" /MIR /NFL /NDL /NJH /NJS /NP | Out-Null }
# 2) 도구 스크립트
New-Item -ItemType Directory -Force "$R\tools\blender" | Out-Null
foreach ($f in 'cycle2.ps1','unity_run.ps1','test_save.ps1','world_run.ps1') { if (Test-Path "$M\$f") { Copy-Item "$M\$f" "$R\tools\" -Force } }
Get-ChildItem "$M\_inbox\b1\*.py" | % { Copy-Item $_.FullName "$R\tools\blender\" -Force }
Copy-Item "$M\tools_site\site_images.ps1" "$R\tools\" -Force
# 3) 사이트 그림(최신 자동 플레이 스크린샷 등)
powershell -ExecutionPolicy Bypass -File "$M\tools_site\site_images.ps1" -Repo $R | Out-Null
# 4) 웹 빌드(-Web: web_build 폴더가 있으면 docs\play 로)
if ($Web -and (Test-Path "$M\web_build\index.html")) { robocopy "$M\web_build" "$R\docs\play" /MIR /NFL /NDL /NJH /NJS /NP | Out-Null; "web copied" }
# 5) 최종 갱신 날짜
$d = Get-Date -Format 'yyyy-MM-dd'
Get-ChildItem "$R\docs\*.html" | % { (Get-Content $_.FullName -Raw -Encoding UTF8) -replace '<!--UPDATED-->[^<·]*', "<!--UPDATED-->$d " | Set-Content $_.FullName -Encoding UTF8 -NoNewline }
# 6) 100MB 넘는 파일 검사(깃허브 거부)
$big = Get-ChildItem $R -Recurse -File | ? { $_.FullName -notmatch '\\.git\\' -and $_.Length -gt 99MB }
if ($big) { "TOO BIG:"; $big | % { "  $($_.FullName) $([int]($_.Length/1MB))MB" }; exit 1 }
$mf = "$env:TEMP\muk_commit_msg.txt"; [IO.File]::WriteAllText($mf, $Message, (New-Object Text.UTF8Encoding $false)); git add -A; git commit -q -F $mf
# 깃허브 웹에서 직접 고친 글(README 등)이 있으면 먼저 받아서 그 위에 올림(안 하면 push 거부됨)
if (-not $NoPush) { git pull -q --rebase origin main; git push -q origin main; if ($LASTEXITCODE -eq 0) { "pushed" } else { "PUSH FAILED" } }



