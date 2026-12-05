# AutoDialer

A lightweight Windows system-tray app that **automatically connects your dial-up / PPPoE (broadband) connection** when Windows starts, and **reconnects it whenever the connection drops** or gets stuck with no internet.

No installation, no admin rights, no extra runtime: it runs on the .NET Framework 4.x that ships with Windows 10/11.

## Features

- Starts automatically with Windows (per-user, via the `Run` registry key, so no admin rights needed)
- Watches the connection and redials immediately when it drops
- Detects "connected but no internet" sessions with a ping check, then disconnects and redials
- Tray icon shows status at a glance: 🟢 online · 🟠 connecting / no internet · 🔴 disconnected · ⚪ paused
- Settings window: pick the connection from a list, credentials, check interval, retry count, startup delay and ping hosts
- Password stored encrypted with Windows DPAPI (readable only by your user account)
- Manual controls: Connect now, Disconnect (pauses auto-reconnect), Pause/Resume, Open log
- Balloon notifications for connect, disconnect and errors, with hints for common `rasdial` error codes
- Single-instance protection and a log file with automatic rotation

## Quick start

1. Download `AutoDialer.exe` from the [Releases](../../releases) page, or build it yourself (see below).
2. Put it in a permanent folder, for example `C:\Tools\AutoDialer\`.
3. Run it. On first launch the Settings window opens:
   - **Connection**: the name shown in *Control Panel → Network Connections*
   - **Username / Password**: your ISP login. Leave both empty if they are already saved in the connection.
   - Click **Save & Connect**.

Right-click the tray icon for all options.

## Build from source

No SDK required. Windows already includes the C# compiler.

```bat
build.bat
```

This compiles `src\AutoDialer.cs` with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` and produces `AutoDialer.exe`.

On Linux/macOS with Mono:

```bash
mcs -langversion:5 -target:winexe -optimize+ -win32icon:src/AutoDialer.ico \
    -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Security.dll \
    -out:AutoDialer.exe src/AutoDialer.cs
```

## Files & logs

| What     | Where                                   |
|----------|-----------------------------------------|
| Settings | `%APPDATA%\AutoDialer\settings.ini`     |
| Log      | `%APPDATA%\AutoDialer\autodialer.log`   |

## Common `rasdial` error codes

| Code      | Meaning                               |
|-----------|---------------------------------------|
| 623       | Connection name not found             |
| 691       | Wrong username / password             |
| 651, 815  | Modem / cable / device problem        |
| 678, 718  | ISP server not responding             |

## Alternative: PowerShell script (no GUI)

The `scripts/` folder has a PowerShell version that runs as a Windows **scheduled task under SYSTEM**. Use it if the connection must come up **before anyone logs in**, for example on a server PC.

1. Edit the settings at the top of `scripts/auto-dialup.ps1`.
2. Run `scripts/install-autodialup.bat` as Administrator.
3. To remove it, run `scripts/uninstall-autodialup.bat` as Administrator.

> Don't run the tray app and the scheduled task at the same time; they would both try to dial.

## License

MIT
