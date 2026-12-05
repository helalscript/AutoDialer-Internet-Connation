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

## Install

### Microsoft Store (recommended)

Install AutoDialer from the Microsoft Store, then open it from the Start menu. On first launch the Settings window opens:

- **Connection**: the name shown in *Control Panel → Network Connections*
- **Username / Password**: your ISP login. Leave both empty if they are already saved in the connection.
- **Start with Windows** is ticked by default; untick it if you don't want that.
- Click **Save & Connect**.

Right-click the tray icon for all options. Opening AutoDialer from the Start menu while it is already running brings up Settings.

**Uninstall:** Start menu → right-click AutoDialer → *Uninstall* (or *Settings → Apps → Installed apps*). Windows removes the app, its startup entry, its settings and its log.

### Portable exe

1. Download `AutoDialer.exe` from the [Releases](../../releases) page, or build it yourself (see below).
2. Put it in a permanent folder, for example `C:\Tools\AutoDialer\`, and run it.

**Uninstall:** untick *Start with Windows* in the tray menu, choose *Exit*, then delete the exe and the `%APPDATA%\AutoDialer` folder.

## Build from source

No SDK required. Windows 10 or later already includes the C# compiler.

```bat
build.bat
```

This compiles `src\AutoDialer.cs` with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` and produces `AutoDialer.exe`.

## Publish to the Microsoft Store

The Store build is an MSIX package of the same exe. The app detects that it runs packaged and then uses the package's startup task and data folder instead of the registry and `%APPDATA%`.

1. **Partner Center:** register at <https://partner.microsoft.com/dashboard> (individual developer accounts are free), create a new app and reserve its name.
2. **Identity:** open *Product management → Product identity* and copy these values into `packaging\identity.json`:

   | identity.json          | Partner Center                     |
   |------------------------|------------------------------------|
   | `IdentityName`         | Package/Identity/Name              |
   | `Publisher`            | Package/Identity/Publisher (`CN=…`) |
   | `PublisherDisplayName` | Package/Properties/PublisherDisplayName |
   | `DisplayName`          | the reserved app name              |

3. **Version:** set `AssemblyVersion` in `src\AutoDialer.cs` (the last number must be `0`, e.g. `1.0.1.0`). Raise it for every upload.
4. **Package:**

   ```bat
   powershell -ExecutionPolicy Bypass -File packaging\package.ps1
   ```

   The first run downloads Microsoft's packaging tools (NuGet `Microsoft.Windows.SDK.BuildTools`) into `tools\`. The output is `dist\AutoDialer_<version>_x64.msix`, unsigned; the Store signs it.
5. **Submission:** upload the `.msix` under *Packages*. The Store will also ask for:
   - a **privacy policy URL**, because the app stores the ISP username and password (locally, encrypted with DPAPI, never sent anywhere)
   - a justification for the **runFullTrust** restricted capability, for example: *"Desktop tray app that runs Windows' rasdial.exe to connect and reconnect the user's dial-up/PPPoE connection."*
   - screenshots, description, category (*Utilities & tools*) and age rating

**Test the package locally** before uploading: turn on *Settings → System → For developers → Developer Mode*, then run `package.ps1 -Install`. It registers `dist\layout` as an installed app so you can check the Start menu entry, *Start with Windows* (*Settings → Apps → Startup*) and uninstalling.

To change the logos, edit `packaging\make-assets.ps1` and run it, or replace the PNGs in `packaging\Assets` using the same file names.

## Files & logs

| What     | Portable exe                          | Store version                                              |
|----------|---------------------------------------|------------------------------------------------------------|
| Settings | `%APPDATA%\AutoDialer\settings.ini`   | `%LOCALAPPDATA%\Packages\<package>\LocalState\settings.ini` |
| Log      | `%APPDATA%\AutoDialer\autodialer.log` | `%LOCALAPPDATA%\Packages\<package>\LocalState\autodialer.log` |

*Open log* in the tray menu opens the right one. When you switch from the portable exe to the Store version, your settings are copied over on first launch.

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
