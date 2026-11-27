using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>
    /// Play Mode only. Lists the BP/ and GP/ animator parameters of an avatar (including PhysBone outputs and contact
    /// proximities), and graphs the last 5 seconds of the selected ones.
    /// </summary>
    public sealed class SoftformMonitorWindow : EditorWindow
    {
        const float WindowSeconds = 5f;
        static readonly string[] PhysBoneSuffixes = { "_IsGrabbed", "_IsPosed", "_Angle", "_Stretch", "_Squish" };

        sealed class Series
        {
            public readonly List<(float t, float v)> samples = new List<(float, float)>();
            public bool graphed;
            public float Last => samples.Count > 0 ? samples[samples.Count - 1].v : 0f;
        }

        readonly Dictionary<string, Series> _series = new Dictionary<string, Series>();
        VRCAvatarDescriptor _avatar;
        Animator _animator;
        Vector2 _scroll;

        [MenuItem("Tools/Softform/Monitor")]
        static void Open() => GetWindow<SoftformMonitorWindow>("Softform Monitor");

        void OnEnable() => EditorApplication.update += OnUpdate;
        void OnDisable() => EditorApplication.update -= OnUpdate;

        void OnUpdate()
        {
            if (!Application.isPlaying) return;
            Sample();
            Repaint();
        }

        void Sample()
        {
            if (!_avatar) { _avatar = FindObjectOfType<VRCAvatarDescriptor>(); _animator = null; _series.Clear(); }
            if (!_avatar) return;
            if (!_animator) _animator = _avatar.GetComponent<Animator>();
            if (!_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController) return;

            float now = Time.realtimeSinceStartup;
            foreach (var p in _animator.parameters)
            {
                if (!p.name.StartsWith("BP/") && !p.name.StartsWith("GP/") && !p.name.StartsWith("SF/")) continue;
                float v;
                switch (p.type)
                {
                    case AnimatorControllerParameterType.Float: v = _animator.GetFloat(p.nameHash); break;
                    case AnimatorControllerParameterType.Int: v = _animator.GetInteger(p.nameHash); break;
                    case AnimatorControllerParameterType.Bool: v = _animator.GetBool(p.nameHash) ? 1f : 0f; break;
                    default: continue; // triggers carry no value
                }
                if (!_series.TryGetValue(p.name, out var s)) _series[p.name] = s = new Series();
                s.samples.Add((now, v));
                while (s.samples.Count > 0 && now - s.samples[0].t > WindowSeconds) s.samples.RemoveAt(0);
            }
        }

        void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode (Gesture Manager or Build & Test emulation) to see live values.", MessageType.Info);
                return;
            }
            if (!_avatar || !_animator)
            {
                EditorGUILayout.HelpBox("No avatar with an Animator found in the scene.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Avatar", _avatar.name);
            Active("BP/On", "BP/GrabOthers");
            if (_series.TryGetValue("GP/On", out var glutes)) EditorGUILayout.LabelField("Glutes", glutes.Last > 0.5f ? "on" : "off");
            if (_series.TryGetValue("SF/On", out var master)) EditorGUILayout.LabelField("Softform (all)", master.Last > 0.5f ? "on" : "off");

            var names = new List<string>(_series.Keys);
            names.Sort();
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(position.height * 0.5f));
            Section("Parameters", names, n => !IsPhysBoneOutput(n) && !IsContact(n));
            Section("PhysBone outputs", names, IsPhysBoneOutput);
            Section("Contact proximities", names, IsContact);
            EditorGUILayout.EndScrollView();

            DrawGraph();
        }

        void Active(string on, string grab)
        {
            string text = _series.TryGetValue(on, out var o) ? (o.Last > 0.5f ? "on" : "off") : "?";
            string g = _series.TryGetValue(grab, out var gs) ? (gs.Last > 0.5f ? "others can grab" : "others cannot grab") : "-";
            EditorGUILayout.LabelField("State", $"{text}, {g}");
        }

        static bool IsPhysBoneOutput(string n)
        {
            foreach (var s in PhysBoneSuffixes) if (n.EndsWith(s)) return true;
            return false;
        }

        static bool IsContact(string n) => n.Contains("Prox") || n.Contains("Contact");

        void Section(string title, List<string> names, System.Func<string, bool> filter)
        {
            bool header = false;
            foreach (var n in names)
            {
                if (!filter(n)) continue;
                if (!header) { EditorGUILayout.LabelField(title, EditorStyles.boldLabel); header = true; }
                var s = _series[n];
                using (new EditorGUILayout.HorizontalScope())
                {
                    s.graphed = EditorGUILayout.ToggleLeft(n, s.graphed, GUILayout.MinWidth(180));
                    EditorGUILayout.LabelField(s.Last.ToString("0.###"), GUILayout.Width(70));
                }
            }
        }

        void DrawGraph()
        {
            var rect = GUILayoutUtility.GetRect(10, 10, 140, 10000, GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(rect, new Color(0.12f, 0.12f, 0.12f));

            float min = float.MaxValue, max = float.MinValue;
            foreach (var s in _series.Values)
            {
                if (!s.graphed) continue;
                foreach (var (_, v) in s.samples) { min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
            }
            if (min > max) return;
            if (Mathf.Approximately(min, max)) { min -= 0.5f; max += 0.5f; }

            float now = Time.realtimeSinceStartup;
            int colorIndex = 0;
            foreach (var kv in _series)
            {
                var s = kv.Value;
                if (!s.graphed || s.samples.Count < 2) continue;
                var points = new Vector3[s.samples.Count];
                for (int i = 0; i < points.Length; i++)
                {
                    float x = rect.xMax - (now - s.samples[i].t) / WindowSeconds * rect.width;
                    float y = rect.yMax - (s.samples[i].v - min) / (max - min) * rect.height;
                    points[i] = new Vector3(x, y, 0f);
                }
                Handles.color = Color.HSVToRGB((colorIndex++ * 0.17f) % 1f, 0.6f, 1f);
                Handles.DrawAAPolyLine(2f, points);
                GUI.Label(new Rect(rect.x + 4, rect.y + 2 + 14 * (colorIndex - 1), rect.width, 16), kv.Key, EditorStyles.miniLabel);
            }
            GUI.Label(new Rect(rect.x + 4, rect.yMax - 16, 120, 16), $"{min:0.##} .. {max:0.##}  (last {WindowSeconds:0}s)", EditorStyles.miniLabel);
        }
    }
}
