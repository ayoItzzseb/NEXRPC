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

## CI

`.github/workflows/windows-build.yml` runs this solution build on Windows for pushes, pull requests, and manual dispatch, then uploads the output directory for seven days. This workflow provides a build check only; there is no automated test project yet. Its success status must be checked in GitHub before reporting the project as building successfully.

## Installer and release

The existing `CustomRPC/Build/Publish.ps1` is an upstream release helper. It downloads/installs packaging tools and creates CustomRP-branded artifacts; it is not a verified NEXRP release pipeline. Do not publish from it until the updated build, artifact verification, signing and installer migration are reviewed. Release publication remains a separate explicit action.
