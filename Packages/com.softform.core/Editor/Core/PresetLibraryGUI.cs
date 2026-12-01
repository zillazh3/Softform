using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// The preset picker block every region inspector shows: ready-made presets (and, for breasts, saved preset assets) in a grouped menu,
    /// reset, save, JSON import and export. Edits go through Undo.
    /// </summary>
    internal static class PresetLibraryGUI
    {
        sealed class Entry
        {
            public string label;      // what the button shows when this preset is the current one
            public string path;       // its place in the menu: "Group/Label", or just the label
            public PresetData data;
        }

        // The ready-made presets never change, so they are built once instead of on every repaint.
        static PresetData[] _breastBuiltIns, _gluteBuiltIns;
        static List<SoftformBreastPreset> _saved;
        static bool _savedDirty = true;

        // Where each ready-made breast preset sits in the menu: from the most supported to the bounciest. Glutes have few presets: no groups.
        static readonly Dictionary<string, string> Groups = new Dictionary<string, string>
        {
            ["Sport"] = "pg.firm", ["Firm"] = "pg.firm", ["Perky"] = "pg.firm",
            ["Short bounce"] = "pg.soft", ["Soft"] = "pg.soft", ["Heavy"] = "pg.soft", ["Marshmallow"] = "pg.soft", ["Anime"] = "pg.soft",
            ["Bouncy Perky"] = "pg.bouncy", ["Bouncy Light"] = "pg.bouncy", ["Bouncy"] = "pg.bouncy", ["Bouncy Heavy"] = "pg.bouncy",
            ["Bouncy Jelly"] = "pg.bouncy", ["Super Bouncy"] = "pg.bouncy", ["Jelly"] = "pg.bouncy",
        };

        [InitializeOnLoadMethod]
        static void WatchProject() => EditorApplication.projectChanged += () => _savedDirty = true;

        /// <summary>
        /// Loads a preset's values. Each side keeps the integration type it has now: Simplified and Advanced hold separate values, so
        /// picking a preset never switches the mode. A preset loaded in the other mode only brings its values for the mode in use.
        /// </summary>
        internal static void Apply(SoftformRegion r, PresetData source, string undoName = "Load Softform preset")
        {
            Undo.RecordObject(r, undoName);
            var left = source.Clone();
            left.integrationType = r.preset.integrationType;
            var right = source.Clone();
            right.integrationType = r.presetRight.integrationType;
            r.preset = left;
            r.presetRight = right;
            EditorUtility.SetDirty(r);
        }

        static List<SoftformBreastPreset> SavedAssets()
        {
            if (_saved != null && !_savedDirty) return _saved;
            _saved = new List<SoftformBreastPreset>();
            foreach (var guid in AssetDatabase.FindAssets("t:SoftformBreastPreset"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<SoftformBreastPreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && asset.data != null) _saved.Add(asset);
            }
            _savedDirty = false;
            return _saved;
        }

        /// <summary>
        /// The ready-made presets (grouped, the default first) and, for breasts, every saved SoftformBreastPreset asset: pick one to load it into
        /// the component, or save the current values. Shows what the component matches: a preset, or "Custom, based on" the last one loaded.
        /// </summary>
        internal static void Draw(SoftformRegion r)
        {
            bool glutes = r is SoftformGlutes;
            var builtIns = glutes ? (_gluteBuiltIns ??= PresetData.GluteBuiltIns()) : (_breastBuiltIns ??= PresetData.BuiltIns());
            string defaultName = glutes ? "Glute Natural" : "Natural";
            string defaultLabelKey = glutes ? "ui.gluteNaturalDefault" : "ui.naturalDefault";

            EditorGUILayout.LabelField(Loc.T("ui.presetLibrary"), EditorStyles.boldLabel);
            // The default first, then the ready-made ones in their order (supported to bouncy), then the saved ones A-Z.
            var entries = new List<Entry>();
            foreach (var p in builtIns)
            {
                if (p.name == defaultName) entries.Insert(0, new Entry { label = Loc.T(defaultLabelKey), path = Loc.T(defaultLabelKey), data = p });
                else entries.Add(new Entry { label = p.name, path = Groups.TryGetValue(p.name, out var g) ? Loc.T(g) + "/" + p.name : p.name, data = p });
            }
            if (!glutes)
            {
                var saved = new List<Entry>();
                foreach (var asset in SavedAssets())
                    if (asset != null) saved.Add(new Entry { label = Loc.F("ui.saved", asset.name), path = Loc.T("pg.saved") + "/" + asset.name, data = asset.data });
                saved.Sort((x, y) => string.Compare(x.label, y.label, System.StringComparison.OrdinalIgnoreCase));
                entries.AddRange(saved);
            }

            int match = entries.FindIndex(e => e.data.ValuesEqualIn(r.preset, r.preset.integrationType)); // in the mode the component uses
            // The loaded preset's name stays on the component, so an edited preset still knows where it came from.
            int basedOn = match >= 0 ? match : entries.FindIndex(e => e.data.name == r.preset.name);
            string current = match >= 0 ? entries[match].label
                : basedOn >= 0 ? Loc.F("ui.basedOn", entries[basedOn].label) : Loc.T("ui.custom");

            var rect = EditorGUILayout.GetControlRect();
            rect = EditorGUI.PrefixLabel(rect, new GUIContent(Loc.T("ui.preset")));
            if (EditorGUI.DropdownButton(rect, new GUIContent(current), FocusType.Keyboard))
            {
                var menu = new GenericMenu();
                for (int i = 0; i < entries.Count; i++)
                {
                    var data = entries[i].data;
                    menu.AddItem(new GUIContent(entries[i].path), i == match, () => Apply(r, data));
                }
                menu.DropDown(rect);
            }

            if (match >= 0 && !string.IsNullOrEmpty(entries[match].data.notes))
                EditorGUILayout.HelpBox(entries[match].data.notes, MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (basedOn >= 0 && GUILayout.Button(Loc.F("ui.resetTo", entries[basedOn].label))) Apply(r, entries[basedOn].data);
                // shortcut: saved preset assets are breast-only (SoftformBreastPreset); a region-neutral asset when more regions need it
                if (!glutes && GUILayout.Button(Loc.T("ui.savePreset"))) SavePreset(r);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Loc.T("ui.importJson"))) ImportJson(r);
                if (GUILayout.Button(Loc.T("ui.exportJson"))) ExportJson(r);
            }
        }

        static void ImportJson(SoftformRegion r)
        {
            string path = EditorUtility.OpenFilePanel(Loc.T("dlg.importTitle"), "", "json");
            if (string.IsNullOrEmpty(path)) return;
            if (!PresetJson.TryParse(System.IO.File.ReadAllText(path), out var parsed, out string error))
            {
                EditorUtility.DisplayDialog("Softform", Loc.F("dlg.importError", error), Loc.T("dlg.ok"));
                return;
            }
            Apply(r, parsed, "Import Softform preset");
        }

        static void ExportJson(SoftformRegion r)
        {
            string path = EditorUtility.SaveFilePanel(Loc.T("dlg.exportTitle"), "", string.IsNullOrEmpty(r.preset.name) ? "preset" : r.preset.name, "json");
            if (string.IsNullOrEmpty(path)) return;
            System.IO.File.WriteAllText(path, PresetJson.ToJson(r.preset));
        }

        static void SavePreset(SoftformRegion r)
        {
            string path = EditorUtility.SaveFilePanelInProject(Loc.T("dlg.saveTitle"), string.IsNullOrEmpty(r.preset.name) ? Loc.T("dlg.newPreset") : r.preset.name,
                "asset", Loc.T("dlg.saveMessage"));
            if (string.IsNullOrEmpty(path)) return;
            var asset = ScriptableObject.CreateInstance<SoftformBreastPreset>();
            asset.data = r.preset.Clone();
            asset.data.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(asset);
        }
    }
}
