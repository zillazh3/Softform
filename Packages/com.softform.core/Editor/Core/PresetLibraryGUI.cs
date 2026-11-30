using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// The preset picker block every region inspector shows: ready-made presets (and, for breasts, saved preset assets), reset, save,
    /// JSON import and export. Edits go through Undo.
    /// </summary>
    internal static class PresetLibraryGUI
    {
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

        /// <summary>Ready-made presets plus, with <paramref name="savedAssets"/>, every saved SoftformBreastPreset asset: load one into the component, or save the current values.</summary>
        /// <param name="defaultName">Name of the preset listed first, shown with the text of <paramref name="defaultLabelKey"/>.</param>
        internal static void Draw(SoftformRegion r, PresetData[] builtIns, string defaultName, string defaultLabelKey, bool savedAssets)
        {
            EditorGUILayout.LabelField(Loc.T("ui.presetLibrary"), EditorStyles.boldLabel);
            // The default first, then everything else A-Z (ready-made and saved presets together).
            var entries = new List<(string label, PresetData data, bool isDefault)>();
            foreach (var p in builtIns) entries.Add((p.name, p, p.name == defaultName));
            if (savedAssets)
                foreach (var guid in AssetDatabase.FindAssets("t:SoftformBreastPreset"))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<SoftformBreastPreset>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null && asset.data != null) entries.Add((Loc.F("ui.saved", asset.name), asset.data, false));
                }
            entries.Sort((x, y) =>
            {
                if (x.isDefault != y.isDefault) return x.isDefault ? -1 : 1;
                return string.Compare(x.label, y.label, StringComparison.OrdinalIgnoreCase);
            });
            var names = entries.Select(e => e.isDefault ? Loc.T(defaultLabelKey) : e.label).ToList();
            var sources = entries.Select(e => e.data).ToList();

            // The popup shows the preset the component currently matches (or Custom) and applies a new choice at once (Undo works).
            int match = sources.FindIndex(s => s.ValuesEqualIn(r.preset, r.preset.integrationType)); // in the mode the component uses
            var shown = new List<string>(names) { Loc.T("ui.custom") };
            int current = match >= 0 ? match : names.Count;
            int pick = EditorGUILayout.Popup(Loc.T("ui.preset"), current, shown.ToArray());
            if (pick != current && pick < names.Count) Apply(r, sources[pick]);

            if (match >= 0 && !string.IsNullOrEmpty(sources[match].notes))
                EditorGUILayout.HelpBox(sources[match].notes, MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (match >= 0 && GUILayout.Button(Loc.T("ui.reset"))) Apply(r, sources[match]);
                // shortcut: saved preset assets are breast-only (SoftformBreastPreset); a region-neutral asset when more regions need it
                if (savedAssets && GUILayout.Button(Loc.T("ui.savePreset"))) SavePreset(r);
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
            string path = EditorUtility.SaveFilePanelInProject(Loc.T("dlg.saveTitle"), string.IsNullOrEmpty(r.preset.name) ? "New Breast Preset" : r.preset.name,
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
