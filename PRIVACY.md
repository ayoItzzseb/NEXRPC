# Privacy notice (development baseline)

This notice describes behavior visible in the current source tree; it is not a guarantee about third-party binaries or future NEXRP releases. The project is derived from Discord CustomRP and retains its App Center integration during this migration.

## When data is sent

The tracked `CustomRPC/AppCenterSecret.cs` contains a placeholder. `Program.Main` calls `AppCenter.Start` only when a build-time App Center secret has been inserted. The build helper `CustomRPC/AppSecret.ps1` reads an ignored local `.appSecret` file for that purpose. Therefore, the source checkout as committed does not start App Center unless a maintainer supplies a secret. This alone does not establish how any previously distributed CustomRP binary was configured.

When App Center is enabled, the application starts its Analytics and Crashes SDKs and uses the Microsoft App Center service. The source-defined analytics events and fields are:

| Event | Fields recorded by the app |
| --- | --- |
| `Connected`, `Disconnected`, `Connection error`, `Connection failed` | Event name only. |
| `Updated presence` | Whether party data is set; timestamp mode; whether a large image is set; whether a small image is set; number of buttons. The event does not include presence text or URLs. |
| `Ignored an update` | The version the user ignored. |
| `Saved a preset`, `Loaded a preset` | Event name only; preset contents are not attached to these analytics events. |
| `Clicked on a supporter` / `Clicked on a translator` | Display name and destination URL. |
| `Opened about window`, `Opened pipe selector window` | Event name only. |

The upstream policy also disclosed OS version, OS language, device model, country derived from OS settings, and app version. The current startup code sets the App Center country code from the local OS region; SDK/provider-level device metadata and retention must be confirmed against the configured service account and Microsoft SDK documentation.

Crash reports are disabled by default through a separate **Allow Crash Reports** setting. If the user enables it and App Center is configured, the application constructs attachments containing serialized user settings except the field named `id`, plus a daily log with lines containing `applicationID` filtered out. Settings include user-entered presence text, URLs, image keys and other preferences. Crash attachments can therefore contain user-generated content; they are not limited to anonymous technical settings.

## Consent and opt-out status

The first-run prompt and **Allow Analytics** setting control Analytics. Crash collection has a separate **Allow Crash Reports** setting, persisted as `crashReports`, which defaults to `false`; its menu handler calls `Crashes.SetEnabledAsync` only when the App Center SDK is configured. A user who allows Analytics has not automatically opted into crash reporting. The SDK/API behavior is based on Microsoft's [Windows App Center Crashes documentation](https://learn.microsoft.com/en-us/appcenter/sdk/crashes/wpf-winforms); runtime consent and report contents still require Windows verification.

The upstream repository privacy text stated 28-day retention, while the older installer privacy text stated 90 days. The source does not independently verify provider-side retention, so neither duration is repeated as a guarantee. The installer’s bundled policy has been updated to remove this contradiction.

Microsoft currently states that App Center Analytics and Diagnostics support will continue until the end of March 2027. The project must choose a supported replacement or remove the integration before that date; an alternative designed for mobile applications should not be assumed to support this Windows desktop application without validation. See Microsoft's [official retirement notice](https://learn.microsoft.com/en-us/appcenter/retirement).

## Current project direction

The modernization roadmap calls for no collection of user-generated presence content by default, crash attachments minimized to diagnostic data, clear disclosure of recipient/retention, and tests proving opt-out behavior. Until then, builders who do not intend to use App Center should leave the tracked placeholder intact and not provide a private `.appSecret`.

For questions or to report a privacy issue, use the repository's GitHub issue process. Do not include your Discord application ID, preset contents, or other private configuration in a public issue.
