# Profiles

NEXRPC profiles store Rich Presence settings. The app keeps theme, language, startup, update, and privacy preferences shared across profiles.

## Open the profile manager

Choose **File → Profiles…**. The list marks the profile used in the current session as **ACTIVE** and the profile selected for startup as **STARTUP**.

Enter a name in the Profile name field, then choose an action:

- **New blank** creates a profile with empty presence fields.
- **Duplicate** copies the selected profile into a new, independent profile.
- **Rename** changes the selected profile’s name.
- **Delete** removes the selected profile after confirmation. The last profile cannot be deleted.
- **Set startup** chooses which profile loads the next time NEXRPC starts.
- **Activate** applies a profile now. If Discord is connected, NEXRPC updates or reconnects the presence.
- **Backup…** saves the complete profile collection and its active/startup selection to a `.nexprofiles` file.
- **Restore…** validates a backup before replacing the complete profile collection. The app asks for confirmation first.

Profile names are trimmed, unique without regard to letter case, and limited to 64 characters. The store accepts up to 32 profiles.

## Existing settings and `.crp` files

On first startup, NEXRPC creates a `Default` profile from the existing CustomRP presence settings. It leaves app-wide preferences in the existing settings file. The selected startup default is loaded on each later launch.

Legacy `.crp` files remain single-profile XML interchange. Loading one replaces the active profile’s presence values. Saving one exports the current presence values in the existing `.crp` format. Existing command-line and second-instance imports continue to use the same path.

## Local data and recovery

The profile store is written to `%LOCALAPPDATA%\NEXRPC\profiles.xml`. It contains the application ID, activity text, URLs, timestamps, party values, and image asset names. The file is local user data and is not encrypted. Backups contain the same presence content; store them as carefully as the original `.crp` files.

Writes use a same-directory temporary file and atomic replacement. Reads are limited to 1 MiB, prohibit DTDs, and validate the schema version and profile data before use. If the store is malformed or uses an unsupported version, NEXRPC reports the error instead of replacing it with a new store. Back up the file before manual editing.

The existing uninstall **Delete Settings** prompt also removes the NEXRPC profile directory when the user confirms. Choosing **No** preserves the data.

## Current verification status

The profile store has automated migration, restart, validation, CRUD, and backup/restore tests. Windows CI run `52048881778` passed the build and test steps for commit `e72f7d9`. The separate profile dialog is English-only. Windows UI interaction, Discord connectivity, and accessibility checks across DPI and right-to-left locales remain open.
