# Security notes

NEXRP is an in-progress derivative of Discord CustomRP. This file records known issues from source review; it does not certify the application as secure. The inherited project targets .NET Framework 4.8 and includes a binary Discord RPC dependency, so dependency and release integrity work remains necessary.

## Known high-priority issues

- **Updater:** the current application downloads a release asset and launches it without checking a trusted SHA-256 manifest or Authenticode signature. Do not describe the updater as integrity-verified. This must be remediated before automatic update execution is part of an NEXRP release.
- **Preset import:** the modernization branch now limits import to 1 MiB, prohibits DTDs, bounds XML document characters, and validates application ID, enum, party-size, and custom timestamp values before applying them. This retains the legacy XML format. It has not yet been compiled or tested on Windows. Per-field/string and URL validation, a versioned schema, regression tests, and migration tests remain outstanding. The initial source review did not confirm an XXE exploit; the primary demonstrated issues were unbounded local input and invalid/partial state.
- **IPC:** a predictable temp-file handoff plus broadcast window messages is used for second-instance preset import. Per-user authentication, message validation, and race-resistant IPC are planned.
- **Crash data:** when App Center is configured, crash attachments can include most settings, including user-entered activity content and URLs. The analytics toggle is not verified to disable crash reporting. See [`../PRIVACY.md`](../PRIVACY.md).
- **Dependency provenance:** the checked-in Discord RPC DLL and other packaged binaries require a license, provenance, version, maintenance, and vulnerability review.
- **Telemetry service lifecycle:** Microsoft's [official retirement notice](https://learn.microsoft.com/en-us/appcenter/retirement) states App Center Analytics and Diagnostics support continues through March 31, 2027. NEXRP needs a validated desktop-compatible replacement or must remove this integration before that date.

## Reporting

Please avoid posting application IDs, private presets, crash logs, or other personal configuration in public issues. For a suspected vulnerability, use GitHub's private vulnerability reporting for this repository if it is enabled; otherwise contact the repository owner privately through an account contact method. No dedicated security response SLA is currently promised.

## Release gate

A NEXRP release should not be produced until updater authenticity/integrity, complete preset validation, IPC boundaries, telemetry controls, dependency review, and Windows install/update/uninstall tests have been addressed and documented. No release is being published from this baseline.
