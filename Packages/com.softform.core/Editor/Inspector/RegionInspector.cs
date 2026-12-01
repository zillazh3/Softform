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
        /// <summary>Own-hand and custom PhysBone colliders every bone of the module is checked against.</summary>
        public readonly int hands;
        public InspectorPerf(PerfStats stats, int hands = 0)
        {
            ok = true;
            this.stats = stats;
            this.hands = hands;
            pc = PerfCounter.Rank(stats, false);
            quest = PerfCounter.Rank(stats, true);
        }
    }

    /// <summary>
    /// The flow shared by the Breast and Glutes inspectors. Status and problems stay on top, always visible. Under them a tab bar
    /// (Setup, Physics, Interaction, Info) shows one task at a time; each tab lists its groups from <see cref="InspectorLayout"/>: a basic
    /// group is open under its title, an advanced group is a foldout that starts closed (and remembers how you left it). Fields that do not apply are hidden.
    /// The validation and the cost are computed once and reused until something changes: they walk the avatar and the body mesh, which is
    /// too much to repeat on every GUI event.
    /// </summary>
    internal abstract class RegionInspector : Editor
    {
        static readonly string[] LanguageNames = { "Auto", "English", "Español (México)" };
        const double MinRefresh = 0.25, MaxAge = 2.0; // seconds: how soon after a change, and how long an unchanged result is trusted

        protected abstract InspectorLayout.Tab[] LayoutTabs { get; }
        /// <summary>Localization key of the text at the top of the Info tab.</summary>
        protected abstract string IntroKey { get; }
        protected abstract bool IsVisible(string field);
        protected abstract List<ValidationIssue> Validate();
        protected abstract InspectorPerf ComputePerf();
        /// <summary>The preset picker (ready-made presets, reset, save, JSON) drawn at the top of the preset group.</summary>
        protected abstract void DrawPresetLibrary();

        SoftformRegion Region => (SoftformRegion)target;
        CustomCollidersList _customColliders;

        // ---- the validation and cost snapshot

        readonly List<ValidationIssue> _shown = new List<ValidationIssue>();   // errors, warnings and Info issues that have a fix button
        readonly List<ValidationIssue> _notes = new List<ValidationIssue>();   // the other Info issues, folded away
        readonly List<string> _visible = new List<string>();
        readonly Dictionary<string, string> _chips = new Dictionary<string, string>(); // field -> what switching it on costs
        InspectorPerf _perf;
        bool _hasSnapshot, _snapshotDirty = true;
        double _snapshotTime;

        void OnEnable()
        {
            Undo.undoRedoPerformed += MarkDirty;
            EditorApplication.hierarchyChanged += MarkDirty;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= MarkDirty;
            EditorApplication.hierarchyChanged -= MarkDirty;
        }

        void MarkDirty()
        {
            _snapshotDirty = true;
            Repaint();
        }

        /// <summary>
        /// Recomputes the issues and the cost at most once per <see cref="MinRefresh"/> after a change and once per <see cref="MaxAge"/> otherwise,
        /// and only on a Layout event, so the Layout and Repaint passes of a frame always draw the same controls.
        /// </summary>
        void RefreshSnapshot()
        {
            bool layout = Event.current.type == EventType.Layout;
            double age = EditorApplication.timeSinceStartup - _snapshotTime;
            if (_hasSnapshot)
            {
                if (!layout) return;
                if (age <= (_snapshotDirty ? MinRefresh : MaxAge))
                {
                    if (_snapshotDirty) Repaint(); // look again when the delay has passed
                    return;
                }
            }

            _shown.Clear();
            _notes.Clear();
            foreach (var issue in Validate())
            {
                if (issue.level == IssueLevel.Info && issue.fix == null) _notes.Add(issue);
                else _shown.Add(issue);
            }
            _perf = ComputePerf();
            _chips.Clear();
            foreach (var cost in PerfCounter.OptionCosts(Region))
            {
                string chip = Chip(cost.Value);
                if (chip != null) _chips[cost.Key] = chip;
            }
            _snapshotTime = EditorApplication.timeSinceStartup;
            _snapshotDirty = false;
            _hasSnapshot = true;
        }

        /// <summary>"Costs +2 contacts, +1 synced bit": what switching an option on adds. Null when it adds nothing countable.</summary>
        static string Chip(PerfStats d)
        {
            var parts = new List<string>();
            void Part(int n, string unitKey)
            {
                if (n != 0) parts.Add((n > 0 ? "+" : "") + n + " " + Loc.T(unitKey));
            }
            Part(d.physBones, "cost.pb");
            Part(d.transforms, "cost.tr");
            Part(d.colliders, "cost.col");
            Part(d.collisionChecks, "cost.chk");
            Part(d.contacts, "cost.con");
            Part(d.syncedBits, "cost.bit");
            Part(d.audioSources, "cost.aud");
            Part(d.particleSystems, "cost.par");
            return parts.Count == 0 ? null : Loc.F("cost.line", string.Join(", ", parts));
        }

        /// <summary>The cost line under a toggle, when there is one.</summary>
        void DrawChip(string field)
        {
            if (_chips.TryGetValue(field, out var chip)) EditorGUILayout.LabelField("", chip, EditorStyles.miniLabel);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            RefreshSnapshot();
            DrawStatus();
            DrawIssues();

            var tabs = LayoutTabs;
            string key = "Softform.Tab." + target.GetType().Name;
            int selected = Mathf.Clamp(SessionState.GetInt(key, 0), 0, tabs.Length);
            var titles = new string[tabs.Length + 1];
            for (int i = 0; i < tabs.Length; i++) titles[i] = Loc.T(tabs[i].titleKey);
            titles[tabs.Length] = Loc.T("tab.info");
            selected = GUILayout.Toolbar(selected, titles);
            SessionState.SetInt(key, selected);
            EditorGUILayout.Space(4);

            if (selected < tabs.Length)
            {
                var tab = tabs[selected];
                if (tab.id != "setup" && !Region.leftBase && !Region.rightBase)
                    EditorGUILayout.HelpBox(Loc.T("ui.needBones"), MessageType.Info);
                foreach (var group in tab.groups) DrawGroup(tab.id, group);
            }
            else
            {
                DrawInfo();
            }

            bool applied = serializedObject.ApplyModifiedProperties();
            if (applied || GUI.changed) _snapshotDirty = true;
            if (applied) SceneView.RepaintAll(); // an edit here shows in the Scene View at once
        }

        // ---- layout helpers

        // The foldout states are per user and survive restarts: EditorPrefs, read once and cached (it is a registry read on Windows).
        static readonly Dictionary<string, bool> FoldCache = new Dictionary<string, bool>();

        /// <summary>A foldout header whose open state is remembered across sessions under <paramref name="id"/>.</summary>
        internal static bool Foldout(string id, string title, bool openByDefault)
        {
            string key = "Softform.Fold." + id;
            if (!FoldCache.TryGetValue(key, out bool open)) FoldCache[key] = open = EditorPrefs.GetBool(key, openByDefault);
            bool now = EditorGUILayout.Foldout(open, title, true, EditorStyles.foldoutHeader);
            if (now != open)
            {
                FoldCache[key] = now;
                EditorPrefs.SetBool(key, now);
            }
            return now;
        }

        /// <summary>Runs a block that edits the component directly (not through the SerializedObject): pending edits are saved first and the object is re-read after.</summary>
        protected void Direct(Action draw)
        {
            serializedObject.ApplyModifiedProperties();
            draw();
            serializedObject.Update();
        }

        void DrawStatus()
        {
            int errors = 0, warnings = 0;
            foreach (var issue in _shown)
            {
                if (issue.level == IssueLevel.Error) errors++;
                else if (issue.level == IssueLevel.Warning) warnings++;
            }
            string pc = _perf.ok ? _perf.pc.Overall.ToString() : "-", quest = _perf.ok ? _perf.quest.Overall.ToString() : "-";
            if (errors == 0 && warnings == 0)
            {
                EditorGUILayout.LabelField(Loc.F("ui.statusOk", pc, quest), EditorStyles.boldLabel);
                return;
            }
            EditorGUILayout.HelpBox(Loc.F("ui.status", errors, warnings, pc, quest), errors > 0 ? MessageType.Error : MessageType.Warning);
        }

        void DrawIssues()
        {
            foreach (var issue in _shown)
            {
                var type = issue.level == IssueLevel.Error ? MessageType.Error
                    : issue.level == IssueLevel.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.HelpBox(issue.Text, type);
                if (issue.fix == null || !GUILayout.Button(issue.FixLabel)) continue;
                issue.fix(Region);
                _hasSnapshot = false;
                GUIUtility.ExitGUI(); // the issue list is stale after a fix: redraw from the top
            }
            if (_notes.Count > 0 && Foldout("Notes", Loc.F("ui.notes", _notes.Count), false))
                foreach (var note in _notes) EditorGUILayout.HelpBox(note.Text, MessageType.Info);
        }

        void DrawGroup(string tabId, InspectorLayout.Group group)
        {
            _visible.Clear();
            foreach (var field in group.fields) if (IsVisible(field)) _visible.Add(field);
            if (_visible.Count == 0) return;

            string title = Loc.T(group.titleKey);
            if (group.advanced)
            {
                // the manual size source starts open once it is on: its weights are drawn under the fields
                bool openByDefault = group.id == "sizeManual" && Region.manualSizeSource;
                if (!Foldout($"{target.GetType().Name}.{tabId}.{group.id}", Loc.F("ui.advanced", title), openByDefault)) return;
            }
            else
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            }

            using (new EditorGUI.IndentLevelScope())
            {
                if (group.id == InspectorLayout.CollisionGroup)
                {
                    // one drawer for both modules: its fields are listed in the layout (so every field is accounted for) but drawn together
                    string colliders = Region is SoftformGlutes ? "gluteColliders" : "breastColliders";
                    _chips.TryGetValue(colliders, out var chip);
                    CollisionInspector.Draw(serializedObject, Region, chip);
                }
                else if (group.id == InspectorLayout.ContactsGroup)
                {
                    CollisionInspector.DrawContacts(serializedObject, Region);
                }
                else
                {
                    Direct(() => DrawBefore(group));
                    foreach (var name in _visible)
                    {
                        var p = serializedObject.FindProperty(name);
                        if (p != null) DrawField(p, name, Loc.Label(p));
                    }
                    Direct(() => DrawAfter(group));
                }
            }
            EditorGUILayout.Space(2);
        }

        /// <summary>What a group shows above its fields.</summary>
        void DrawBefore(InspectorLayout.Group group)
        {
            if (group.id == "preset") DrawPresetLibrary();
            else if (group.id == "hands") DrawHandsInfo();
        }

        /// <summary>What a group shows under its fields.</summary>
        void DrawAfter(InspectorLayout.Group group)
        {
            switch (group.id)
            {
                case "bones":
                    if (GUILayout.Button(Loc.T("ui.suggestBones"))) RegionTools.SuggestBones(Region);
                    break;
                case "shape": RegionTools.DrawSizeSection(Region); break;
                case "sizeManual": RegionTools.DrawManualSize(Region); break;
            }
        }

        /// <summary>How many hand colliders the module listens to, and what they cost: each one is checked against every bone of every PhysBone.</summary>
        void DrawHandsInfo()
        {
            if (!_perf.ok) return;
            EditorGUILayout.HelpBox(Loc.F("hands.info", _perf.hands, _perf.stats.collisionChecks), MessageType.None);
        }

        void DrawInfo()
        {
            EditorGUILayout.HelpBox(Loc.T(IntroKey), MessageType.None);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(Loc.T("info.willBuild"), EditorStyles.boldLabel);
            DrawBuildSummary();
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(Loc.T("s.perf"), EditorStyles.boldLabel);
            DrawPerformance(_perf);
            EditorGUILayout.Space(4);
            var language = (Loc.Language)EditorGUILayout.Popup(Loc.T("ui.language"), (int)Loc.Setting, LanguageNames);
            if (language != Loc.Setting) Loc.Setting = language;
        }

        /// <summary>The menu entries and synced parameters the build adds: what the avatar's radial menu and parameter memory will see.</summary>
        void DrawBuildSummary()
        {
            var plan = CollisionVolumes.Plan(Region);
            if (plan == null)
            {
                EditorGUILayout.HelpBox(Loc.T("pf.fixErrors"), MessageType.None);
                return;
            }
            var names = Region is SoftformGlutes ? RegionNames.Glutes : RegionNames.Breast;
            var menu = new List<string> { "On" };
            var parameters = new List<string> { names.On };
            if (plan.gravityMode != GravityMode.Off) { menu.Add("Gravity"); parameters.Add(AnimatorBuilder.ParamGravity); }
            if (plan.TouchOthersMenu) { menu.Add("Touch Others"); parameters.Add(names.TouchOthers); }
            if (plan.TouchSelfMenu) { menu.Add("Touch Self"); parameters.Add(names.TouchSelf); }
            if (plan.allowOthersGrab) { menu.Add("Allow Grab"); parameters.Add(names.GrabOthers); }

            string menuName = string.IsNullOrEmpty(Region.menuName) ? (Region is SoftformGlutes ? "Glutes" : "Breasts") : Region.menuName;
            EditorGUILayout.HelpBox(Loc.F("info.menu", menuName, string.Join(", ", menu)), MessageType.None);
            EditorGUILayout.HelpBox(Loc.F("info.params", parameters.Count, string.Join(", ", parameters)), MessageType.None);
        }

        // ---- field helpers

        protected virtual void DrawField(SerializedProperty p, string name, GUIContent label)
        {
            if (name == "preset" || name == "presetRight") DrawPresetValues(p, Region);
            else if (name == "customColliders") (_customColliders ??= new CustomCollidersList()).Draw(this, p, label);
            else if (name == "asymmetry") DrawAsymmetry(p, label);
            else if (p.propertyType == SerializedPropertyType.Enum) EnumField(p, label, EnumTypeOf(target.GetType(), name));
            else
            {
                EditorGUILayout.PropertyField(p, label, true);
                DrawChip(name);
            }
        }

        static readonly Dictionary<string, Type> EnumTypes = new Dictionary<string, Type>();

        /// <summary>The enum type of a serialized field, found by name on the component (cached).</summary>
        static Type EnumTypeOf(Type component, string field)
        {
            string key = component.Name + "." + field;
            if (!EnumTypes.TryGetValue(key, out var type)) EnumTypes[key] = type = component.GetField(field)?.FieldType;
            return type;
        }

        /// <summary>Popup with localized value names (the enums are declared 0..n-1, so the index is the value).</summary>
        internal static void EnumField(SerializedProperty p, GUIContent label, Type enumType)
        {
            if (enumType == null)
            {
                EditorGUILayout.PropertyField(p, label);
                return;
            }
            var shown = Enum.GetNames(enumType).Select(n => new GUIContent(Loc.T($"e.{enumType.Name}.{n}", n))).ToArray();
            EditorGUI.BeginChangeCheck();
            int index = EditorGUILayout.Popup(label, p.enumValueIndex, shown);
            if (EditorGUI.EndChangeCheck()) p.enumValueIndex = index;
        }

        /// <summary>The left / right difference stored as a fraction (0..0.1), shown as a percentage.</summary>
        static void DrawAsymmetry(SerializedProperty p, GUIContent label)
        {
            var rect = EditorGUILayout.GetControlRect();
            label = EditorGUI.BeginProperty(rect, label, p);
            EditorGUI.BeginChangeCheck();
            float percent = EditorGUI.Slider(rect, label, p.floatValue * 100f, 0f, 10f);
            if (EditorGUI.EndChangeCheck()) p.floatValue = percent / 100f;
            EditorGUI.EndProperty();
        }

        /// <summary>
        /// One preset's values in three labelled blocks (motion, weight, limits). Only the integration-specific values of the selected mode are
        /// shown (Simplified: Spring; Advanced: Momentum and Stiffness); the hidden ones keep their values. The name and the description are
        /// not tunable and stay out; the splay factor only exists on breasts. With Mirror L/R off the two sides get a heading each.
        /// </summary>
        static void DrawPresetValues(SerializedProperty p, SoftformRegion region)
        {
            bool right = p.name == "presetRight";
            if (!region.mirrorLR) EditorGUILayout.LabelField(Loc.T(right ? "f.presetRight" : "ui.leftValues"), EditorStyles.boldLabel);

            var integration = p.FindPropertyRelative("integrationType");
            EditorGUILayout.PropertyField(integration, Loc.Label(integration));
            bool simplified = integration.intValue == (int)VRC.Dynamics.VRCPhysBoneBase.IntegrationType.Simplified;

            Subheading("pb.motion");
            PresetValue(p, "pull");
            PresetValue(p, simplified ? "spring" : "momentum");
            if (!simplified) PresetValue(p, "stiffness");
            Subheading("pb.weight");
            PresetValue(p, "gravity");
            PresetValue(p, "gravityFalloff");
            PresetValue(p, "immobile");
            Subheading("pb.limits");
            PresetValue(p, "maxPitch");
            PresetValue(p, "maxYaw");
            PresetValue(p, "maxStretch");
            PresetValue(p, "maxSquish");
            PresetValue(p, "stretchMotion");
            if (!(region is SoftformGlutes)) PresetValue(p, "splayFactor");
            EditorGUILayout.Space(2);
        }

        static void Subheading(string key) => EditorGUILayout.LabelField(Loc.T(key), EditorStyles.miniBoldLabel);

        static void PresetValue(SerializedProperty preset, string name)
        {
            var child = preset.FindPropertyRelative(name);
            if (child != null) EditorGUILayout.PropertyField(child, Loc.Label(child), true);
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
            EditorGUILayout.HelpBox(Loc.T(stats.audioSources > 0 || stats.particleSystems > 0 ? "pf.noteExtras" : "pf.noteModule"), MessageType.None);
        }

        static void Row(string label, int count, PerformanceRating pc = PerformanceRating.None, PerformanceRating quest = PerformanceRating.None)
        {
            Row(label, count.ToString(), pc == PerformanceRating.None ? "" : pc.ToString(),
                quest == PerformanceRating.None ? "" : quest.ToString(), false, pc, quest);
        }

        // One style per rating colour, built once: a new GUIStyle per cell on every repaint is wasteful.
        static readonly Dictionary<(bool bold, PerformanceRating rating), GUIStyle> RowStyles = new Dictionary<(bool, PerformanceRating), GUIStyle>();

        static GUIStyle StyleFor(bool bold, PerformanceRating rating)
        {
            if (RowStyles.TryGetValue((bold, rating), out var cached) && cached != null) return cached;
            var style = new GUIStyle(bold ? EditorStyles.boldLabel : EditorStyles.label);
            style.normal.textColor = ColorOf(rating, style.normal.textColor);
            return RowStyles[(bold, rating)] = style;
        }

        static void Row(string label, string count, string pcText, string questText, bool bold, PerformanceRating pc, PerformanceRating quest)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var style = bold ? EditorStyles.boldLabel : EditorStyles.label;
                EditorGUILayout.LabelField(label, style, GUILayout.MinWidth(130));
                EditorGUILayout.LabelField(count, style, GUILayout.Width(50));
                EditorGUILayout.LabelField(pcText, StyleFor(bold, pc), GUILayout.Width(70));
                EditorGUILayout.LabelField(questText, StyleFor(bold, quest), GUILayout.Width(70));
            }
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
