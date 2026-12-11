using System;
using System.Collections.Generic;
using System.Linq;
using Declutter_Main_Buttons_Bar.Presets;
using RimWorld;
using UnityEngine;
using Verse;

namespace Declutter_Main_Buttons_Bar
{
    // Preset capture/apply. Lives in the ModSettings partial so it can reuse the private
    // resolvers, backing fields and cache rebuilders. No try/catch: Apply only assigns and does
    // silent-fail def lookups, and PresetData has already been parsed and validated.
    public partial class ModSettings
    {
        // ---------------------------------------------------------------- capture

        internal static PresetData CapturePreset(string name)
        {
            PresetData data = new PresetData
            {
                name = name,
                createdUtc = DateTime.UtcNow,
                modVersion = typeof(ModSettings).Assembly.GetName().Version.ToString(),
                gameVersion = VersionControl.CurrentVersionString,
                screenWidth = UI.screenWidth,
                knownButtons = MainButtonsCache.AllButtonsInOrder.Select(def => def.defName).ToList(),
            };

            for (int i = 0; i < PresetScalarCatalog.Bools.Count; i++)
            {
                data.boolScalars[PresetScalarCatalog.Bools[i].name] = PresetScalarCatalog.Bools[i].get();
            }

            for (int i = 0; i < PresetScalarCatalog.Floats.Count; i++)
            {
                data.floatScalars[PresetScalarCatalog.Floats[i].name] = PresetScalarCatalog.Floats[i].get();
            }

            data.hiddenFromBarDefs.AddRange(CaptureDefNames(hiddenFromBarDefs));
            data.forceShowDefs.AddRange(CaptureDefNames(forceShowDefs).OrderBy(n => n, StringComparer.Ordinal));
            data.favoriteDefs.AddRange(CaptureDefNames(favoriteDefs));
            data.blacklistedFromMenuDefs.AddRange(CaptureDefNames(blacklistedFromMenuDefs));
            data.customOrderDefs.AddRange(CaptureDefNames(customOrderDefs));

            AddSorted(data.freeSizeWidths, CaptureDefDictionary(freeSizeWidths));
            AddSorted(data.freeSizeXPositions, CaptureDefDictionary(freeSizeXPositions));
            AddSorted(data.minimizedOverrides, CaptureDefDictionary(minimizedOverrides));
            AddSorted(data.widgetWidths, widgetWidths.Where(kvp => MainBarWidgetIds.IsKnown(kvp.Key)));
            AddSorted(data.widgetXPositions, widgetXPositions.Where(kvp => MainBarWidgetIds.IsKnown(kvp.Key)));

            foreach (KeyValuePair<string, MainButtonAppearanceConfig> kvp in CaptureAppearanceDictionary(mainButtonAppearances).OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                data.appearances.Add(new PresetAppearance
                {
                    def = kvp.Key,
                    customLabel = kvp.Value.customLabel,
                    customDescription = kvp.Value.customDescription,
                    iconPath = kvp.Value.iconPath,
                    showIcon = kvp.Value.showIcon,
                    preferIconOnly = kvp.Value.preferIconOnly,
                });
            }

            for (int i = 0; i < dropdownConfigs.Count; i++)
            {
                MainButtonDropdownConfig config = dropdownConfigs[i];
                if (config == null || config.parent == null)
                {
                    continue;
                }

                List<string> entries = CaptureDefNames(config.entries);
                if (entries.Count == 0)
                {
                    continue;
                }

                data.dropdowns.Add(new PresetDropdown
                {
                    parent = config.parent.defName,
                    entries = entries,
                    entryOrder = CaptureDefNames(config.entryOrder),
                });
            }

            return data;
        }

        private static void AddSorted<T>(List<KeyValuePair<string, T>> target, IEnumerable<KeyValuePair<string, T>> source)
        {
            target.AddRange(source.OrderBy(kvp => kvp.Key, StringComparer.Ordinal));
        }

        // ---------------------------------------------------------------- inspection helpers

        // Distinct main-button names the preset references that are not installed right now.
        internal static int CountUnknownButtons(PresetData data)
        {
            HashSet<string> unknown = new HashSet<string>();

            void Check(string defName)
            {
                if (ResolveMainButtonDef(defName) == null)
                {
                    unknown.Add(defName);
                }
            }

            void CheckList(List<string> names)
            {
                for (int i = 0; i < names.Count; i++)
                {
                    Check(names[i]);
                }
            }

            CheckList(data.hiddenFromBarDefs);
            CheckList(data.forceShowDefs);
            CheckList(data.favoriteDefs);
            CheckList(data.blacklistedFromMenuDefs);
            CheckList(data.customOrderDefs);
            foreach (KeyValuePair<string, float> kvp in data.freeSizeWidths) Check(kvp.Key);
            foreach (KeyValuePair<string, float> kvp in data.freeSizeXPositions) Check(kvp.Key);
            foreach (KeyValuePair<string, bool> kvp in data.minimizedOverrides) Check(kvp.Key);
            for (int i = 0; i < data.appearances.Count; i++)
            {
                Check(data.appearances[i].def);
            }

            for (int i = 0; i < data.dropdowns.Count; i++)
            {
                Check(data.dropdowns[i].parent);
                CheckList(data.dropdowns[i].entries);
                CheckList(data.dropdowns[i].entryOrder);
            }

            return unknown.Count;
        }

        private static int CountBits(int value)
        {
            int count = 0;
            while (value != 0)
            {
                count += value & 1;
                value >>= 1;
            }

            return count;
        }

        private static int LiveRestartFlagMask()
        {
            int mask = 0;
            for (int i = 0; i < PresetScalarCatalog.RestartOnlyFlags.Length; i++)
            {
                string flag = PresetScalarCatalog.RestartOnlyFlags[i];
                PresetScalarCatalog.BoolEntry entry = PresetScalarCatalog.Bools.Find(e => e.name == flag);
                if (entry != null && entry.get())
                {
                    mask |= 1 << i;
                }
            }

            return mask;
        }

        // A flag a preset does not mention falls back to its default (true) on apply.
        private static int PresetRestartFlagMask(PresetData data)
        {
            int mask = 0;
            for (int i = 0; i < PresetScalarCatalog.RestartOnlyFlags.Length; i++)
            {
                if (!data.TryGetBool(PresetScalarCatalog.RestartOnlyFlags[i], out bool value) || value)
                {
                    mask |= 1 << i;
                }
            }

            return mask;
        }

        // How many of the five restart-only patch toggles loading this preset would change.
        internal static int CountRestartFlagChanges(PresetData data)
        {
            return CountBits(LiveRestartFlagMask() ^ PresetRestartFlagMask(data));
        }

        // ---------------------------------------------------------------- apply

        internal static void ApplyPreset(PresetData data, out PresetApplyReport report)
        {
            report = new PresetApplyReport
            {
                skippedUnknownButtons = CountUnknownButtons(data),
                restartFlagsChanged = CountRestartFlagChanges(data),
            };

            // Everything not mentioned by the preset falls back to its default.
            ResetProfileToDefaults();

            for (int i = 0; i < PresetScalarCatalog.Bools.Count; i++)
            {
                PresetScalarCatalog.BoolEntry entry = PresetScalarCatalog.Bools[i];
                if (data.boolScalars.TryGetValue(entry.name, out bool value))
                {
                    entry.set(value);
                }
            }

            for (int i = 0; i < PresetScalarCatalog.Floats.Count; i++)
            {
                PresetScalarCatalog.FloatEntry entry = PresetScalarCatalog.Floats[i];
                if (data.floatScalars.TryGetValue(entry.name, out float value) && IsFinite(value))
                {
                    entry.set(value);
                }
            }

            // Same silent-drop and dedupe semantics as PostLoadInit; unknown buttons were counted above.
            bool ignored = false;
            hiddenFromBarDefs = ResolveDefList(data.hiddenFromBarDefs, ref ignored);
            forceShowDefs = ResolveDefSet(data.forceShowDefs, ref ignored);
            favoriteDefs = ResolveDefList(data.favoriteDefs, ref ignored);
            blacklistedFromMenuDefs = ResolveDefList(data.blacklistedFromMenuDefs, ref ignored);
            if (data.customOrderDefs.Count > 0)
            {
                customOrderDefs = ResolveDefList(data.customOrderDefs, ref ignored);
            }

            freeSizeWidths = ResolveDefDictionary(ToFloatDictionary(data.freeSizeWidths, positiveOnly: true), ref ignored);
            freeSizeXPositions = ResolveDefDictionary(ToFloatDictionary(data.freeSizeXPositions, positiveOnly: false), ref ignored);
            minimizedOverrides = ResolveDefDictionary(ToBoolDictionary(data.minimizedOverrides), ref ignored);

            widgetWidths = ToFloatDictionary(data.widgetWidths, positiveOnly: true)
                .Where(kvp => MainBarWidgetIds.IsKnown(kvp.Key))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
            widgetXPositions = ToFloatDictionary(data.widgetXPositions, positiveOnly: false)
                .Where(kvp => MainBarWidgetIds.IsKnown(kvp.Key))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

            mainButtonAppearances = ResolveAppearanceDictionary(BuildAppearanceDictionary(data.appearances), ref ignored);
            dropdownConfigs = BuildDropdownConfigs(data.dropdowns);

            ClampProfileValues();
            NormalizeProfileExclusions();

            // Presets only: if a hand-edited file enables both layout modes, advanced wins
            // (matches the settings UI order).
            if (useAdvancedEditMode && useFixedWidthMode)
            {
                useFixedWidthMode = false;
            }

            NormalizeDropdownConfigs();
            RebuildCaches();
            EnsureCustomOrderCoverage();

            // Buttons the preset never saw: hidden when the preset itself opts into that policy.
            if (defaultNewButtonsToHidden && data.knownButtons != null)
            {
                HashSet<string> known = new HashSet<string>(data.knownButtons);
                List<MainButtonDef> allButtons = MainButtonsCache.AllButtonsInOrder;
                for (int i = 0; i < allButtons.Count; i++)
                {
                    MainButtonDef def = allButtons[i];
                    if (!known.Contains(def.defName) && !IsHiddenFromBar(def))
                    {
                        SetHiddenFromBar(def, hidden: true);
                    }
                }
            }

            editDropdownsMode = false;
            enabledWidgetCacheInitialized = false;
            enabledWidgetCacheFlags = -1;
            MainButtonsAtlasTextureCache.ClearCache();
            MainButtonsRoot_DoButtons_Patch.InvalidateOrderedVisibleCache();
            MainButtonsRoot_DoButtons_Patch.ClearDropdownState();

            // Several workers throw with no game, and the free-size layout is re-normalized
            // lazily while drawing, so skipping this on the main menu is safe.
            if (Current.Game != null && useAdvancedEditMode)
            {
                MainButtonsRoot_DoButtons_Patch.ReconcileFreeSizeAfterChange();
            }

            // Qualified: Verse.ModSettings has an instance member named Mod.
            Declutter_Main_Buttons_Bar.Mod.Settings.Write();
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static Dictionary<string, float> ToFloatDictionary(List<KeyValuePair<string, float>> source, bool positiveOnly)
        {
            Dictionary<string, float> result = new Dictionary<string, float>();
            for (int i = 0; i < source.Count; i++)
            {
                float value = source[i].Value;
                if (!IsFinite(value) || (positiveOnly && value <= 0f))
                {
                    continue;
                }

                // First occurrence wins, like ResolveDefDictionary.
                if (!result.ContainsKey(source[i].Key))
                {
                    result[source[i].Key] = value;
                }
            }

            return result;
        }

        private static Dictionary<string, bool> ToBoolDictionary(List<KeyValuePair<string, bool>> source)
        {
            Dictionary<string, bool> result = new Dictionary<string, bool>();
            for (int i = 0; i < source.Count; i++)
            {
                if (!result.ContainsKey(source[i].Key))
                {
                    result[source[i].Key] = source[i].Value;
                }
            }

            return result;
        }

        private static Dictionary<string, MainButtonAppearanceConfig> BuildAppearanceDictionary(List<PresetAppearance> source)
        {
            Dictionary<string, MainButtonAppearanceConfig> result = new Dictionary<string, MainButtonAppearanceConfig>();
            for (int i = 0; i < source.Count; i++)
            {
                PresetAppearance appearance = source[i];
                if (result.ContainsKey(appearance.def))
                {
                    continue;
                }

                string label = MainButtonAppearanceConfig.NormalizeLabel(appearance.customLabel);
                string description = MainButtonAppearanceConfig.NormalizeDescription(appearance.customDescription);
                string iconPath = appearance.iconPath;
                if (iconPath != null && !MainButtonAppearanceCatalog.IsPersistableKey(iconPath))
                {
                    iconPath = null;
                }

                result[appearance.def] = new MainButtonAppearanceConfig
                {
                    customLabel = string.IsNullOrEmpty(label) ? null : label,
                    customDescription = description,
                    iconPath = iconPath,
                    showIcon = appearance.showIcon,
                    preferIconOnly = appearance.preferIconOnly,
                };
            }

            return result;
        }

        private static List<MainButtonDropdownConfig> BuildDropdownConfigs(List<PresetDropdown> source)
        {
            List<MainButtonDropdownConfig> result = new List<MainButtonDropdownConfig>();
            HashSet<MainButtonDef> seenParents = new HashSet<MainButtonDef>();
            bool ignored = false;

            for (int i = 0; i < source.Count; i++)
            {
                MainButtonDef parent = ResolveMainButtonDef(source[i].parent);
                if (parent == null || !seenParents.Add(parent))
                {
                    continue;
                }

                List<MainButtonDef> entries = ResolveDefList(source[i].entries, ref ignored);
                entries.Remove(parent);
                List<MainButtonDef> order = ResolveDefList(source[i].entryOrder, ref ignored);

                // NormalizeDropdownConfigs reconciles order against membership and drops empties.
                result.Add(new MainButtonDropdownConfig
                {
                    parent = parent,
                    entries = entries,
                    entryOrder = order,
                });
            }

            return result;
        }
    }
}
