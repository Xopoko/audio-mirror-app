# AudioMirror

AudioMirror is a Windows WPF desktop app that mirrors a single process audio session to multiple output devices at the same time. It uses WASAPI loopback capture and resamples with Media Foundation to keep device chains stable.

> UI note: the current interface text is in English.

## Features
- Enumerates active audio sessions (excluding system sounds).
- Per-session selection of multiple render devices.
- Process loopback capture on Windows 10 2004+.
- Lightweight file logging for troubleshooting.

## Requirements
- Windows 10 2004+ or Windows 11
- .NET 8 SDK
- Visual Studio 2022 (recommended)
- NuGet access to restore NAudio

## Quick start
```bash
dotnet restore AudioMirror.App.sln
dotnet build AudioMirror.App.sln -c Release
dotnet run --project AudioMirror.App
```

## Usage
1. Launch the app.
2. Click the Refresh button to update active sessions.
3. Select target output devices for a session.
4. Press Start to begin mirroring or Stop to end it.

## Screenshot
<img src="docs/screenshot.svg" alt="AudioMirror UI screenshot" width="900">

## Logs
Runtime logs are stored at `%LOCALAPPDATA%\AudioMirror\logs\AudioMirror.log`.

## PowerShell utilities
This repository includes device-specific PowerShell scripts for troubleshooting Bluetooth and endpoint behavior. They are optional and must be run as Administrator. Review and adjust device IDs before running:
- `disable_endpoints.ps1`
- `disable_registry.ps1`
- `fix_headphones.ps1`
- `force_disable_reg.ps1`
- `list_mics.ps1`
- `set_default_mic.ps1`

## Notes
- Different output devices may use different sample rates; resampling is handled automatically.
- The first capture may discard ~1-2 seconds while the output chain warms up.

## Credits
- Audio capture and device enumeration are powered by NAudio.

## Status
Feature-complete desktop prototype with a working device-mirroring pipeline.

## License
MIT. See `LICENSE`.
