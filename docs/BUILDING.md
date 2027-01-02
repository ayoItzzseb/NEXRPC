# Building NEXRP (current legacy baseline)

## Requirements

Build on Windows with Visual Studio or Visual Studio Build Tools, the .NET desktop build workload, and the .NET Framework 4.8 Developer Pack/targeting pack. The source project is a non-SDK-style Windows Forms project targeting `v4.8`. The checked-in Discord RPC assembly is referenced directly from the project; other dependencies are declared in the legacy project file.

A Linux build or runtime is not supported by this project configuration and has not been verified.

## Build from a Developer Command Prompt

At the repository root, run:

```powershell
msbuild .\CustomRPC.sln /restore /m /p:Configuration=Release /p:Platform="Any CPU" /verbosity:minimal
```

The legacy output assembly is expected at `CustomRPC\bin\Release\CustomRP.exe`. The executable is still named `CustomRP.exe` to avoid an unplanned break in current identity and configuration behavior; renaming is part of the migration plan, not a completed change.

## Tests

The `NEXRPC.Tests` project targets .NET Framework 4.8 and currently contains 33 focused tests for bounded XML preset parsing/validation, persistence-failure rollback and atomic export, default-off crash-report consent, HTTP(S)-only URL handling, updater digest/asset rules, Authenticode rejection of unsigned installers, and single-instance named-pipe IPC. Preset coverage includes valid and oversized non-seekable streams. IPC coverage includes malformed/oversized requests, unsupported protocol versions, bounded connection failure, and a live pipe test that verifies malformed requests are rejected without stopping later valid requests. The settings rollback tests use injected persistence delegates; they do not simulate a failure inside the real user-settings provider. First build the solution as above, then run the built test assembly from a Windows Developer Command Prompt:

```powershell
dotnet vstest .\NEXRPC.Tests\bin\Release\net48\NEXRPC.Tests.dll --logger:console
```

The suite is intentionally focused on behavior extracted from the UI so it can be exercised without launching the WinForms application. The IPC integration test runs on Windows CI, but it does not replace full interactive WinForms/startup/import testing, Discord IPC, installer, or upgrade testing.

## CI

`.github/workflows/windows-build.yml` builds the solution and runs `NEXRPC.Tests` on Windows for pushes, pull requests, and manual dispatch, then uploads the application output directory for seven days. Run `51930957140` for source commit `838347e` built successfully and passed all 33 tests. This does not verify interactive application behavior, Discord integration, installer operation, real settings-provider recovery, or end-to-end update flow; check a CI result for the exact candidate commit before reporting it as building and passing tests.

## Installer and release

The existing `CustomRPC/Build/Publish.ps1` is an upstream release helper. It downloads/installs packaging tools and creates CustomRP-branded artifacts; it is not a verified NEXRP release pipeline. Do not publish from it until the updated build, artifact verification, signing and installer migration are reviewed. Release publication remains a separate explicit action.
