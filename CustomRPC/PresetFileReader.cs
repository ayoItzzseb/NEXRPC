using DiscordRPC;
using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace CustomRPC
{
    /// <summary>
    /// Reads and validates legacy .crp XML presets without changing application state.
    /// The caller retains ownership of the input stream.
    /// </summary>
    internal static class PresetFileReader
    {
        internal const long MaximumFileBytes = 1024 * 1024;
        private const long MaximumDocumentCharacters = 1024 * 1024;

        internal static Preset Read(Stream input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            var readerSettings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumDocumentCharacters,
                MaxCharactersFromEntities = 1024,
                CloseInput = false
            };

            Preset preset;
            using (var boundedInput = new MemoryStream())
            {
                CopyWithLimit(input, boundedInput);
                boundedInput.Position = 0;

                using (var reader = XmlReader.Create(boundedInput, readerSettings))
                {
                    var serializer = new XmlSerializer(typeof(Preset)); // Preserve the existing XML preset format.
                    preset = (Preset)serializer.Deserialize(reader);
                }
            }

            Validate(preset);
            return preset;
        }

        private static void CopyWithLimit(Stream input, Stream output)
        {
            byte[] buffer = new byte[8192];
            long totalBytes = 0;

            while (true)
            {
                int read = input.Read(buffer, 0, buffer.Length);
                if (read == 0)
                    return;

                totalBytes += read;
                if (totalBytes > MaximumFileBytes)
                    throw new InvalidDataException("The preset file is larger than the 1 MiB import limit.");

                output.Write(buffer, 0, read);
            }
        }

        private static void Validate(Preset preset)
        {
            if (preset.ID != null &&
                (preset.ID.Length > 32 || Array.Exists(preset.ID.ToCharArray(), character => character < '0' || character > '9')))
                throw new InvalidDataException("The application ID must contain only digits and be no longer than 32 characters.");

            if (!Enum.IsDefined(typeof(ActivityType), preset.Type) ||
                !Enum.IsDefined(typeof(StatusDisplayType), preset.Display) ||
                !Enum.IsDefined(typeof(TimestampType), preset.Timestamps))
                throw new InvalidDataException("The preset contains an unsupported activity, display, or timestamp type.");

            if (preset.PartySize < 0 || preset.PartySize > 10000 || preset.PartyMax < 0 || preset.PartyMax > 10000 ||
                (preset.PartyMax > 0 && preset.PartySize > preset.PartyMax))
                throw new InvalidDataException("The preset contains an invalid party size.");

            if (preset.Timestamps == (int)TimestampType.Custom && preset.CustomTimestampEndEnabled &&
                preset.CustomTimestampEnd <= preset.CustomTimestamp)
                throw new InvalidDataException("The custom end timestamp must be later than its start timestamp.");
        }
    }
}
