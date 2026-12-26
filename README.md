# RAM Clear

A small, open source memory cleaner for Windows. One window, no installer, no ads, no telemetry.

Website: https://faizan.is-a.dev/ram-clear/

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
- Exclude processes from cleaning: use the Exclude button next to an app in Top apps (saved in `%APPDATA%\RamClear\exclude.txt`)
- Remembers theme, auto-clean, deep clean and threshold settings across restarts (`%APPDATA%\RamClear\settings.txt`)
- Light, dark and system theme
- Command line mode: `ram-clear.exe --clean`

## Before / after

| Before | After |
| --- | --- |
| ![Before](docs/screenshot-dark.png) | ![After](docs/after-clean.png) |

One click on a 16 GB machine: 10.1 GB used (65%) down to 4.1 GB used (26%). Usage climbs again as apps reload pages, so treat it as a short window, not a permanent drop.

## Download

Get `ram-clear-setup.exe` from [Releases](https://github.com/faizan-2005/ram-clear/releases).

The installer sets up RAM Clear for the current user - no admin needed - with a Start Menu shortcut and optional desktop icon and start-with-Windows entry.

This project uses the [SignPath Foundation](https://signpath.org) for code signing of Windows builds.

## Build

Windows 10 or 11 with .NET Framework 4.x. Run `build.bat`, or let the GitHub Actions workflow do it.

## How it works

It calls `EmptyWorkingSet` on each process it can open, skipping the built-in system processes and any processes on your exclude list. With administrator rights it also clears the standby list.

## What to expect

Windows already manages memory well. Trimmed pages can be loaded again when apps need them, so the freed number may not last. This helps most before starting a memory heavy task.

## Author

Faizan Baig ([@faizan-2005](https://github.com/faizan-2005))

## License

MIT
