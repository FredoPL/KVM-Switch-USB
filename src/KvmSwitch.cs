// KVM Switch - tray app: switches monitor inputs (DDC/CI, VCP 0x60) when a USB device appears/disappears.
// Build: build.ps1 (uses .NET Framework csc, C# 5).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("KVM Switch")]
[assembly: System.Reflection.AssemblyProduct("KVM Switch")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]

namespace KvmSwitch
{
    // ------------------------------------------------------------------ localisation
    static class L
    {
        public const string Version = "1.1";

        // "en" or "pl"
        public static string Lang = "en";

        // key -> { English, Polish }
        static readonly Dictionary<string, string[]> S = new Dictionary<string, string[]>
        {
            { "NoChange",        new[] { "(no change)", "(bez zmiany)" } },
            { "NoDdc",           new[] { "no DDC/CI", "brak DDC/CI" } },
            { "InputIs",         new[] { "input: {0}", "wejście: {0}" } },
            { "NotConnected",    new[] { "{0}  (not connected)", "{0}  (niepodłączone)" } },
            { "TrayText",        new[] { "KVM: USB at {0}", "KVM: USB przy {0}" } },
            { "TrayNoUsb",       new[] { "KVM: no USB device selected", "KVM: nie wybrano urządzenia USB" } },
            { "AutoOff",         new[] { " (auto off)", " (auto wył.)" } },
            { "MenuHeader",      new[] { "KVM Switch — USB at: {0}", "KVM Switch — USB przy: {0}" } },
            { "MenuHeaderNoUsb", new[] { "KVM Switch — no USB device selected", "KVM Switch — nie wybrano urządzenia USB" } },
            { "AllTo",           new[] { "All monitors → {0}", "Wszystkie monitory → {0}" } },
            { "NoMonitors",      new[] { "No DDC/CI monitors", "Brak monitorów z DDC/CI" } },
            { "Identify",        new[] { "Identify monitors", "Identyfikuj monitory" } },
            { "AutoMenu",        new[] { "Automatic switching (USB)", "Automatyczne przełączanie (USB)" } },
            { "SettingsMenu",    new[] { "Settings…", "Ustawienia…" } },
            { "LanguageMenu",    new[] { "Language / Język", "Język / Language" } },
            { "LangAuto",        new[] { "Automatic (Windows language)", "Automatycznie (język Windows)" } },
            { "Exit",            new[] { "Exit", "Zakończ" } },
            { "DefaultThisPc",   new[] { "This PC", "Ten komputer" } },
            { "DefaultOtherPc",  new[] { "Other PC", "Drugi komputer" } },

            { "SettingsTitle",   new[] { "KVM Switch — settings", "KVM Switch — ustawienia" } },
            { "Loading",         new[] { "Searching for devices…", "Wyszukiwanie urządzeń…" } },
            { "MFile",           new[] { "&File", "&Plik" } },
            { "MSave",           new[] { "&Save", "&Zapisz" } },
            { "MHide",           new[] { "Hide to tray", "Ukryj do zasobnika" } },
            { "MExit",           new[] { "Exit program", "Zakończ program" } },
            { "MSwitch",         new[] { "S&witch", "P&rzełącz" } },
            { "MHelp",           new[] { "&Help", "Pomo&c" } },
            { "MOpenFolder",     new[] { "Open settings and log folder", "Otwórz folder ustawień i logu" } },
            { "MAbout",          new[] { "About", "O programie" } },
            { "AboutText",       new[] { "KVM Switch {0}\n\nSwitches monitor inputs (DDC/CI) when a USB device appears or disappears (e.g. after pressing the button on a USB switch).\n\nSettings: {1}",
                                         "KVM Switch {0}\n\nPrzełącza wejścia monitorów (DDC/CI), gdy urządzenie USB pojawia się lub znika (np. po przełączeniu przełącznika USB).\n\nUstawienia: {1}" } },

            { "GUsb",            new[] { "USB device (when it disappears → monitors go to the other computer)", "Urządzenie USB (gdy zniknie → monitory na drugi komputer)" } },
            { "Refresh",         new[] { "Refresh", "Odśwież" } },
            { "GMonitors",       new[] { "Monitors — input for each computer", "Monitory — wejście dla każdego komputera" } },
            { "ColMonitor",      new[] { "Monitor", "Monitor" } },
            { "ColNow",          new[] { "Now", "Teraz" } },
            { "NoMonitorsFound", new[] { "No monitors with DDC/CI found.", "Nie znaleziono monitorów z DDC/CI." } },
            { "GNames",          new[] { "Computer names (shown in menus)", "Nazwy komputerów (w menu)" } },
            { "ThisPcLabel",     new[] { "This computer:", "Ten komputer:" } },
            { "OtherPcLabel",    new[] { "Other computer:", "Drugi komputer:" } },
            { "GOptions",        new[] { "Options", "Opcje" } },
            { "ChkAuto",         new[] { "Switch monitors automatically together with the USB device", "Automatyczne przełączanie monitorów razem z urządzeniem USB" } },
            { "ChkStartup",      new[] { "Start with Windows", "Uruchamiaj razem z systemem Windows" } },
            { "ChkMinimized",    new[] { "Start minimised (tray icon only)", "Uruchamiaj zminimalizowany (tylko ikona w zasobniku)" } },
            { "LanguageLabel",   new[] { "Language:", "Język:" } },
            { "Save",            new[] { "Save", "Zapisz" } },
            { "Cancel",          new[] { "Cancel", "Anuluj" } },
            { "SelectDevice",    new[] { "Select a device from the list.", "Wybierz urządzenie z listy." } },
            { "UsbHere",         new[] { "{0}: connected to this computer", "{0}: podłączone do tego komputera" } },
            { "UsbAway",         new[] { "{0}: not connected", "{0}: niepodłączone" } },
            { "SelectUsb",       new[] { "Select a USB device from the list.", "Wybierz urządzenie USB z listy." } },
            { "SaveFailed",      new[] { "Could not save: {0}", "Nie udało się zapisać: {0}" } },
        };

        public static string T(string key)
        {
            string[] v;
            if (!S.TryGetValue(key, out v)) return key;
            return Lang == "pl" ? v[1] : v[0];
        }

        public static string F(string key, params object[] args) { return string.Format(T(key), args); }

        // setting: "en", "pl" or empty/null = follow the Windows UI language
        public static string Resolve(string setting)
        {
            if (setting == "en" || setting == "pl") return setting;
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl" ? "pl" : "en";
        }
    }

    class LangItem
    {
        public string Code;   // "", "en", "pl"
        public string Name;
        public override string ToString() { return Name; }

        public static List<LangItem> All()
        {
            return new List<LangItem>
            {
                new LangItem { Code = "", Name = L.T("LangAuto") },
                new LangItem { Code = "en", Name = "English" },
                new LangItem { Code = "pl", Name = "Polski" },
            };
        }
    }

    // ------------------------------------------------------------------ config
    public class MonitorCfg
    {
        public int Connect { get; set; }      // 0 = leave this monitor alone
        public int Disconnect { get; set; }
    }

    public class AppConfig
    {
        public string UsbDevice { get; set; }       // "VID:PID", e.g. "046D:C08B"; empty = not chosen yet
        public string UsbDeviceName { get; set; }
        public bool AutoSwitch { get; set; }
        public bool StartMinimized { get; set; }
        public string ThisPcName { get; set; }      // empty = localised default
        public string OtherPcName { get; set; }
        public string Language { get; set; }        // "", "en", "pl"
        public List<MonitorCfg> Monitors { get; set; }

        public AppConfig()
        {
            UsbDevice = "";
            UsbDeviceName = "";
            AutoSwitch = true;
            StartMinimized = true;
            ThisPcName = "";
            OtherPcName = "";
            Language = "";
            Monitors = new List<MonitorCfg>();
        }

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KvmSwitch"); } }
        public static string FilePath { get { return Path.Combine(Dir, "config.json"); } }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var c = new JavaScriptSerializer().Deserialize<AppConfig>(File.ReadAllText(FilePath, Encoding.UTF8));
                    if (c != null)
                    {
                        if (c.Monitors == null) c.Monitors = new List<MonitorCfg>();
                        if (c.UsbDevice == null) c.UsbDevice = "";
                        if (c.Language == null) c.Language = "";
                        return c;
                    }
                }
            }
            catch (Exception ex) { Log.Write("Config read error: " + ex.Message); }
            return new AppConfig();
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(this), Encoding.UTF8);
        }

        public AppConfig Clone()
        {
            var js = new JavaScriptSerializer();
            return js.Deserialize<AppConfig>(js.Serialize(this));
        }

        public bool HasUsb { get { return Usb.Parse(UsbDevice) != null; } }

        public string UsbDisplayName
        {
            get { return string.IsNullOrEmpty(UsbDeviceName) ? UsbDevice : UsbDeviceName; }
        }

        public string ThisPc { get { return string.IsNullOrWhiteSpace(ThisPcName) ? L.T("DefaultThisPc") : ThisPcName; } }
        public string OtherPc { get { return string.IsNullOrWhiteSpace(OtherPcName) ? L.T("DefaultOtherPc") : OtherPcName; } }

        public MonitorCfg For(int index)
        {
            while (Monitors.Count <= index) Monitors.Add(new MonitorCfg());
            return Monitors[index];
        }
    }

    // ------------------------------------------------------------------ log
    static class Log
    {
        static readonly object Sync = new object();
        public static string FilePath { get { return Path.Combine(AppConfig.Dir, "kvm.log"); } }

        public static void Write(string msg)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(AppConfig.Dir);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        File.Copy(FilePath, FilePath + ".old", true);
                        File.Delete(FilePath);
                    }
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ DDC/CI
    public class MonitorInfo
    {
        public int Index;          // 0-based
        public string Description;
        public int Current;        // -1 = no DDC/CI answer
        public Rectangle Bounds;   // position on the desktop
    }

    // Big number shown on a monitor for a few seconds ("which one is 1 and which is 2").
    class IdentifyOverlay : Form
    {
        public static void ShowAll(List<MonitorInfo> mons)
        {
            foreach (var m in mons) new IdentifyOverlay(m).Show();
        }

        IdentifyOverlay(MonitorInfo m)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(0, 120, 215);
            Opacity = 0.92;
            var size = new Size(Math.Min(360, m.Bounds.Width / 2), Math.Min(300, m.Bounds.Height / 2));
            Bounds = new Rectangle(m.Bounds.Left + (m.Bounds.Width - size.Width) / 2, m.Bounds.Top + (m.Bounds.Height - size.Height) / 2, size.Width, size.Height);

            var num = new Label
            {
                Text = (m.Index + 1).ToString(), ForeColor = Color.White, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 110F, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            var info = new Label
            {
                Text = m.Description + "\n" + (m.Current < 0 ? L.T("NoDdc") : L.F("InputIs", Ddc.InputName(m.Current))),
                ForeColor = Color.White, Dock = DockStyle.Bottom, Height = 56,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 15F, GraphicsUnit.Pixel)
            };
            Controls.Add(num);
            Controls.Add(info);

            EventHandler close = delegate { Close(); };
            num.Click += close;
            info.Click += close;
            Click += close;
            var t = new System.Windows.Forms.Timer { Interval = 3000 };
            t.Tick += delegate { t.Stop(); t.Dispose(); Close(); };
            t.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }
    }

    static class Ddc
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
        }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
        delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data);

        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMon, out uint n);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMon, uint n, [Out] PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint cur, out uint max);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool SetVCPFeature(IntPtr h, byte code, uint value);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetCapabilitiesStringLength(IntPtr h, out uint len);
        [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Ansi)] static extern bool CapabilitiesRequestAndCapabilitiesReply(IntPtr h, StringBuilder s, uint len);

        const byte VcpInput = 0x60;
        static readonly object Sync = new object();      // serialises all DDC/CI traffic
        static readonly object CapsSync = new object();
        static readonly Dictionary<int, List<int>> capsCache = new Dictionary<int, List<int>>();
        public static readonly int[] DefaultInputs = { 15, 16, 17, 18 };

        public static string InputName(int v)
        {
            switch (v)
            {
                case 0: return L.T("NoChange");
                case 1: return "VGA1";
                case 2: return "VGA2";
                case 3: return "DVI1";
                case 4: return "DVI2";
                case 15: return "DisplayPort1";
                case 16: return "DisplayPort2";
                case 17: return "HDMI1";
                case 18: return "HDMI2";
                case 27: return "USB-C";
                default: return "0x" + v.ToString("X2");
            }
        }

        delegate void MonitorAction(int index, IntPtr handle, string description);

        // bounds (optional) receives the desktop rectangle of each physical monitor, in the same order as the indexes
        static void ForEach(MonitorAction action, List<Rectangle> bounds = null)
        {
            var hmons = new List<IntPtr>();
            var rects = new List<Rectangle>();
            MonitorEnumProc cb = delegate(IntPtr h, IntPtr dc, ref RECT r, IntPtr d)
            {
                hmons.Add(h);
                rects.Add(Rectangle.FromLTRB(r.l, r.t, r.r, r.b));
                return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            int i = 0;
            for (int k = 0; k < hmons.Count; k++)
            {
                uint n;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hmons[k], out n) || n == 0) continue;
                var arr = new PHYSICAL_MONITOR[n];
                if (!GetPhysicalMonitorsFromHMONITOR(hmons[k], n, arr)) continue;
                try
                {
                    foreach (var pm in arr)
                    {
                        if (bounds != null) bounds.Add(rects[k]);
                        action(i, pm.hPhysicalMonitor, pm.szPhysicalMonitorDescription);
                        i++;
                    }
                }
                finally { DestroyPhysicalMonitors(n, arr); }
            }
        }

        public static List<MonitorInfo> List()
        {
            var res = new List<MonitorInfo>();
            var bounds = new List<Rectangle>();
            lock (Sync)
            {
                ForEach(delegate(int i, IntPtr h, string d)
                {
                    uint cur, max;
                    int c = GetVCPFeatureAndVCPFeatureReply(h, VcpInput, IntPtr.Zero, out cur, out max) ? (int)(cur & 0xFF) : -1;
                    res.Add(new MonitorInfo { Index = i, Description = d, Current = c });
                }, bounds);
            }
            for (int k = 0; k < res.Count; k++) res[k].Bounds = bounds[k];
            return res;
        }

        public static bool SetInput(int index, int value)
        {
            bool ok = false;
            lock (Sync)
            {
                ForEach(delegate(int i, IntPtr h, string d) { if (i == index) ok = SetVCPFeature(h, VcpInput, (uint)value); });
            }
            return ok;
        }

        // values[i] = input for monitor i (0 = leave alone). Returns true when every requested monitor is done.
        public static bool SetInputs(IList<int> values, StringBuilder report)
        {
            bool all = true;
            var seen = new bool[values.Count];
            lock (Sync)
            {
                ForEach(delegate(int i, IntPtr h, string d)
                {
                    if (i >= values.Count || values[i] <= 0) return;
                    seen[i] = true;
                    uint cur, max;
                    if (GetVCPFeatureAndVCPFeatureReply(h, VcpInput, IntPtr.Zero, out cur, out max) && (int)(cur & 0xFF) == values[i])
                    {
                        report.AppendFormat(" mon{0}=ok(already)", i + 1);
                        return;
                    }
                    bool ok = SetVCPFeature(h, VcpInput, (uint)values[i]);
                    report.AppendFormat(" mon{0}={1}", i + 1, ok ? "ok" : "error " + Marshal.GetLastWin32Error());
                    if (!ok) all = false;
                });
            }
            for (int k = 0; k < values.Count; k++)
                if (values[k] > 0 && !seen[k]) { all = false; report.AppendFormat(" mon{0}=missing", k + 1); }
            return all;
        }

        // Inputs the monitor reports in its capabilities string (slow: ~1 s per monitor, so cached).
        public static List<int> SupportedInputs(int index)
        {
            lock (CapsSync)
            {
                List<int> cached;
                if (capsCache.TryGetValue(index, out cached)) return cached;
            }
            string caps = null;
            lock (Sync)
            {
                ForEach(delegate(int i, IntPtr h, string d)
                {
                    if (i != index) return;
                    uint len;
                    if (GetCapabilitiesStringLength(h, out len) && len > 0)
                    {
                        var sb = new StringBuilder((int)len);
                        if (CapabilitiesRequestAndCapabilitiesReply(h, sb, len)) caps = sb.ToString();
                    }
                });
            }
            var l = new List<int>();
            if (caps != null)
            {
                var m = Regex.Match(caps, @"\b60\(([0-9A-Fa-f ]+)\)");
                if (m.Success)
                    foreach (var t in m.Groups[1].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        l.Add(Convert.ToInt32(t, 16));
            }
            if (l.Count == 0) return new List<int>(DefaultInputs);
            lock (CapsSync) capsCache[index] = l;
            return l;
        }

        public static List<int> CachedInputs(int index)
        {
            lock (CapsSync)
            {
                List<int> cached;
                if (capsCache.TryGetValue(index, out cached)) return cached;
            }
            return new List<int>(DefaultInputs);
        }
    }

    // ------------------------------------------------------------------ USB
    class UsbDeviceEntry
    {
        public string Id;      // "046D:C08B"
        public string Name;
        public bool Present = true;
        public override string ToString() { return Present ? Name : L.F("NotConnected", Name); }
    }

    static class Usb
    {
        // Accepts "046D:C08B", "VID_046D&PID_C08B", "USB\VID_046D&PID_C08B&MI_00\..." ; returns "046D:C08B" or null.
        public static string Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var m = Regex.Match(s, @"(?:VID_)?([0-9A-Fa-f]{4})(?::|&PID_)([0-9A-Fa-f]{4})");
            return m.Success ? (m.Groups[1].Value + ":" + m.Groups[2].Value).ToUpperInvariant() : null;
        }

        // null = no device configured or query failed
        public static bool? IsPresent(string device)
        {
            var id = Parse(device);
            if (id == null) return null;
            var p = id.Split(':');
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB\\\\VID_" + p[0] + "&PID_" + p[1] + "%'"))
                using (var r = s.Get())
                    return r.Count > 0;
            }
            catch (Exception ex) { Log.Write("WMI: " + ex.Message); return null; }
        }

        // Name the device itself reports over USB (e.g. "G502 HERO Gaming Mouse"); null if unavailable.
        static string BusReportedName(ManagementObject o)
        {
            try
            {
                var inParams = o.GetMethodParameters("GetDeviceProperties");
                inParams["devicePropertyKeys"] = new[] { "DEVPKEY_Device_BusReportedDeviceDesc" };
                var outParams = o.InvokeMethod("GetDeviceProperties", inParams, null);
                var props = outParams["deviceProperties"] as ManagementBaseObject[];
                if (props != null)
                    foreach (var p in props)
                    {
                        var d = p["Data"] as string;
                        if (!string.IsNullOrWhiteSpace(d)) return d.Trim();
                    }
            }
            catch { }
            return null;
        }

        static readonly Regex TopLevelUsb = new Regex(@"^USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}\\", RegexOptions.IgnoreCase);

        // Top-level USB devices currently present (no per-interface entries), named by what the device reports.
        public static List<UsbDeviceEntry> ListDevices()
        {
            var map = new Dictionary<string, UsbDeviceEntry>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT DeviceID, PNPDeviceID, Name FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB\\\\VID%'"))
                using (var r = s.Get())
                {
                    foreach (ManagementObject o in r)
                    {
                        string pnp = o["PNPDeviceID"] as string;
                        if (pnp == null || !TopLevelUsb.IsMatch(pnp)) continue;
                        string id = Parse(pnp);
                        if (id == null || map.ContainsKey(id)) continue;
                        string name = BusReportedName(o) ?? (o["Name"] as string) ?? id;
                        map[id] = new UsbDeviceEntry { Id = id, Name = name };
                    }
                }
            }
            catch (Exception ex) { Log.Write("WMI: " + ex.Message); }

            var res = new List<UsbDeviceEntry>(map.Values);
            res.Sort(delegate(UsbDeviceEntry a, UsbDeviceEntry b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return res;
        }
    }

    // ------------------------------------------------------------------ autostart
    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "KvmSwitch";

        public static bool Enabled
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(ValueName) != null;
            }
        }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue(ValueName, false);
            }
        }
    }

    // ------------------------------------------------------------------ device notifications
    class DeviceWatcher : NativeWindow
    {
        const int WM_DEVICECHANGE = 0x0219;
        public event EventHandler Changed;
        public DeviceWatcher() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DEVICECHANGE && Changed != null) Changed(this, EventArgs.Empty);
            base.WndProc(ref m);
        }
    }

    // ------------------------------------------------------------------ tray app
    class TrayApp : ApplicationContext
    {
        public AppConfig Config;
        public Icon AppIcon;
        readonly Icon iconHere, iconAway;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly DeviceWatcher watcher;
        readonly Control invoker;
        readonly System.Windows.Forms.Timer debounce, poll;
        bool usbPresent;
        int generation;
        SettingsForm form;

        public TrayApp(bool showSettings)
        {
            bool firstRun = !File.Exists(AppConfig.FilePath);
            Config = AppConfig.Load();
            if (firstRun) { try { Config.Save(); } catch { } }
            L.Lang = L.Resolve(Config.Language);

            iconHere = MakeIcon(Color.FromArgb(0, 120, 215));
            iconAway = MakeIcon(Color.FromArgb(230, 140, 0));
            AppIcon = iconHere;

            invoker = new Control();
            var forceHandle = invoker.Handle;

            menu = new ContextMenuStrip();
            menu.Opening += MenuOpening;

            tray = new NotifyIcon { Icon = iconHere, Text = "KVM Switch", ContextMenuStrip = menu, Visible = true };
            tray.MouseDoubleClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowSettings(); };

            debounce = new System.Windows.Forms.Timer { Interval = 400 };
            debounce.Tick += delegate { debounce.Stop(); CheckUsb(); };
            poll = new System.Windows.Forms.Timer { Interval = 3000 };
            poll.Tick += delegate { CheckUsb(); };
            poll.Start();

            watcher = new DeviceWatcher();
            watcher.Changed += delegate { debounce.Stop(); debounce.Start(); };

            var p = Usb.IsPresent(Config.UsbDevice);
            usbPresent = p.HasValue && p.Value;
            UpdateTray();
            Log.Write("Start. USB " + (Config.HasUsb ? Config.UsbDisplayName + " (" + Config.UsbDevice + ")" + (usbPresent ? " connected" : " not connected") : "not selected") + ", auto=" + Config.AutoSwitch);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try { foreach (var m in Ddc.List()) Ddc.SupportedInputs(m.Index); } catch { }
            });

            if (showSettings || firstRun || !Config.HasUsb) ShowSettings();
        }

        public void InvokeShowSettings()
        {
            invoker.BeginInvoke(new MethodInvoker(ShowSettings));
        }

        static Icon MakeIcon(Color screen)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var dark = new SolidBrush(Color.FromArgb(45, 45, 48)))
                    using (var scr = new SolidBrush(screen))
                    {
                        g.FillRectangle(dark, 1, 3, 30, 21);
                        g.FillRectangle(scr, 3, 5, 26, 17);
                        g.FillRectangle(dark, 13, 24, 6, 4);
                        g.FillRectangle(dark, 7, 27, 18, 3);
                    }
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        string WhereIsUsb { get { return usbPresent ? Config.ThisPc : Config.OtherPc; } }

        void UpdateTray()
        {
            tray.Icon = usbPresent || !Config.HasUsb ? iconHere : iconAway;
            string t = Config.HasUsb ? L.F("TrayText", WhereIsUsb) : L.T("TrayNoUsb");
            if (!Config.AutoSwitch) t += L.T("AutoOff");
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
        }

        void CheckUsb()
        {
            var p = Usb.IsPresent(Config.UsbDevice);
            if (!p.HasValue || p.Value == usbPresent) return;
            usbPresent = p.Value;
            UpdateTray();
            Log.Write("USB " + (usbPresent ? "connected" : "disconnected"));
            if (Config.AutoSwitch) SwitchAll(usbPresent, "auto");
        }

        public void SwitchAll(bool toThisPc, string reason)
        {
            var values = new List<int>();
            foreach (var m in Config.Monitors) values.Add(toThisPc ? m.Connect : m.Disconnect);
            int gen = Interlocked.Increment(ref generation);
            Log.Write(reason + ": all monitors -> " + (toThisPc ? Config.ThisPc : Config.OtherPc));
            ThreadPool.QueueUserWorkItem(delegate
            {
                for (int attempt = 1; attempt <= 10; attempt++)
                {
                    if (Thread.VolatileRead(ref generation) != gen) return;   // superseded by a newer switch
                    var sb = new StringBuilder();
                    bool ok;
                    try { ok = Ddc.SetInputs(values, sb); }
                    catch (Exception ex) { ok = false; sb.Append(" exception: " + ex.Message); }
                    Log.Write("  attempt " + attempt + ":" + sb);
                    if (ok) return;
                    Thread.Sleep(1000);
                }
                Log.Write("  WARNING: not all monitors were switched");
            });
        }

        void SetOne(int index, int value)
        {
            Interlocked.Increment(ref generation);
            Log.Write("menu: monitor " + (index + 1) + " -> " + Ddc.InputName(value));
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try { ok = Ddc.SetInput(index, value); } catch { }
                if (!ok) Log.Write("  error switching monitor " + (index + 1));
            });
        }

        public void SetLanguage(string code)
        {
            Config.Language = code;
            try { Config.Save(); } catch { }
            L.Lang = L.Resolve(code);
            Log.Write("language=" + (code == "" ? "auto" : code) + " -> " + L.Lang);
            UpdateTray();
            if (form != null && !form.IsDisposed)   // rebuild the open settings window in the new language
            {
                form.Close();
                ShowSettings();
            }
        }

        void MenuOpening(object sender, CancelEventArgs e)
        {
            menu.Items.Clear();
            List<MonitorInfo> mons;
            try { mons = Ddc.List(); } catch { mons = new List<MonitorInfo>(); }

            menu.Items.Add(new ToolStripMenuItem(Config.HasUsb ? L.F("MenuHeader", WhereIsUsb) : L.T("MenuHeaderNoUsb")) { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(L.F("AllTo", Config.ThisPc), null, delegate { SwitchAll(true, "menu"); }));
            menu.Items.Add(new ToolStripMenuItem(L.F("AllTo", Config.OtherPc), null, delegate { SwitchAll(false, "menu"); }));
            menu.Items.Add(new ToolStripSeparator());

            if (mons.Count == 0) menu.Items.Add(new ToolStripMenuItem(L.T("NoMonitors")) { Enabled = false });
            foreach (var m in mons)
            {
                var mon = m;
                string cur = mon.Current < 0 ? L.T("NoDdc") : Ddc.InputName(mon.Current);
                var sub = new ToolStripMenuItem(string.Format("{0} {1}: {2}  [{3}]", L.T("ColMonitor"), mon.Index + 1, mon.Description, cur));
                MonitorCfg mc = mon.Index < Config.Monitors.Count ? Config.Monitors[mon.Index] : null;
                foreach (int v in Ddc.CachedInputs(mon.Index))
                {
                    int val = v;
                    string label = Ddc.InputName(val);
                    if (mc != null && mc.Connect == val) label += "   (" + Config.ThisPc + ")";
                    else if (mc != null && mc.Disconnect == val) label += "   (" + Config.OtherPc + ")";
                    var it = new ToolStripMenuItem(label, null, delegate { SetOne(mon.Index, val); });
                    it.Checked = val == mon.Current;
                    sub.DropDownItems.Add(it);
                }
                menu.Items.Add(sub);
            }

            if (mons.Count > 0)
                menu.Items.Add(new ToolStripMenuItem(L.T("Identify"), null, delegate { IdentifyOverlay.ShowAll(mons); }));

            menu.Items.Add(new ToolStripSeparator());
            var auto = new ToolStripMenuItem(L.T("AutoMenu")) { Checked = Config.AutoSwitch };
            auto.Click += delegate
            {
                Config.AutoSwitch = !Config.AutoSwitch;
                try { Config.Save(); } catch { }
                Log.Write("auto=" + Config.AutoSwitch);
                UpdateTray();
            };
            menu.Items.Add(auto);
            menu.Items.Add(new ToolStripMenuItem(L.T("SettingsMenu"), null, delegate { ShowSettings(); }));

            var lang = new ToolStripMenuItem(L.T("LanguageMenu"));
            foreach (var li in LangItem.All())
            {
                var code = li.Code;
                var it = new ToolStripMenuItem(li.Name, null, delegate { SetLanguage(code); });
                it.Checked = (Config.Language ?? "") == code;
                lang.DropDownItems.Add(it);
            }
            menu.Items.Add(lang);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(L.T("Exit"), null, delegate { ExitApp(); }));
            e.Cancel = false;
        }

        public void ShowSettings()
        {
            if (form != null && !form.IsDisposed)
            {
                if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                form.Activate();
                return;
            }
            form = new SettingsForm(this);
            var f = form;
            f.FormClosed += delegate { if (form == f) form = null; };
            f.Show();
            f.Activate();
        }

        public void ApplyConfig(AppConfig c)
        {
            Config = c;
            Config.Save();
            L.Lang = L.Resolve(Config.Language);
            var p = Usb.IsPresent(Config.UsbDevice);
            if (p.HasValue) usbPresent = p.Value;
            UpdateTray();
            Log.Write("Settings saved. USB " + Config.UsbDisplayName + " (" + Config.UsbDevice + "), auto=" + Config.AutoSwitch + ", language=" + L.Lang);
        }

        public bool? UsbPresentNow(string device) { return Usb.IsPresent(device); }

        public void ExitApp()
        {
            Log.Write("Exit.");
            if (form != null && !form.IsDisposed) form.Close();
            poll.Stop();
            tray.Visible = false;
            tray.Dispose();
            watcher.DestroyHandle();
            ExitThread();
        }
    }

    // ------------------------------------------------------------------ settings window
    class InputItem
    {
        public int Value;
        public InputItem(int v) { Value = v; }
        public override string ToString() { return Ddc.InputName(Value); }
    }

    class SettingsForm : Form
    {
        readonly TrayApp app;
        readonly AppConfig cfg;
        // filled in the background (first query of monitor capabilities takes a few seconds)
        List<MonitorInfo> mons = new List<MonitorInfo>();
        readonly Dictionary<int, List<int>> inputs = new Dictionary<int, List<int>>();
        List<UsbDeviceEntry> usbDevices = new List<UsbDeviceEntry>();
        Label loading;
        ComboBox usbCombo, langCombo;
        Label usbState;
        readonly ToolTip tips = new ToolTip();
        int hoverIndex = -1;
        TextBox thisName, otherName;
        CheckBox chkAuto, chkStartup, chkMinimized;
        readonly List<ComboBox> connectCombos = new List<ComboBox>();
        readonly List<ComboBox> disconnectCombos = new List<ComboBox>();
        readonly List<Label> nowLabels = new List<Label>();

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            cfg = app.Config.Clone();

            Text = L.T("SettingsTitle");
            Icon = app.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;   // layout is scaled by hand in FinishLoading (built after the form is shown)
            Font = new Font("Segoe UI", 9F);

            BuildMenu();
            loading = new Label
            {
                Text = L.T("Loading"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 12F), ForeColor = Color.DimGray, UseWaitCursor = true
            };
            Controls.Add(loading);
            loading.BringToFront();
            float f = DpiFactor();
            ClientSize = new Size((int)(560 * f), (int)(420 * f));

            Shown += delegate { StartLoading(); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Close(); };   // minimise = back to tray
        }

        float DpiFactor()
        {
            using (var g = CreateGraphics()) return g.DpiX / 96F;
        }

        void StartLoading()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<MonitorInfo> m;
                try { m = Ddc.List(); } catch { m = new List<MonitorInfo>(); }
                var inp = new Dictionary<int, List<int>>();
                foreach (var mi in m)
                {
                    try { inp[mi.Index] = Ddc.SupportedInputs(mi.Index); } catch { inp[mi.Index] = new List<int>(Ddc.DefaultInputs); }
                }
                var usb = Usb.ListDevices();
                try
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        mons = m;
                        foreach (var kv in inp) inputs[kv.Key] = kv.Value;
                        usbDevices = usb;
                        FinishLoading();
                    }));
                }
                catch (InvalidOperationException) { }   // window closed while loading
            });
        }

        void FinishLoading()
        {
            if (IsDisposed) return;
            var center = new Point(Left + Width / 2, Top + Height / 2);
            SuspendLayout();
            var body = BuildBody();
            float f = DpiFactor();
            body.Scale(new SizeF(f, f));
            body.Location = new Point(0, MainMenuStrip.Bottom);
            Controls.Remove(loading);
            loading.Dispose();
            Controls.Add(body);
            ClientSize = new Size(body.Width, body.Bottom);
            ResumeLayout();
            Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            LoadValues();
        }

        void BuildMenu()
        {
            var ms = new MenuStrip();
            var file = new ToolStripMenuItem(L.T("MFile"));
            file.DropDownItems.Add(new ToolStripMenuItem(L.T("MSave"), null, delegate { Save(); }, Keys.Control | Keys.S));
            file.DropDownItems.Add(new ToolStripMenuItem(L.T("MHide"), null, delegate { Close(); }));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(new ToolStripMenuItem(L.T("MExit"), null, delegate { app.ExitApp(); }));

            var sw = new ToolStripMenuItem(L.T("MSwitch"));
            sw.DropDownItems.Add(new ToolStripMenuItem(L.F("AllTo", app.Config.ThisPc), null, delegate { app.SwitchAll(true, "menu"); }));
            sw.DropDownItems.Add(new ToolStripMenuItem(L.F("AllTo", app.Config.OtherPc), null, delegate { app.SwitchAll(false, "menu"); }));

            var help = new ToolStripMenuItem(L.T("MHelp"));
            help.DropDownItems.Add(new ToolStripMenuItem(L.T("MOpenFolder"), null, delegate
            {
                Directory.CreateDirectory(AppConfig.Dir);
                Process.Start("explorer.exe", "\"" + AppConfig.Dir + "\"");
            }));
            help.DropDownItems.Add(new ToolStripMenuItem(L.T("MAbout"), null, delegate
            {
                MessageBox.Show(this, L.F("AboutText", L.Version, AppConfig.FilePath),
                    L.T("MAbout"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }));

            ms.Items.Add(file);
            ms.Items.Add(sw);
            ms.Items.Add(help);
            MainMenuStrip = ms;
            Controls.Add(ms);
        }

        static Label MakeLabel(string text, int x, int y, int w = 0)
        {
            var l = new Label { Text = text, Location = new Point(x, y), AutoSize = w == 0 };
            if (w > 0) { l.Size = new Size(w, 20); l.AutoEllipsis = true; }
            return l;
        }

        // Builds the settings layout at 96 DPI inside a panel; the caller scales it.
        Panel BuildBody()
        {
            const int W = 560;
            int y = 8;
            var body = new Panel();

            // USB device
            var gUsb = new GroupBox { Text = L.T("GUsb"), Location = new Point(12, y), Size = new Size(W - 24, 84) };
            usbCombo = new ComboBox { Location = new Point(12, 24), Width = 400, DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed };
            usbCombo.DrawItem += UsbComboDrawItem;
            usbCombo.DropDownClosed += delegate { tips.Hide(usbCombo); hoverIndex = -1; };
            usbCombo.SelectedIndexChanged += delegate { UpdateUsbState(); };
            var refresh = new Button { Text = L.T("Refresh"), Location = new Point(420, 23), Width = 92 };
            refresh.Click += delegate { FillUsb(SelectedUsb()); };
            usbState = MakeLabel("", 12, 56);
            gUsb.Controls.AddRange(new Control[] { usbCombo, refresh, usbState });
            body.Controls.Add(gUsb);
            y += 94;

            // Monitors
            int rows = Math.Max(mons.Count, 1);
            var gMon = new GroupBox { Text = L.T("GMonitors"), Location = new Point(12, y), Size = new Size(W - 24, 52 + 30 * rows + 36) };
            var ident = new Button { Text = L.T("Identify"), Location = new Point(12, 48 + 30 * rows), Width = 150 };
            ident.Click += delegate { IdentifyOverlay.ShowAll(mons); };
            gMon.Controls.Add(ident);
            gMon.Controls.Add(MakeLabel(L.T("ColMonitor"), 12, 22));
            gMon.Controls.Add(MakeLabel(cfg.ThisPc, 250, 22, 110));
            gMon.Controls.Add(MakeLabel(cfg.OtherPc, 370, 22, 100));
            gMon.Controls.Add(MakeLabel(L.T("ColNow"), 480, 22));
            if (mons.Count == 0) gMon.Controls.Add(MakeLabel(L.T("NoMonitorsFound"), 12, 46));
            foreach (var m in mons)
            {
                int ry = 44 + 30 * m.Index;
                gMon.Controls.Add(MakeLabel((m.Index + 1) + ": " + m.Description, 12, ry + 3, 230));
                var cc = new ComboBox { Location = new Point(250, ry), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
                var dc = new ComboBox { Location = new Point(370, ry), Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
                var now = MakeLabel(m.Current < 0 ? L.T("NoDdc") : Ddc.InputName(m.Current), 480, ry + 3, 50);
                gMon.Controls.AddRange(new Control[] { cc, dc });
                gMon.Controls.Add(now);
                connectCombos.Add(cc);
                disconnectCombos.Add(dc);
                nowLabels.Add(now);
            }
            body.Controls.Add(gMon);
            y += gMon.Height + 10;

            // Names
            var gNames = new GroupBox { Text = L.T("GNames"), Location = new Point(12, y), Size = new Size(W - 24, 60) };
            gNames.Controls.Add(MakeLabel(L.T("ThisPcLabel"), 12, 27));
            thisName = new TextBox { Location = new Point(110, 24), Width = 140 };
            gNames.Controls.Add(MakeLabel(L.T("OtherPcLabel"), 270, 27));
            otherName = new TextBox { Location = new Point(380, 24), Width = 132 };
            gNames.Controls.AddRange(new Control[] { thisName, otherName });
            body.Controls.Add(gNames);
            y += 70;

            // Options
            var gOpt = new GroupBox { Text = L.T("GOptions"), Location = new Point(12, y), Size = new Size(W - 24, 130) };
            chkAuto = new CheckBox { Text = L.T("ChkAuto"), Location = new Point(12, 22), AutoSize = true };
            chkStartup = new CheckBox { Text = L.T("ChkStartup"), Location = new Point(12, 46), AutoSize = true };
            chkMinimized = new CheckBox { Text = L.T("ChkMinimized"), Location = new Point(12, 70), AutoSize = true };
            var langLabel = MakeLabel(L.T("LanguageLabel"), 12, 99);
            langCombo = new ComboBox { Location = new Point(110, 96), Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
            gOpt.Controls.AddRange(new Control[] { chkAuto, chkStartup, chkMinimized, langLabel, langCombo });
            body.Controls.Add(gOpt);
            y += 140;

            var save = new Button { Text = L.T("Save"), Location = new Point(W - 12 - 92 - 8 - 92, y), Width = 92 };
            var cancel = new Button { Text = L.T("Cancel"), Location = new Point(W - 12 - 92, y), Width = 92 };
            save.Click += delegate { Save(); };
            cancel.Click += delegate { Close(); };
            body.Controls.AddRange(new Control[] { save, cancel });
            AcceptButton = save;
            CancelButton = cancel;

            body.Size = new Size(W, y + 40);
            return body;
        }

        UsbDeviceEntry SelectedUsb() { return usbCombo.SelectedItem as UsbDeviceEntry; }

        // keep = entry to keep selected (also shown when the device is not plugged in right now)
        void FillUsb(UsbDeviceEntry keep, List<UsbDeviceEntry> devices = null)
        {
            Cursor.Current = Cursors.WaitCursor;
            usbCombo.Items.Clear();
            int sel = -1;
            foreach (var d in devices ?? Usb.ListDevices())
            {
                usbCombo.Items.Add(d);
                if (keep != null && d.Id == keep.Id) sel = usbCombo.Items.Count - 1;
            }
            if (sel < 0 && keep != null)
            {
                usbCombo.Items.Insert(0, new UsbDeviceEntry { Id = keep.Id, Name = keep.Name, Present = false });
                sel = 0;
            }
            usbCombo.SelectedIndex = sel;
            UpdateUsbState();
        }

        void UsbComboDrawItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0) return;
            var d = (UsbDeviceEntry)usbCombo.Items[e.Index];
            TextRenderer.DrawText(e.Graphics, d.ToString(), e.Font, e.Bounds, e.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
            // tooltip with the USB ID for the item under the mouse in the open list
            if (usbCombo.DroppedDown && (e.State & DrawItemState.Selected) != 0 && hoverIndex != e.Index)
            {
                hoverIndex = e.Index;
                tips.Show("USB ID: " + d.Id, usbCombo, e.Bounds.Right + 8, usbCombo.Height + e.Bounds.Top, 4000);
            }
        }

        void UpdateUsbState()
        {
            var d = SelectedUsb();
            if (d == null)
            {
                usbState.Text = L.T("SelectDevice");
                usbState.ForeColor = Color.Firebrick;
                tips.SetToolTip(usbCombo, null);
                tips.SetToolTip(usbState, null);
                return;
            }
            var p = app.UsbPresentNow(d.Id);
            usbState.Text = L.F(p == true ? "UsbHere" : "UsbAway", d.Name);
            usbState.ForeColor = p == true ? Color.ForestGreen : Color.DarkOrange;
            tips.SetToolTip(usbCombo, "USB ID: " + d.Id);
            tips.SetToolTip(usbState, "USB ID: " + d.Id);
        }

        static void FillInputs(ComboBox cb, List<int> inputs, int selected)
        {
            cb.Items.Clear();
            var all = new List<int> { 0 };
            all.AddRange(inputs);
            if (selected > 0 && !all.Contains(selected)) all.Add(selected);
            foreach (var v in all)
            {
                cb.Items.Add(new InputItem(v));
                if (v == selected) cb.SelectedIndex = cb.Items.Count - 1;
            }
            if (cb.SelectedIndex < 0) cb.SelectedIndex = 0;
        }

        void LoadValues()
        {
            FillUsb(cfg.HasUsb ? new UsbDeviceEntry { Id = Usb.Parse(cfg.UsbDevice), Name = cfg.UsbDisplayName } : null, usbDevices);
            for (int i = 0; i < mons.Count; i++)
            {
                List<int> list;
                if (!inputs.TryGetValue(mons[i].Index, out list)) list = new List<int>(Ddc.DefaultInputs);
                var mc = cfg.For(mons[i].Index);
                FillInputs(connectCombos[i], list, mc.Connect);
                FillInputs(disconnectCombos[i], list, mc.Disconnect);
            }
            thisName.Text = cfg.ThisPc;
            otherName.Text = cfg.OtherPc;
            chkAuto.Checked = cfg.AutoSwitch;
            chkStartup.Checked = Startup.Enabled;
            chkMinimized.Checked = cfg.StartMinimized;
            foreach (var li in LangItem.All())
            {
                langCombo.Items.Add(li);
                if (li.Code == (cfg.Language ?? "")) langCombo.SelectedIndex = langCombo.Items.Count - 1;
            }
            if (langCombo.SelectedIndex < 0) langCombo.SelectedIndex = 0;
        }

        void Save()
        {
            if (usbCombo == null) return;   // still loading
            var usb = SelectedUsb();
            if (usb == null)
            {
                MessageBox.Show(this, L.T("SelectUsb"), "KVM Switch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            cfg.UsbDevice = usb.Id;
            cfg.UsbDeviceName = usb.Name;
            for (int i = 0; i < mons.Count; i++)
            {
                var mc = cfg.For(mons[i].Index);
                mc.Connect = ((InputItem)connectCombos[i].SelectedItem).Value;
                mc.Disconnect = ((InputItem)disconnectCombos[i].SelectedItem).Value;
            }
            // a name equal to the localised default is stored as empty, so it follows later language changes
            string tn = thisName.Text.Trim(), on = otherName.Text.Trim();
            cfg.ThisPcName = tn == L.T("DefaultThisPc") ? "" : tn;
            cfg.OtherPcName = on == L.T("DefaultOtherPc") ? "" : on;
            cfg.AutoSwitch = chkAuto.Checked;
            cfg.StartMinimized = chkMinimized.Checked;
            var lang = langCombo.SelectedItem as LangItem;
            cfg.Language = lang != null ? lang.Code : "";
            try
            {
                Startup.Set(chkStartup.Checked);
                app.ApplyConfig(cfg);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.F("SaveFailed", ex.Message), "KVM Switch", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Close();
        }
    }

    // ------------------------------------------------------------------ entry point
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "Local\\KvmSwitchApp_SingleInstance", out created))
            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\KvmSwitchApp_Show"))
            {
                if (!created) { showEvent.Set(); return; }   // already running: bring its window up

                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool show = !AppConfig.Load().StartMinimized || Array.IndexOf(args, "--show") >= 0;
                var app = new TrayApp(show);

                var t = new Thread(delegate() { while (showEvent.WaitOne()) app.InvokeShowSettings(); });
                t.IsBackground = true;
                t.Start();

                Application.Run(app);
                GC.KeepAlive(mutex);
            }
        }
    }
}
