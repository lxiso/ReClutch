param([string]$App, [string]$Game)
# a game opens and closes: is it recorded, and what does the app do when it ends. Twice, to see that the second recording starts too
Add-Type -AssemblyName System.Windows.Forms
$cfg = Join-Path (Split-Path $App) 'cfg'; New-Item -ItemType Directory -Force $cfg | Out-Null
'{"generalSettings":{"startMinimized":true},"captureSettings":{"recordingMode":"automatic","useDisplayCapture":true,"useReplayBuffer":false}}' | Set-Content "$cfg/userSettings.json"
$log = "$cfg/logs.txt"; Remove-Item $log -EA SilentlyContinue
function Until([string]$text, [int]$count, [int]$sec) { $w=[Diagnostics.Stopwatch]::StartNew(); while ($w.Elapsed.TotalSeconds -lt $sec) { if ((Test-Path $log) -and (Select-String -Path $log -SimpleMatch $text | Measure).Count -ge $count) { return [math]::Round($w.Elapsed.TotalSeconds,1) }; Start-Sleep -Milliseconds 100 }; return "NEVER ($sec s)" }
$p = Start-Process "$App/RePlays.exe" -WorkingDirectory $App -PassThru
"libobs ready after $(Until 'Successfully started LibObs' 1 60) s"; Start-Sleep 5
foreach ($n in 1..2) {
  $g = Start-Process $Game -PassThru
  "recording ${n}: started after $(Until 'LibObs started recording' $n 90) s"
  Start-Sleep 3; $p.Refresh(); $a = $p.TotalProcessorTime.TotalSeconds; Start-Sleep 15; $p.Refresh()
  "recording ${n}: app cpu {0:0.0}% of one core" -f (100*($p.TotalProcessorTime.TotalSeconds-$a)/15)
  Stop-Process $g -Force
  "recording ${n}: end of the game noticed after $(Until 'WindowDeletion:' $n 30) s, saved after $(Until 'Session recording saved' $n 40) s"
  Start-Sleep 4
}
"alive: $(-not $p.HasExited)"
Stop-Process $p -Force
$videos = Get-ChildItem -Recurse ([Environment]::GetFolderPath('MyVideos')) -Include *.mp4,*.mkv -EA SilentlyContinue
$videos | % { "$($_.Name) $($_.Length) bytes " + (& "$App/ffprobe.exe" -v error -show_entries stream=codec_type,width,height,avg_frame_rate,nb_frames -show_entries format=duration -of csv=p=0 $_.FullName 2>&1 | Out-String).Replace("`r`n",' | ') }
