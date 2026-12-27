# NEXRP

NEXRP is a modernization of [Discord CustomRP](https://github.com/maximmax42/Discord-CustomRP), a Windows application for configuring a custom Discord Rich Presence. The goal is to retain the useful capabilities of the original while improving reliability, security, maintainability, and usability.

> **Development status:** NEXRP is not yet a finished or supported replacement release. This repository currently contains the upstream Windows Forms/.NET Framework 4.8 application with initial audit, reliability, and CI work in progress. No NEXRP installer or runtime release is being published from this branch.

## Current application capabilities

The inherited application supports Discord Rich Presence, custom application IDs and activity text, image assets and hover text, buttons and URLs, timestamps and party size, XML `.crp` preset import/export, themes, extensive translations, startup and tray behavior, Discord pipe selection, reconnection, and update checks. The development branch adds named Rich Presence profiles with a local manager, a startup default, full-store backup/restore, and a dark/orange/purple theme pass. See [Profiles](docs/PROFILES.md) for behavior and data storage.

The app still uses the inherited fixed-size Windows Forms interface. The dashboard/live preview, deeper architecture extraction, accessibility and localization validation, signed installer, trusted updater metadata, and interactive Windows/Discord tests remain incomplete. This branch is not a finished or supported release.

## Build requirements

The current solution targets Windows and .NET Framework 4.8. Build it on Windows using Visual Studio with the .NET desktop workload and .NET Framework 4.8 Developer Pack, or with Visual Studio Build Tools/MSBuild and the same targeting pack.

From a Developer Command Prompt at the repository root:

```powershell
msbuild .\CustomRPC.sln /restore /m /p:Configuration=Release /p:Platform="Any CPU" /verbosity:minimal
```

The current legacy project emits `CustomRP.exe` under `CustomRPC\bin\Release`. It has not yet been renamed because executable, settings, startup, installer, and preset-association identity changes need a tested migration plan. Linux build and Windows runtime support are not claimed. See [Building](docs/BUILDING.md) for details.

## Repository documentation

- [Baseline audit](docs/AUDIT.md) — verified findings and remaining audit questions.
- [Engineering roadmap](ROADMAP.md) — staged implementation and acceptance gates.
- [Architecture](docs/ARCHITECTURE.md) — current structure and planned boundaries.
- [Security notes](docs/SECURITY.md) — known gaps and security priorities.
- [Privacy notice](PRIVACY.md) — current code paths for analytics and crash data.
- [Installation status](docs/INSTALLATION.md) — current availability and migration status.
- [Build guide](docs/BUILDING.md) — Windows build and CI instructions.
- [Profiles](docs/PROFILES.md) — create, switch, back up, and restore named profiles.
- [Contributing](CONTRIBUTING.md) and [changelog](CHANGELOG.md).

## License and upstream credit

This repository retains the upstream MIT license and copyright notice. NEXRP is derived from the open-source [Discord-CustomRP project](https://github.com/maximmax42/Discord-CustomRP) by maximmax42 and contributors; see [`LICENSE`](LICENSE) for the applicable terms. Third-party components retain their own licenses.
