using CustomRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace NEXRPC.Tests
{
    [TestClass]
    public class ProfileStoreTests
    {
        [TestMethod]
        public void LoadOrCreate_MigratesLegacySnapshotAndIsIdempotent()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                Preset legacy = CreatePreset("Legacy activity");

                ProfileStore first = ProfileStore.LoadOrCreate(path, legacy);
                ProfileStore reopened = ProfileStore.LoadOrCreate(path, CreatePreset("Must not replace migrated data"));

                Assert.AreEqual("Default", first.ActiveProfile.Name);
                Assert.AreEqual(first.ActiveProfileId, first.DefaultProfileId);
                Assert.AreEqual(legacy.Name, reopened.ActiveProfile.Preset.Name);
                Assert.AreEqual(first.ActiveProfileId, reopened.ActiveProfileId);
            });
        }

        [TestMethod]
        public void CreateAndDuplicate_UseUniqueIdsAndIndependentPresenceSnapshots()
        {
            WithTemporaryDirectory(directory =>
            {
                ProfileStore store = CreateStore(directory);
                string originalId = store.ActiveProfileId;
                string copiedId = store.DuplicateProfile(originalId, "Copied");
                ProfileRecord copy = store.GetProfiles().Single(profile => profile.Id == copiedId);

                Assert.AreNotEqual(originalId, copiedId);
                Assert.AreEqual("Starting activity", copy.Preset.Name);
                store.UpdatePreset(copiedId, CreatePreset("Changed copy"));
                Assert.AreEqual("Starting activity", store.GetProfiles().Single(profile => profile.Id == originalId).Preset.Name);
                Assert.AreEqual("Changed copy", store.GetProfiles().Single(profile => profile.Id == copiedId).Preset.Name);
            });
        }

        [TestMethod]
        public void Rename_RequiresUniqueNonEmptyNameAndTrimsInput()
        {
            WithTemporaryDirectory(directory =>
            {
                ProfileStore store = CreateStore(directory);
                string second = store.CreateProfile("Second", CreatePreset("Second activity"));

                store.RenameProfile(second, "  Weekend  ");

                Assert.AreEqual("Weekend", store.GetProfiles().Single(profile => profile.Id == second).Name);
                Assert.ThrowsException<ArgumentException>(() => store.RenameProfile(second, "Default"));
                Assert.ThrowsException<ArgumentException>(() => store.RenameProfile(second, "  "));
                Assert.ThrowsException<ArgumentException>(() => store.RenameProfile(second, new string('x', 65)));
            });
        }

        [TestMethod]
        public void ActiveAndDefault_AreIndependentAndSurviveRestart()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                ProfileStore store = ProfileStore.LoadOrCreate(path, CreatePreset("Default activity"));
                string first = store.ActiveProfileId;
                string second = store.CreateProfile("Other", CreatePreset("Other activity"));

                store.SetDefaultProfile(second);
                store.ActivateProfile(first);
                ProfileStore reopened = ProfileStore.LoadOrCreate(path, default(Preset));

                Assert.AreEqual(first, reopened.ActiveProfileId);
                Assert.AreEqual(second, reopened.DefaultProfileId);
                Assert.AreEqual("Other", reopened.DefaultProfile.Name);
            });
        }

        [TestMethod]
        public void Delete_RejectsLastAndDeterministicallyReassignsActiveAndDefault()
        {
            WithTemporaryDirectory(directory =>
            {
                ProfileStore store = CreateStore(directory);
                string first = store.ActiveProfileId;
                Assert.ThrowsException<InvalidOperationException>(() => store.DeleteProfile(first));

                string second = store.CreateProfile("Second", CreatePreset("Second activity"));
                store.ActivateProfile(second);
                store.SetDefaultProfile(second);
                store.DeleteProfile(second);

                Assert.AreEqual(first, store.ActiveProfileId);
                Assert.AreEqual(first, store.DefaultProfileId);
                Assert.AreEqual(1, store.GetProfiles().Count);
            });
        }

        [TestMethod]
        public void UpdateAndActivate_InvalidIdentifiersOrInvalidPresenceAreRejected()
        {
            WithTemporaryDirectory(directory =>
            {
                ProfileStore store = CreateStore(directory);
                Preset invalid = CreatePreset("Invalid");
                invalid.PartySize = 7;
                invalid.PartyMax = 2;

                Assert.ThrowsException<InvalidDataException>(() => store.UpdatePreset(store.ActiveProfileId, invalid));
                Assert.ThrowsException<InvalidDataException>(() => store.CreateProfile("Bad", invalid));
                Assert.ThrowsException<System.Collections.Generic.KeyNotFoundException>(() => store.ActivateProfile(Guid.NewGuid().ToString("N")));
                Assert.AreEqual("Starting activity", store.ActiveProfile.Preset.Name);
            });
        }

        [TestMethod]
        public void LoadOrCreate_RejectsUnsupportedVersionWithoutOverwritingFile()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                const string invalid = "<NEXRPCProfiles><SchemaVersion>999</SchemaVersion></NEXRPCProfiles>";
                File.WriteAllText(path, invalid, Encoding.UTF8);

                Assert.ThrowsException<InvalidDataException>(() => ProfileStore.LoadOrCreate(path, CreatePreset("Legacy")));

                Assert.AreEqual(invalid, File.ReadAllText(path, Encoding.UTF8));
            });
        }

        [TestMethod]
        public void LoadOrCreate_RejectsDtdAndOversizedFiles()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                File.WriteAllText(path, "<!DOCTYPE x [<!ENTITY a 'b'>]><NEXRPCProfiles>&a;</NEXRPCProfiles>", Encoding.UTF8);
                try
                {
                    ProfileStore.LoadOrCreate(path, CreatePreset("Legacy"));
                    Assert.Fail("DTD-bearing profile stores must be rejected.");
                }
                catch (Exception exception)
                {
                    Assert.IsTrue(exception is InvalidOperationException || exception is System.Xml.XmlException ||
                        exception.InnerException is System.Xml.XmlException,
                        "Expected a profile XML parser error when DTD processing is prohibited.");
                }

                File.WriteAllBytes(path, new byte[checked((int)ProfileStore.MaximumFileBytes + 1)]);
                Assert.ThrowsException<InvalidDataException>(() => ProfileStore.LoadOrCreate(path, CreatePreset("Legacy")));
            });
        }

        [TestMethod]
        public void Mutation_WhenAtomicWriterFails_LeavesInMemoryStateUnchanged()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                bool failWrites = false;
                ProfileStore store = ProfileStore.LoadOrCreate(path, CreatePreset("Original"), (destination, value) =>
                {
                    if (failWrites)
                        throw new IOException("simulated disk failure");
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (var stream = new FileStream(destination, FileMode.Create, FileAccess.Write))
                        new System.Xml.Serialization.XmlSerializer(typeof(ProfileStoreDocument)).Serialize(stream, value);
                });
                string activeId = store.ActiveProfileId;
                failWrites = true;

                Assert.ThrowsException<IOException>(() => store.CreateProfile("Uncommitted", CreatePreset("Other")));

                Assert.AreEqual(activeId, store.ActiveProfileId);
                Assert.AreEqual(1, store.GetProfiles().Count);
                Assert.AreEqual("Original", store.ActiveProfile.Preset.Name);
            });
        }

        [TestMethod]
        public void BackupAndRestore_RoundTripValidatedFullStore()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                string backup = Path.Combine(directory, "backup.xml");
                ProfileStore store = ProfileStore.LoadOrCreate(path, CreatePreset("One"));
                string second = store.CreateProfile("Two", CreatePreset("Two activity"));
                store.SetDefaultProfile(second);
                store.Backup(backup);
                store.DeleteProfile(second);

                store.Restore(backup);

                Assert.AreEqual(2, store.GetProfiles().Count);
                Assert.AreEqual(second, store.DefaultProfileId);
                Assert.AreEqual("Two activity", store.DefaultProfile.Preset.Name);
            });
        }

        [TestMethod]
        public void Restore_InvalidBackup_DoesNotChangeCurrentStoreOrFile()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "profiles.xml");
                string backup = Path.Combine(directory, "bad-backup.xml");
                ProfileStore store = CreateStore(directory);
                string active = store.ActiveProfileId;
                string priorStore = File.ReadAllText(path);
                File.WriteAllText(backup, "<NEXRPCProfiles><SchemaVersion>88</SchemaVersion></NEXRPCProfiles>");

                Assert.ThrowsException<InvalidDataException>(() => store.Restore(backup));

                Assert.AreEqual(active, store.ActiveProfileId);
                Assert.AreEqual(priorStore, File.ReadAllText(path));
            });
        }

        private static ProfileStore CreateStore(string directory)
        {
            return ProfileStore.LoadOrCreate(Path.Combine(directory, "profiles.xml"), CreatePreset("Starting activity"));
        }

        private static Preset CreatePreset(string name)
        {
            return new Preset
            {
                ID = "123456789012345678",
                Type = 0,
                Display = 0,
                Name = name,
                Details = "Profile details",
                Timestamps = (int)TimestampType.SinceStartup,
                CustomTimestamp = new DateTime(2024, 1, 1),
                CustomTimestampEnd = new DateTime(2024, 1, 2),
                PartySize = 2,
                PartyMax = 4
            };
        }

        private static void WithTemporaryDirectory(Action<string> test)
        {
            string directory = Path.Combine(Path.GetTempPath(), "NEXRPC-ProfileTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                test(directory);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }
    }
}
