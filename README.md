<div align="center">

<img src="src/TinyDeck/Assets/TinyDeck.ico" width="72" alt="">

# TinyDeck

**Bluetooth battery and music controls, right in the Windows taskbar.**

[![Latest release](https://img.shields.io/github/v/release/vitorbizarra/tiny-deck?label=release)](https://github.com/vitorbizarra/tiny-deck/releases/latest)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

**English** · [Português](README.pt-BR.md)

<br>

<img src="docs/images/taskbar.gif" alt="TinyDeck in the taskbar: Bluetooth battery, album cover, song title and controls">

<br><br>

[**Download for Windows**](https://github.com/vitorbizarra/tiny-deck/releases/latest/download/TinyDeck-win-Setup.exe)

</div>

---

## Features

<table>
<tr>
<td width="50%" valign="top">

**In the taskbar**

- Battery level of each connected Bluetooth device
- Album cover, song title and artist
- Previous / play-pause / next
- Long titles scroll in a loop

**In the panel** (click the widget)

- Every Bluetooth device with its battery
- The song that is playing, with a seek bar
- Pin which app shows in the taskbar when more than one is playing

</td>
<td width="50%" align="center">
<img src="docs/images/popup.png" alt="TinyDeck panel with Bluetooth devices and the song that is playing" width="340">
</td>
</tr>
<tr>
<td width="50%" align="center">
<img src="docs/images/config.png" alt="TinyDeck settings" width="300">
</td>
<td width="50%" valign="top">

**Settings** (gear icon in the panel)

- Language: English, Portuguese or the same as Windows
- Choose what shows in the taskbar
- Widget size: small, medium, large or custom
- Position: next to the notification area or at the left
- Panel theme: Windows, dark or light
- Accent color
- Start with Windows
- Automatic updates

</td>
</tr>
</table>

## Install

1. Download [`TinyDeck-win-Setup.exe`](https://github.com/vitorbizarra/tiny-deck/releases/latest/download/TinyDeck-win-Setup.exe) and run it.
2. Windows SmartScreen may say *"Windows protected your PC"*, because the installer
   is not signed. Click **More info → Run anyway**.

It installs per user in `%LocalAppData%\TinyDeck`, without administrator rights, and
starts with Windows. Updates download in the background and are applied on the next
start, or right away from the widget's right-click menu.

To uninstall: **Settings → Apps → TinyDeck**.

### Troubleshooting

- **The widget doesn't show up correctly in the taskbar:** turn on
  **Draw on top of the taskbar** in the settings, which draws it on top of the taskbar
  instead of inside it.
- **A device shows "—":** it doesn't report its battery level to Windows.
- **Log:** `%LOCALAPPDATA%\TinyDeck\tinydeck.log`

## Known limitations

- Taskbar embedding **is not an official API** and may break with Windows updates.
- Vertical taskbars (Windows 10) are not supported yet: the widget stays hidden.
- On Windows 11, the left position may cover the Windows Widgets button.

## Development

Requires Windows 10 1809+ or Windows 11 (x64) and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/TinyDeck              # embedded in the taskbar
dotnet run --project src/TinyDeck -- --overlay # drawn on top of the taskbar
```

### How it works

| Part | File | API |
|---|---|---|
| Taskbar embedding | `Taskbar/TaskbarHost.cs` | Win32 `SetParent` into `Shell_TrayWnd` |
| Music | `Services/MediaService.cs` | `GlobalSystemMediaTransportControlsSessionManager` |
| Bluetooth + battery | `Services/BluetoothService.cs` | `DeviceInformation` + PnP battery property, GATT as fallback |
| UI | `Views/` | WPF |

On **Windows 10** the taskbar's app list (`MSTaskSwWClass`) is shrunk to make room
and given back on exit. On **Windows 11** the icons can't be pushed, so the widget
takes the free space next to the notification area.

### Releasing

Pushing a `v*.*.*` tag runs `.github/workflows/release.yml`, which builds a
self-contained app, packages it with [Velopack](https://velopack.io) and publishes
the installer, the portable version and the update packages. The app version comes
from the tag.

```powershell
git tag v0.4.0
git push origin v0.4.0
```

The `Velopack` package version in the `.csproj` and the `vpk` version in the
workflow must match.
