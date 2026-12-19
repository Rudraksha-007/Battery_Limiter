# Battery Limiter — Project Context

Last updated: 2026-12-19

## What this project is

A small Windows desktop utility that monitors the battery charge level and shows
a notification when the battery:

- reaches the configured **upper limit** while plugged in, or
- drops below the configured **lower limit**.

It is a **WinUI 3** app using the **Windows App SDK**, distributed as an **MSI**
installer. It runs from the system tray when started with Windows, and opens its
window when launched normally or when the tray icon is clicked.

## Tech stack

| Item | Value |
| --- | --- |
| UI framework | WinUI 3 / Windows App SDK |
| .NET | `net10.0-windows10.0.19041.0` |
| Platform | x64 Windows 10 1809+ / Windows 11 |
| Packaging | Unpackaged, self-contained WinUI 3 app wrapped in an MSI |
| Installer | WiX Toolset v5.0.2 (local dotnet tool) |
| Tray icon | `H.NotifyIcon.WinUI` 2.4.1 |
| Windows App SDK | `Microsoft.WindowsAppSDK` 1.8.260921001 |
| Windows SDK build tools | `Microsoft.Windows.SDK.BuildTools` 10.0.28000.1721 |

The app is **self-contained**: the published output includes .NET and Windows
App SDK files. The client does not need to install any runtime separately.

## Project layout

```
Battery_Limiter/
├─ App.xaml / App.xaml.cs              App startup, tray icon, window lifecycle
├─ MainWindow.xaml / MainWindow.xaml.cs  Main UI (sliders, save, autostart checkbox)
├─ Battery_Limiter.csproj              Project settings + publish fix
├─ app.manifest                        Windows 10/11 compatibility + DPI awareness
├─ Assets/
│  └─ BatteryLimiter.ico               App / window / shortcut icon
├─ Modules/
│  └─ ConfigurationService.cs          JSON config read/write
├─ Services/
│  ├─ AutostartService.cs              HKCU Run entry management (--tray)
│  ├─ BatteryMonitorService.cs         Background battery polling + alert logic
│  ├─ NotificationService.cs           Windows app notifications
│  └─ PowerStatusService.cs            GetSystemPowerStatus P/Invoke wrapper
├─ Installer/
│  ├─ Battery_Limiter.wxs              WiX MSI authoring
│  └─ build-msi.ps1                    Publish + build + validate + optional signing
├─ dotnet-tools.json                   Pins WiX 5.0.2
├─ artifacts/
│  ├─ publish/                         Published app payload
│  └─ BatteryLimiter-1.0.0-x64.msi     Installer output
└─ CONTEXT.md                          This file
```

Note: `ConfigurationService` lives in `Modules/` but declares the namespace
`Battery_Limiter.Services`.

## Runtime behavior

### Startup modes

- **Normal launch**: creates the main window and calls `Activate()`, so the UI
  appears.
- **Autostart launch**: the HKCU Run entry stores:

  ```
  "<path>\Battery_Limiter.exe" --tray
  ```

  When `--tray` is present, `App.OnLaunched` creates the window and tray icon but
  does **not** show the window. Only the tray icon is visible.
- **Tray click**: left click opens the window.
- **Tray context menu**: Open Battery Limiter / Exit.
- **Closing the window**: hides it instead of exiting; the app keeps running in
  the tray.
- **Exit**: disposes the tray icon, closes the window, and shuts down.

`AutostartService.EnsureCommandUpToDate()` runs on every launch and rewrites the
Run entry if the executable path changed (for example after an update).

### Configuration

Stored at:

```
%LOCALAPPDATA%\BatteryLimiter\config.json
```

Default contents:

```json
{"UpperLimit":80,"LowerLimit":20}
```

- Upper limit: 1–100
- Lower limit: 0–99
- Upper must be greater than lower; invalid values fall back to defaults in the
  UI.
- Saving from the UI writes the JSON and asks the monitor thread to reload the
  limits immediately.

### Monitoring

`BatteryMonitorService.RunAsync` runs on a background task:

- Checks immediately, then every **3 seconds**.
- Uses `GetSystemPowerStatus` via `PowerStatusService`.
- Upper-limit alert: plugged in (`AC`) and battery >= upper limit.
- Lower-limit alert: battery < lower limit.
- Notifies only when a condition transitions from inactive to active, to avoid
  repeated notifications every 3 seconds.
- Notifications are marshalled to the UI thread through `DispatcherQueue`.
- Notification failures are swallowed; the monitor keeps running.

## Build and run

### Normal development build

```powershell
dotnet build .\Battery_Limiter.csproj -c Debug
dotnet run --project .\Battery_Limiter.csproj
```

### Release publish

```powershell
dotnet publish .\Battery_Limiter.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -o .\artifacts\publish
```

### Build the MSI

```powershell
powershell -NoProfile -ExecutionPolicy Bypass `
  -File .\Installer\build-msi.ps1 -Version 1.0.0
```

The script:

1. Deletes `artifacts\publish`.
2. Runs `dotnet publish` self-contained for `win-x64`.
3. Optionally signs `Battery_Limiter.exe`.
4. Restores the local WiX tool and UI extension.
5. Builds the MSI with WiX.
6. Normalizes MSI `File.Language` values to neutral (`0`).
7. Runs `dotnet wix msi validate`.
8. Optionally signs the MSI.
9. Writes `artifacts\BatteryLimiter-<Version>-x64.msi`.

## Critical packaging gotcha

`dotnet publish` on this WinUI 3 project **drops three required files** unless
they are explicitly included:

- `App.xbf`
- `MainWindow.xbf`
- `Battery_Limiter.pri`

The Windows App SDK marks these as `CopyToOutputDirectory`, not
`CopyToPublishDirectory`, so they exist in `bin\...` but are missing from
`artifacts\publish`.

**Symptom:** the app launches and immediately exits with
`0xC000027B` (WinUI stowed exception). Normal build output works, but the
published/installed app crashes.

**Fix:** the `IncludeWinUIXamlResourcesInPublish` target in
`Battery_Limiter.csproj` adds them to `ResolvedFileToPublish`.

**Do not remove that target.** After every publish, verify:

```powershell
Get-ChildItem .\artifacts\publish -File |
  Where-Object { $_.Extension -in '.xbf', '.pri' } |
  Select-Object Name, Length
```

Expected root files include `App.xbf`, `MainWindow.xbf`,
`Battery_Limiter.pri`, plus the Windows App SDK `.pri` files.

## MSI installer details

- Product name: `Battery Limiter`
- Version: supplied with `-Version` (default `1.0.0`)
- Scope: per-machine (`Program Files\Battery Limiter`)
- UpgradeCode: `A1AA2968-0DF0-4628-93B6-6092871FF39A`
- `AllowSameVersionUpgrades="yes"`: reinstalling the same version replaces the
  previous install.
- UI: `WixUI_InstallDir`, so the install directory can be changed.
- Shortcuts: Start Menu and Public Desktop.
- ARP icon: `Assets\BatteryLimiter.ico`.
- Payload: all publish files except the explicit exe and `*.pdb`.
- Expected validation warning: `ICE61` about same-version upgrades. This is
  intentional; validation should still exit 0.

The script clears `File.Language` because some Windows App SDK binaries carry
language IDs that fail ICE03 validation. Clearing it is safe for these files.

### Signing

No code-signing certificate is currently installed on the development machine.
The MSI is unsigned unless `-PfxPath` or `-CertThumbprint` is supplied.

Using a PFX:

```powershell
$env:BATTERYLIMITER_PFX_PASSWORD = "password"
powershell -NoProfile -ExecutionPolicy Bypass `
  -File .\Installer\build-msi.ps1 `
  -Version 1.0.0 `
  -PfxPath "C:\path\cert.pfx"
```

Using a certificate in the Windows store or a hardware token:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass `
  -File .\Installer\build-msi.ps1 `
  -Version 1.0.0 `
  -CertThumbprint "THUMBPRINT"
```

The script signs both the app executable and the MSI, with SHA-256 and a
timestamp. Unsigned MSIs trigger SmartScreen / "Unknown publisher" warnings on
client machines.

## Validation checklist

Before delivering an MSI:

1. Build with `Installer\build-msi.ps1`.
2. Confirm `dotnet wix msi validate` exits 0.
3. Confirm the publish folder contains the root `.xbf` and `.pri` files.
4. Administrative extraction test:

   ```powershell
   msiexec /a ".\artifacts\BatteryLimiter-1.0.0-x64.msi" /qn TARGETDIR="$env:TEMP\bl-extract"
   ```

5. Launch the extracted exe normally and confirm a window appears.
6. Launch the extracted exe with `--tray` and confirm it stays alive with
   `MainWindowHandle = 0`.
7. Record the final file size and SHA-256 hash.

## Current state

- The publish fix is in place and verified.
- The current MSI is built from the fixed publish output and validates cleanly.
- Last verified MSI:

  ```
  artifacts\BatteryLimiter-1.0.0-x64.msi
  Size:   70,778,880 bytes (67.50 MB)
  SHA256: 709A676F3914F5667B0E4091069BA23E8475449D518ECA0C8015B6BD8F6567FA
  ```

- A previous 1.0.0 install on the development machine contains the broken
  payload. Reinstall using the current MSI; same-version upgrades are enabled.
- The MSI is unsigned.
- `Installer/`, `artifacts/`, `.wix/`, `Services/AutostartService.cs`, and
  `dotnet-tools.json` are not committed to git yet. `App.xaml.cs`,
  `MainWindow.xaml`, `MainWindow.xaml.cs`, and
  `Services/BatteryMonitorService.cs` have uncommitted changes.

## Notes for future work

- Do not replace the MSI with a single-file `.exe`; WinUI 3 needs the
  accompanying DLLs, XBF, PRI, and asset files. A portable ZIP of
  `artifacts\publish` is a better fallback if an installer is not wanted.
- Microsoft's preferred packaging for WinUI 3 is MSIX. The current MSI is a
  practical alternative for unpackaged self-contained deployment.
- If adding new XAML pages/resources, confirm their `.xbf` files also end up in
  the publish root (the target currently includes `$(TargetDir)*.xbf`).
- Keep the WiX version pinned at 5.0.2 in `dotnet-tools.json`; the UI extension
  version is also pinned in `build-msi.ps1`.
