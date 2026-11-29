param([string]$Method = "", [string]$Tag = "run", [switch]$Quit)
# Unity ë°°ì¹˜ ?¤í–‰ ?„ìš°ë¯? ë¡œê·¸ë¥??¨ê¸°ê³??µì‹¬ ì¤„ë§Œ ì¶œë ¥?œë‹¤.
$u = 'C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe'
$p = 'C:\Users\USER\Documents\Mukyoung\MukyoungUnity'
$log = "C:\Users\USER\Documents\Mukyoung\logs\unity_$Tag.log"
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$args = @('-batchmode', '-projectPath', "`"$p`"", '-logFile', "`"$log`"")
if ($Method) { $args += @('-executeMethod', $Method) }
if ($Quit) { $args += '-quit' }
$proc = Start-Process -FilePath $u -ArgumentList $args -PassThru -Wait
"exit: " + $proc.ExitCode
Get-Content $log | Select-String -Pattern 'PKG_|SETUP_|BUILD_|TEST_|error CS|NullReference|Scripts have compiler errors|Internal build system error' | Select -First 40 | % { $_.Line }
