# kvm-watch.ps1 - software KVM for one PC side:
# watches a USB device (e.g. mouse behind a USB sharing switch) and switches monitor inputs via DDC/CI.
#   device present  -> each monitor to its "connect" input   (this PC)
#   device gone     -> each monitor to its "disconnect" input (the other computer)
# Usage: powershell -ExecutionPolicy Bypass -File kvm-watch.ps1 [-Config path\kvm-config.json]
param([string]$Config = "$PSScriptRoot\kvm-config.json")

$cfg = Get-Content $Config -Raw -Encoding UTF8 | ConvertFrom-Json
$logFile  = if ($cfg.logFile) { $cfg.logFile } else { "$PSScriptRoot\kvm-watch.log" }
$pollMs   = if ($cfg.pollMs) { [int]$cfg.pollMs } else { 500 }
$usbMatch = $cfg.usbDevice.ToUpper() -replace ':', '&PID_'   # "046D:C08B" -> "046D&PID_C08B"
$usbMatch = "USB\VID_$usbMatch"

function Write-Log($msg) {
    $line = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') $msg"
    Write-Host $line
    Add-Content -Path $logFile -Value $line -Encoding UTF8
}

$src = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class KvmDdc {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PHYSICAL_MONITOR {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
    }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }
    delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data);

    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMon, out uint n);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMon, uint n, [Out] PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint cur, out uint max);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool SetVCPFeature(IntPtr h, byte code, uint value);

    // values[i] = target input for monitor i+1 (0 = skip). Returns per-monitor status string.
    public static string[] SetInputs(uint[] values) {
        var hmons = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref RECT r, IntPtr d) { hmons.Add(h); return true; }, IntPtr.Zero);
        var status = new string[values.Length];
        for (int k = 0; k < status.Length; k++) status[k] = "not found";
        int i = 0;
        foreach (var hm in hmons) {
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hm, out n) || n == 0) continue;
            var arr = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(hm, n, arr)) continue;
            try {
                foreach (var pm in arr) {
                    i++;
                    if (i > values.Length || values[i - 1] == 0) continue;
                    uint cur, max;
                    bool readOk = GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, 0x60, IntPtr.Zero, out cur, out max);
                    if (readOk && (cur & 0xFF) == values[i - 1]) { status[i - 1] = "ok (already)"; continue; }
                    status[i - 1] = SetVCPFeature(pm.hPhysicalMonitor, 0x60, values[i - 1]) ? "ok" : "error " + Marshal.GetLastWin32Error();
                }
            } finally { DestroyPhysicalMonitors(n, arr); }
        }
        return status;
    }
}
'@
if (-not ([System.Management.Automation.PSTypeName]'KvmDdc').Type) { Add-Type -TypeDefinition $src }

$wql = "SELECT PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE '$($usbMatch.Replace('\','\\'))%'"
function Test-UsbPresent { [bool](Get-CimInstance -Query $wql) }

function Set-Monitors([string]$which) {
    $vals = [uint32[]]($cfg.monitors | ForEach-Object { [uint32]$_.$which })
    for ($attempt = 1; $attempt -le 10; $attempt++) {
        $st = [KvmDdc]::SetInputs($vals)
        Write-Log ("  proba {0}: {1}" -f $attempt, (($st | ForEach-Object -Begin { $n = 0 } -Process { $n++; "mon$n=$_" }) -join ', '))
        if (-not ($st | Where-Object { $_ -notlike 'ok*' })) { return }
        Start-Sleep -Seconds 1
    }
    Write-Log "  UWAGA: nie wszystkie monitory przelaczone."
}

Write-Log "start: urzadzenie $($cfg.usbDevice), monitory: $(($cfg.monitors | ForEach-Object { "connect=$($_.connect)/disconnect=$($_.disconnect)" }) -join '; ')"
$state = Test-UsbPresent
Write-Log "stan poczatkowy: $(if ($state) { 'podlaczone' } else { 'odlaczone' }) (bez przelaczania)"

while ($true) {
    Start-Sleep -Milliseconds $pollMs
    $now = Test-UsbPresent
    if ($now -eq $state) { continue }
    Start-Sleep -Milliseconds $pollMs          # debounce: confirm the change
    if ((Test-UsbPresent) -ne $now) { continue }
    $state = $now
    if ($state) { Write-Log "USB podlaczone -> wejscia 'connect'";    Set-Monitors 'connect' }
    else        { Write-Log "USB odlaczone -> wejscia 'disconnect'"; Set-Monitors 'disconnect' }
}
