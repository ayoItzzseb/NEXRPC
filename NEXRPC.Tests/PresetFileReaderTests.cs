using CustomRPC;
using CustomRPC.Properties;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace NEXRPC.Tests
{
    [TestClass]
    public class PresetFileReaderTests
    {
        [TestMethod]
        public void CrashReportConsent_DefaultsToOff()
        {
            Assert.IsFalse(Settings.Default.crashReports);
        }

        [TestMethod]
        public void Read_PreservesLegacyPresetFieldsAndLeavesStreamOpen()
        {
            var original = new Preset
            {
                ID = "123456789012345678",
                Type = 0,
                Display = 0,
                Name = "Legacy preset",
                Details = "Example details",
                Timestamps = (int)TimestampType.SinceStartup
            };

            using (MemoryStream stream = Serialize(original))
            {
                Preset actual = PresetFileReader.Read(stream);

                Assert.AreEqual(original.ID, actual.ID);
                Assert.AreEqual(original.Name, actual.Name);
                Assert.AreEqual(original.Details, actual.Details);
                Assert.IsTrue(stream.CanRead, "The parser must leave stream ownership with its caller.");
            }
        }

        [TestMethod]
        public void Read_RejectsFilesLargerThanOneMiB()
        {
            using (var stream = new MemoryStream(new byte[(int)(PresetFileReader.MaximumFileBytes + 1)]))
            {
                Assert.ThrowsException<InvalidDataException>(() => PresetFileReader.Read(stream));
            }
        }

        [TestMethod]
        public void Read_AcceptsValidNonSeekableLegacyPreset()
        {
            var original = new Preset
            {
                ID = "123456789012345678",
                Type = 0,
                Display = 0,
                Name = "Non-seekable legacy preset",
                Timestamps = (int)TimestampType.SinceStartup
            };
            using (MemoryStream serialized = Serialize(original))
            using (var stream = new NonSeekableReadStream(serialized.ToArray()))
            {
                Preset actual = PresetFileReader.Read(stream);

                Assert.AreEqual(original.Name, actual.Name);
                Assert.IsTrue(stream.CanRead, "The parser must leave stream ownership with its caller.");
            }
        }

        [TestMethod]
        public void Read_RejectsNonSeekableInputLargerThanOneMiB()
        {
            using (var stream = new NonSeekableReadStream(new byte[(int)(PresetFileReader.MaximumFileBytes + 1)]))
            {
                Assert.ThrowsException<InvalidDataException>(() => PresetFileReader.Read(stream));
                Assert.IsTrue(stream.CanRead, "The parser must leave stream ownership with its caller on failure too.");
            }
        }

        [TestMethod]
        public void Read_RejectsDtdDeclarations()
        {
            const string xml = "<!DOCTYPE Preset [<!ENTITY content 'unsafe'>]><Preset><Name>&content;</Name></Preset>";
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
            {
                try
                {
                    PresetFileReader.Read(stream);
                    Assert.Fail("DTD-bearing presets must be rejected.");
                }
                catch (Exception exception)
                {
                    Assert.IsTrue(exception is XmlException || exception.InnerException is XmlException,
                        "Expected an XML parser error when DTD processing is prohibited.");
                }
            }
        }

        [TestMethod]
        public void Read_RejectsUnsupportedEnumValues()
        {
            var preset = new Preset
            {
                Type = int.MaxValue,
                Display = 0,
                Timestamps = (int)TimestampType.SinceStartup
            };

            using (MemoryStream stream = Serialize(preset))
            {
                Assert.ThrowsException<InvalidDataException>(() => PresetFileReader.Read(stream));
            }
        }

        [TestMethod]
        public void Read_RejectsInconsistentPartySizes()
        {
            var preset = new Preset
            {
                Type = 0,
                Display = 0,
                Timestamps = (int)TimestampType.SinceStartup,
                PartySize = 5,
                PartyMax = 4
            };

            using (MemoryStream stream = Serialize(preset))
            {
                Assert.ThrowsException<InvalidDataException>(() => PresetFileReader.Read(stream));
            }
        }

        private static MemoryStream Serialize(Preset preset)
        {
            var stream = new MemoryStream();
            new XmlSerializer(typeof(Preset)).Serialize(stream, preset);
            stream.Position = 0;
            return stream;
        }

        private sealed class NonSeekableReadStream : Stream
        {
            private readonly MemoryStream inner;

            public NonSeekableReadStream(byte[] data)
            {
                inner = new MemoryStream(data, writable: false);
            }

            public override bool CanRead { get { return inner.CanRead; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) { return inner.Read(buffer, offset, count); }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    inner.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
