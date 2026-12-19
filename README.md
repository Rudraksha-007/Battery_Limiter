<h1 align="center">
  <img src="https://battery-limiter.rudrakshadwivedi.workers.dev/battery.png" alt="Battery Limiter" width="110" />
  <br />
  Battery Limiter
</h1>

<p align="center">
  A lightweight Windows tray app that notifies you when your battery reaches your chosen charge limits.
</p>

## Features

- Set custom upper and lower battery limits
- Get notified when the battery is full or running low
- Runs quietly in the system tray
- Optionally starts with Windows
- Self-contained installer no separate runtime(s) required

## Install

### WinGet

```powershell
winget install --id BatteryLimiter.BatteryLimiter -e
```

### Direct download

Download and run the latest MSI from the [Releases](https://github.com/Rudraksha-007/Battery_Limiter/releases/latest) page.

Requires Windows 10 1809 or later (x64).

## Usage

1. Open Battery Limiter from the Start menu or system tray.
2. Set your preferred upper and lower limits.
3. Click **Save**. Enable **Start with Windows** if you want it to run in the background.

## Built with

[WinUI 3](https://learn.microsoft.com/windows/apps/winui/winui3/) · [Windows App SDK](https://learn.microsoft.com/windows/apps/windows-app-sdk/) · .NET
