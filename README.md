# RAM Clear

A small, open source memory cleaner for Windows. One window, no installer, no ads, no telemetry.

![RAM Clear](docs/icon.png)

| Dark | Light |
| --- | --- |
| ![Dark theme](docs/screenshot-dark.png) | ![Light theme](docs/screenshot-light.png) |

## Features

- Live memory usage, commit charge, system cache and a 60 second history
- One click trim of process working sets
- Optional standby cache purge (administrator)
- Auto-clean above a threshold you choose
- Top memory consuming apps
- Light, dark and system theme
- Command line mode: `ram-clear.exe --clean`

## Download

Get `ram-clear.exe` from [Releases](https://github.com/faizan-2005/ram-clear/releases).

## Build

Windows 10 or 11 with .NET Framework 4.x. Run `build.bat`.

## How it works

It calls `EmptyWorkingSet` on each process it can open. With administrator rights it also clears the standby list.

## What to expect

Windows already manages memory well. Trimmed pages can be loaded again when apps need them, so the freed number may not last. This helps most before starting a memory heavy task.

## Author

Faizan Baig ([@faizan-2005](https://github.com/faizan-2005))

## License

MIT
