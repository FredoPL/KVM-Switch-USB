# KVM Switch

A small Windows tray app that turns a cheap **USB sharing switch** into a software **KVM**.
When a chosen USB device (for example your mouse) disappears from this computer, the app switches
your monitors to the other computer's input over **DDC/CI**. When the device comes back, it switches them back.

- One file, no installer and no dependencies: it uses the .NET Framework 4.x that ships with Windows 10/11
- Supports several monitors, each with its own input for each computer
- Reads the list of available inputs from the monitor itself
- Tray menu for manual switching of all monitors or a single one
- "Identify monitors" shows a big number on each screen
- Can start with Windows
- English and Polish interface (follows the Windows language, can be changed in the app)

## Requirements

- Windows 10 or 11
- Monitors with **DDC/CI enabled** in their on-screen menu (on many monitors it is off by default)
- A USB switch that moves your keyboard and mouse between computers (tested with the UGREEN CM662)
- The app only needs to run on **one** computer. It switches the monitors to the other computer when the
  USB device leaves, and back to itself when the device returns. The other computer needs nothing installed.

## Getting started

1. Download `KvmSwitch.exe` from [Releases](../../releases) or build it yourself (see below).
2. Run it. On first start the settings window opens.
3. **USB device:** pick a device that sits behind the USB switch, for example your mouse.
4. **Monitors:** for each monitor, choose the input that shows *this* computer and the input that shows the *other* one.
   Use **Identify monitors** if you are not sure which is which.
   `(no change)` leaves a monitor alone.
5. Save. Press the button on your USB switch: the monitors should follow.

Settings are stored in `%APPDATA%\KvmSwitch\config.json`, and the log in `%APPDATA%\KvmSwitch\kvm.log`.

## Building

No SDK is needed. The C# compiler that comes with .NET Framework is enough:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This produces `KvmSwitch.exe` next to the script.

## Diagnostic scripts

| Script | What it does |
|---|---|
| `ddc-check.ps1` | Read-only: lists monitors, their current input and the inputs they report (DDC/CI capabilities). |
| `ddc-switch-test.ps1` | Switches one monitor to another input, waits, then switches it back. |
| `usb-diff.ps1` | Shows which devices disappear or appear when you press the USB switch button. |
| `kvm-watch.ps1` | Minimal console-only version of the app. Copy `kvm-config.example.json` to `kvm-config.json` and fill it in. |

The diagnostic scripts print their messages in Polish.

Common DDC/CI input values: `15` DisplayPort 1, `16` DisplayPort 2, `17` HDMI 1, `18` HDMI 2, `27` USB-C.
Some monitors use non-standard values. `ddc-check.ps1` shows what yours reports.

## Limitations

- Monitors connected through some docks, KVMs or adapters do not pass DDC/CI.
- Some monitors stop answering DDC/CI while they show another input, so the app cannot switch them *back*.
  With such a monitor, also run the app on the other computer (if it is a Windows PC), so each computer
  can switch the monitors to itself.

## Acknowledgements

The idea comes from [display-switch](https://github.com/haimgel/display-switch) by Haim Gelfenbeyn
and [usb-monitor-switch](https://github.com/Mads80/usb-monitor-switch). This project is a separate
implementation and does not contain their code.

## License

[MIT](LICENSE). The software comes **without any warranty**. Changing monitor settings over DDC/CI is done at your own risk.

This is a personal project shared as-is. **No support is provided**, and issues or pull requests may not get a response.
