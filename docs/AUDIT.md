# NEXRP baseline audit

**Repository:** `ayoItzzseb/NEXRPC`
**Product name in the project brief:** NEXRP
**Upstream source:** [`maximmax42/Discord-CustomRP`](https://github.com/maximmax42/Discord-CustomRP)
**Audited upstream revision:** `88b4ba4e49b40d854b532d595e98701fc2d59808`
**Status:** Initial baseline; this is not a claim that the full audit or redevelopment is complete.

## Scope and environment

The source checkout contains a Visual Studio solution (`CustomRPC.sln`) and an old-style Windows Forms project (`CustomRPC/CustomRPC.csproj`) targeting .NET Framework 4.8. The application includes 21 legacy C# files and extensive localized `.resx` resources, references a checked-in `DiscordRPC.dll`, and carries App Center binaries for a legacy Windows 7 packaging path. `MainForm.cs` remains a large form that owns much of the editor, persistence, RPC lifecycle, update flow, and UI state. User preferences use generated `ApplicationSettingsBase` properties; the `.crp` format is XML. A focused `net48` MSTest project now covers bounded preset parsing, default-off crash-report consent, and HTTP(S)-only URL handling; broad application coverage is still absent. The only upstream GitHub Actions workflow publishes a WinGet manifest on release.

This audit was performed in a Linux sandbox; no Windows workspace or local .NET Framework toolchain was available. Windows CI for commit `b41ea5b` built the solution and passed all fifteen automated tests. Interactive WinForms/RPC runtime, real release download/signature, installer, upgrade, and framework-migration tests remain unperformed. The existing .NET Framework target is retained pending those compatibility checks.

## Verified findings

| Area | Finding | Evidence and impact |
| --- | --- | --- |
| Crash logging | Upstream retried a failed append forever and called `Task.Delay(100)` without awaiting it, so it could spin at full CPU. | `CustomRPC/Program.cs`, upstream lines 233–247. The current branch replaces that with five bounded attempts and synchronous 100 ms pauses. |
| Startup responsiveness | The main form no longer synchronously waits on the Analytics SDK to initialize the menu state. | `CustomRPC/MainForm.cs:293–295` uses the persisted `analytics` and `crashReports` settings; startup reapplies the stored SDK enablement after App Center starts. SDK runtime behavior still needs an App Center-configured Windows run. |
| Updater trust | The updater now targets `ayoItzzseb/NEXRPC`, selects exactly one safe `.exe` or `.zip` asset, retrieves GitHub's SHA-256 digest over HTTPS, enforces a 256 MiB and exact-size limit, verifies bytes before use, restricts HTTPS download/redirect hosts, and requires a trusted Authenticode signature before launching an installer. ZIPs are shown selected in Explorer rather than opened/launched by the app. | `CustomRPC/UpdateArtifactDownloader.cs`; `MainForm.cs:593–613, 685–755`. GitHub's digest is delivered by the same repository API, not a separate signed manifest; the code does not pin a specific NEXRP publisher certificate. The public NEXRPC repository currently has no release assets, so update execution has not been exercised end to end and remains unavailable until a signed release pipeline exists. |
| Preset import safety | Upstream deserialized arbitrary input with `XmlSerializer`, then copied values into persistent settings before validation, without size limits. | The current `PresetFileReader` caps seekable imports at 1 MiB, prohibits DTDs, limits XML characters, and validates IDs, enums, party sizes, and custom timestamps before UI mutation. Fifteen Windows CI tests cover parser protections, default-off crash consent, URL handling, update digest/asset rules, and legacy URL preservation. Schema versioning, timestamp edge cases, and representative real-world presets remain open. The source review did not confirm XXE. |
| IPC | A second instance writes a preset path to a predictable file in the shared temp directory and broadcasts registered Windows messages. The receiver reads the handoff without sender validation or a read exception guard. | `CustomRPC/Program.cs:95–117`; `MainForm.cs:466–475`. This is a local IPC trust boundary; implement per-user authenticated IPC and strict request validation. |
| URL validation | Rich Presence fields and browser links now normalize optional links as HTTP(S), map scheme-less legacy values to HTTPS, and reject unsupported schemes, malformed authorities, credentials, controls, backslashes, and over-limit values rather than truncating them. | `CustomRPC/HttpUrlValidator.cs`; `MainForm.cs` uses it for Rich Presence links and `Utils.OpenInBrowser` validates before shell launch. Preset import still preserves original URL fields for compatibility; validation is applied when a link is used. Windows CI passed unit tests for accepted/rejected cases and no-truncation behavior. |
| Privacy / telemetry | App Center starts only if a build-time secret is supplied. Crash attachments include serialized settings except `id` and a filtered daily log; settings include user-entered text and URLs. | Analytics consent remains independent. The new **Allow Crash Reports** setting is stored as `crashReports`, defaults to `false`, and calls `Crashes.SetEnabledAsync` only when the SDK is configured; the app also skips the previous-crash dialog without that opt-in. Windows CI has built this code and tested the default, but actual SDK/network suppression and attachment contents have not been runtime-tested with a configured secret. |
| Privacy policy drift | Repository policy claimed 28-day retention, while `CustomRPC/Build/Privacy Policy.txt` claimed 90 days; `License combined.txt` said 28 days and omitted opt-out detail. Neither retention duration is verifiable from app source. | Root and installer privacy text are now aligned to observed code behavior without unsupported retention claims. |
| App Center lifecycle | Microsoft states Analytics and Diagnostics support continues through March 31, 2027. | [Microsoft's retirement notice](https://learn.microsoft.com/en-us/appcenter/retirement), updated April 15, 2026. Select a validated desktop-compatible replacement or remove the integration before that date. |
| Project architecture | RPC callbacks/state, editor control flow, persistence, and networking are coupled into the main form; user preferences form a 38-property compatibility surface, and timestamp numeric values are used in serialized presets. | `CustomRPC/MainForm.cs`; `CustomRPC/Properties/Settings.settings`; generated settings accessors; `MainForm.cs:102–112`. Preserve or migrate deliberately. |
| Localization/theme | The project has broad localization coverage, including RTL locales, custom theme drawing, and native Windows title-bar behavior. | `CustomRPC/*.resx`, `Themes.cs`, `Utils.cs`, and designer files. A redesign must preserve translation coverage, accessibility, DPI/RTL behavior, and tray flow. |
| Build/release | The old-style project targets .NET Framework 4.8, uses direct binary and NuGet dependencies, and depends on Windows COM/native APIs. The fifteen-test suite remains focused and does not cover the overall application. The release script fetches packaging tools without a pinned source revision. Version values are inconsistent across the root `version`, assembly metadata, and installer fallback. | `CustomRPC/CustomRPC.csproj`; `NEXRPC.Tests`; `Build/Publish.ps1`; `Build/Installer.iss`; `Properties/AssemblyInfo.cs`; `version`. Windows CI verifies the solution build and focused tests; reproducible packaging and runtime acceptance still remain. |
| Compatibility | The installer uses a stable AppId and user-data folder, registers `.crp` files, and has CustomRP-specific process, mutex, startup, and settings identities. | `CustomRPC/Build/Installer.iss:18, 27, 122–146`; `CustomRPC/Program.cs:45–49`. Map all identifiers before renaming to avoid stranding data or associations. |

## Existing capabilities to preserve

The source implements Discord Rich Presence, application IDs and asset selection, activity details/state, buttons/URLs, timestamps, party size, presets, localization, themes, tray behavior, startup options, Discord pipe selection, auto-connection, and update checks. Additional interactions include file drag/drop, launch-minimized, `.crp` file association, language-change restart, and custom activity URLs. These behaviors are distributed across `MainForm.cs`, generated settings and resources, `PipeSelector.cs`, `Themes.cs`, `Program.cs`, and the installer. They should be retained or have an explicit migration replacement; this baseline does not claim every interaction has passed a runtime test.

## Open audit questions

- Complete the source-by-source inventory of RPC lifecycle, reconnect/disposal behavior, all dependencies/transitive licenses and checked-in binary provenance.
- Verify App Center SDK behavior, release-time secret injection, and the appropriate Windows desktop telemetry choice before the March 31, 2027 service date.
- Validate preset compatibility against representative user-created files and continue expanding the focused test suite.
- Verify installer upgrade/uninstall effects and Windows runtime behavior on an available Windows host.

## Immediate changes in this milestone

- Replaced the non-awaited, unbounded crash-log delay loop with bounded retries.
- Added bounded, DTD-disabled legacy preset parsing and pre-apply validation.
- Added a Windows CI workflow; commit `b41ea5b` built successfully and passed fifteen tests, but interactive runtime and installer verification remain open.
- Added updater SHA-256 verification, bounded downloads, strict GitHub host/asset rules, Authenticode enforcement for installers, and non-executing ZIP handling; a publisher pin and signed release pipeline remain open.
- Added shared strict HTTP(S) URL normalization for Rich Presence links and browser launch, preserving scheme-less legacy preset values and rejecting truncation.
- Added an independent default-off crash-report consent setting and removed the blocking Analytics enabled-state read from the form constructor.
- Updated README, root and installer privacy disclosures, and contributor/security/build/installation documentation to reflect the present code and limitations.
- Kept the legacy framework and identity intact until migration tests are available.
