using System.Collections.Generic;
using Declutter_Main_Buttons_Bar.Compat;
using Declutter_Main_Buttons_Bar.Presets;
using RimWorld;
using UnityEngine;
using Verse;

namespace Declutter_Main_Buttons_Bar
{
    // Presets tab: save, load, overwrite, rename, delete, copy and import named presets.
    public static partial class ModSettingsWindow
    {
        private const float PresetControlHeight = 30f;
        private const float PresetControlGap = 8f;
        private const float PresetRowPadding = 6f;
        private const float PresetLoadButtonWidth = 90f;
        private const float PresetMoreButtonWidth = 44f;

        private static Vector2 presetsScrollPosition = Vector2.zero;
        private static float presetsContentHeight = 600f;
        private static string presetNameInput;

        // Set after loading a preset that changed a restart-only patch toggle; shown as a banner
        // on this tab for the rest of the session.
        public static bool PendingRestartNotice;

        private static void OnPresetsTabOpened()
        {
            PresetStore.Refresh();
        }

        private static void DrawPresetsTab(Rect rect)
        {
            if (presetNameInput == null)
            {
                presetNameInput = "DMMB.PresetDefaultName".Translate();
            }

            DrawScrollableTab(rect, ref presetsScrollPosition, ref presetsContentHeight, listing =>
            {
                listing.Label("DMMB.PresetIntro".Translate());
                listing.Gap(6f);

                if (Compat_FernyModConfigs.IsEnabled() && ModSettings.autoLoadFernyModConfigs)
                {
                    DrawPresetNotice(listing, "DMMB.PresetFernyWarning".Translate(), new Color(1f, 0.8f, 0.3f));
                }

                if (PendingRestartNotice)
                {
                    DrawPresetNotice(listing, "DMMB.PresetRestartNotice".Translate(), new Color(1f, 0.8f, 0.3f));
                }

                listing.Label("DMMB.PresetSaveNewLabel".Translate());
                Rect saveRow = listing.GetRect(PresetControlHeight);
                float saveButtonWidth = 190f;
                Rect nameRect = new Rect(saveRow.x, saveRow.y, saveRow.width - saveButtonWidth - PresetControlGap, saveRow.height);
                Rect saveRect = new Rect(saveRow.xMax - saveButtonWidth, saveRow.y, saveButtonWidth, saveRow.height);
                string typed = Widgets.TextField(nameRect, presetNameInput);
                if (typed.Length <= PresetData.MaxNameLength)
                {
                    presetNameInput = typed;
                }

                if (Widgets.ButtonText(saveRect, "DMMB.PresetSaveNewButton".Translate()))
                {
                    SaveNewFromInput();
                }

                listing.Gap(8f);

                Rect toolsRow = listing.GetRect(PresetControlHeight);
                string[] toolLabels =
                {
                    "DMMB.PresetImportClipboard".Translate(),
                    "DMMB.PresetCopyCurrentToClipboard".Translate(),
                    "DMMB.PresetOpenFolder".Translate(),
                    "DMMB.PresetRefresh".Translate(),
                };
                float toolWidth = (toolsRow.width - PresetControlGap * (toolLabels.Length - 1)) / toolLabels.Length;
                for (int i = 0; i < toolLabels.Length; i++)
                {
                    Rect toolRect = new Rect(toolsRow.x + i * (toolWidth + PresetControlGap), toolsRow.y, toolWidth, toolsRow.height);
                    if (Widgets.ButtonText(toolRect, toolLabels[i]))
                    {
                        RunPresetTool(i);
                    }
                }

                listing.GapLine();

                // Safe against Refresh() during the loop: Refresh assigns a new list instance.
                List<PresetStore.Entry> entries = PresetStore.Entries;
                if (entries.Count == 0)
                {
                    listing.Label("DMMB.PresetEmpty".Translate());
                    return;
                }

                for (int i = 0; i < entries.Count; i++)
                {
                    DrawPresetRow(listing, entries[i]);
                }
            });
        }

        private static void DrawPresetNotice(Listing_Standard listing, string text, Color color)
        {
            float height = Text.CalcHeight(text, listing.ColumnWidth);
            Rect rect = listing.GetRect(height);
            Color previous = GUI.color;
            GUI.color = color;
            Widgets.Label(rect, text);
            GUI.color = previous;
            listing.Gap(6f);
        }

        private static void RunPresetTool(int index)
        {
            switch (index)
            {
                case 0:
                    ImportPresetFromClipboard();
                    break;
                case 1:
                    GUIUtility.systemCopyBuffer = PresetSerializer.Serialize(
                        ModSettings.CapturePreset("DMMB.PresetCurrentSettingsName".Translate()));
                    Messages.Message("DMMB.PresetCopiedToClipboard".Translate(), MessageTypeDefOf.TaskCompletion, historical: false);
                    break;
                case 2:
                    PresetStore.OpenFolder();
                    break;
                case 3:
                    PresetStore.Refresh();
                    break;
            }
        }

        private static void DrawPresetRow(Listing_Standard listing, PresetStore.Entry entry)
        {
            bool valid = entry.IsValid;
            bool widthHint = valid
                && entry.meta.screenWidth > 0
                && entry.meta.screenWidth != UI.screenWidth;

            Text.Font = GameFont.Small;
            float smallLine = Text.LineHeight;
            Text.Font = GameFont.Tiny;
            float tinyLine = Text.LineHeight;
            Text.Font = GameFont.Small;

            string subLine = valid ? BuildPresetMetaLine(entry) : entry.errorText;
            float infoWidth = listing.ColumnWidth - PresetLoadButtonWidth - PresetMoreButtonWidth - PresetControlGap * 2f - PresetRowPadding * 2f;
            Text.Font = GameFont.Tiny;
            float subHeight = Text.CalcHeight(subLine ?? string.Empty, infoWidth);
            float hintHeight = widthHint ? Text.CalcHeight("DMMB.PresetScreenWidthHint".Translate(entry.meta.screenWidth), infoWidth) : 0f;
            Text.Font = GameFont.Small;

            float rowHeight = Mathf.Max(PresetControlHeight + PresetRowPadding * 2f, smallLine + subHeight + hintHeight + PresetRowPadding * 2f);
            Rect rowRect = listing.GetRect(rowHeight);
            Widgets.DrawHighlightIfMouseover(rowRect);

            Rect inner = rowRect.ContractedBy(PresetRowPadding);
            Rect moreRect = new Rect(inner.xMax - PresetMoreButtonWidth, inner.y + (inner.height - PresetControlHeight) / 2f, PresetMoreButtonWidth, PresetControlHeight);
            Rect loadRect = new Rect(moreRect.x - PresetControlGap - PresetLoadButtonWidth, moreRect.y, PresetLoadButtonWidth, PresetControlHeight);
            Rect infoRect = new Rect(inner.x, inner.y, infoWidth, inner.height);

            Color previousColor = GUI.color;
            TextAnchor previousAnchor = Text.Anchor;
            Text.Anchor = TextAnchor.UpperLeft;

            GUI.color = valid ? Color.white : new Color(1f, 0.45f, 0.45f);
            Widgets.Label(new Rect(infoRect.x, infoRect.y, infoRect.width, smallLine), entry.DisplayName);

            Text.Font = GameFont.Tiny;
            GUI.color = valid ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 0.45f, 0.45f);
            float y = infoRect.y + smallLine;
            Widgets.Label(new Rect(infoRect.x, y, infoRect.width, subHeight), subLine ?? string.Empty);
            if (widthHint)
            {
                y += subHeight;
                GUI.color = new Color(1f, 1f, 1f, 0.45f);
                Widgets.Label(new Rect(infoRect.x, y, infoRect.width, hintHeight), "DMMB.PresetScreenWidthHint".Translate(entry.meta.screenWidth));
            }

            Text.Font = GameFont.Small;
            Text.Anchor = previousAnchor;
            GUI.color = previousColor;

            if (valid)
            {
                if (Widgets.ButtonText(loadRect, "DMMB.PresetLoadButton".Translate()))
                {
                    BeginLoadPreset(entry);
                }

                if (Widgets.ButtonText(moreRect, "..."))
                {
                    OpenPresetMenu(entry);
                }
            }
            else
            {
                Rect deleteRect = new Rect(moreRect.xMax - PresetLoadButtonWidth, moreRect.y, PresetLoadButtonWidth, PresetControlHeight);
                if (Widgets.ButtonText(deleteRect, "DMMB.PresetDeleteButton".Translate()))
                {
                    ConfirmDeletePreset(entry);
                }
            }

            listing.Gap(2f);
        }

        private static string BuildPresetMetaLine(PresetStore.Entry entry)
        {
            System.DateTime saved = (entry.meta.createdUtc ?? entry.lastWriteUtc).ToLocalTime();
            string version = string.IsNullOrEmpty(entry.meta.modVersion) ? "?" : entry.meta.modVersion;
            return "DMMB.PresetRowMeta".Translate(saved.ToString("g"), version, entry.meta.hiddenCount, entry.meta.widgetCount);
        }

        private static void OpenPresetMenu(PresetStore.Entry entry)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption("DMMB.PresetOverwriteAction".Translate(), () => ConfirmOverwritePreset(entry)),
                new FloatMenuOption("DMMB.PresetRenameAction".Translate(), () => BeginRenamePreset(entry)),
                new FloatMenuOption("DMMB.PresetCopyToClipboard".Translate(), () => CopyPresetToClipboard(entry)),
                new FloatMenuOption("DMMB.PresetDeleteAction".Translate(), () => ConfirmDeletePreset(entry)),
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void RejectPreset(string text)
        {
            Messages.Message(text, MessageTypeDefOf.RejectInput, historical: false);
        }

        // ---------------------------------------------------------------- save / overwrite

        private static void SaveNewFromInput()
        {
            string error = PresetStore.ValidateName(presetNameInput);
            if (error != null)
            {
                RejectPreset(error);
                return;
            }

            string name = presetNameInput.Trim();
            PresetStore.Entry existing = PresetStore.FindByName(name);
            if (existing == null)
            {
                SavePresetByName(name, overwrite: false);
                return;
            }

            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "DMMB.PresetOverwriteConfirm".Translate(existing.DisplayName),
                () => SavePresetByName(name, overwrite: true),
                destructive: true));
        }

        private static void SavePresetByName(string name, bool overwrite)
        {
            PresetData data = ModSettings.CapturePreset(name);
            if (!PresetStore.TrySave(name, data, overwrite, out string error))
            {
                RejectPreset(error);
                return;
            }

            Messages.Message("DMMB.PresetSaved".Translate(name), MessageTypeDefOf.TaskCompletion, historical: false);
        }

        private static void ConfirmOverwritePreset(PresetStore.Entry entry)
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "DMMB.PresetOverwriteConfirm".Translate(entry.DisplayName),
                () =>
                {
                    PresetData data = ModSettings.CapturePreset(entry.DisplayName);
                    if (!PresetStore.TryOverwrite(entry, data, out string error))
                    {
                        RejectPreset(error);
                        return;
                    }

                    Messages.Message("DMMB.PresetSaved".Translate(entry.DisplayName), MessageTypeDefOf.TaskCompletion, historical: false);
                },
                destructive: true));
        }

        // ---------------------------------------------------------------- load

        private static void BeginLoadPreset(PresetStore.Entry entry)
        {
            if (!PresetStore.TryReadAllText(entry.filePath, out string text, out string readError))
            {
                RejectPreset(readError);
                PresetStore.Refresh();
                return;
            }

            if (!PresetSerializer.TryParse(text, out PresetData data, out string errorKey, out string detail))
            {
                RejectPreset(PresetStore.FormatError(errorKey, detail));
                PresetStore.Refresh();
                return;
            }

            string name = entry.DisplayName;
            int unknown = ModSettings.CountUnknownButtons(data);
            int restartChanges = ModSettings.CountRestartFlagChanges(data);

            System.Text.StringBuilder message = new System.Text.StringBuilder();
            message.Append("DMMB.PresetLoadConfirm".Translate(name).ToString());
            if (unknown > 0)
            {
                message.Append("\n\n").Append("DMMB.PresetLoadConfirmUnknown".Translate(unknown).ToString());
            }

            if (restartChanges > 0)
            {
                message.Append("\n\n").Append("DMMB.PresetLoadConfirmRestart".Translate(restartChanges).ToString());
            }

            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                message.ToString(),
                () => ApplyLoadedPreset(data, name)));
        }

        private static void ApplyLoadedPreset(PresetData data, string name)
        {
            CloseDeclutterEditorWindows();
            ModSettings.ApplyPreset(data, out PresetApplyReport report);

            if (report.skippedUnknownButtons > 0)
            {
                Messages.Message(
                    "DMMB.PresetLoadedSkipped".Translate(name, report.skippedUnknownButtons),
                    MessageTypeDefOf.TaskCompletion,
                    historical: false);
            }
            else
            {
                Messages.Message("DMMB.PresetLoaded".Translate(name), MessageTypeDefOf.TaskCompletion, historical: false);
            }

            if (report.RestartRequired)
            {
                PendingRestartNotice = true;
                Find.WindowStack.Add(new Dialog_MessageBox("DMMB.PresetRestartDialog".Translate(report.restartFlagsChanged)));
            }
        }

        // The settings window absorbs input, but a Declutter editor opened from it may still be
        // up; it would keep editing state the preset is about to replace.
        private static void CloseDeclutterEditorWindows()
        {
            List<Window> windows = new List<Window>(Find.WindowStack.Windows);
            for (int i = 0; i < windows.Count; i++)
            {
                if (windows[i] is MainButtonAppearanceEditorWindow || windows[i] is MainButtonsDropdownEditorWindow)
                {
                    Find.WindowStack.TryRemove(windows[i], doCloseSound: false);
                }
            }
        }

        // ---------------------------------------------------------------- rename / delete / clipboard

        private static void BeginRenamePreset(PresetStore.Entry entry)
        {
            Find.WindowStack.Add(new Dialog_PresetName(
                "DMMB.PresetRenameTitle".Translate(),
                entry.DisplayName,
                newName =>
                {
                    if (!PresetStore.TryRename(entry, newName, out string error))
                    {
                        return error;
                    }

                    return null;
                }));
        }

        private static void ConfirmDeletePreset(PresetStore.Entry entry)
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "DMMB.PresetDeleteConfirm".Translate(entry.DisplayName),
                () =>
                {
                    if (!PresetStore.TryDelete(entry, out string error))
                    {
                        RejectPreset(error);
                    }
                },
                destructive: true));
        }

        private static void CopyPresetToClipboard(PresetStore.Entry entry)
        {
            if (!PresetStore.TryReadAllText(entry.filePath, out string text, out string error))
            {
                RejectPreset(error);
                return;
            }

            GUIUtility.systemCopyBuffer = text;
            Messages.Message("DMMB.PresetCopiedToClipboard".Translate(), MessageTypeDefOf.TaskCompletion, historical: false);
        }

        private static void ImportPresetFromClipboard()
        {
            string text = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrWhiteSpace(text))
            {
                RejectPreset(PresetErrors.NoClipboard.Translate());
                return;
            }

            if (!PresetSerializer.TryParse(text, out PresetData data, out string errorKey, out string detail))
            {
                RejectPreset(PresetStore.FormatError(errorKey, detail));
                return;
            }

            string suggested = PresetStore.MakeUniqueName(data.name ?? "DMMB.PresetImportedName".Translate());
            Find.WindowStack.Add(new Dialog_PresetName(
                "DMMB.PresetImportTitle".Translate(),
                suggested,
                name =>
                {
                    if (!PresetStore.TrySave(name, data, overwrite: false, out string error))
                    {
                        return error;
                    }

                    Messages.Message("DMMB.PresetSaved".Translate(name), MessageTypeDefOf.TaskCompletion, historical: false);
                    return null;
                }));
        }
    }
}
