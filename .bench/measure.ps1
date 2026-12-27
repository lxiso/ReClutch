param([string]$App)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Diagnostics; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class Mice {
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public uint type; public MI mi; }
  [DllImport("user32.dll", SetLastError=true)] static extern uint SendInput(uint n, IN[] i, int size);
  // moves the mouse `hz` times a second and tells how long each move took to be accepted by the system
  public static string Move(int seconds, int hz) {
    var took = new List<double>(); var w = Stopwatch.StartNew(); long n = 0; int sent = 0; double step = Stopwatch.Frequency/(double)hz;
    while (w.Elapsed.TotalSeconds < seconds) {
      while (w.ElapsedTicks < n*step) { }
      n++; var a = new IN[1]; a[0].type = 0; a[0].mi.dx = n%2==0?1:-1; a[0].mi.flags = 1;
      long t0 = w.ElapsedTicks; sent += (int)SendInput(1,a,Marshal.SizeOf(typeof(IN))); took.Add((w.ElapsedTicks-t0)*1e6/Stopwatch.Frequency);
    }
    took.Sort();
    return string.Format("sent={0} p50={1:0}us p99={2:0}us max={3:0}us", sent, took[took.Count/2], took[took.Count*99/100], took[took.Count-1]);
  }
}
'@
function Cpu { # seconds of processor used so far
  $r = @{}
  $r.app = (Get-Process RePlays -EA SilentlyContinue | % { $_.TotalProcessorTime.TotalSeconds } | Measure -Sum).Sum
  $r.wmi = (Get-Process WmiPrvSE -EA SilentlyContinue | % { $_.TotalProcessorTime.TotalSeconds } | Measure -Sum).Sum
  $svc = (Get-CimInstance Win32_Service -Filter "Name='Winmgmt'").ProcessId
  $r.winmgmt = (Get-Process -Id $svc).TotalProcessorTime.TotalSeconds
  $r
}
function Window([string]$name, [int]$sec, [scriptblock]$do) {
  $a = Cpu; $w = [Diagnostics.Stopwatch]::StartNew()
  $extra = if ($do) { & $do } else { Start-Sleep $sec; '' }
  $s = $w.Elapsed.TotalSeconds; $b = Cpu
  "{0,-28} app={1:0.000}% wmi={2:0.000}% winmgmt={3:0.000}% of one core over {4:0}s {5}" -f $name, (100*($b.app-$a.app)/$s), (100*($b.wmi-$a.wmi)/$s), (100*($b.winmgmt-$a.winmgmt)/$s), $s, $extra
}
$out = @()
"processors: $env:NUMBER_OF_PROCESSORS, processes: $((Get-Process).Count)"
Start-Sleep 15
$out += Window 'no app, idle' 60
$out += Window 'no app, mouse 1000/s' 20 { [Mice]::Move(20,1000) }
foreach ($q in "Select * From Win32_PnPEntity", "SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass = 'AudioEndpoint'") {
  $out += "audio query, 5 times: " + ((1..5 | % { [math]::Round((Measure-Command { ([wmisearcher]$q).Get() | % { $_.Properties['Name'].Value } }).TotalMilliseconds) }) -join ' ms, ') + " ms  [$q]"
}
$cfg = Join-Path (Split-Path $App) 'cfg'; New-Item -ItemType Directory -Force $cfg | Out-Null
'{"generalSettings":{"startMinimized":true}}' | Set-Content "$cfg/userSettings.json"
foreach ($round in 1..2) {
  $p = Start-Process "$App/RePlays.exe" -WorkingDirectory $App -PassThru
  Start-Sleep 45
  $p.Refresh(); if ($p.HasExited) { "the app left with $($p.ExitCode)"; break }
  $out += "round $round start: cpu={0:0.00}s" -f $p.TotalProcessorTime.TotalSeconds
  $out += Window "round $round idle" 60
  $p.Refresh()
  $out += "round $round memory: private={0:0}MB working={1:0}MB threads={2} handles={3}" -f ($p.PrivateMemorySize64/1MB), ($p.WorkingSet64/1MB), $p.Threads.Count, $p.HandleCount
  $out += Window "round $round mouse 1000/s" 20 { [Mice]::Move(20,1000) }
  # programs being opened and brought forward, as with alt-tab
  $out += Window "round $round 20 windows" 20 { foreach ($i in 1..20) { $n = Start-Process "$env:ProgramFiles\Git\usr\bin\mintty.exe" -ArgumentList '-t',"w$i",'sleep','2' -PassThru -EA SilentlyContinue; Start-Sleep 1 } ; '' }
  Stop-Process $p -Force; Start-Sleep 5
}
$out
$out | ForEach-Object { "    $_" } | Out-File -Append $env:GITHUB_STEP_SUMMARY
