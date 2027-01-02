using DiscordRPC;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace CustomRPC
{
    /// <summary>Serializable schema for the versioned per-user profile store.</summary>
    [XmlRoot("NEXRPCProfiles")]
    public sealed class ProfileStoreDocument
    {
        public int SchemaVersion { get; set; }
        public string ActiveProfileId { get; set; }
        public string DefaultProfileId { get; set; }
        [XmlArray("Profiles")]
        [XmlArrayItem("Profile")]
        public List<ProfileRecord> Profiles { get; set; }
    }

    /// <summary>A named, presence-only profile. App-wide preferences are deliberately excluded.</summary>
    public sealed class ProfileRecord
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public Preset Preset { get; set; }
    }

    /// <summary>
    /// Versioned profile persistence with strict input validation and atomic replacement.
    /// The caller keeps application settings and Discord/UI behavior outside this class.
    /// </summary>
    internal sealed class ProfileStore
    {
        internal const int CurrentSchemaVersion = 1;
        internal const int MaximumProfiles = 32;
        internal const int MaximumNameLength = 64;
        internal const long MaximumFileBytes = 1024 * 1024;

        private readonly string path;
        private readonly Action<string, ProfileStoreDocument> writeDocument;
        private ProfileStoreDocument document;

        private ProfileStore(string path, ProfileStoreDocument initial, Action<string, ProfileStoreDocument> writer)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A profile-store path is required.", nameof(path));
            this.path = Path.GetFullPath(path);
            writeDocument = writer ?? WriteDocumentAtomically;
            document = Clone(initial);
        }

        internal static ProfileStore LoadOrCreate(string path, Preset legacySettings, Action<string, ProfileStoreDocument> writer = null)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A profile-store path is required.", nameof(path));

            string fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                ProfileStoreDocument loaded = ReadDocument(fullPath);
                ValidateDocument(loaded);
                return new ProfileStore(fullPath, loaded, writer);
            }

            ValidatePreset(legacySettings);
            var migrated = new ProfileStoreDocument
            {
                SchemaVersion = CurrentSchemaVersion,
                Profiles = new List<ProfileRecord>
                {
                    NewRecord("Default", legacySettings)
                }
            };
            migrated.ActiveProfileId = migrated.Profiles[0].Id;
            migrated.DefaultProfileId = migrated.ActiveProfileId;

            var store = new ProfileStore(fullPath, migrated, writer);
            store.Persist(migrated);
            return store;
        }

        internal string ActiveProfileId { get { return document.ActiveProfileId; } }
        internal string DefaultProfileId { get { return document.DefaultProfileId; } }
        internal ProfileRecord ActiveProfile { get { return Copy(Find(document, document.ActiveProfileId)); } }
        internal ProfileRecord DefaultProfile { get { return Copy(Find(document, document.DefaultProfileId)); } }

        internal IReadOnlyList<ProfileRecord> GetProfiles()
        {
            return document.Profiles.Select(Copy).ToList().AsReadOnly();
        }

        internal string CreateProfile(string name, Preset preset)
        {
            ValidatePreset(preset);
            EnsureNameAvailable(document, name, null);
            if (document.Profiles.Count >= MaximumProfiles)
                throw new InvalidOperationException("The profile limit has been reached.");

            string id = Guid.NewGuid().ToString("N");
            Mutate(next => next.Profiles.Add(new ProfileRecord { Id = id, Name = name.Trim(), Preset = preset }));
            return id;
        }

        internal string DuplicateProfile(string sourceId, string name)
        {
            ProfileRecord source = Find(document, sourceId);
            return CreateProfile(name, source.Preset);
        }

        internal void RenameProfile(string id, string name)
        {
            EnsureNameAvailable(document, name, id);
            string normalized = name.Trim();
            Mutate(next => Find(next, id).Name = normalized);
        }

        internal void UpdatePreset(string id, Preset preset)
        {
            ValidatePreset(preset);
            Mutate(next => Find(next, id).Preset = preset);
        }

        internal void SetDefaultProfile(string id)
        {
            string profileId = Find(document, id).Id;
            Mutate(next => next.DefaultProfileId = profileId);
        }

        internal void ActivateProfile(string id)
        {
            string profileId = Find(document, id).Id;
            Mutate(next => next.ActiveProfileId = profileId);
        }

        internal void DeleteProfile(string id)
        {
            ProfileRecord target = Find(document, id);
            if (document.Profiles.Count <= 1)
                throw new InvalidOperationException("The last profile cannot be deleted.");

            string replacementId = document.Profiles.First(profile => profile.Id != target.Id).Id;
            Mutate(next =>
            {
                next.Profiles.RemoveAll(profile => string.Equals(profile.Id, target.Id, StringComparison.OrdinalIgnoreCase));
                if (string.Equals(next.ActiveProfileId, target.Id, StringComparison.OrdinalIgnoreCase))
                    next.ActiveProfileId = replacementId;
                if (string.Equals(next.DefaultProfileId, target.Id, StringComparison.OrdinalIgnoreCase))
                    next.DefaultProfileId = replacementId;
            });
        }

        /// <summary>Writes a validated full-store backup using the same atomic replacement strategy.</summary>
        internal void Backup(string backupPath)
        {
            string fullPath = Path.GetFullPath(backupPath);
            writeDocument(fullPath, Clone(document));
        }

        /// <summary>Validates a complete backup before replacing the current store.</summary>
        internal void Restore(string backupPath)
        {
            ProfileStoreDocument restored = ReadDocument(backupPath);
            ValidateDocument(restored);
            Persist(restored);
            document = Clone(restored);
        }

        internal static ProfileStoreDocument ReadDocument(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
                throw new ArgumentException("A profile-store path is required.", nameof(sourcePath));

            using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (input.Length > MaximumFileBytes)
                    throw new InvalidDataException("The profile store exceeds the 1 MiB size limit.");

                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = MaximumFileBytes,
                    MaxCharactersFromEntities = 1024,
                    CloseInput = false
                };
                using (XmlReader reader = XmlReader.Create(input, settings))
                {
                    var serializer = new XmlSerializer(typeof(ProfileStoreDocument));
                    var result = serializer.Deserialize(reader) as ProfileStoreDocument;
                    if (result == null)
                        throw new InvalidDataException("The profile-store document is empty or invalid.");
                    return result;
                }
            }
        }

        internal static void ValidateDocument(ProfileStoreDocument value)
        {
            if (value == null)
                throw new InvalidDataException("The profile store is missing.");
            if (value.SchemaVersion != CurrentSchemaVersion)
                throw new InvalidDataException("The profile store uses an unsupported schema version.");
            if (value.Profiles == null || value.Profiles.Count == 0 || value.Profiles.Count > MaximumProfiles)
                throw new InvalidDataException("The profile store must contain between 1 and 32 profiles.");

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ProfileRecord profile in value.Profiles)
            {
                if (profile == null || !Guid.TryParseExact(profile.Id, "N", out _))
                    throw new InvalidDataException("A profile has an invalid identifier.");
                if (!ids.Add(profile.Id))
                    throw new InvalidDataException("Profile identifiers must be unique.");
                if (string.IsNullOrWhiteSpace(profile.Name) || profile.Name.Length > MaximumNameLength || profile.Name != profile.Name.Trim())
                    throw new InvalidDataException("Profile names must be 1–64 characters without surrounding whitespace.");
                if (!names.Add(profile.Name))
                    throw new InvalidDataException("Profile names must be unique, ignoring case.");
                ValidatePreset(profile.Preset);
            }

            if (!ids.Contains(value.ActiveProfileId ?? string.Empty) || !ids.Contains(value.DefaultProfileId ?? string.Empty))
                throw new InvalidDataException("The active and default profiles must refer to profiles in the store.");
        }

        internal static void ValidatePreset(Preset preset)
        {
            if (preset.ID != null && (preset.ID.Length > 32 || preset.ID.Any(character => character < '0' || character > '9')))
                throw new InvalidDataException("The application ID must contain only digits and be no longer than 32 characters.");
            if (!Enum.IsDefined(typeof(ActivityType), preset.Type) ||
                !Enum.IsDefined(typeof(StatusDisplayType), preset.Display) ||
                !Enum.IsDefined(typeof(TimestampType), preset.Timestamps))
                throw new InvalidDataException("The profile contains an unsupported activity, display, or timestamp type.");
            if (preset.PartySize < 0 || preset.PartySize > 10000 || preset.PartyMax < 0 || preset.PartyMax > 10000 ||
                (preset.PartyMax > 0 && preset.PartySize > preset.PartyMax))
                throw new InvalidDataException("The profile contains an invalid party size.");
            if (preset.Timestamps == (int)TimestampType.Custom && preset.CustomTimestampEndEnabled &&
                preset.CustomTimestampEnd <= preset.CustomTimestamp)
                throw new InvalidDataException("The custom end timestamp must be later than its start timestamp.");
        }

        private void Mutate(Action<ProfileStoreDocument> change)
        {
            ProfileStoreDocument next = Clone(document);
            change(next);
            ValidateDocument(next);
            Persist(next);
            document = next;
        }

        private void Persist(ProfileStoreDocument value)
        {
            ValidateDocument(value);
            writeDocument(path, Clone(value));
        }

        private static ProfileRecord Find(ProfileStoreDocument value, string id)
        {
            ProfileRecord profile = value.Profiles.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
            if (profile == null)
                throw new KeyNotFoundException("The requested profile does not exist.");
            return profile;
        }

        private static void EnsureNameAvailable(ProfileStoreDocument value, string name, string exceptId)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaximumNameLength)
                throw new ArgumentException("Profile names must contain 1–64 non-whitespace characters.", nameof(name));
            string normalized = name.Trim();
            if (value.Profiles.Any(profile => !string.Equals(profile.Id, exceptId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(profile.Name, normalized, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A profile with that name already exists.", nameof(name));
        }

        private static ProfileRecord NewRecord(string name, Preset preset)
        {
            return new ProfileRecord { Id = Guid.NewGuid().ToString("N"), Name = name, Preset = preset };
        }

        private static ProfileRecord Copy(ProfileRecord profile)
        {
            return new ProfileRecord { Id = profile.Id, Name = profile.Name, Preset = profile.Preset };
        }

        private static ProfileStoreDocument Clone(ProfileStoreDocument source)
        {
            return new ProfileStoreDocument
            {
                SchemaVersion = source.SchemaVersion,
                ActiveProfileId = source.ActiveProfileId,
                DefaultProfileId = source.DefaultProfileId,
                Profiles = source.Profiles == null ? null : source.Profiles.Select(Copy).ToList()
            };
        }

        private static void WriteDocumentAtomically(string destination, ProfileStoreDocument value)
        {
            string fullPath = Path.GetFullPath(destination);
            string directory = Path.GetDirectoryName(fullPath);
            Directory.CreateDirectory(directory);
            PresetFileWriter.WriteAtomically(fullPath, stream =>
                new XmlSerializer(typeof(ProfileStoreDocument)).Serialize(stream, value));
        }
    }

    /// <summary>Bridges the versioned profile store to the legacy active Settings working copy.</summary>
    internal static class ProfileStoreRuntime
    {
        internal static ProfileStore Store { get; private set; }

        internal static void Initialize(Properties.Settings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("The local application-data folder is unavailable.");

            string path = Path.Combine(root, "NEXRPC", "profiles.xml");
            Store = ProfileStore.LoadOrCreate(path, PresetSettingsTransaction.CreatePreset(settings));

            // The selected default is the startup profile; active switches are session state.
            if (Store.ActiveProfileId != Store.DefaultProfileId)
                Store.ActivateProfile(Store.DefaultProfileId);

            ApplyActiveProfile(settings);
        }

        internal static void ApplyActiveProfile(Properties.Settings settings)
        {
            if (Store == null)
                return;

            Preset active = Store.ActiveProfile.Preset;
            PresetSettingsTransaction.Apply(settings, active, () =>
            {
                settings.Save();
                return true;
            });
        }

        internal static void ActivateProfile(Properties.Settings settings, string profileId)
        {
            if (Store == null)
                throw new InvalidOperationException("The profile store has not been initialized.");

            ProfileRecord target = Store.GetProfiles().FirstOrDefault(profile => profile.Id == profileId);
            if (target == null)
                throw new KeyNotFoundException("The requested profile does not exist.");

            Preset previous = PresetSettingsTransaction.CreatePreset(settings);
            PresetSettingsTransaction.Apply(settings, target.Preset, () =>
            {
                settings.Save();
                return true;
            });

            try
            {
                Store.ActivateProfile(profileId);
            }
            catch
            {
                PresetSettingsTransaction.Apply(settings, previous, () =>
                {
                    settings.Save();
                    return true;
                });
                throw;
            }
        }
    }
}
