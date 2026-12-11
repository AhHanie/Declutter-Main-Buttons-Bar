using System;
using System.Collections.Generic;

namespace Declutter_Main_Buttons_Bar.Presets
{
    // Pure data model of a preset. Names/strings only - no Defs - so parsing and serializing
    // never depend on which mods are loaded, and a parsed preset can be validated before any
    // live setting is touched.
    internal sealed class PresetData
    {
        public const int CurrentFormatVersion = 1;
        public const int MaxNameLength = 40;

        // Metadata.
        public int formatVersion = CurrentFormatVersion;
        public string name;
        public DateTime? createdUtc;
        public string modVersion;
        public string gameVersion;
        public int screenWidth;

        // Buttons that existed when the preset was saved. Null when the file did not say.
        public List<string> knownButtons;

        // Scalars keyed by ModSettings field name.
        public readonly Dictionary<string, bool> boolScalars = new Dictionary<string, bool>();
        public readonly Dictionary<string, float> floatScalars = new Dictionary<string, float>();

        // Collections (def names).
        public readonly List<string> hiddenFromBarDefs = new List<string>();
        public readonly List<string> forceShowDefs = new List<string>();
        public readonly List<string> favoriteDefs = new List<string>();
        public readonly List<string> blacklistedFromMenuDefs = new List<string>();
        public readonly List<string> customOrderDefs = new List<string>();
        public readonly List<KeyValuePair<string, float>> freeSizeWidths = new List<KeyValuePair<string, float>>();
        public readonly List<KeyValuePair<string, float>> freeSizeXPositions = new List<KeyValuePair<string, float>>();
        public readonly List<KeyValuePair<string, bool>> minimizedOverrides = new List<KeyValuePair<string, bool>>();
        public readonly List<KeyValuePair<string, float>> widgetWidths = new List<KeyValuePair<string, float>>();
        public readonly List<KeyValuePair<string, float>> widgetXPositions = new List<KeyValuePair<string, float>>();
        public readonly List<PresetAppearance> appearances = new List<PresetAppearance>();
        public readonly List<PresetDropdown> dropdowns = new List<PresetDropdown>();

        // Non-fatal problems found while parsing (skipped elements). Not serialized.
        public int parseWarnings;

        public bool TryGetBool(string key, out bool value)
        {
            return boolScalars.TryGetValue(key, out value);
        }
    }

    internal sealed class PresetAppearance
    {
        public string def;
        public string customLabel;
        public string customDescription;
        public string iconPath;
        public bool showIcon = true;
        public bool preferIconOnly;
    }

    internal sealed class PresetDropdown
    {
        public string parent;
        public List<string> entries = new List<string>();
        public List<string> entryOrder = new List<string>();
    }

    // Header fields cached for the preset list. Intentionally does not keep the whole data.
    internal sealed class PresetMeta
    {
        public string name;
        public DateTime? createdUtc;
        public string modVersion;
        public string gameVersion;
        public int screenWidth;
        public int hiddenCount;
        public int widgetCount;
    }

    internal struct PresetApplyReport
    {
        public int skippedUnknownButtons;
        public int restartFlagsChanged;

        public bool RestartRequired => restartFlagsChanged > 0;
    }
}
