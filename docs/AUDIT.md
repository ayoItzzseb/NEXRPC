# NEXRP baseline audit

**Repository:** `ayoItzzseb/NEXRPC`
**Product name in the project brief:** NEXRP
**Upstream source:** [`maximmax42/Discord-CustomRP`](https://github.com/maximmax42/Discord-CustomRP)
**Audited upstream revision:** `88b4ba4e49b40d854b532d595e98701fc2d59808`
**Status:** Initial baseline; this is not a claim that the full audit or redevelopment is complete.

## Scope and environment

The source checkout contains a single Visual Studio solution (`CustomRPC.sln`) and an old-style Windows Forms project (`CustomRPC/CustomRPC.csproj`) targeting .NET Framework 4.8. The application includes 21 C# files and extensive localized `.resx` resources, references a checked-in `DiscordRPC.dll`, and carries App Center binaries for a legacy Windows 7 packaging path. `MainForm.cs` is roughly 1,945 lines and handles much of the editor, persistence, RPC lifecycle, update flow, and UI state. User preferences use generated `ApplicationSettingsBase` properties; the `.crp` format is XML. There is no unit-test project. The only checked-in GitHub Actions workflow publishes a WinGet manifest on release.

This audit was performed in a Linux sandbox. No Windows workspace was available, and the .NET SDK/MSBuild are not installed in this environment. Consequently, no Windows build, runtime test, installer test, or framework migration has yet been performed. The existing .NET Framework target is retained pending verified Windows compatibility work.

## Verified findings

| Area | Finding | Evidence and impact |
| --- | --- | --- |
| Crash logging | A failed append retried forever. The loop called `Task.Delay(100)` without awaiting it, so it did not yield and could spin at full CPU. | `CustomRPC/Program.cs`, prior lines 233–247. Replaced in this milestone with five bounded attempts and a synchronous 100 ms pause between attempts. |
| Startup responsiveness | The main form constructor synchronously waits on `Analytics.IsEnabledAsync().Result`. | `CustomRPC/MainForm.cs:293`. This can block the UI startup path and may deadlock depending on the SDK synchronization context. |
| Updater trust | The updater downloads an executable/ZIP and immediately opens it without checksum, expected-host/asset, or Authenticode verification. Successful downloads are retained in `%TEMP%`; the UI can also keep retrying on repeated failures. | `CustomRPC/MainForm.cs:671–723`. A verified integrity and signature strategy is required before downloaded installers can be executed automatically. |
| Preset import safety | Presets are deserialized directly from an arbitrary input stream with `XmlSerializer`; values are copied into persistent settings before validation, and the handler catches all failures. No file size/string length cap is applied first. | `CustomRPC/MainForm.cs:1242–1307`. This risks excessive resource use, partial configuration changes, and poor diagnostics. Source review did not confirm an XXE exploit. |
| IPC | A second instance writes a preset path to a predictable file in the shared temp directory and broadcasts registered Windows messages. The receiver reads the handoff without a sender check or read exception guard. | `CustomRPC/Program.cs:95–117`; `MainForm.cs:466–475`. This is a local IPC trust boundary; implement per-user authenticated IPC and strict request validation. |
| URL validation | Current URL processing accepts any absolute URI scheme and can retain malformed strings rather than rejecting them. | `CustomRPC/MainForm.cs:916–943, 1011–1033`. Add an explicit scheme allowlist and reject malformed/unsupported values. |
| Privacy / telemetry | App Center is started only if a build-time secret is supplied. Crash attachments include serialized settings except `id` and a filtered daily log; settings include user-entered text and URLs. The menu opt-out calls the Analytics API, but that code does not disable crash reporting. | `CustomRPC/Program.cs:155–221`; `CustomRPC/MainForm.cs:1466–1469`. The source's consent/toggle is therefore not an opt-out from crash reports. |
| Privacy policy drift | Repository policy claimed 28-day retention, while `CustomRPC/Build/Privacy Policy.txt` claimed 90 days; `License combined.txt` said 28 days and omitted the opt-out detail. Neither retention duration is verifiable from app source. | These bundled and root files are now aligned to describe source-observed behavior without making unsupported retention claims. |
| App Center lifecycle | Microsoft states Analytics and Diagnostics support continues through March 31, 2027. | [Microsoft's retirement notice](https://learn.microsoft.com/en-us/appcenter/retirement), updated April 15, 2026. Select a validated desktop-compatible replacement or remove the integration before that date. |
| Project architecture | RPC callbacks/state, editor control flow, persistence, and networking are coupled into the main form; user preferences form a 38-property compatibility surface, and timestamp numeric values are used in serialized presets. | `CustomRPC/MainForm.cs`; `CustomRPC/Properties/Settings.settings`; generated settings accessors; `MainForm.cs:102–112`. Preserve or migrate deliberately. |
| Localization/theme | The project has broad localization coverage, including RTL locales, custom theme drawing, and native Windows title-bar behavior. | `CustomRPC/*.resx`, `Themes.cs`, `Utils.cs`, and designer files. A redesign must preserve translation coverage, accessibility, DPI/RTL behavior, and tray flow. |
| Build/release | The old-style project targets .NET Framework 4.8, has direct binary and NuGet dependencies, and uses Windows-specific COM/native APIs. No tests are present. The release script fetches packaging tools without a pinned source revision. Version values are inconsistent across the root `version`, assembly metadata, and installer fallback. | `CustomRPC/CustomRPC.csproj`; `Build/Publish.ps1`; `Build/Installer.iss`; `Properties/AssemblyInfo.cs`; `version`. A Windows baseline build and reproducible release workflow are needed before migration. |
| Compatibility | The installer uses a stable AppId and user-data folder, registers `.crp` files, and has CustomRP-specific process, mutex, startup, and settings identities. | `CustomRPC/Build/Installer.iss:18, 27, 122–146`; `CustomRPC/Program.cs:45–49`. Map all identifiers before renaming to avoid stranding data or associations. |

## Existing capabilities to preserve

The source implements Discord Rich Presence, application IDs and asset selection, activity details/state, buttons/URLs, timestamps, party size, presets, localization, themes, tray behavior, startup options, Discord pipe selection, auto-connection, and update checks. Additional interactions include file drag/drop, launch-minimized, `.crp` file association, language-change restart, and custom activity URLs. These behaviors are distributed across `MainForm.cs`, generated settings and resources, `PipeSelector.cs`, `Themes.cs`, `Program.cs`, and the installer. They should be retained or have an explicit migration replacement; this baseline does not claim every interaction has passed a runtime test.

## Open audit questions

- Complete the source-by-source inventory of RPC lifecycle, reconnect/disposal behavior, all dependencies/transitive licenses and checked-in binary provenance.
- Verify App Center SDK behavior, release-time secret injection, and the appropriate Windows desktop telemetry choice before the March 31, 2027 service date.
- Validate preset schema/size/enum constraints and legacy configuration against representative data.
- Verify installer upgrade/uninstall effects and Windows runtime behavior on an available Windows host.

## Immediate changes in this milestone

- Replaced the non-awaited, unbounded crash-log delay loop with bounded retries.
- Added a Windows CI build workflow; actual results must come from its run on the repository branch or a Windows build.
- Updated README, root and installer privacy disclosures, and contributor/security/build/installation documentation to reflect the present code and limitations.
- Kept the legacy framework and identity intact until migration tests are available.
