param([string]$App, [string]$Out)
# the window open, minimized and open again: what the page costs in each, and a picture to see that it comes back
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type 'using System; using System.Runtime.InteropServices; public static class W { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }'
New-Item -ItemType Directory -Force $Out | Out-Null
$cfg = Join-Path (Split-Path $App) 'cfg'; Remove-Item -Recurse -Force $cfg -EA SilentlyContinue; New-Item -ItemType Directory -Force $cfg | Out-Null
'{"generalSettings":{"startMinimized":false}}' | Set-Content "$cfg/userSettings.json"
function Web { $p = Get-Process msedgewebview2 -EA SilentlyContinue; [pscustomobject]@{ n = $p.Count; cpu = ($p | % { $_.TotalProcessorTime.TotalSeconds } | Measure -Sum).Sum; mb = [math]::Round(($p | Measure WorkingSet64 -Sum).Sum/1MB) } }
function Shot($name) { $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0,0,0,0,$i.Size); $i.Save("$Out/$name.png") }
function Cost($name) { $a = Web; Start-Sleep 15; $b = Web; "window {0,-10} processes={1} cpu={2:0.00}% of one core memory={3}MB" -f $name, $b.n, (100*($b.cpu-$a.cpu)/15), $b.mb }
$p = Start-Process "$App/RePlays.exe" -WorkingDirectory $App -PassThru
Start-Sleep 25; $p.Refresh(); $h = $p.MainWindowHandle; [W]::SetForegroundWindow($h) | Out-Null; Start-Sleep 2
Shot 'open'; Cost 'open'
[W]::ShowWindow($h, 6) | Out-Null; Start-Sleep 5; Shot 'minimized'; Cost 'minimized'
[W]::ShowWindow($h, 9) | Out-Null; Start-Sleep 2; [W]::SetForegroundWindow($h) | Out-Null; Start-Sleep 1; Shot 'again'; Cost 'again'
"window alive: $(-not $p.HasExited)"; Stop-Process $p -Force; Get-Content "$cfg/logs.txt" | Select-String 'rest|Initializ|UserSett|WebView2 Version|BrowserReady|Failed' | % { "$_".Substring(0, [math]::Min(200, "$_".Length)) }
