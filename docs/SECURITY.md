# Security notes

NEXRP is an in-progress derivative of Discord CustomRP. This file records known issues from source review; it does not certify the application as secure. The inherited project targets .NET Framework 4.8 and includes a binary Discord RPC dependency, so dependency and release integrity work remains necessary.

## Known high-priority issues

- **Updater trust:** the app now selects a unique `.exe`/`.zip` asset from `ayoItzzseb/NEXRPC`, requires HTTPS GitHub download/redirect hosts, enforces exact asset size and a 256 MiB bound, and verifies the downloaded bytes against GitHub's SHA-256 asset digest before use. The [official release-assets API schema](https://docs.github.com/en/rest/releases/assets) defines `digest` as nullable; the updater fails closed when it is absent. Installer EXEs additionally require a valid Windows Authenticode trust result; ZIPs are not opened by the updater and are only selected in Explorer after digest verification. This has passed Windows CI unit/build checks, but no NEXRPC releases currently exist and no end-to-end update has been run. GitHub's digest comes from the same repository API rather than a separate signed manifest, and the expected NEXRP publisher certificate is not pinned; both the release pipeline and publisher identity must be established before shipping automatic updates.
- **Preset import:** the modernization branch limits imports to 1 MiB, prohibits DTDs, bounds XML document characters, and validates application ID, enum, party-size, and custom timestamp values before applying them. Fifteen focused Windows CI tests now run. This retains the legacy XML format. Per-field/string validation, a versioned schema, representative legacy presets, and broader migration tests remain outstanding. HTTP(S) URL validation is applied when a link is used so legacy preset URL values remain import-compatible. The initial source review did not confirm an XXE exploit; the primary demonstrated issues were unbounded local input and invalid/partial state.
- **IPC:** a predictable temp-file handoff plus broadcast window messages is used for second-instance preset import. Per-user authentication, message validation, and race-resistant IPC are planned.
- **Crash data:** crash-report consent is now a separate setting, defaults to off, and is applied through the App Center Crashes API; Analytics remains independent. When enabled and App Center is configured, attachments can include settings with user-entered activity content and URLs. Windows runtime suppression and attachment contents have not been tested. See [`../PRIVACY.md`](../PRIVACY.md).
- **Dependency provenance:** the checked-in Discord RPC DLL and other packaged binaries require a license, provenance, version, maintenance, and vulnerability review.
- **Telemetry service lifecycle:** Microsoft's [official retirement notice](https://learn.microsoft.com/en-us/appcenter/retirement) states App Center Analytics and Diagnostics support continues through March 31, 2027. NEXRP needs a validated desktop-compatible replacement or must remove this integration before that date.

## Reporting

Please avoid posting application IDs, private presets, crash logs, or other personal configuration in public issues. For a suspected vulnerability, use GitHub's private vulnerability reporting for this repository if it is enabled; otherwise contact the repository owner privately through an account contact method. No dedicated security response SLA is currently promised.

## Release gate

A NEXRP release should not be produced until updater authenticity/integrity, complete preset validation, IPC boundaries, telemetry controls, dependency review, and Windows install/update/uninstall tests have been addressed and documented. No release is being published from this baseline.
