using System;
using System.Collections.Generic;
using CustomRPC.Properties;

namespace CustomRPC
{
    /// <summary>
    /// Maps validated legacy presets to the current settings and restores the prior
    /// presence values if persistence fails, so callers never expose a half-applied import.
    /// </summary>
    internal static class PresetSettingsTransaction
    {
        private static readonly string[] PresenceSettingNames =
        {
            "id", "type", "display", "name", "details", "detailsURL", "state", "stateURL",
            "partySize", "partyMax", "timestamps", "customTimestamp", "customTimestampEndEnabled",
            "customTimestampEnd", "largeKey", "largeText", "largeURL", "smallKey", "smallText",
            "smallURL", "button1Text", "button1URL", "button2Text", "button2URL"
        };

        internal static Preset CreatePreset(Settings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            return new Preset
            {
                ID = settings.id,
                Type = settings.type,
                Display = settings.display,
                Name = settings.name,
                Details = settings.details,
                DetailsURL = settings.detailsURL,
                State = settings.state,
                StateURL = settings.stateURL,
                PartySize = checked((int)settings.partySize),
                PartyMax = checked((int)settings.partyMax),
                Timestamps = settings.timestamps,
                CustomTimestamp = settings.customTimestamp,
                CustomTimestampEndEnabled = settings.customTimestampEndEnabled,
                CustomTimestampEnd = settings.customTimestampEnd,
                LargeKey = settings.largeKey,
                LargeText = settings.largeText,
                LargeURL = settings.largeURL,
                SmallKey = settings.smallKey,
                SmallText = settings.smallText,
                SmallURL = settings.smallURL,
                Button1Text = settings.button1Text,
                Button1URL = settings.button1URL,
                Button2Text = settings.button2Text,
                Button2URL = settings.button2URL
            };
        }

        internal static bool Apply(Settings settings, Preset preset, Func<bool> persist)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            if (persist == null)
                throw new ArgumentNullException(nameof(persist));

            var previousValues = new Dictionary<string, object>(PresenceSettingNames.Length, StringComparer.Ordinal);
            foreach (string settingName in PresenceSettingNames)
                previousValues.Add(settingName, settings[settingName]);

            try
            {
                settings.id = preset.ID ?? string.Empty;
                settings.type = preset.Type;
                settings.display = preset.Display;
                settings.name = preset.Name ?? string.Empty;
                settings.details = preset.Details ?? string.Empty;
                settings.detailsURL = preset.DetailsURL ?? string.Empty;
                settings.state = preset.State ?? string.Empty;
                settings.stateURL = preset.StateURL ?? string.Empty;
                settings.partySize = preset.PartySize;
                settings.partyMax = preset.PartyMax;
                settings.timestamps = preset.Timestamps;
                settings.customTimestamp = preset.CustomTimestamp;
                settings.customTimestampEndEnabled = preset.CustomTimestampEndEnabled;
                settings.customTimestampEnd = preset.CustomTimestampEnd;
                settings.largeKey = preset.LargeKey ?? string.Empty;
                settings.largeText = preset.LargeText ?? string.Empty;
                settings.largeURL = preset.LargeURL ?? string.Empty;
                settings.smallKey = preset.SmallKey ?? string.Empty;
                settings.smallText = preset.SmallText ?? string.Empty;
                settings.smallURL = preset.SmallURL ?? string.Empty;
                settings.button1Text = preset.Button1Text ?? string.Empty;
                settings.button1URL = preset.Button1URL ?? string.Empty;
                settings.button2Text = preset.Button2Text ?? string.Empty;
                settings.button2URL = preset.Button2URL ?? string.Empty;

                if (persist())
                    return true;

                Restore(settings, previousValues);
                return false;
            }
            catch
            {
                Restore(settings, previousValues);
                throw;
            }
        }

        private static void Restore(Settings settings, IDictionary<string, object> previousValues)
        {
            foreach (string settingName in PresenceSettingNames)
                settings[settingName] = previousValues[settingName];
        }
    }
}
