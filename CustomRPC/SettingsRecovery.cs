using System;
using System.IO;

namespace CustomRPC
{
    internal static class SettingsRecovery
    {
        internal const long MaximumBackupBytes = 16L * 1024L * 1024L;

        internal static string CreateCorruptSettingsBackup(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
                throw new ArgumentException("A settings file path is required.", nameof(sourcePath));

            string fullSourcePath = Path.GetFullPath(sourcePath);
            var source = new FileInfo(fullSourcePath);
            if (!source.Exists)
                throw new FileNotFoundException("The corrupt settings file could not be found.", fullSourcePath);
            if (source.Length > MaximumBackupBytes)
                throw new InvalidDataException("The corrupt settings file is too large to back up safely.");

            string backupPath = fullSourcePath + ".corrupt-" + Guid.NewGuid().ToString("N") + ".bak";
            string temporaryPath = backupPath + ".tmp";
            try
            {
                File.Copy(fullSourcePath, temporaryPath, false);
                if (new FileInfo(temporaryPath).Length != source.Length)
                    throw new IOException("The settings backup size does not match the original file.");

                File.Move(temporaryPath, backupPath);
                return backupPath;
            }
            catch
            {
                try
                {
                    if (File.Exists(temporaryPath))
                        File.Delete(temporaryPath);
                }
                catch
                {
                }

                throw;
            }
        }
    }
}
