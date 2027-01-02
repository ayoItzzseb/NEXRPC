using CustomRPC.Properties;
using DiscordRPC;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace CustomRPC
{
    /// <summary>Normalizes typed but semantically invalid legacy settings before they reach the UI or RPC layer.</summary>
    internal static class SettingsValidation
    {
        private static readonly string[] StringSettingNames =
        {
            "id", "name", "details", "detailsURL", "state", "stateURL", "largeKey", "largeText",
            "largeURL", "smallKey", "smallText", "smallURL", "button1Text", "button1URL",
            "button2Text", "button2URL", "ignoreVersion", "language"
        };

        internal static IList<string> Normalize(Settings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var changed = new List<string>();
            foreach (string name in StringSettingNames)
            {
                if (settings[name] == null)
                {
                    settings[name] = name == "language" ? "auto" : string.Empty;
                    changed.Add(name);
                }
            }

            if (!IsValidApplicationId(settings.id))
                Set(settings, "id", string.Empty, changed);

            if (!Enum.IsDefined(typeof(ActivityType), settings.type))
                Set(settings, "type", (int)ActivityType.Playing, changed);

            if (!Enum.IsDefined(typeof(StatusDisplayType), settings.display))
                Set(settings, "display", (int)StatusDisplayType.Name, changed);

            if (!Enum.IsDefined(typeof(TimestampType), settings.timestamps))
                Set(settings, "timestamps", (int)TimestampType.SinceLastConnection, changed);

            if (!IsValidPartyValue(settings.partySize))
                Set(settings, "partySize", 0m, changed);

            if (!IsValidPartyValue(settings.partyMax))
                Set(settings, "partyMax", 0m, changed);

            if (settings.partyMax > 0 && settings.partySize > settings.partyMax)
                Set(settings, "partyMax", settings.partySize, changed);

            if (settings.customTimestampEndEnabled && settings.customTimestampEnd <= settings.customTimestamp)
                Set(settings, "customTimestampEndEnabled", false, changed);

            string language = settings.language;
            if (!IsValidCulture(language))
                Set(settings, "language", "auto", changed);
            else if (language.Equals("auto", StringComparison.OrdinalIgnoreCase) && language != "auto")
                Set(settings, "language", "auto", changed);

            if (!IsValidIgnoredVersion(settings.ignoreVersion))
                Set(settings, "ignoreVersion", string.Empty, changed);

            if (settings.pipe < -1 || settings.pipe > 9 || decimal.Truncate(settings.pipe) != settings.pipe)
                Set(settings, "pipe", -1m, changed);

            return changed.AsReadOnly();
        }

        private static bool IsValidApplicationId(string value)
        {
            if (string.IsNullOrEmpty(value))
                return true;
            if (value.Length > 32)
                return false;

            foreach (char character in value)
            {
                if (character < '0' || character > '9')
                    return false;
            }

            return true;
        }

        private static bool IsValidPartyValue(decimal value)
        {
            return value >= 0 && value <= 10000 && decimal.Truncate(value) == value;
        }

        private static bool IsValidCulture(string value)
        {
            if (value == null || value.Equals("auto", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            try
            {
                CultureInfo.GetCultureInfo(value);
                return true;
            }
            catch (CultureNotFoundException)
            {
                return false;
            }
        }

        private static bool IsValidIgnoredVersion(string value)
        {
            if (string.IsNullOrEmpty(value))
                return true;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            try
            {
                VersionHelper.GetVersion(value);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static void Set(Settings settings, string name, object value, ICollection<string> changed)
        {
            if (object.Equals(settings[name], value))
                return;

            settings[name] = value;
            changed.Add(name);
        }
    }
}
