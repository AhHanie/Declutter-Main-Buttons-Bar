using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Declutter_Main_Buttons_Bar.Presets
{
    // Translation keys for every preset error, shared by the serializer, store and UI.
    internal static class PresetErrors
    {
        public const string TooLarge = "DMMB.PresetErrorTooLarge";
        public const string NotPreset = "DMMB.PresetErrorNotPreset";
        public const string NewerFormat = "DMMB.PresetErrorNewerFormat";
        public const string Unreadable = "DMMB.PresetErrorUnreadable";
        public const string EmptyName = "DMMB.PresetErrorEmptyName";
        public const string InvalidName = "DMMB.PresetErrorInvalidName";
        public const string ReservedName = "DMMB.PresetErrorReservedName";
        public const string NameTooLong = "DMMB.PresetErrorNameTooLong";
        public const string IoFailed = "DMMB.PresetErrorIoFailed";
        public const string NoClipboard = "DMMB.PresetErrorNoClipboard";
        public const string NameExists = "DMMB.PresetErrorNameExists";
    }

    // PresetData <-> XML text. Parsing is pure: it builds a PresetData and never touches live
    // settings. System.Xml.Linq is used instead of Scribe so a bad file cannot leave RimWorld's
    // global Scribe state half-loaded.
    internal static class PresetSerializer
    {
        public const string RootName = "DeclutterPreset";
        public const int MaxChars = 512 * 1024;
        public const int MaxListItems = 2000;
        private const int MaxStringLength = 1000;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // ---------------------------------------------------------------- write

        public static string Serialize(PresetData data)
        {
            XElement root = new XElement(RootName);
            root.Add(new XElement("formatVersion", data.formatVersion.ToString(Invariant)));
            root.Add(new XElement("name", data.name ?? string.Empty));
            if (data.createdUtc.HasValue)
            {
                root.Add(new XElement("createdUtc", data.createdUtc.Value.ToUniversalTime().ToString("o", Invariant)));
            }
            AddText(root, "modVersion", data.modVersion);
            AddText(root, "gameVersion", data.gameVersion);
            root.Add(new XElement("screenWidth", data.screenWidth.ToString(Invariant)));
            if (data.knownButtons != null)
            {
                root.Add(StringList("knownButtons", data.knownButtons));
            }

            XElement settings = new XElement("settings");
            for (int i = 0; i < PresetScalarCatalog.Bools.Count; i++)
            {
                string key = PresetScalarCatalog.Bools[i].name;
                if (data.boolScalars.TryGetValue(key, out bool b))
                {
                    settings.Add(new XElement(key, b ? "True" : "False"));
                }
            }
            for (int i = 0; i < PresetScalarCatalog.Floats.Count; i++)
            {
                string key = PresetScalarCatalog.Floats[i].name;
                if (data.floatScalars.TryGetValue(key, out float f))
                {
                    settings.Add(new XElement(key, FormatFloat(f)));
                }
            }
            root.Add(settings);

            root.Add(StringList(nameof(ModSettings.hiddenFromBarDefs), data.hiddenFromBarDefs));
            root.Add(StringList(nameof(ModSettings.forceShowDefs), data.forceShowDefs));
            root.Add(StringList(nameof(ModSettings.favoriteDefs), data.favoriteDefs));
            root.Add(StringList(nameof(ModSettings.blacklistedFromMenuDefs), data.blacklistedFromMenuDefs));
            root.Add(StringList(nameof(ModSettings.customOrderDefs), data.customOrderDefs));
            root.Add(FloatMap(nameof(ModSettings.freeSizeWidths), "def", data.freeSizeWidths));
            root.Add(FloatMap(nameof(ModSettings.freeSizeXPositions), "def", data.freeSizeXPositions));

            XElement minimized = new XElement(nameof(ModSettings.minimizedOverrides));
            foreach (KeyValuePair<string, bool> kvp in data.minimizedOverrides)
            {
                minimized.Add(new XElement("li", new XAttribute("def", kvp.Key), kvp.Value ? "True" : "False"));
            }
            root.Add(minimized);

            root.Add(FloatMap(nameof(ModSettings.widgetWidths), "id", data.widgetWidths));
            root.Add(FloatMap(nameof(ModSettings.widgetXPositions), "id", data.widgetXPositions));

            XElement appearances = new XElement(nameof(ModSettings.mainButtonAppearances));
            foreach (PresetAppearance a in data.appearances)
            {
                XElement li = new XElement("li", new XAttribute("def", a.def));
                // Null means "use the original", so it is omitted rather than written empty.
                AddText(li, "customLabel", a.customLabel);
                AddText(li, "customDescription", a.customDescription);
                AddText(li, "iconPath", a.iconPath);
                li.Add(new XElement("showIcon", a.showIcon ? "True" : "False"));
                li.Add(new XElement("preferIconOnly", a.preferIconOnly ? "True" : "False"));
                appearances.Add(li);
            }
            root.Add(appearances);

            XElement dropdowns = new XElement(nameof(ModSettings.dropdownConfigs));
            foreach (PresetDropdown d in data.dropdowns)
            {
                dropdowns.Add(new XElement("li",
                    new XElement("parent", d.parent),
                    StringList("entries", d.entries),
                    StringList("entryOrder", d.entryOrder)));
            }
            root.Add(dropdowns);

            XDocument doc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
            XmlWriterSettings writerSettings = new XmlWriterSettings
            {
                Indent = true,
                OmitXmlDeclaration = false,
                Encoding = new UTF8Encoding(false),
            };
            using (Utf8StringWriter writer = new Utf8StringWriter())
            {
                using (XmlWriter xmlWriter = XmlWriter.Create(writer, writerSettings))
                {
                    doc.Save(xmlWriter);
                }
                return writer.ToString();
            }
        }

        private sealed class Utf8StringWriter : StringWriter
        {
            public override Encoding Encoding => Encoding.UTF8;
        }

        private static string FormatFloat(float value)
        {
            return value.ToString("R", Invariant);
        }

        private static void AddText(XElement parent, string name, string value)
        {
            if (value != null)
            {
                parent.Add(new XElement(name, value));
            }
        }

        private static XElement StringList(string name, IEnumerable<string> items)
        {
            XElement element = new XElement(name);
            foreach (string item in items)
            {
                element.Add(new XElement("li", item));
            }
            return element;
        }

        private static XElement FloatMap(string name, string keyAttribute, IEnumerable<KeyValuePair<string, float>> items)
        {
            XElement element = new XElement(name);
            foreach (KeyValuePair<string, float> kvp in items)
            {
                element.Add(new XElement("li", new XAttribute(keyAttribute, kvp.Key), FormatFloat(kvp.Value)));
            }
            return element;
        }

        // ---------------------------------------------------------------- read

        public static bool TryParseHeader(string xml, out PresetMeta meta, out string errorKey, out string detail)
        {
            meta = null;
            if (!TryParse(xml, out PresetData data, out errorKey, out detail))
            {
                return false;
            }

            meta = BuildMeta(data);
            return true;
        }

        public static PresetMeta BuildMeta(PresetData data)
        {
            int widgets = 0;
            string[] widgetFlags =
            {
                nameof(ModSettings.showTimeWidget),
                nameof(ModSettings.showTimeIrlWidget),
                nameof(ModSettings.showTimeSpeedWidget),
                nameof(ModSettings.showWeatherWidget),
                nameof(ModSettings.showFpsTpsWidget),
                nameof(ModSettings.showBatteryWidget),
            };
            for (int i = 0; i < widgetFlags.Length; i++)
            {
                if (data.boolScalars.TryGetValue(widgetFlags[i], out bool on) && on)
                {
                    widgets++;
                }
            }

            return new PresetMeta
            {
                name = data.name,
                createdUtc = data.createdUtc,
                modVersion = data.modVersion,
                gameVersion = data.gameVersion,
                screenWidth = data.screenWidth,
                hiddenCount = data.hiddenFromBarDefs.Count,
                widgetCount = widgets,
            };
        }

        public static bool TryParse(string xml, out PresetData data, out string errorKey, out string detail)
        {
            data = null;
            errorKey = null;
            detail = null;

            if (string.IsNullOrWhiteSpace(xml))
            {
                errorKey = PresetErrors.NotPreset;
                return false;
            }

            if (xml.Length > MaxChars)
            {
                errorKey = PresetErrors.TooLarge;
                return false;
            }

            XDocument doc = null;
            XmlReaderSettings readerSettings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxChars,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
            };

            // I/O + parse boundary: the only place malformed XML can throw. AGENTS.md carves out
            // try/catch for the preset file/clipboard boundary; everything below is catch-free.
            try
            {
                using (StringReader stringReader = new StringReader(xml))
                using (XmlReader reader = XmlReader.Create(stringReader, readerSettings))
                {
                    doc = XDocument.Load(reader, LoadOptions.None);
                }
            }
            catch (Exception ex)
            {
                errorKey = PresetErrors.Unreadable;
                detail = ex.Message;
                return false;
            }

            XElement root = doc.Root;
            if (root == null || root.Name.LocalName != RootName)
            {
                errorKey = PresetErrors.NotPreset;
                return false;
            }

            PresetData result = new PresetData();
            bool tooMany = false;

            XElement versionElement = root.Element("formatVersion");
            if (versionElement != null && int.TryParse(versionElement.Value.Trim(), NumberStyles.Integer, Invariant, out int version))
            {
                if (version > PresetData.CurrentFormatVersion)
                {
                    errorKey = PresetErrors.NewerFormat;
                    return false;
                }
                result.formatVersion = version;
            }
            else
            {
                result.parseWarnings++;
            }

            string name = ReadString(root, "name");
            if (name != null)
            {
                name = name.Trim();
                if (name.Length > PresetData.MaxNameLength)
                {
                    name = name.Substring(0, PresetData.MaxNameLength).TrimEnd();
                    result.parseWarnings++;
                }
                result.name = name.Length > 0 ? name : null;
            }

            string created = ReadString(root, "createdUtc");
            if (created != null
                && DateTime.TryParse(created, Invariant, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime createdUtc))
            {
                result.createdUtc = createdUtc;
            }

            result.modVersion = Limit(ReadString(root, "modVersion"), 40);
            result.gameVersion = Limit(ReadString(root, "gameVersion"), 40);
            string screen = ReadString(root, "screenWidth");
            if (screen != null && int.TryParse(screen, NumberStyles.Integer, Invariant, out int screenWidth) && screenWidth > 0 && screenWidth < 100000)
            {
                result.screenWidth = screenWidth;
            }

            XElement known = root.Element("knownButtons");
            if (known != null)
            {
                result.knownButtons = new List<string>();
                ReadStringList(known, result.knownButtons, ref tooMany);
            }

            XElement settings = root.Element("settings");
            if (settings != null)
            {
                for (int i = 0; i < PresetScalarCatalog.Bools.Count; i++)
                {
                    string key = PresetScalarCatalog.Bools[i].name;
                    string text = ReadString(settings, key);
                    if (text == null)
                    {
                        continue;
                    }

                    if (bool.TryParse(text.Trim(), out bool value))
                    {
                        result.boolScalars[key] = value;
                    }
                    else
                    {
                        result.parseWarnings++;
                    }
                }

                for (int i = 0; i < PresetScalarCatalog.Floats.Count; i++)
                {
                    string key = PresetScalarCatalog.Floats[i].name;
                    string text = ReadString(settings, key);
                    if (text == null)
                    {
                        continue;
                    }

                    if (TryParseFloat(text, out float value))
                    {
                        result.floatScalars[key] = value;
                    }
                    else
                    {
                        result.parseWarnings++;
                    }
                }
            }

            ReadStringList(root.Element(nameof(ModSettings.hiddenFromBarDefs)), result.hiddenFromBarDefs, ref tooMany);
            ReadStringList(root.Element(nameof(ModSettings.forceShowDefs)), result.forceShowDefs, ref tooMany);
            ReadStringList(root.Element(nameof(ModSettings.favoriteDefs)), result.favoriteDefs, ref tooMany);
            ReadStringList(root.Element(nameof(ModSettings.blacklistedFromMenuDefs)), result.blacklistedFromMenuDefs, ref tooMany);
            ReadStringList(root.Element(nameof(ModSettings.customOrderDefs)), result.customOrderDefs, ref tooMany);
            ReadFloatMap(root.Element(nameof(ModSettings.freeSizeWidths)), "def", result.freeSizeWidths, result, ref tooMany);
            ReadFloatMap(root.Element(nameof(ModSettings.freeSizeXPositions)), "def", result.freeSizeXPositions, result, ref tooMany);
            ReadFloatMap(root.Element(nameof(ModSettings.widgetWidths)), "id", result.widgetWidths, result, ref tooMany);
            ReadFloatMap(root.Element(nameof(ModSettings.widgetXPositions)), "id", result.widgetXPositions, result, ref tooMany);

            XElement minimized = root.Element(nameof(ModSettings.minimizedOverrides));
            if (minimized != null)
            {
                int count = 0;
                foreach (XElement li in minimized.Elements("li"))
                {
                    if (++count > MaxListItems)
                    {
                        tooMany = true;
                        break;
                    }

                    string def = ReadKey(li, "def");
                    if (def != null && bool.TryParse(li.Value.Trim(), out bool value))
                    {
                        result.minimizedOverrides.Add(new KeyValuePair<string, bool>(def, value));
                    }
                    else
                    {
                        result.parseWarnings++;
                    }
                }
            }

            XElement appearances = root.Element(nameof(ModSettings.mainButtonAppearances));
            if (appearances != null)
            {
                int count = 0;
                foreach (XElement li in appearances.Elements("li"))
                {
                    if (++count > MaxListItems)
                    {
                        tooMany = true;
                        break;
                    }

                    string def = ReadKey(li, "def");
                    if (def == null)
                    {
                        result.parseWarnings++;
                        continue;
                    }

                    PresetAppearance appearance = new PresetAppearance
                    {
                        def = def,
                        customLabel = Limit(ReadString(li, "customLabel"), MaxStringLength),
                        customDescription = Limit(ReadString(li, "customDescription"), MaxStringLength),
                        iconPath = Limit(ReadString(li, "iconPath"), MaxStringLength),
                    };

                    string showIcon = ReadString(li, "showIcon");
                    if (showIcon != null)
                    {
                        if (bool.TryParse(showIcon.Trim(), out bool show))
                        {
                            appearance.showIcon = show;
                        }
                        else
                        {
                            result.parseWarnings++;
                        }
                    }

                    string iconOnly = ReadString(li, "preferIconOnly");
                    if (iconOnly != null)
                    {
                        if (bool.TryParse(iconOnly.Trim(), out bool only))
                        {
                            appearance.preferIconOnly = only;
                        }
                        else
                        {
                            result.parseWarnings++;
                        }
                    }

                    result.appearances.Add(appearance);
                }
            }

            XElement dropdowns = root.Element(nameof(ModSettings.dropdownConfigs));
            if (dropdowns != null)
            {
                int count = 0;
                foreach (XElement li in dropdowns.Elements("li"))
                {
                    if (++count > MaxListItems)
                    {
                        tooMany = true;
                        break;
                    }

                    string parent = ReadKey(li, "parent", asChild: true);
                    if (parent == null)
                    {
                        result.parseWarnings++;
                        continue;
                    }

                    PresetDropdown dropdown = new PresetDropdown { parent = parent };
                    ReadStringList(li.Element("entries"), dropdown.entries, ref tooMany);
                    ReadStringList(li.Element("entryOrder"), dropdown.entryOrder, ref tooMany);
                    result.dropdowns.Add(dropdown);
                }
            }

            if (tooMany)
            {
                errorKey = PresetErrors.TooLarge;
                return false;
            }

            data = result;
            return true;
        }

        private static string ReadString(XElement parent, string name)
        {
            XElement element = parent.Element(name);
            return element?.Value;
        }

        private static string Limit(string value, int max)
        {
            if (value == null || value.Length <= max)
            {
                return value;
            }

            return value.Substring(0, max);
        }

        // Def names / widget ids: trimmed, non-empty, bounded. Null when unusable.
        private static string ReadKey(XElement element, string name, bool asChild = false)
        {
            string value = asChild ? element.Element(name)?.Value : element.Attribute(name)?.Value;
            if (value == null)
            {
                return null;
            }

            value = value.Trim();
            if (value.Length == 0 || value.Length > 200)
            {
                return null;
            }

            return value;
        }

        private static bool TryParseFloat(string text, out float value)
        {
            return float.TryParse(text.Trim(), NumberStyles.Float, Invariant, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void ReadStringList(XElement parent, List<string> target, ref bool tooMany)
        {
            if (parent == null)
            {
                return;
            }

            int count = 0;
            foreach (XElement li in parent.Elements("li"))
            {
                if (++count > MaxListItems)
                {
                    tooMany = true;
                    return;
                }

                string value = li.Value.Trim();
                if (value.Length > 0 && value.Length <= 200)
                {
                    target.Add(value);
                }
            }
        }

        private static void ReadFloatMap(XElement parent, string keyAttribute, List<KeyValuePair<string, float>> target, PresetData data, ref bool tooMany)
        {
            if (parent == null)
            {
                return;
            }

            int count = 0;
            foreach (XElement li in parent.Elements("li"))
            {
                if (++count > MaxListItems)
                {
                    tooMany = true;
                    return;
                }

                string key = ReadKey(li, keyAttribute);
                if (key != null && TryParseFloat(li.Value, out float value))
                {
                    target.Add(new KeyValuePair<string, float>(key, value));
                }
                else
                {
                    data.parseWarnings++;
                }
            }
        }
    }
}
