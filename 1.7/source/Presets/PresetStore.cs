using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Declutter_Main_Buttons_Bar.Presets
{
    // Preset files on disk. Stored under the platform save-data root (not Config/), because
    // players routinely delete Config to "reset RimWorld" and would lose their presets.
    // File/clipboard I/O is the one place try/catch is allowed (see AGENTS.md); every public
    // method reports failure through its bool + translated error string instead of throwing.
    internal static class PresetStore
    {
        internal sealed class Entry
        {
            public string filePath;
            public string fileStem;
            public DateTime lastWriteUtc;
            public PresetMeta meta;
            public string errorText;

            public bool IsValid => meta != null;
            public string DisplayName => !string.IsNullOrEmpty(meta?.name) ? meta.name : fileStem;
        }

        private const string Extension = ".xml";

        private static readonly string[] ReservedNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        private static List<Entry> entries;

        public static string FolderPath => Path.Combine(GenFilePaths.SaveDataFolderPath, "DeclutterUI", "Presets");

        public static List<Entry> Entries
        {
            get
            {
                if (entries == null)
                {
                    Refresh();
                }

                return entries;
            }
        }

        // Rebuilds the cached list. A new list instance is assigned (never mutated in place) so
        // UI code iterating the previous list is unaffected by a refresh triggered mid-loop.
        public static void Refresh()
        {
            List<Entry> result = new List<Entry>();

            try
            {
                string folder = FolderPath;
                if (Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder, "*" + Extension))
                    {
                        result.Add(ReadEntry(file));
                    }
                }
            }
            catch (Exception)
            {
                // Unreadable folder: show an empty list; the next operation reports the real error.
            }

            result.Sort((a, b) => b.lastWriteUtc.CompareTo(a.lastWriteUtc));
            entries = result;
        }

        private static Entry ReadEntry(string file)
        {
            Entry entry = new Entry
            {
                filePath = file,
                fileStem = Path.GetFileNameWithoutExtension(file),
            };

            try
            {
                entry.lastWriteUtc = File.GetLastWriteTimeUtc(file);
            }
            catch (Exception)
            {
                entry.lastWriteUtc = DateTime.MinValue;
            }

            if (!TryReadAllText(file, out string text, out string readError))
            {
                entry.errorText = readError;
                return entry;
            }

            if (PresetSerializer.TryParseHeader(text, out PresetMeta meta, out string errorKey, out string detail))
            {
                entry.meta = meta;
            }
            else
            {
                entry.errorText = FormatError(errorKey, detail);
            }

            return entry;
        }

        public static string FormatError(string errorKey, string detail)
        {
            string text = errorKey.Translate().ToString();
            return string.IsNullOrEmpty(detail) ? text : text + " (" + detail + ")";
        }

        // ---------------------------------------------------------------- names

        // Returns null when the name is usable, otherwise a translated error.
        public static string ValidateName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return PresetErrors.EmptyName.Translate();
            }

            string trimmed = name.Trim();
            if (trimmed.Length > PresetData.MaxNameLength)
            {
                return PresetErrors.NameTooLong.Translate(PresetData.MaxNameLength);
            }

            if (!GenText.IsValidFilename(trimmed) || trimmed.EndsWith(".") || trimmed.EndsWith(" "))
            {
                return PresetErrors.InvalidName.Translate();
            }

            string stem = ToFileStem(trimmed);
            if (stem.Length == 0)
            {
                return PresetErrors.InvalidName.Translate();
            }

            // "CON" and "CON.anything" are both reserved on Windows.
            int dot = stem.IndexOf('.');
            string reservedCheck = (dot >= 0 ? stem.Substring(0, dot) : stem).Trim();
            for (int i = 0; i < ReservedNames.Length; i++)
            {
                if (string.Equals(reservedCheck, ReservedNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return PresetErrors.ReservedName.Translate();
                }
            }

            return null;
        }

        public static string ToFileStem(string name)
        {
            return GenText.SanitizeFilename(name.Trim()).TrimEnd(' ', '.');
        }

        private static string PathForName(string name)
        {
            return Path.Combine(FolderPath, ToFileStem(name) + Extension);
        }

        public static Entry FindByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            string stem = ToFileStem(name);
            List<Entry> list = Entries;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].fileStem, stem, StringComparison.OrdinalIgnoreCase))
                {
                    return list[i];
                }
            }

            return null;
        }

        // Appends " (2)", " (3)", ... (keeping the 40 character limit) until the name is free.
        public static string MakeUniqueName(string name)
        {
            string baseName = string.IsNullOrWhiteSpace(name) ? "Preset" : name.Trim();
            if (baseName.Length > PresetData.MaxNameLength)
            {
                baseName = baseName.Substring(0, PresetData.MaxNameLength).TrimEnd();
            }

            if (FindByName(baseName) == null)
            {
                return baseName;
            }

            for (int i = 2; i < 1000; i++)
            {
                string suffix = " (" + i + ")";
                string candidateBase = baseName.Length + suffix.Length > PresetData.MaxNameLength
                    ? baseName.Substring(0, PresetData.MaxNameLength - suffix.Length).TrimEnd()
                    : baseName;
                string candidate = candidateBase + suffix;
                if (FindByName(candidate) == null)
                {
                    return candidate;
                }
            }

            return baseName;
        }

        // ---------------------------------------------------------------- operations

        public static bool TryReadAllText(string path, out string text, out string error)
        {
            text = null;
            error = null;

            try
            {
                FileInfo info = new FileInfo(path);
                if (info.Length > PresetSerializer.MaxChars * 4L)
                {
                    error = PresetErrors.TooLarge.Translate();
                    return false;
                }

                text = File.ReadAllText(path, Encoding.UTF8);
                if (text.Length > PresetSerializer.MaxChars)
                {
                    text = null;
                    error = PresetErrors.TooLarge.Translate();
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = FormatError(PresetErrors.IoFailed, ex.Message);
                return false;
            }
        }

        public static bool TrySave(string name, PresetData data, bool overwrite, out string error)
        {
            error = ValidateName(name);
            if (error != null)
            {
                return false;
            }

            string trimmed = name.Trim();
            data.name = trimmed;
            string path = PathForName(trimmed);
            Entry existing = FindByName(trimmed);
            if (existing != null)
            {
                if (!overwrite)
                {
                    error = PresetErrors.NameExists.Translate(existing.DisplayName);
                    return false;
                }

                // Keep the existing file name's casing so a case-only match overwrites in place.
                path = existing.filePath;
            }

            bool ok = TryWriteAtomic(path, PresetSerializer.Serialize(data), out error);
            Refresh();
            return ok;
        }

        // Overwrites an existing entry's file in place, keeping its display name.
        public static bool TryOverwrite(Entry entry, PresetData data, out string error)
        {
            data.name = entry.DisplayName;
            bool ok = TryWriteAtomic(entry.filePath, PresetSerializer.Serialize(data), out error);
            Refresh();
            return ok;
        }

        public static bool TryRename(Entry entry, string newName, out string error)
        {
            error = ValidateName(newName);
            if (error != null)
            {
                return false;
            }

            string trimmed = newName.Trim();
            Entry collision = FindByName(trimmed);
            if (collision != null && !string.Equals(collision.filePath, entry.filePath, StringComparison.OrdinalIgnoreCase))
            {
                error = PresetErrors.NameExists.Translate(collision.DisplayName);
                return false;
            }

            if (!TryReadAllText(entry.filePath, out string text, out error))
            {
                return false;
            }

            if (!PresetSerializer.TryParse(text, out PresetData data, out string errorKey, out string detail))
            {
                error = FormatError(errorKey, detail);
                return false;
            }

            data.name = trimmed;
            string newPath = PathForName(trimmed);
            bool samePath = string.Equals(newPath, entry.filePath, StringComparison.OrdinalIgnoreCase);

            // Rewrite in place first (also covers a case-only rename), then move/delete.
            string targetPath = samePath ? entry.filePath : newPath;
            bool ok = TryWriteAtomic(targetPath, PresetSerializer.Serialize(data), out error);
            if (ok && samePath && !string.Equals(newPath, entry.filePath, StringComparison.Ordinal))
            {
                try
                {
                    File.Move(entry.filePath, newPath);
                }
                catch (Exception ex)
                {
                    error = FormatError(PresetErrors.IoFailed, ex.Message);
                    ok = false;
                }
            }
            else if (ok && !samePath)
            {
                ok = TryDeleteFile(entry.filePath, out error);
            }

            Refresh();
            return ok;
        }

        public static bool TryDelete(Entry entry, out string error)
        {
            bool ok = TryDeleteFile(entry.filePath, out error);
            Refresh();
            return ok;
        }

        private static bool TryDeleteFile(string path, out string error)
        {
            error = null;
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception ex)
            {
                error = FormatError(PresetErrors.IoFailed, ex.Message);
                return false;
            }
        }

        // Write to <file>.tmp, then replace/move into place so a crash never leaves a half-written preset.
        private static bool TryWriteAtomic(string path, string contents, out string error)
        {
            error = null;
            string tempPath = path + ".tmp";

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tempPath, contents, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Replace(tempPath, path, null);
                }
                else
                {
                    File.Move(tempPath, path);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = FormatError(PresetErrors.IoFailed, ex.Message);
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch (Exception)
                {
                    // Best effort cleanup; the original error is what matters.
                }

                return false;
            }
        }

        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                Application.OpenURL(FolderPath);
            }
            catch (Exception ex)
            {
                Messages.Message(FormatError(PresetErrors.IoFailed, ex.Message), MessageTypeDefOf.RejectInput, historical: false);
            }
        }
    }
}
