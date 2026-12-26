# Contributing

NEXRP is being modernized incrementally from Discord CustomRP. Contributions should preserve existing behavior unless the change includes a documented, tested migration. Keep upstream license and copyright notices intact, and retain third-party license notices.

## Development process

1. Create a focused branch and describe the problem and compatibility impact.
2. For settings, presets, installer identity, update logic, or IPC changes, update the relevant audit/security/architecture documentation and tests in the same change.
3. Build on Windows with the .NET Framework 4.8 targeting pack. The CI workflow is the baseline gate; do not claim a build or test passed until a run has completed successfully.
4. Include positive and failure-case tests for parsing, persistence, network failure, and migration as relevant. Never include real application IDs, `.appSecret` contents, user presets, or logs in commits/issues.
5. Keep release creation and publication separate from normal development changes.

## Current limitations

Automated tests have not yet been added, the current project remains on .NET Framework 4.8, and no supported NEXRP release exists. See [`ROADMAP.md`](ROADMAP.md) before attempting a framework, installer, file-format, or application-identity change.
