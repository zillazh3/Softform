using System.Collections.Generic;
using Softform.Core;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using VRC.Dynamics;

namespace Softform
{
    /// <summary>
    /// The Custom colliders list of a region inspector: a reorderable list (the handle is the only grab area) of PhysBone collider fields,
    /// a "+" button, a right-click menu per row (remove, ping), drag and drop of colliders or GameObjects onto the list, and the build warnings.
    /// Every edit goes through the SerializedProperty, so undo, redo and prefab overrides work as for any other field.
    /// </summary>
    internal sealed class CustomCollidersList
    {
        const string Field = "customColliders";
        static readonly Color DropHighlight = new Color(0.3f, 0.6f, 1f, 0.2f);

        ReorderableList _list;
        GUIContent _label;
        Rect _rect;       // the list's rect from the last repaint: the drag and drop and the empty-space menu hit-test against it
        bool _rowClick;   // a right-click landed on a row this pass: the row's own menu handles it
        bool _hover;      // a valid drag is over the list

        [InitializeOnLoadMethod]
        static void Register() => EditorApplication.contextualPropertyMenu += RowMenu;

        public void Draw(Editor editor, SerializedProperty prop, GUIContent label)
        {
            _label = label;
            if (_list == null || _list.serializedProperty.serializedObject != prop.serializedObject) Build(prop);
            var e = Event.current;
            HandleDrag(editor);

            _rowClick = false;
            _list.DoLayoutList();
            if (e.type == EventType.Repaint)
            {
                _rect = GUILayoutUtility.GetLastRect();
                if (_hover) EditorGUI.DrawRect(_rect, DropHighlight);
            }

            if (e.type == EventType.ContextClick && !_rowClick && _rect.Contains(e.mousePosition))
            {
                var so = prop.serializedObject;
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent(Loc.T("ui.ccAdd")), false, () => { so.Update(); Append(so.FindProperty(Field), null); so.ApplyModifiedProperties(); });
                menu.ShowAsContext();
                e.Use();
            }

            foreach (var issue in CustomColliders.Issues((SoftformRegion)editor.target))
                EditorGUILayout.HelpBox(issue.Text, MessageType.Warning);
        }

        void Build(SerializedProperty prop)
        {
            // draggable, header, add button, no remove button (removing is the row's right-click menu)
            _list = new ReorderableList(prop.serializedObject, prop, true, true, true, false)
            {
                elementHeight = EditorGUIUtility.singleLineHeight + 4,
                drawHeaderCallback = r => EditorGUI.LabelField(r, _label),
                drawElementCallback = (r, i, active, focused) =>
                {
                    r.y += 2;
                    r.height = EditorGUIUtility.singleLineHeight;
                    var e = Event.current;
                    // a right-click selects its row first (before the field opens the menu)
                    if (e.type == EventType.ContextClick && r.Contains(e.mousePosition)) { _list.index = i; _rowClick = true; }
                    EditorGUI.PropertyField(r, _list.serializedProperty.GetArrayElementAtIndex(i), GUIContent.none);
                },
                onAddCallback = l =>
                {
                    Append(l.serializedProperty, null);
                    l.index = l.serializedProperty.arraySize - 1;
                },
            };
        }

        /// <summary>Colliders dropped on the list: PhysBone colliders directly, and every collider component on a dropped GameObject.</summary>
        static List<VRCPhysBoneColliderBase> Dropped()
        {
            var found = new List<VRCPhysBoneColliderBase>();
            foreach (var o in DragAndDrop.objectReferences)
            {
                if (o is VRCPhysBoneColliderBase c) found.Add(c);
                else if (o is GameObject go) found.AddRange(go.GetComponents<VRCPhysBoneColliderBase>());
            }
            return found;
        }

        void HandleDrag(Editor editor)
        {
            var e = Event.current;
            if (e.type == EventType.DragExited)
            {
                if (_hover) { _hover = false; editor.Repaint(); }
                return;
            }
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return;
            if (!_rect.Contains(e.mousePosition))
            {
                if (_hover) { _hover = false; editor.Repaint(); }
                return;
            }

            var dropped = Dropped();
            if (dropped.Count == 0)
            {
                _hover = false;
                DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
                e.Use();
                return;
            }
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            _hover = e.type == EventType.DragUpdated;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                var list = _list.serializedProperty;
                var existing = new HashSet<Object>();
                for (int i = 0; i < list.arraySize; i++)
                {
                    var o = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (o) existing.Add(o);
                }
                int skipped = 0;
                foreach (var c in dropped)
                {
                    if (existing.Add(c)) Append(list, c);
                    else skipped++;
                }
                if (skipped > 0) Debug.Log(Loc.F("ui.ccSkipped", skipped));
            }
            e.Use();
            editor.Repaint();
        }

        static void Append(SerializedProperty list, Object value)
        {
            int i = list.arraySize;
            list.arraySize++;
            list.GetArrayElementAtIndex(i).objectReferenceValue = value; // a new element would otherwise copy the last one
        }

        // ---- row menu: added to the property's own right-click menu (prefab revert, copy and paste stay there)

        static void RowMenu(GenericMenu menu, SerializedProperty property)
        {
            const string prefix = Field + ".Array.data[";
            var path = property.propertyPath;
            if (!path.StartsWith(prefix) || !(property.serializedObject.targetObject is SoftformRegion)) return;
            int index = int.Parse(path.Substring(prefix.Length, path.IndexOf(']') - prefix.Length));
            var so = property.serializedObject;
            var value = property.objectReferenceValue;

            menu.AddSeparator("");
            menu.AddItem(new GUIContent(Loc.T("ui.ccRemove")), false, () => Remove(so, index));
            if (value) menu.AddItem(new GUIContent(Loc.T("ui.ccPing")), false, () => EditorGUIUtility.PingObject(value));
            else menu.AddDisabledItem(new GUIContent(Loc.T("ui.ccPing")));
        }

        static void Remove(SerializedObject so, int index)
        {
            so.Update();
            var list = so.FindProperty(Field);
            if (index >= list.arraySize) return;
            var element = list.GetArrayElementAtIndex(index);
            if (element.objectReferenceValue) element.objectReferenceValue = null; // deleting a set element only clears it; the second delete removes the row
            list.DeleteArrayElementAtIndex(index);
            so.ApplyModifiedProperties();
        }
    }
}
