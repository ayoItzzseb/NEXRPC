# Changelog

This file records NEXRP changes; it does not imply that a release has been published.

## Unreleased — modernization

- Added an initial source audit and staged engineering roadmap with explicit runtime, compatibility, and release gates.
- Replaced the unawaited, unbounded crash-log retry loop with five bounded attempts and removed the blocking Analytics enabled-state read from MainForm construction.
- Hardened legacy `.crp` parsing: DTD resolution is disabled, XML characters and total input bytes are bounded, and application IDs, enums, party sizes, and custom timestamp constraints are validated before parsed values are applied. The byte limit now applies to non-seekable streams as well as files.
- Added strict HTTP(S) URL validation for Rich Presence links and browser launches, including legacy scheme-less normalization and rejection instead of truncation.
- Hardened the updater with bounded HTTPS downloads, GitHub asset/redirect host checks, exact size and SHA-256 digest comparison, and Windows Authenticode trust checks for installer executables. ZIPs are selected in Explorer and not opened or launched by the updater. A separately trusted signed manifest, expected publisher pin, and release pipeline remain outstanding.
- Replaced predictable temp-file and broadcast-message instance handoff with bounded/versioned named-pipe requests and a protected current-user SID ACL; added finite retries and in-memory startup queuing.
- Added independent crash-report consent, default off; crash attachment minimization and runtime/provider verification remain incomplete.
- Made preset import rollback all in-memory presence settings if persistence reports failure, with UI/RPC application deferred until save succeeds; added atomic `.crp` export through a same-directory temporary file and replacement.
- Added a versioned, bounded, DTD-prohibited profile store with legacy-settings migration, startup-default selection, named-profile CRUD, atomic full-store backup/restore, and rollback when profile-file writes fail. The File menu now opens a profile manager; `.crp` remains the compatible single-profile import/export format.
- Added a dark/orange/purple theme pass to the existing WinForms controls and action buttons without replacing the inherited form or tray workflows.
- Added an idempotent MainForm shutdown path: disposal stops and disposes both timers, RPC disposal is centralized, and queued timer/RPC/IPC UI callbacks skip work after shutdown begins. Commit `4ad42f3` wires shutdown cancellation into updater metadata/download requests and Discord asset HTTP requests, cleans up incomplete or unverified downloads, suppresses cancellation dialogs, and guards late async form updates. Some AppCenter/Octokit calls remain non-cancellable or untracked; Windows lifecycle/runtime checks remain open.
- Added automated profile-store migration, persistence, validation, CRUD, and backup/restore tests. Windows CI run `52048881778` built the solution and passed the test step for commit `e72f7d9`.
- Added five persistence-failure/atomic-export regression tests. Windows CI run `51930957140` for commit `838347e` built successfully and passed all 33 tests. This does not constitute interactive WinForms, Discord integration, installer, end-to-end updater verification, or real settings-provider failure testing.
- Updated repository documentation to describe the inherited .NET Framework 4.8 baseline, current limitations, verified controls, and uncompleted release gates.
- Windows CI run `52049952564` built the solution and passed tests for exact commit `f2ebe500f6f6ee4880122a0d2527c2933073fbb2`. This verifies build/tests only; interactive WinForms, Discord, installer, updater runtime, and Windows lifecycle checks remain open.
- Windows CI run `52050465464` built exact commit `4ad42f351e405b980a31eb018ccb7f867a75937b` and passed all 47 tests (0 failed, 0 skipped), including pre-canceled updater-token regressions. It does not verify interactive WinForms, an active Discord client, installer/updater runtime, or Windows shutdown races.
