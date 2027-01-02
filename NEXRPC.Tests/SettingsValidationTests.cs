using CustomRPC;
using CustomRPC.Properties;
using DiscordRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace NEXRPC.Tests
{
    [TestClass]
    public class SettingsValidationTests
    {
        [TestMethod]
        public void Normalize_ReplacesInvalidValuesWithSafeDefaults()
        {
            var settings = new Settings
            {
                id = "123x",
                type = int.MaxValue,
                display = int.MaxValue,
                timestamps = (int)TimestampType.Custom,
                partySize = 10001,
                partyMax = 3,
                customTimestamp = new DateTime(2020, 1, 2),
                customTimestampEnd = new DateTime(2020, 1, 2),
                customTimestampEndEnabled = true,
                language = "not a culture",
                ignoreVersion = "not a version",
                pipe = 10
            };

            var changed = SettingsValidation.Normalize(settings);

            CollectionAssert.AreEquivalent(new[]
            {
                "id", "type", "display", "partySize", "customTimestampEndEnabled",
                "language", "ignoreVersion", "pipe"
            }, changed.ToArray());
            Assert.AreEqual(string.Empty, settings.id);
            Assert.AreEqual((int)ActivityType.Playing, settings.type);
            Assert.AreEqual((int)StatusDisplayType.Name, settings.display);
            Assert.AreEqual((int)TimestampType.Custom, settings.timestamps);
            Assert.AreEqual(0m, settings.partySize);
            Assert.AreEqual(3m, settings.partyMax);
            Assert.IsFalse(settings.customTimestampEndEnabled);
            Assert.AreEqual("auto", settings.language);
            Assert.AreEqual(string.Empty, settings.ignoreVersion);
            Assert.AreEqual(-1m, settings.pipe);
        }

        [TestMethod]
        public void Normalize_PreservesValidLegacySettings()
        {
            var settings = new Settings
            {
                id = "123456789012345678",
                type = (int)ActivityType.Watching,
                display = (int)StatusDisplayType.Details,
                timestamps = (int)TimestampType.SincePresenceUpdate,
                partySize = 2,
                partyMax = 4,
                language = "auto",
                ignoreVersion = "v1.2",
                pipe = 9
            };

            var changed = SettingsValidation.Normalize(settings);

            Assert.AreEqual(0, changed.Count);
            Assert.AreEqual("123456789012345678", settings.id);
            Assert.AreEqual((int)ActivityType.Watching, settings.type);
            Assert.AreEqual((int)TimestampType.SincePresenceUpdate, settings.timestamps);
            Assert.AreEqual(2m, settings.partySize);
            Assert.AreEqual(4m, settings.partyMax);
            Assert.AreEqual("v1.2", settings.ignoreVersion);
            Assert.AreEqual(9m, settings.pipe);
        }

        [TestMethod]
        public void Normalize_RaisesPartyMaximumToPreserveLegacyPartySize()
        {
            var settings = new Settings { partySize = 8, partyMax = 4 };

            var changed = SettingsValidation.Normalize(settings);

            CollectionAssert.AreEqual(new[] { "partyMax" }, changed.ToArray());
            Assert.AreEqual(8m, settings.partySize);
            Assert.AreEqual(8m, settings.partyMax);
        }
    }
}
