# Changelog

This file records NEXRP changes; it does not imply a release has been published.

## Unreleased — modernization baseline

- Added an initial source audit and staged engineering roadmap.
- Replaced the unawaited, unbounded crash-log retry loop with five bounded attempts.
- Added a Windows MSBuild workflow for pull requests, pushes, and manual runs.
- Rewrote repository documentation to identify the upstream project, current Windows/.NET Framework 4.8 status, and lack of an NEXRP installer.
- Documented the updater, preset parsing, IPC, App Center attachment, and analytics opt-out issues requiring remediation.
