# TinyDeck

**English** · [Português](README.pt-BR.md)

A widget that lives inside the Windows taskbar (10 and 11), built with C#/WPF. It shows:

- connected Bluetooth devices and the battery level of each one;
- the song that is playing, with previous / play-pause / next controls.

![TinyDeck widget in the taskbar: mouse and keyboard battery, album cover, song title and controls](docs/images/taskbar.png)

Clicking the widget opens a panel with the details right above the taskbar:

![TinyDeck panel with Bluetooth devices and the song that is playing](docs/images/popup.png)

Right-clicking the widget shows the version, the option to start with Windows and **Exit**.

The interface is currently in Portuguese.

## Install

Download `TinyDeck-win-Setup.exe` from the [latest release](https://github.com/vitorbizarra/tiny-deck/releases/latest)
and run it. It installs per user (in `%LocalAppData%\TinyDeck`), does not ask for
administrator rights and adds a Start menu shortcut. TinyDeck then starts with
Windows; you can turn that off from the widget's right-click menu.

Updates download automatically in the background. When one is ready, the widget
menu shows an option to update and restart; if you don't click it, the update is
installed the next time TinyDeck starts.

The installer is not digitally signed, so Windows SmartScreen may show
"Windows protected your PC". Click **More info → Run anyway**.

To uninstall: Settings → Apps → TinyDeck.

## Requirements

- Windows 10 1809+ or Windows 11, x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download) to build

## Run from source

```powershell
dotnet run --project src/TinyDeck
```

If the widget doesn't show up correctly inside the taskbar, try the alternative
mode, which draws the widget on top of the taskbar instead of inside it:

```powershell
dotnet run --project src/TinyDeck -- --overlay
```

Log: `%LOCALAPPDATA%\TinyDeck\tinydeck.log`.

## Release a version

The `.github/workflows/release.yml` workflow runs when a `v*.*.*` tag is pushed:

```powershell
git tag v0.2.0
git push origin v0.2.0
```

It builds the app (self-contained, no .NET install needed), packages it with
[Velopack](https://velopack.io) and publishes the release with `TinyDeck-win-Setup.exe`,
the portable version and the update packages. The app version comes from the tag.

The `Velopack` package version in the `.csproj` and the `vpk` version in the
workflow must match.

## How it works

| Part | File | API |
|---|---|---|
| Taskbar embedding | `Taskbar/TaskbarHost.cs` | Win32: `SetParent` into `Shell_TrayWnd` |
| Music | `Services/MediaService.cs` | `GlobalSystemMediaTransportControlsSessionManager` |
| Bluetooth + battery | `Services/BluetoothService.cs` | `DeviceInformation` + the PnP battery property, with GATT as a fallback |
| UI | `Views/` | WPF |

**Windows 10:** the taskbar's app list (`MSTaskSwWClass`) is shrunk to make room,
and the widget sits to the left of the notification area. The space is given back on exit.

**Windows 11:** the taskbar doesn't allow pushing the icons, so the widget takes the
free space to the left of the notification area.

## Known limitations

- Taskbar embedding **is not an official API** and may break with Windows updates.
- Vertical taskbars (Win10) are not supported yet: the widget stays hidden.
- Some Bluetooth devices don't report their battery to Windows and show "—".
- The popup always uses the dark theme.
