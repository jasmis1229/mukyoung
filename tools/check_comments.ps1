# 같은 실수 방지: '//' 주석 뒤에 코드(= ... ;)가 붙은 줄을 찾음 — 붙어 있으면 그 코드는 실행되지 않음(v0.9b·v0.9d에서 세 번 겪음)
param([string[]]$Paths = @("$PSScriptRoot\MukyoungUnity\Assets\Scripts", "$PSScriptRoot\MukyoungUnity\Assets\Editor"))
$hits = foreach ($p in $Paths) { Get-ChildItem $p -Filter *.cs -Recurse | Select-String -Pattern '//.*[A-Za-z_\]\)]\s*(=|\+=|-=)\s*[^=;]*;' -Encoding UTF8 }
if ($hits) { $hits | % { "COMMENT_SWALLOW $($_.Filename):$($_.LineNumber): $($_.Line.Trim())" }; exit 1 } else { "comment check ok" }
