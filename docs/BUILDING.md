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

The `NEXRPC.Tests` project targets .NET Framework 4.8 and currently contains fifteen focused tests for bounded XML preset parsing/validation, default-off crash-report consent, HTTP(S)-only URL handling, updater digest/asset rules, and Authenticode rejection of unsigned installers. First build the solution as above, then run the built test assembly from a Windows Developer Command Prompt:

```powershell
dotnet vstest .\NEXRPC.Tests\bin\Release\net48\NEXRPC.Tests.dll --logger:console
```

The suite is intentionally focused on behavior extracted from the UI so it can be exercised without launching the WinForms application. It does not replace Windows runtime, Discord IPC, installer, or upgrade testing.

## CI

`.github/workflows/windows-build.yml` builds the solution and runs `NEXRPC.Tests` on Windows for pushes, pull requests, and manual dispatch, then uploads the application output directory for seven days. Its success status must be checked in GitHub before reporting the current revision as building and passing tests.

## Installer and release

The existing `CustomRPC/Build/Publish.ps1` is an upstream release helper. It downloads/installs packaging tools and creates CustomRP-branded artifacts; it is not a verified NEXRP release pipeline. Do not publish from it until the updated build, artifact verification, signing and installer migration are reviewed. Release publication remains a separate explicit action.
