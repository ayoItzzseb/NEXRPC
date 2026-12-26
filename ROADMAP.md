# NEXRP engineering roadmap

This roadmap turns the modernization brief into reviewable stages. Preserve working capabilities and the upstream license/attribution. Do not publish releases, replace the repository default branch, or remove compatibility behavior without a verified migration path.

## Stage 0 — Baseline, audit, and safe workspace

- [x] Clone and pin the upstream baseline in Git history.
- [x] Record the verified initial audit findings and platform limitations in [`docs/AUDIT.md`](docs/AUDIT.md).
- [x] Work on a separate modernization branch rather than rewriting the upstream baseline.
- [ ] Complete source-by-source audit and dependency/license inventory.

## Stage 1 — Reliability and safe defaults

- [x] Bound crash-log write retries and remove the accidental busy loop.
- [ ] Remove synchronous waits from startup/UI code and ensure shutdown/disposal cancels async work.
- [ ] Validate settings at load time and recover without destructive automatic deletion.
- [ ] Replace broad exception swallowing with actionable, privacy-conscious diagnostics.
- [ ] Verify connection state transitions, reconnect backoff, and form-lifetime behavior.

## Stage 2 — Security and privacy

- [x] Bound legacy preset parsing, prohibit DTDs, and validate enum/party/timestamp/application-ID values before applying settings.
- [ ] Add per-field and URL validation plus a versioned preset schema and tests; retain legacy `.crp` compatibility.
- [ ] Design and implement per-user, authenticated IPC; remove predictable shared-temp-file messaging.
- [ ] Add updater artifact integrity and publisher verification based on a trustworthy manifest/signing process; never execute an unverified download.
- [ ] Ensure crash reporting is consent-based and attachments exclude user-generated presence content by default; test opt-out behavior.
- [ ] Audit third-party binaries, licenses, update sources, temporary-file use, and dependency maintenance.
- [ ] Choose a desktop-compatible telemetry path or remove App Center before Microsoft's current Analytics/Diagnostics support end date of March 31, 2027.

## Stage 3 — Maintainable architecture and automated tests

- [ ] Extract Discord RPC, configuration, preset, updater, logging, and diagnostics responsibilities from UI event handlers.
- [ ] Add tests for preset serialization/validation, atomic settings updates, timestamp rules, version comparison, updater verification, connection transitions, and configuration migration.
- [ ] Make CI restore/build/test on Windows and publish build artifacts only for branch/PR verification; keep release publishing separately authorized.

## Stage 4 — NEXRP product identity and UX

- [ ] Apply NEXRP naming and the requested dark / orange / purple visual system while preserving all existing capabilities.
- [ ] Add the requested dashboard, editor/preview, presets, applications, themes, settings, diagnostics, and updates surfaces through an incremental UI plan.
- [ ] Preserve keyboard use, localization, tray interaction, and Windows accessibility.
- [ ] Define a backwards-compatible data/config migration before renaming executable, mutex, settings namespace, installer IDs, startup entries, or `.crp` associations.

## Stage 5 — Runtime, packaging, and release readiness

- [ ] Decide whether a modern supported .NET target is practical after dependency checks; do not migrate until Windows builds and runtime tests pass.
- [ ] Produce a self-contained Windows distribution/installer, test clean install, upgrade, uninstall and repair behavior, and verify signing readiness.
- [ ] Keep README, build/installation docs, architecture, privacy/security notes, changelog and contribution guidance aligned with implementation.
- [ ] Perform Windows runtime smoke tests for Discord connectivity, preset round trips, startup/tray behavior, updates, malformed settings, and shutdown.

## Acceptance gates

1. Every feature named in the modernization brief is preserved or has an explicitly tested replacement.
2. All imported presets are validated before settings are changed; malformed input cannot partially update a user profile.
3. Update artifacts are cryptographically checked against trusted metadata and/or a trusted publisher before launch.
4. CI build and tests pass on Windows; no test result is reported without a corresponding run.
5. Migration and install/update/uninstall paths are tested using representative legacy profiles and `.crp` files.
6. The final privacy and security documents match the implemented behavior, not planned behavior.
