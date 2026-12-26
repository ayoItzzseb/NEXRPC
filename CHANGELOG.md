# Changelog

This file records NEXRP changes; it does not imply a release has been published.

## Unreleased — modernization baseline

- Added an initial source audit and staged engineering roadmap.
- Replaced the unawaited, unbounded crash-log retry loop with five bounded attempts.
- Bounded legacy preset import to 1 MiB, disabled DTD resolution, capped XML document characters, and validate application ID, enum, party-size, and custom timestamp values before settings are changed.
- Added a Windows MSBuild workflow for pull requests, pushes, and manual runs.
- Rewrote repository documentation to identify the upstream project, current Windows/.NET Framework 4.8 status, and lack of an NEXRP installer.
- Aligned the installer and repository privacy disclosures, documenting crash attachment content, the analytics opt-out gap, unsupported retention claims, and App Center's announced support deadline.
