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
- Added five persistence-failure/atomic-export regression tests. Windows CI run `51930957140` for commit `838347e` built successfully and passed all 33 tests. This does not constitute interactive WinForms, Discord integration, installer, end-to-end updater verification, or real settings-provider failure testing.
- Updated repository documentation to describe the inherited .NET Framework 4.8 baseline, current limitations, verified controls, and uncompleted release gates.
