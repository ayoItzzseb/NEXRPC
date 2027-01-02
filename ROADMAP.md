# NEXRP engineering roadmap

This roadmap turns the modernization brief into reviewable stages. Preserve useful CustomRP functionality and upstream license/attribution. Do not publish releases, replace the repository default branch, or remove compatibility behavior without a tested migration path.

## Progress snapshot

- **Development branch:** `nexrp/modernization`; latest verified implementation commit at this snapshot: `1c82863`.
- **Baseline branch:** `main` remains at `ba4337d`; no release has been published.
- **Latest verified Windows CI:** run `53285793905` for `1c8286382dca3cb5eaf706a6db862f4cb923b486` built the .NET Framework 4.8 solution and passed all 52 tests. This is build/test evidence, not a manual WinForms, Discord, installer, or updater runtime test.
- **Environment limitation:** development is taking place in a Linux sandbox without .NET/MSBuild/Mono; Windows CI supplies build/test coverage. Interactive Windows runtime and installer verification remain open.

## Stage 0 — Baseline, audit, and safe workspace

- [x] Preserve the upstream baseline and work on `nexrp/modernization`, leaving `main` unchanged.
- [x] Record verified findings and limitations in [`docs/AUDIT.md`](docs/AUDIT.md).
- [x] Compare the development branch with `main` and record compatibility-sensitive identity and packaging areas.
- [ ] Complete a source-by-source inventory of all runtime paths, third-party binaries, licenses, provenance, and dependency maintenance.

## Stage 1 — Reliability and safe defaults

- [x] Bound crash-log write retries and remove the unawaited-delay busy-loop defect.
- [x] Remove the synchronous Analytics-enabled-state read from MainForm construction.
- [ ] Complete coordinated, idempotent shutdown. At verified `4ad42f3`, MainForm disposal cancels updater and Discord asset HTTP requests, stops/disposes timers, centralizes RPC disposal, and the IPC server is disposed in `Program.finally`; late AppCenter/Octokit continuations are guarded before form updates. Some third-party calls cannot be cancelled or are not tracked/awaited; Windows lifecycle-race checks remain open.
- [ ] Validate settings at load time and complete non-destructive recovery. Startup now normalizes invalid IDs, enums, party sizes, custom timestamp ranges, cultures, ignored versions, pipe values, and null strings; it backs up the settings file before saving repairs. Corrupt-XML recovery also preserves a bounded backup. Remaining text-field bounds, schema/migration coverage, provider-failure cases, and recovery UI/runtime checks remain open.
- [ ] Replace broad exception swallowing with actionable, privacy-conscious diagnostics.
- [ ] Verify connection state transitions, retry exhaustion/backoff, callback races, and form-lifetime behavior.

## Stage 2 — Security and privacy

- [x] Bound preset parsing to 1 MiB for seekable and non-seekable streams; prohibit DTDs; cap XML characters; validate application ID, enum, party size, and custom timestamp constraints before applying parsed data.
- [x] Validate Rich Presence and browser URLs as HTTP(S), preserve compatible legacy preset values until link use, and reject truncation.
- [x] Replace predictable shared-temp-file/window-broadcast IPC with current-user-SID ACL named pipes, a bounded/versioned protocol, request validation, finite client retry, and bounded startup queuing.
- [x] Add bounded download, GitHub asset/redirect host and size checks, SHA-256 digest comparison, and Authenticode trust checks for downloaded installer EXEs; ZIPs are selected rather than opened/launched by the updater.
- [x] Make crash-report consent a separate setting that defaults off.
- [x] Restore in-memory presence settings if preset persistence fails; keep UI/RPC application after successful persistence and write `.crp` exports through a same-directory temporary file plus atomic replacement.
- [ ] Verify rollback against the real settings provider/on-disk failure path; complete per-field validation and a versioned schema while retaining legacy `.crp` support.
- [ ] Establish an independently trusted updater manifest or equivalent signing trust, pin expected publisher identity, and define ZIP authenticity before enabling automatic installer execution/release updates.
- [ ] Minimize crash attachments so user-authored presence content is excluded by default; test opt-out and actual attachment contents on Windows.
- [ ] Audit checked-in binaries, licenses, sources, versions, hashes, dependency updates, and resolved NuGet dependency graph.
- [ ] Remove App Center or select and validate a supported desktop telemetry replacement before Analytics/Diagnostics support ends March 31, 2027.
- [ ] Verify named-pipe ACL denial across users/sessions and the complete second-instance activation/import flow on Windows; CI currently tests the pipe protocol under the runner identity, not cross-user denial.

## Stage 3 — Maintainable architecture and automated tests

- [ ] Extract Discord RPC/presence, connection lifecycle, configuration, preset management, updater, logging, and diagnostics responsibilities from UI event handlers.
- [ ] Add an explicit connection state model and tests for transitions, retry/backoff, cancellation, and shutdown races.
- [x] Add focused persistence-failure rollback and atomic-export tests (5 tests).
- [ ] Add remaining settings migration/rollback tests, timestamp edge cases, representative legacy `.crp` corpus round trips, and real updater transport/error cleanup tests; corrupt-settings backup and settings-normalization tests now pass.
- [x] Add Windows CI that restores/builds the solution, runs MSTest via `dotnet vstest`, and uploads branch build output; run `53285793905` passed for `1c82863` (52 tests).
- [ ] Add the missing automated scenarios above; passing focused CI is not equivalent to application/runtime acceptance.

## Stage 4 — NEXRP product identity and UX

- [ ] Inventory all existing controls, settings, shortcuts, tray/menu actions, and `.crp` workflows against the target feature set before replacing the current UI.
- [x] Apply a dark/orange/purple theme pass to inherited WinForms controls and action buttons while preserving the existing form and tray workflows.
- [ ] Incrementally add dashboard, editor/live preview, profile manager, applications/assets, themes, settings, diagnostics, and updates surfaces; do not mark a surface complete until its controls work.
- [ ] Preserve keyboard use, localization, tray interaction, Windows accessibility, DPI scaling, and RTL layout; validate with representative long translations.
- [ ] Define and test a backwards-compatible migration before renaming executable, mutex, settings namespace, installer IDs, startup entries, or `.crp` associations.

## Stage 5 — Profiles and advanced features

- [x] Add a versioned profile store with named-profile CRUD, startup default and activation, full-store backup/restore, and `.crp` single-profile import/export; automated tests cover migration, restart, validation, CRUD, and backup/restore.
- [ ] Add asset key management and local preview with clear Discord Developer Portal upload instructions; do not imply asset upload through an unsupported API.
- [ ] Implement only supported and tested scheduling, condition-based profile switching, or rotating presence; no inert placeholder controls.
- [ ] Document Discord Rich Presence API/platform restrictions and distinguish local preview from published presence.

## Stage 6 — Runtime, packaging, and release readiness

- [ ] Decide whether migration from .NET Framework 4.8 is practical after inventorying Discord RPC, WinForms, COM, installer, and native dependencies; do not migrate without Windows runtime evidence.
- [ ] Establish one product/version identity and explicit legacy data/association migration policy.
- [ ] Produce a reproducible, signed Windows distribution/installer with pinned packaging tools and expected publisher identity.
- [ ] Test fresh install, upgrade, repair, uninstall, reinstall, user-data preservation, signing, and a complete signed updater flow on Windows.
- [ ] Pin third-party GitHub Actions to immutable revisions, minimize release workflow permissions, and validate WinGet identity/manifests.
- [ ] Keep README, user guide, install/troubleshooting, architecture, privacy/security, changelog, build, and release instructions aligned with implemented behavior.
- [ ] Perform Windows runtime smoke tests for Discord connectivity, presence updates, profile/preset round trips, startup/tray behavior, updates, malformed settings, and shutdown.

## Acceptance gates

1. Every feature named in the modernization brief is preserved or has an explicitly tested replacement.
2. Malformed or unsuccessfully persisted presets cannot partially modify saved/live settings; legacy imports and exports round-trip against a representative corpus and provider failure is verified.
3. Updates are verified against trusted integrity metadata and a pinned expected publisher before installer execution.
4. Windows CI build and tests pass on the exact candidate commit; no test result is reported without its run and commit.
5. Windows runtime, accessibility, migration, and install/update/uninstall gates pass before describing the product as release-ready.
6. Privacy/security documentation matches implemented behavior and observed provider behavior, not planned behavior.
7. `main` remains unchanged and no public release is created until the owner authorizes those operations after the gates pass.
