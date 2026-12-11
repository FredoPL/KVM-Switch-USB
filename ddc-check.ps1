# ddc-check.ps1 - read-only DDC/CI diagnostic (does NOT change any monitor setting)
# Lists physical monitors, reads current input (VCP 0x60) and capabilities string.

$src = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class DdcCheck {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PHYSICAL_MONITOR {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
    }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX {
        public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }
    delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data);

    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFOEX mi);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMon, out uint n);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMon, uint n, [Out] PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint cur, out uint max);
    [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetCapabilitiesStringLength(IntPtr h, out uint len);
    [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Ansi)] static extern bool CapabilitiesRequestAndCapabilitiesReply(IntPtr h, StringBuilder s, uint len);

    public class Result {
        public string Display; public string Description;
        public bool InputReadOk; public uint CurrentInput; public uint MaxInput; public int InputError;
        public string Capabilities; public int CapsError;
    }

    public static List<Result> Run() {
        var hmons = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, ref RECT r, IntPtr d) { hmons.Add(h); return true; }, IntPtr.Zero);
        var results = new List<Result>();
        foreach (var hm in hmons) {
            var mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            GetMonitorInfo(hm, ref mi);
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hm, out n) || n == 0) continue;
            var arr = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(hm, n, arr)) continue;
            foreach (var pm in arr) {
                var res = new Result { Display = mi.szDevice, Description = pm.szPhysicalMonitorDescription };
                uint cur, max;
                res.InputReadOk = GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, 0x60, IntPtr.Zero, out cur, out max);
                if (res.InputReadOk) { res.CurrentInput = cur & 0xFF; res.MaxInput = max; }
                else res.InputError = Marshal.GetLastWin32Error();
                uint len;
                if (GetCapabilitiesStringLength(pm.hPhysicalMonitor, out len) && len > 0) {
                    var sb = new StringBuilder((int)len);
                    if (CapabilitiesRequestAndCapabilitiesReply(pm.hPhysicalMonitor, sb, len)) res.Capabilities = sb.ToString();
                    else res.CapsError = Marshal.GetLastWin32Error();
                } else res.CapsError = Marshal.GetLastWin32Error();
                results.Add(res);
            }
            DestroyPhysicalMonitors(n, arr);
        }
        return results;
    }
}
'@
if (-not ([System.Management.Automation.PSTypeName]'DdcCheck').Type) { Add-Type -TypeDefinition $src }

$names = @{ 1='VGA1'; 2='VGA2'; 3='DVI1'; 4='DVI2'; 15='DisplayPort1'; 16='DisplayPort2'; 17='HDMI1'; 18='HDMI2'; 27='USB-C (0x1B)' }
function Get-InputName([int]$v) { if ($names.ContainsKey($v)) { $names[$v] } else { 'nieznane' } }

# EDID model names (for reference)
$edid = Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorID -ErrorAction SilentlyContinue | ForEach-Object {
    $dec = { param($a) (($a | Where-Object { $_ -ne 0 } | ForEach-Object { [char]$_ }) -join '') }
    '{0} {1} (SN {2})' -f (& $dec $_.ManufacturerName), (& $dec $_.UserFriendlyName), (& $dec $_.SerialNumberID)
}
Write-Host "Monitory wg EDID:" ; $edid | ForEach-Object { Write-Host "  - $_" } ; Write-Host ""

$i = 0
foreach ($r in [DdcCheck]::Run()) {
    $i++
    Write-Host "=== Monitor $i : $($r.Display) / $($r.Description) ==="
    if ($r.InputReadOk) {
        Write-Host ("  DDC/CI: OK. Aktualne wejscie (VCP 0x60) = {0} (0x{0:X2}) -> {1}" -f $r.CurrentInput, (Get-InputName $r.CurrentInput))
    } else {
        Write-Host "  DDC/CI: BRAK odpowiedzi przy odczycie 0x60 (blad Win32 $($r.InputError)). Sprawdz, czy DDC/CI jest wlaczone w menu OSD."
    }
    if ($r.Capabilities) {
        if ($r.Capabilities -match 'model\(([^)]*)\)') { Write-Host "  Model (caps): $($Matches[1])" }
        if ($r.Capabilities -match '60\(([0-9A-Fa-f ]+)\)') {
            $vals = $Matches[1].Trim() -split '\s+' | ForEach-Object { [Convert]::ToInt32($_, 16) }
            Write-Host "  Wejscia zgloszone w capabilities:"
            $vals | ForEach-Object { Write-Host ("    {0,3} (0x{0:X2}) -> {1}" -f $_, (Get-InputName $_)) }
        } else { Write-Host "  Capabilities nie zawieraja listy wejsc (60)." }
        Write-Host "  Pelny capabilities string:"; Write-Host "    $($r.Capabilities)"
    } else {
        Write-Host "  Capabilities: nie udalo sie odczytac (blad Win32 $($r.CapsError))."
    }
    Write-Host ""
}
if ($i -eq 0) { Write-Host "Nie znaleziono zadnego monitora fizycznego przez Dxva2." }
