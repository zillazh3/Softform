using System;
using System.Collections.Generic;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Validation.Performance;

namespace Softform
{
    /// <summary>The cost of a module and how it ranks: what the status line and the Info tab show.</summary>
    internal readonly struct InspectorPerf
    {
        public readonly bool ok;
        public readonly PerfStats stats;
        public readonly PerfRanks pc, quest;
        public InspectorPerf(PerfStats stats)
        {
            ok = true;
            this.stats = stats;
            pc = PerfCounter.Rank(stats, false);
            quest = PerfCounter.Rank(stats, true);
        }
    }

    /// <summary>
    /// The flow shared by the Breast and Glutes inspectors. Status and problems stay on top, always visible. Under them a tab bar
    /// (Setup, Physics, Effects, Info) shows one task at a time; each tab lists its groups from <see cref="InspectorLayout"/>: a basic
    /// group is open under its title, an advanced group is a foldout that starts closed. Fields that do not apply are hidden.
    /// </summary>
    internal abstract class RegionInspector : Editor
    {
        static readonly string[] LanguageNames = { "Auto", "English", "Español (México)" };

        protected abstract InspectorLayout.Tab[] LayoutTabs { get; }
        /// <summary>Localization key of the text at the top of the Info tab.</summary>
        protected abstract string IntroKey { get; }
        protected abstract bool IsVisible(string field);
        protected abstract List<ValidationIssue> Validate();
        protected abstract InspectorPerf ComputePerf();

        /// <summary>Extra content of a group, drawn directly (not through the SerializedObject) before or after its fields.</summary>
        protected virtual void BeforeGroup(InspectorLayout.Group group) { }
        protected virtual void AfterGroup(InspectorLayout.Group group) { }
        /// <summary>Runs the one-click fix of an issue (an issue without a fix never gets a button).</summary>
        protected virtual void RunFix(ValidationIssue issue) { }

        protected virtual void DrawField(SerializedProperty p, string name, GUIContent label)
        {
            if (name == "preset" || name == "presetRight") DrawPresetValues(p, label);
            else EditorGUILayout.PropertyField(p, label, true);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var issues = Validate();
            var perf = ComputePerf();
            DrawStatus(issues, perf);
            DrawIssues(issues);

            var tabs = LayoutTabs;
            var titles = tabs.Select(t => Loc.T(t.titleKey)).Append(Loc.T("tab.info")).ToArray();
            string key = "Softform.Tab." + target.GetType().Name;
            int selected = Mathf.Clamp(SessionState.GetInt(key, 0), 0, titles.Length - 1);
            selected = GUILayout.Toolbar(selected, titles);
            SessionState.SetInt(key, selected);
            EditorGUILayout.Space(4);

            if (selected < tabs.Length)
                foreach (var group in tabs[selected].groups) DrawGroup(tabs[selected].id, group);
            else
                DrawInfo(perf);

            if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll(); // an edit here shows in the Scene View at once
        }

        // ---- layout helpers

        static bool Foldout(string id, string title, bool openByDefault)
        {
            string key = "Softform.Fold." + id;
            bool open = EditorGUILayout.Foldout(SessionState.GetBool(key, openByDefault), title, true, EditorStyles.foldoutHeader);
            SessionState.SetBool(key, open);
            return open;
        }

        /// <summary>Runs a block that edits the component directly (not through the SerializedObject): pending edits are saved first and the object is re-read after.</summary>
        protected void Direct(Action draw)
        {
            serializedObject.ApplyModifiedProperties();
            draw();
            serializedObject.Update();
        }

        void DrawStatus(List<ValidationIssue> issues, InspectorPerf perf)
        {
            int errors = issues.Count(i => i.level == IssueLevel.Error), warnings = issues.Count(i => i.level == IssueLevel.Warning);
            string pc = perf.ok ? perf.pc.Overall.ToString() : "-", quest = perf.ok ? perf.quest.Overall.ToString() : "-";
            var type = errors > 0 ? MessageType.Error : warnings > 0 ? MessageType.Warning : MessageType.Info;
            EditorGUILayout.HelpBox(Loc.F("ui.status", errors, warnings, pc, quest), type);
        }

        void DrawIssues(List<ValidationIssue> issues)
        {
            foreach (var issue in issues)
            {
                var type = issue.level == IssueLevel.Error ? MessageType.Error
                    : issue.level == IssueLevel.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.HelpBox(issue.Text, type);
                if (issue.fix == null || !GUILayout.Button(issue.FixLabel)) continue;
                RunFix(issue);
                GUIUtility.ExitGUI(); // the issue list is stale after a fix: redraw from the top
            }
        }

        void DrawGroup(string tabId, InspectorLayout.Group group)
        {
            var fields = group.fields.Where(IsVisible).ToList();
            if (fields.Count == 0) return;

            string title = Loc.T(group.titleKey);
            if (group.id == InspectorLayout.CollisionGroup)
            {
                // one drawer for both modules: its fields are listed in the layout (so every field is accounted for) but drawn together
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                CollisionInspector.Draw(serializedObject, (SoftformRegion)target);
                EditorGUILayout.Space(2);
                return;
            }
            if (group.advanced)
            {
                if (!Foldout($"{target.GetType().Name}.{tabId}.{group.id}", Loc.F("ui.advanced", title), false)) return;
            }
            else
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            }

            using (new EditorGUI.IndentLevelScope())
            {
                Direct(() => BeforeGroup(group));
                foreach (var name in fields)
                {
                    var p = serializedObject.FindProperty(name);
                    if (p != null) DrawField(p, name, Loc.Label(p));
                }
                Direct(() => AfterGroup(group));
            }
            EditorGUILayout.Space(2);
        }

        void DrawInfo(InspectorPerf perf)
        {
            var language = (Loc.Language)EditorGUILayout.Popup(Loc.T("ui.language"), (int)Loc.Setting, LanguageNames);
            if (language != Loc.Setting) Loc.Setting = language;
            EditorGUILayout.HelpBox(Loc.T(IntroKey), MessageType.None);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(Loc.T("s.perf"), EditorStyles.boldLabel);
            DrawPerformance(perf);
        }

        // ---- field helpers

        /// <summary>Popup with localized value names (the enums are declared 0..n-1, so the index is the value).</summary>
        internal static void EnumField(SerializedProperty p, GUIContent label, Type enumType)
        {
            var shown = Enum.GetNames(enumType).Select(n => new GUIContent(Loc.T($"e.{enumType.Name}.{n}", n))).ToArray();
            EditorGUI.BeginChangeCheck();
            int index = EditorGUILayout.Popup(label, p.enumValueIndex, shown);
            if (EditorGUI.EndChangeCheck()) p.enumValueIndex = index;
        }

        /// <summary>
        /// One preset's values, each with its own localized label and tooltip, under a foldout. Only the integration-specific values of the
        /// selected mode are shown (Simplified: Spring; Advanced: Momentum and Stiffness); the hidden ones keep their values.
        /// </summary>
        protected static void DrawPresetValues(SerializedProperty p, GUIContent label)
        {
            p.isExpanded = EditorGUILayout.Foldout(p.isExpanded, label, true);
            if (!p.isExpanded) return;
            bool simplified = p.FindPropertyRelative("integrationType").intValue == (int)VRC.Dynamics.VRCPhysBoneBase.IntegrationType.Simplified;
            var child = p.Copy();
            var end = p.GetEndProperty();
            bool enter = true;
            using (new EditorGUI.IndentLevelScope())
                while (child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end))
                {
                    enter = false;
                    if (simplified ? child.name == "momentum" || child.name == "stiffness" : child.name == "spring") continue;
                    EditorGUILayout.PropertyField(child, Loc.Label(child), true);
                }
        }

        // ---- performance table

        static void DrawPerformance(InspectorPerf perf)
        {
            if (!perf.ok)
            {
                EditorGUILayout.HelpBox(Loc.T("pf.fixErrors"), MessageType.None);
                return;
            }
            var stats = perf.stats;
            var pc = perf.pc;
            var quest = perf.quest;

            Row("", Loc.T("pf.count"), "PC", "Quest", true, default, default);
            Row(Loc.T("pf.physBones"), stats.physBones, pc.physBones, quest.physBones);
            Row(Loc.T("pf.transforms"), stats.transforms, pc.transforms, quest.transforms);
            Row(Loc.T("pf.colliders"), stats.colliders, pc.colliders, quest.colliders);
            Row(Loc.T("pf.checks"), stats.collisionChecks, pc.collisionChecks, quest.collisionChecks);
            Row(Loc.T("pf.contacts"), stats.contacts, pc.contacts, quest.contacts);
            if (stats.audioSources > 0) Row(Loc.T("pf.audio"), stats.audioSources);
            if (stats.particleSystems > 0) Row(Loc.T("pf.particles"), stats.particleSystems);
            Row(Loc.T("pf.constraints"), stats.constraints);
            Row(Loc.T("pf.bits"), stats.syncedBits);
            Row(Loc.T("pf.overall"), "", pc.Overall.ToString(), quest.Overall.ToString(), true, pc.Overall, quest.Overall);
        }

        static void Row(string label, int count, PerformanceRating pc = PerformanceRating.None, PerformanceRating quest = PerformanceRating.None)
        {
            Row(label, count.ToString(), pc == PerformanceRating.None ? "" : pc.ToString(),
                quest == PerformanceRating.None ? "" : quest.ToString(), false, pc, quest);
        }

        static void Row(string label, string count, string pcText, string questText, bool bold, PerformanceRating pc, PerformanceRating quest)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var style = bold ? EditorStyles.boldLabel : EditorStyles.label;
                EditorGUILayout.LabelField(label, style, GUILayout.MinWidth(130));
                EditorGUILayout.LabelField(count, style, GUILayout.Width(50));
                Colored(pcText, pc, style);
                Colored(questText, quest, style);
            }
        }

        static void Colored(string text, PerformanceRating rating, GUIStyle baseStyle)
        {
            var style = new GUIStyle(baseStyle);
            style.normal.textColor = ColorOf(rating, style.normal.textColor);
            EditorGUILayout.LabelField(text, style, GUILayout.Width(70));
        }

        static Color ColorOf(PerformanceRating r, Color fallback)
        {
            switch (r)
            {
                case PerformanceRating.Excellent: return new Color(0.3f, 0.8f, 0.4f);
                case PerformanceRating.Good: return new Color(0.6f, 0.8f, 0.3f);
                case PerformanceRating.Medium: return new Color(0.9f, 0.8f, 0.2f);
                case PerformanceRating.Poor: return new Color(0.95f, 0.55f, 0.2f);
                case PerformanceRating.VeryPoor: return new Color(0.9f, 0.3f, 0.3f);
                default: return fallback;
            }
        }
    }
}
