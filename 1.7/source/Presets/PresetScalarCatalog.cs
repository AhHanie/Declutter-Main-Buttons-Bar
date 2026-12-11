using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Declutter_Main_Buttons_Bar.Presets
{
    // Explicit table of every scalar ModSettings field a preset carries. Field names come from
    // nameof(), so a rename breaks the build instead of silently dropping a setting. The DEBUG
    // audit in PresetDevTools verifies no public ModSettings field is missing from Bools/Floats,
    // CollectionFields or ExcludedFields.
    internal static class PresetScalarCatalog
    {
        internal sealed class BoolEntry
        {
            public string name;
            public Func<bool> get;
            public Action<bool> set;
        }

        internal sealed class FloatEntry
        {
            public string name;
            public float min;
            public float max;
            public Func<float> get;
            public Action<float> set;
        }

        // The five Harmony Prepare() flags: only take effect after a restart.
        internal static readonly string[] RestartOnlyFlags =
        {
            nameof(ModSettings.enableCommandGizmoSizePatches),
            nameof(ModSettings.enableGizmoLabelVisibilityPatches),
            nameof(ModSettings.enableSelectorSelectionStatePatches),
            nameof(ModSettings.enableVanillaWidgetPatches),
            nameof(ModSettings.enableAtlasOptimizationPatch),
        };

        internal static readonly string[] CollectionFields =
        {
            nameof(ModSettings.hiddenFromBarDefs),
            nameof(ModSettings.forceShowDefs),
            nameof(ModSettings.favoriteDefs),
            nameof(ModSettings.blacklistedFromMenuDefs),
            nameof(ModSettings.customOrderDefs),
            nameof(ModSettings.freeSizeWidths),
            nameof(ModSettings.freeSizeXPositions),
            nameof(ModSettings.minimizedOverrides),
            nameof(ModSettings.widgetWidths),
            nameof(ModSettings.widgetXPositions),
            nameof(ModSettings.mainButtonAppearances),
            nameof(ModSettings.dropdownConfigs),
        };

        // Internal bookkeeping and runtime-only state that presets deliberately do not carry.
        internal static readonly string[] ExcludedFields =
        {
            nameof(ModSettings.knownMainButtonDefNames),
            nameof(ModSettings.autoLoadFernyModConfigs),
            nameof(ModSettings.lastFernyPresetName),
            nameof(ModSettings.lastFernyPresetVersion),
            nameof(ModSettings.lastFernyPresetAppliedUtc),
            nameof(ModSettings.editDropdownsMode),
        };

        internal static readonly List<BoolEntry> Bools = BuildBools();
        internal static readonly List<FloatEntry> Floats = BuildFloats();

        private static List<BoolEntry> BuildBools()
        {
            string[] names =
            {
                nameof(ModSettings.useAdvancedEditMode),
                nameof(ModSettings.useFixedWidthMode),
                nameof(ModSettings.centerFixedWidthButtons),
                nameof(ModSettings.pinMenuButtonRight),
                nameof(ModSettings.renderDropdownsAboveWindows),
                nameof(ModSettings.defaultNewButtonsToHidden),
                nameof(ModSettings.placeShownButtonsBeforeMenuButton),
                nameof(ModSettings.experimentalMainButtonsAtlasOptimization),
                nameof(ModSettings.pinMainButtonsMenuWindowRight),
                nameof(ModSettings.focusMainButtonsMenuSearch),
                nameof(ModSettings.useSearchablePlaySettingsMenu),
                nameof(ModSettings.revealPlaySettingsOnHover),
                nameof(ModSettings.reservePlaySettingsHoverSpace),
                nameof(ModSettings.hideEditModePlaySettingsButton),
                nameof(ModSettings.showTimeWidget),
                nameof(ModSettings.showTimeIrlWidget),
                nameof(ModSettings.showTimeSpeedWidget),
                nameof(ModSettings.showWeatherWidget),
                nameof(ModSettings.showFpsTpsWidget),
                nameof(ModSettings.showBatteryWidget),
                nameof(ModSettings.disableVanillaDateReadout),
                nameof(ModSettings.disableVanillaTimeControls),
                nameof(ModSettings.disableVanillaWeatherWidget),
                nameof(ModSettings.disableVanillaConditionsWidget),
                nameof(ModSettings.revealVanillaResourceReadoutOnHover),
                nameof(ModSettings.disableVanillaResourceReadout),
                nameof(ModSettings.disableVanillaMouseoverReadout),
                nameof(ModSettings.disableVanillaTemperatureWidget),
                nameof(ModSettings.hideAllGizmoLabels),
                nameof(ModSettings.hideGizmoLabelsForSelectedColonistsOnly),
                nameof(ModSettings.gizmoScaleMapOnly),
                nameof(ModSettings.enableCommandGizmoSizePatches),
                nameof(ModSettings.enableGizmoLabelVisibilityPatches),
                nameof(ModSettings.enableSelectorSelectionStatePatches),
                nameof(ModSettings.enableVanillaWidgetPatches),
                nameof(ModSettings.enableAtlasOptimizationPatch),
            };

            List<BoolEntry> result = new List<BoolEntry>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                FieldInfo field = typeof(ModSettings).GetField(names[i], BindingFlags.Public | BindingFlags.Static);
                result.Add(new BoolEntry
                {
                    name = names[i],
                    get = () => (bool)field.GetValue(null),
                    set = value => field.SetValue(null, value),
                });
            }

            return result;
        }

        private static List<FloatEntry> BuildFloats()
        {
            List<FloatEntry> result = new List<FloatEntry>();
            AddFloat(result, nameof(ModSettings.snapThreshold), 0f, 30f);
            AddFloat(result, nameof(ModSettings.fixedButtonWidth), 50f, 200f);
            AddFloat(result, nameof(ModSettings.gizmoDrawerOffsetX), -10000f, 10000f);
            AddFloat(result, nameof(ModSettings.gizmoDrawerOffsetY), -10000f, 10000f);
            AddFloat(result, nameof(ModSettings.gizmoDrawerScale), 0.5f, 1.5f);
            AddFloat(result, nameof(ModSettings.gizmoSpacingX), 0f, 20f);
            AddFloat(result, nameof(ModSettings.gizmoSpacingY), -10f, 30f);
            return result;
        }

        private static void AddFloat(List<FloatEntry> list, string name, float min, float max)
        {
            FieldInfo field = typeof(ModSettings).GetField(name, BindingFlags.Public | BindingFlags.Static);
            list.Add(new FloatEntry
            {
                name = name,
                min = min,
                max = max,
                get = () => (float)field.GetValue(null),
                set = value => field.SetValue(null, Mathf.Clamp(value, min, max)),
            });
        }
    }
}
