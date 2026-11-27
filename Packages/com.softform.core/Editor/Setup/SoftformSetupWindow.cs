using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>
    /// Tools > Softform > Setup: pick an avatar, check the bones, body mesh and size blendshapes Softform found by name, and add the
    /// Softform Breast / Softform Glutes component with one button. Nothing is changed until Add or Update is pressed (one undo step).
    /// </summary>
    public sealed class SoftformSetupWindow : EditorWindow
    {
        sealed class Section
        {
            public bool glutes;
            public SetupProposal proposal = new SetupProposal();
        }

        readonly Section _breasts = new Section();
        readonly Section _glutes = new Section { glutes = true };
        VRCAvatarDescriptor _avatar;
        Vector2 _scroll;

        [MenuItem("Tools/Softform/Setup")]
        static void Open() => GetWindow<SoftformSetupWindow>(Loc.T("ui.setup.title")).Show();

        void OnEnable()
        {
            titleContent = new GUIContent(Loc.T("ui.setup.title"));
            minSize = new Vector2(360f, 420f);
            SetAvatar(AvatarFromSelection() ?? OnlyAvatarInScene());
        }

        void OnSelectionChange()
        {
            var picked = AvatarFromSelection();
            if (picked && picked != _avatar) SetAvatar(picked);
            Repaint();
        }

        static VRCAvatarDescriptor AvatarFromSelection()
        {
            var go = Selection.activeGameObject;
            return go && go.scene.IsValid() ? go.GetComponentInParent<VRCAvatarDescriptor>(true) : null;
        }

        static VRCAvatarDescriptor OnlyAvatarInScene()
        {
            var all = FindObjectsOfType<VRCAvatarDescriptor>();
            return all.Length == 1 ? all[0] : null;
        }

        void SetAvatar(VRCAvatarDescriptor avatar)
        {
            _avatar = avatar;
            Refresh(_breasts, false);
            Refresh(_glutes, false);
        }

        /// <summary>Loads the section's fields: the existing component's values, or a fresh proposal (always the proposal when <paramref name="redetect"/>).</summary>
        void Refresh(Section s, bool redetect)
        {
            if (!_avatar) { s.proposal = new SetupProposal(); return; }
            var existing = Existing(s);
            s.proposal = existing && !redetect ? ModuleSetup.FromExisting(existing) : ModuleSetup.Propose(_avatar.transform, s.glutes);
        }

        SoftformRegion Existing(Section s)
        {
            if (!_avatar) return null;
            if (s.glutes) return _avatar.GetComponentInChildren<SoftformGlutes>(true);
            return _avatar.GetComponentInChildren<SoftformBreast>(true);
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox(Loc.T("ui.setup.intro"), MessageType.Info);

            EditorGUI.BeginChangeCheck();
            var picked = (VRCAvatarDescriptor)EditorGUILayout.ObjectField(Loc.T("ui.setup.avatar"), _avatar, typeof(VRCAvatarDescriptor), true);
            if (EditorGUI.EndChangeCheck()) SetAvatar(picked);

            if (!_avatar)
            {
                EditorGUILayout.HelpBox(Loc.T("ui.setup.noAvatar"), MessageType.None);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawSection(_breasts);
            DrawSection(_glutes);
            EditorGUILayout.EndScrollView();
        }

        void DrawSection(Section s)
        {
            var p = s.proposal;
            string component = Loc.T(s.glutes ? "ui.setup.compGlutes" : "ui.setup.compBreast");
            var existing = Existing(s);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(Loc.T(s.glutes ? "ui.setup.glutes" : "ui.setup.breasts"), EditorStyles.boldLabel);

            if (existing) EditorGUILayout.HelpBox(Loc.F("ui.setup.exists", component), MessageType.None);
            else if (!p.left && !p.right) EditorGUILayout.HelpBox(Loc.T("ui.setup.noneFound"), MessageType.Warning);
            if (s.glutes) EditorGUILayout.HelpBox(Loc.T("ui.setup.glutesNote"), MessageType.None);

            p.left = (Transform)EditorGUILayout.ObjectField(Loc.T("ui.setup.leftBone"), p.left, typeof(Transform), true);
            p.right = (Transform)EditorGUILayout.ObjectField(Loc.T("ui.setup.rightBone"), p.right, typeof(Transform), true);
            p.mesh = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(Loc.T("ui.setup.mesh"), p.mesh, typeof(SkinnedMeshRenderer), true);

            string shapes = p.sizeShapes.Count == 0 ? Loc.T("ui.setup.noShapes") : Loc.F("ui.setup.shapes", string.Join(", ", p.sizeShapes.Take(6)) + (p.sizeShapes.Count > 6 ? "..." : ""));
            EditorGUILayout.LabelField(shapes, EditorStyles.miniLabel);

            bool complete = p.IsComplete(_avatar.transform);
            if ((p.left || p.right) && !complete) EditorGUILayout.HelpBox(Loc.T("ui.setup.outside"), MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Loc.T("ui.setup.detect"))) Refresh(s, true);
                using (new EditorGUI.DisabledScope(!complete))
                {
                    if (GUILayout.Button(Loc.F(existing ? "ui.setup.update" : "ui.setup.add", component), GUILayout.MinWidth(160f))) Add(s);
                }
            }
        }

        void Add(Section s)
        {
            SoftformRegion added = s.glutes
                ? (SoftformRegion)ModuleSetup.Apply<SoftformGlutes>(_avatar, s.proposal)
                : ModuleSetup.Apply<SoftformBreast>(_avatar, s.proposal);
            Selection.activeGameObject = added.gameObject;
            EditorGUIUtility.PingObject(added);
            Refresh(s, false);
        }
    }
}
