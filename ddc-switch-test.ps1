# ddc-switch-test.ps1 - switch one monitor's input (VCP 0x60), wait, then restore the original input.
# Usage: .\ddc-switch-test.ps1 -Monitor 1 -InputValue 15 -Seconds 10
param(
    [int]$Monitor = 1,          # 1-based index, same order as ddc-check.ps1
    [int]$InputValue = 15,      # 15=DP1, 17=HDMI1, 18=HDMI2
    [int]$Seconds = 10,
    [switch]$NoRestore
)

$src = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class DdcSwitch {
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

    // index is 1-based; returns -1 if read failed, else current value
    static int WithMonitor(int index, Func<IntPtr, int> action) {
        var hmons = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref RECT r, IntPtr d) { hmons.Add(h); return true; }, IntPtr.Zero);
        int i = 0;
        foreach (var hm in hmons) {
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hm, out n) || n == 0) continue;
            var arr = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(hm, n, arr)) continue;
            try {
                foreach (var pm in arr) { i++; if (i == index) return action(pm.hPhysicalMonitor); }
            } finally { DestroyPhysicalMonitors(n, arr); }
        }
        return -2; // monitor not found
    }

    public static int GetInput(int index) {
        return WithMonitor(index, delegate(IntPtr h) {
            uint cur, max;
            return GetVCPFeatureAndVCPFeatureReply(h, 0x60, IntPtr.Zero, out cur, out max) ? (int)(cur & 0xFF) : -1;
        });
    }
    public static int SetInput(int index, uint value) {
        return WithMonitor(index, delegate(IntPtr h) { return SetVCPFeature(h, 0x60, value) ? 1 : -Marshal.GetLastWin32Error(); });
    }
}
'@
if (-not ([System.Management.Automation.PSTypeName]'DdcSwitch').Type) { Add-Type -TypeDefinition $src }

$orig = [DdcSwitch]::GetInput($Monitor)
if ($orig -lt 0) { Write-Host "Nie mozna odczytac wejscia monitora $Monitor (kod $orig). Przerywam."; exit 1 }
Write-Host "Monitor $Monitor : obecne wejscie = $orig. Przelaczam na $InputValue..."

$r = [DdcSwitch]::SetInput($Monitor, [uint32]$InputValue)
if ($r -ne 1) { Write-Host "SetVCPFeature nie powiodl sie (kod $r)."; exit 1 }
Write-Host "Polecenie wyslane OK."

if ($NoRestore) { exit 0 }

Write-Host "Czekam $Seconds s..."
Start-Sleep -Seconds $Seconds

$after = [DdcSwitch]::GetInput($Monitor)
Write-Host "Odczyt przed przywroceniem: $after (-1 = brak odpowiedzi DDC, -2 = monitor nie znaleziony)"

for ($try = 1; $try -le 5; $try++) {
    $r = [DdcSwitch]::SetInput($Monitor, [uint32]$orig)
    if ($r -eq 1) {
        Start-Sleep -Seconds 3
        $now = [DdcSwitch]::GetInput($Monitor)
        Write-Host "Proba $try : przywracanie wyslane, odczyt = $now"
        if ($now -eq $orig) { Write-Host "Przywrocono wejscie $orig."; exit 0 }
    } else {
        Write-Host "Proba $try : blad przywracania (kod $r)"
        Start-Sleep -Seconds 2
    }
}
Write-Host "NIE udalo sie przywrocic wejscia automatycznie - przelacz je recznie przyciskami monitora."
exit 2
