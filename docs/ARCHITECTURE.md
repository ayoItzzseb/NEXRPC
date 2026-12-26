# Architecture overview

## Current implementation

The repository currently contains a single old-style Visual Studio solution and one WinForms application project. The solution targets .NET Framework 4.8 and produces `CustomRP.exe`. `MainForm` is the largest component and coordinates editor controls, Discord RPC lifecycle and callbacks, timers, update checks, preset serialization, settings, and UI state. Startup, single-instance behavior, crash reporting, and telemetry are in `Program`; user preferences use generated `ApplicationSettingsBase` settings; themes and Windows interop live in `Themes` and `Utils`; RPC uses a checked-in `DiscordRPC.dll`.

The project also includes generated designer code, several hundred localized resource files, a pipe-selection form, installer/build scripts, a WinGet workflow, and legacy third-party binaries. Resource files and persisted setting names/enums are compatibility surfaces, not disposable generated clutter.

## Intended direction

Refactoring is staged to avoid breaking existing profiles. Planned seams are: (1) a validated settings repository with backup/recovery and migration, (2) a versioned preset codec/validator that produces an immutable validated model before applying anything, (3) an RPC adapter and explicit connection-state model independent of WinForms, (4) an updater that verifies a signed or otherwise trusted integrity manifest before launching an artifact, and (5) centralized logging/diagnostic policy with explicit privacy filtering. UI forms should become consumers of those services rather than owning persistence or transport policy.

## Compatibility constraints

Before changing the product identity, determine the migration path for `ApplicationSettingsBase` storage, `.crp` XML, executable and mutex names, startup shortcuts, the installer AppId/folder, and the `.crp` file association. Keep legacy format readers during migration and test against representative old files. Preserve language resource coverage and verify RTL/DPI behavior in any user-interface redesign.

No service extraction, framework migration, or new dashboard/editor redesign is claimed complete in this baseline. See [`../ROADMAP.md`](../ROADMAP.md) for acceptance criteria and sequencing.
