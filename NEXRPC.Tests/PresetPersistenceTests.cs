using CustomRPC;
using CustomRPC.Properties;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text;

namespace NEXRPC.Tests
{
    [TestClass]
    public class PresetPersistenceTests
    {
        [TestMethod]
        public void Apply_WhenPersistenceSucceeds_CommitsPresetAndPreservesUnrelatedSettings()
        {
            var settings = new Settings
            {
                name = "Before",
                details = "Previous details",
                button2URL = "https://old.example/",
                analytics = false
            };
            Preset preset = CreatePreset();
            int persistCalls = 0;

            bool applied = PresetSettingsTransaction.Apply(settings, preset, () =>
            {
                persistCalls++;
                return true;
            });

            Assert.IsTrue(applied);
            Assert.AreEqual(1, persistCalls);
            Assert.AreEqual(preset.Name, settings.name);
            Assert.AreEqual(preset.Details, settings.details);
            Assert.AreEqual(preset.Button2URL, settings.button2URL);
            Assert.IsFalse(settings.analytics, "Import must not overwrite non-presence settings.");
        }

        [TestMethod]
        public void Apply_WhenPersistenceFails_RestoresAllPresenceSettings()
        {
            var settings = new Settings
            {
                id = "987654321",
                type = 2,
                display = 1,
                name = "Before",
                details = "Old details",
                detailsURL = "https://old.example/details",
                state = "Old state",
                stateURL = "https://old.example/state",
                partySize = 7,
                partyMax = 9,
                timestamps = 3,
                customTimestamp = new DateTime(2020, 1, 2),
                customTimestampEndEnabled = true,
                customTimestampEnd = new DateTime(2020, 1, 3),
                largeKey = "old-large",
                largeText = "old large text",
                largeURL = "https://old.example/large",
                smallKey = "old-small",
                smallText = "old small text",
                smallURL = "https://old.example/small",
                button1Text = "old button 1",
                button1URL = "https://old.example/one",
                button2Text = "old button 2",
                button2URL = "https://old.example/two"
            };
            Preset previous = PresetSettingsTransaction.CreatePreset(settings);

            bool applied = PresetSettingsTransaction.Apply(settings, CreatePreset(), () => false);

            Assert.IsFalse(applied);
            AssertPresetEquals(previous, PresetSettingsTransaction.CreatePreset(settings));
        }

        [TestMethod]
        public void Apply_WhenPersistenceThrows_RestoresSettingsAndRethrows()
        {
            var settings = new Settings { name = "Existing" };
            Preset previous = PresetSettingsTransaction.CreatePreset(settings);

            Assert.ThrowsException<IOException>(() => PresetSettingsTransaction.Apply(
                settings,
                CreatePreset(),
                () => { throw new IOException("simulated persistence failure"); }));

            AssertPresetEquals(previous, PresetSettingsTransaction.CreatePreset(settings));
        }

        [TestMethod]
        public void Write_ReplacesExistingFileWithCompleteLegacyPreset()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "activity.crp");
                File.WriteAllText(path, "previous contents", Encoding.UTF8);

                PresetFileWriter.Write(path, CreatePreset());

                using (var input = File.OpenRead(path))
                {
                    Preset written = PresetFileReader.Read(input);
                    Assert.AreEqual("Imported name", written.Name);
                    Assert.AreEqual("Imported button", written.Button2Text);
                    Assert.AreEqual("https://example.org/button", written.Button2URL);
                }
                Assert.AreEqual(1, Directory.GetFiles(directory).Length, "Temporary export files should be removed after commit.");
            });
        }

        [TestMethod]
        public void Write_WhenSerializationFails_PreservesExistingFileAndCleansTemporaryFile()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = Path.Combine(directory, "activity.crp");
                const string original = "known-good preset bytes";
                File.WriteAllText(path, original, Encoding.UTF8);

                Assert.ThrowsException<InvalidOperationException>(() => PresetFileWriter.WriteAtomically(path, stream =>
                {
                    byte[] partialOutput = Encoding.UTF8.GetBytes("partial output");
                    stream.Write(partialOutput, 0, partialOutput.Length);
                    throw new InvalidOperationException("simulated serializer failure");
                }));

                Assert.AreEqual(original, File.ReadAllText(path, Encoding.UTF8));
                Assert.AreEqual(1, Directory.GetFiles(directory).Length, "Failed temporary exports should be cleaned up.");
            });
        }

        private static Preset CreatePreset()
        {
            return new Preset
            {
                ID = "123456789012345678",
                Type = 0,
                Display = 0,
                Name = "Imported name",
                Details = "Imported details",
                DetailsURL = "https://example.org/details",
                State = "Imported state",
                StateURL = "https://example.org/state",
                PartySize = 2,
                PartyMax = 4,
                Timestamps = (int)TimestampType.SinceStartup,
                CustomTimestamp = new DateTime(2024, 2, 3),
                CustomTimestampEndEnabled = true,
                CustomTimestampEnd = new DateTime(2024, 2, 4),
                LargeKey = "large-key",
                LargeText = "large text",
                LargeURL = "https://example.org/large",
                SmallKey = "small-key",
                SmallText = "small text",
                SmallURL = "https://example.org/small",
                Button1Text = "Button one",
                Button1URL = "https://example.org/one",
                Button2Text = "Imported button",
                Button2URL = "https://example.org/button"
            };
        }

        private static void AssertPresetEquals(Preset expected, Preset actual)
        {
            Assert.AreEqual(expected.ID, actual.ID);
            Assert.AreEqual(expected.Type, actual.Type);
            Assert.AreEqual(expected.Display, actual.Display);
            Assert.AreEqual(expected.Name, actual.Name);
            Assert.AreEqual(expected.Details, actual.Details);
            Assert.AreEqual(expected.DetailsURL, actual.DetailsURL);
            Assert.AreEqual(expected.State, actual.State);
            Assert.AreEqual(expected.StateURL, actual.StateURL);
            Assert.AreEqual(expected.PartySize, actual.PartySize);
            Assert.AreEqual(expected.PartyMax, actual.PartyMax);
            Assert.AreEqual(expected.Timestamps, actual.Timestamps);
            Assert.AreEqual(expected.CustomTimestamp, actual.CustomTimestamp);
            Assert.AreEqual(expected.CustomTimestampEndEnabled, actual.CustomTimestampEndEnabled);
            Assert.AreEqual(expected.CustomTimestampEnd, actual.CustomTimestampEnd);
            Assert.AreEqual(expected.LargeKey, actual.LargeKey);
            Assert.AreEqual(expected.LargeText, actual.LargeText);
            Assert.AreEqual(expected.LargeURL, actual.LargeURL);
            Assert.AreEqual(expected.SmallKey, actual.SmallKey);
            Assert.AreEqual(expected.SmallText, actual.SmallText);
            Assert.AreEqual(expected.SmallURL, actual.SmallURL);
            Assert.AreEqual(expected.Button1Text, actual.Button1Text);
            Assert.AreEqual(expected.Button1URL, actual.Button1URL);
            Assert.AreEqual(expected.Button2Text, actual.Button2Text);
            Assert.AreEqual(expected.Button2URL, actual.Button2URL);
        }

        private static void WithTemporaryDirectory(Action<string> test)
        {
            string directory = Path.Combine(Path.GetTempPath(), "NEXRPC-PresetTests-" + Guid.NewGuid().ToString("N"));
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
