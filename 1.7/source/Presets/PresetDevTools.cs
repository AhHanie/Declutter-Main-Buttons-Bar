#if DEBUG
using System;
using System.Collections.Generic;
using System.Reflection;
using LudeonTK;
using Verse;

namespace Declutter_Main_Buttons_Bar.Presets
{
    // Developer safety nets, compiled only into Debug builds.
    internal static class PresetDevTools
    {
        // Fails loudly when someone adds a public ModSettings field without deciding whether a
        // preset carries it. Add the field to the scalar catalog (or the collection/excluded
        // lists in PresetScalarCatalog) to silence it.
        public static void AuditCatalog()
        {
            HashSet<string> classified = new HashSet<string>();
            for (int i = 0; i < PresetScalarCatalog.Bools.Count; i++)
            {
                classified.Add(PresetScalarCatalog.Bools[i].name);
            }

            for (int i = 0; i < PresetScalarCatalog.Floats.Count; i++)
            {
                classified.Add(PresetScalarCatalog.Floats[i].name);
            }

            classified.UnionWith(PresetScalarCatalog.CollectionFields);
            classified.UnionWith(PresetScalarCatalog.ExcludedFields);

            FieldInfo[] fields = typeof(ModSettings).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            for (int i = 0; i < fields.Length; i++)
            {
                if (!classified.Contains(fields[i].Name))
                {
                    Logger.Error("Preset audit: ModSettings." + fields[i].Name + " is not in the preset catalog, collection list or exclusion list.");
                }
            }
        }

        [DebugAction("Declutter UI", "Preset round-trip self-test", allowedGameStates = AllowedGameStates.Entry | AllowedGameStates.Playing)]
        public static void PresetRoundTripSelfTest()
        {
            DateTime stamp = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            List<string> failures = new List<string>();

            // The test applies presets, so snapshot the live settings and restore them afterwards.
            PresetData backup = ModSettings.CapturePreset("backup");
            backup.createdUtc = stamp;

            // 1. capture -> serialize -> parse -> apply -> capture -> compare.
            PresetData first = ModSettings.CapturePreset("selftest");
            first.createdUtc = stamp;
            string xml1 = PresetSerializer.Serialize(first);
            if (!PresetSerializer.TryParse(xml1, out PresetData parsed, out string errorKey, out string detail))
            {
                failures.Add("round-trip parse failed: " + errorKey + " " + detail);
            }
            else
            {
                ModSettings.ApplyPreset(parsed, out PresetApplyReport _);
                PresetData second = ModSettings.CapturePreset("selftest");
                second.createdUtc = stamp;
                string xml2 = PresetSerializer.Serialize(second);
                if (xml1 != xml2)
                {
                    failures.Add("round-trip XML differs after apply");
                }
            }

            // 2. unknown def, out-of-range float and an unparsable bool.
            PresetData dirty = ModSettings.CapturePreset("selftest dirty");
            dirty.createdUtc = stamp;
            dirty.hiddenFromBarDefs.Add("DMMB_SelfTest_NoSuchButton");
            dirty.floatScalars[nameof(ModSettings.gizmoDrawerScale)] = 99f;
            dirty.boolScalars[nameof(ModSettings.showTimeWidget)] = true;
            string dirtyXml = PresetSerializer.Serialize(dirty)
                .Replace("<showTimeWidget>True</showTimeWidget>", "<showTimeWidget>banana</showTimeWidget>");
            if (!PresetSerializer.TryParse(dirtyXml, out PresetData dirtyParsed, out errorKey, out detail))
            {
                failures.Add("dirty preset failed to parse: " + errorKey);
            }
            else
            {
                if (dirtyParsed.parseWarnings < 1)
                {
                    failures.Add("bad bool was not counted as a warning");
                }

                ModSettings.ApplyPreset(dirtyParsed, out PresetApplyReport report);
                if (report.skippedUnknownButtons != 1)
                {
                    failures.Add("unknown button count was " + report.skippedUnknownButtons);
                }

                if (ModSettings.gizmoDrawerScale != 1.5f)
                {
                    failures.Add("out-of-range float was not clamped: " + ModSettings.gizmoDrawerScale);
                }

                if (ModSettings.showTimeWidget)
                {
                    failures.Add("unparsable bool was not skipped");
                }
            }

            // 3. malformed input must be rejected without side effects.
            string[] bad =
            {
                xml1.Substring(0, xml1.Length / 2),
                "<NotAPreset/>",
                xml1.Replace("<formatVersion>1</formatVersion>", "<formatVersion>99</formatVersion>"),
                "<!DOCTYPE DeclutterPreset [<!ENTITY x \"y\">]><DeclutterPreset/>",
                string.Empty,
            };
            for (int i = 0; i < bad.Length; i++)
            {
                if (PresetSerializer.TryParse(bad[i], out PresetData _, out string _, out string _))
                {
                    failures.Add("malformed input #" + i + " was accepted");
                }
            }

            // Restore the player's real settings.
            ModSettings.ApplyPreset(backup, out PresetApplyReport _);

            if (failures.Count == 0)
            {
                Logger.Message("Preset round-trip self-test: PASS");
            }
            else
            {
                Logger.Error("Preset round-trip self-test: FAIL\n- " + string.Join("\n- ", failures));
            }
        }
    }
}
#endif
