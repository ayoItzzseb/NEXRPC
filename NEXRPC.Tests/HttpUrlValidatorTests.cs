using CustomRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text;
using System.Xml.Serialization;

namespace NEXRPC.Tests
{
    [TestClass]
    public class HttpUrlValidatorTests
    {
        [TestMethod]
        public void TryNormalize_AcceptsHttpHttpsAndLegacySchemeLessUrls()
        {
            string normalized;

            Assert.IsTrue(HttpUrlValidator.TryNormalize("https://example.com/path?q=1#part", 512, out normalized));
            Assert.AreEqual("https://example.com/path?q=1#part", normalized);

            Assert.IsTrue(HttpUrlValidator.TryNormalize("HTTP://EXAMPLE.COM", 512, out normalized));
            Assert.AreEqual("http", new Uri(normalized).Scheme);
            Assert.AreEqual("example.com", new Uri(normalized).Host);

            Assert.IsTrue(HttpUrlValidator.TryNormalize("example.com/path", 512, out normalized));
            Assert.AreEqual("https://example.com/path", normalized);

            Assert.IsTrue(HttpUrlValidator.TryNormalize("localhost:8080/path", 512, out normalized));
            Assert.AreEqual("https://localhost:8080/path", normalized);

            Assert.IsTrue(HttpUrlValidator.TryNormalize("https://example.com:8443/path", 512, out normalized));
            Assert.AreEqual(8443, new Uri(normalized).Port);

            Assert.IsTrue(HttpUrlValidator.TryNormalize("https://bücher.de/path", 512, out normalized));
            Assert.AreEqual("xn--bcher-kva.de", new Uri(normalized).IdnHost);
        }

        [TestMethod]
        public void TryNormalize_RejectsUnsupportedOrMalformedTargets()
        {
            string[] invalid =
            {
                "ftp://example.com/file",
                "file:///C:/secret.txt",
                "javascript:alert(1)",
                "javascript://example.com/path",
                "data:text/html,hello",
                "https:example.com",
                "https:///path",
                "https://",
                "https://?query=value",
                "https://example.com:bad/path",
                "https://example.com:99999/path",
                "https://user:password@example.com/path",
                "https://example.com\\@evil.test/path",
                "\nhttps://example.com"
            };

            foreach (string value in invalid)
            {
                string normalized;
                Assert.IsFalse(HttpUrlValidator.TryNormalize(value, 512, out normalized), "Unexpectedly accepted: " + value);
                Assert.AreEqual(string.Empty, normalized);
            }
        }

        [TestMethod]
        public void TryNormalize_AllowsOptionalEmptyValuesAndNeverTruncates()
        {
            string normalized;
            Assert.IsTrue(HttpUrlValidator.TryNormalize(null, 0, out normalized));
            Assert.AreEqual(string.Empty, normalized);
            Assert.IsTrue(HttpUrlValidator.TryNormalize("  ", 0, out normalized));
            Assert.AreEqual(string.Empty, normalized);

            Assert.IsTrue(HttpUrlValidator.TryNormalize("example.com/path", 512, out normalized));
            int exactLength = normalized.Length;
            Assert.IsTrue(HttpUrlValidator.TryNormalize("example.com/path", exactLength, out normalized));
            Assert.IsFalse(HttpUrlValidator.TryNormalize("example.com/path", exactLength - 1, out normalized));
            Assert.AreEqual(string.Empty, normalized, "An over-limit URL must fail rather than return a truncated prefix.");
        }

        [TestMethod]
        public void Read_PreservesLegacySchemeLessButtonUrlForUseTimeNormalization()
        {
            var preset = new Preset
            {
                Type = 0,
                Display = 0,
                Timestamps = 0,
                Button1Text = "Open site",
                Button1URL = "example.com/legacy"
            };

            using (var stream = new MemoryStream())
            {
                new XmlSerializer(typeof(Preset)).Serialize(stream, preset);
                stream.Position = 0;
                Preset actual = PresetFileReader.Read(stream);

                Assert.AreEqual("example.com/legacy", actual.Button1URL,
                    "Import must preserve the original preset field; normalization happens only when the URL is used.");
            }

            string normalized;
            Assert.IsTrue(HttpUrlValidator.TryNormalize(preset.Button1URL, 512, out normalized));
            Assert.AreEqual("https://example.com/legacy", normalized);
        }
    }
}
