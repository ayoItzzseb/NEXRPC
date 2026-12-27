using CustomRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace NEXRPC.Tests
{
    [TestClass]
    public class SettingsRecoveryTests
    {
        [TestMethod]
        public void CreateCorruptSettingsBackup_CopiesOriginalWithoutDeletingIt()
        {
            string directory = CreateTempDirectory();
            try
            {
                string sourcePath = Path.Combine(directory, "user.config");
                byte[] original = { 0x3C, 0x78, 0x6D, 0x6C, 0xFF, 0x00 };
                File.WriteAllBytes(sourcePath, original);

                string backupPath = SettingsRecovery.CreateCorruptSettingsBackup(sourcePath);

                Assert.IsTrue(File.Exists(sourcePath), "Recovery backup creation must not delete the source file.");
                Assert.IsTrue(File.Exists(backupPath));
                CollectionAssert.AreEqual(original, File.ReadAllBytes(backupPath));
                Assert.IsTrue(backupPath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void CreateCorruptSettingsBackup_RejectsOversizedFileWithoutChangingIt()
        {
            string directory = CreateTempDirectory();
            try
            {
                string sourcePath = Path.Combine(directory, "user.config");
                using (var source = new FileStream(sourcePath, FileMode.CreateNew, FileAccess.Write))
                    source.SetLength(SettingsRecovery.MaximumBackupBytes + 1);

                Assert.ThrowsException<InvalidDataException>(
                    () => SettingsRecovery.CreateCorruptSettingsBackup(sourcePath));
                Assert.IsTrue(File.Exists(sourcePath));
                Assert.AreEqual(SettingsRecovery.MaximumBackupBytes + 1, new FileInfo(sourcePath).Length);
                Assert.AreEqual(1, Directory.GetFiles(directory).Length);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static string CreateTempDirectory()
        {
            string path = Path.Combine(Path.GetTempPath(), "NEXRPC-SettingsTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
