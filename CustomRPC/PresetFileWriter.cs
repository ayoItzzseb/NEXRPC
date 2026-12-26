using System;
using System.IO;
using System.Xml.Serialization;

namespace CustomRPC
{
    /// <summary>
    /// Writes legacy .crp files through a same-directory temporary file so a failed
    /// serialization never truncates or partially replaces an existing preset.
    /// </summary>
    internal static class PresetFileWriter
    {
        internal static void Write(string path, Preset preset)
        {
            WriteAtomically(path, stream => new XmlSerializer(typeof(Preset)).Serialize(stream, preset));
        }

        internal static void WriteAtomically(string path, Action<Stream> writeContent)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A destination path is required.", nameof(path));
            if (writeContent == null)
                throw new ArgumentNullException(nameof(writeContent));

            string fullPath = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(fullPath);
            string fileName = Path.GetFileName(fullPath);
            string temporaryPath = Path.Combine(directory, "." + fileName + "." + Guid.NewGuid().ToString("N") + ".tmp");

            try
            {
                using (var temporaryFile = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    writeContent(temporaryFile);
                    temporaryFile.Flush(true);
                }

                if (File.Exists(fullPath))
                    File.Replace(temporaryPath, fullPath, null);
                else
                    File.Move(temporaryPath, fullPath);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }
    }
}
