using System.Collections.Generic;
using nadena.dev.modular_avatar.core;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Softform.Core
{
    /// <summary>Generates the Modular Avatar menu, parameters and animator merge for a module.</summary>
    internal static class MenuBuilder
    {
        const string MenuRootKey = "menu:root";

        /// <summary>The shared "Softform" menu GameObject, created once per avatar.</summary>
        internal static Transform GetMenuRoot(SoftformBuildState state, Transform generatedRoot)
        {
            return state.Sensors.GetOrCreate(MenuRootKey, () =>
            {
                var go = new GameObject("Softform Menu");
                go.transform.SetParent(generatedRoot, false);
                go.AddComponent<ModularAvatarMenuInstaller>(); // no asset: installs this item's children into the root menu
                MenuItem(go, VRCExpressionsMenu.Control.ControlType.SubMenu, "Softform", null, 0f);
                return go.transform;
            });
        }

        /// <summary>
        /// Adds "Softform > menuName" with the BP/On toggle and one toggle per synced option (gravity, touch others, touch self, allow grab).
        /// </summary>
        internal static void AddModuleMenu(Transform menuRoot, string menuName, RegionNames names, bool gravity, bool touchOthers, bool touchSelf, bool grabOthers = false)
        {
            var submenu = new GameObject(menuName);
            submenu.transform.SetParent(menuRoot, false);
            MenuItem(submenu, VRCExpressionsMenu.Control.ControlType.SubMenu, menuName, null, 0f);

            var on = new GameObject("On");
            on.transform.SetParent(submenu.transform, false);
            MenuItem(on, VRCExpressionsMenu.Control.ControlType.Toggle, "On", names.On, 1f);

            if (gravity)
            {
                var grav = new GameObject("Gravity");
                grav.transform.SetParent(submenu.transform, false);
                MenuItem(grav, VRCExpressionsMenu.Control.ControlType.Toggle, "Gravity", AnimatorBuilder.ParamGravity, 1f);
            }

            if (touchOthers) AddToggle(submenu, "Touch Others", names.TouchOthers);
            if (touchSelf) AddToggle(submenu, "Touch Self", names.TouchSelf);
            if (grabOthers) AddToggle(submenu, "Allow Grab", names.GrabOthers);
        }

        /// <summary>
        /// "Softform > All": the synced SF/On toggle that switches every module off at once (physics and effects). Created once per avatar,
        /// only when the avatar has more than one module, and listed first.
        /// </summary>
        internal static void AddMasterToggle(SoftformBuildState state, Transform menuRoot, Transform avatarRoot)
        {
            state.Sensors.GetOrCreate("menu:master", () =>
            {
                AddToggle(menuRoot.gameObject, "All", RegionNames.MasterOn);
                menuRoot.GetChild(menuRoot.childCount - 1).SetAsFirstSibling();

                var host = new GameObject("SF_Master");
                host.transform.SetParent(avatarRoot, false);
                host.AddComponent<ModularAvatarParameters>().parameters.Add(SyncedBool(RegionNames.MasterOn, 1f));
                return host;
            });
        }

        static ParameterConfig SyncedBool(string name, float defaultValue) => new ParameterConfig
        {
            nameOrPrefix = name,
            syncType = ParameterSyncType.Bool,
            defaultValue = defaultValue,
            hasExplicitDefaultValue = true,
            saved = true,
        };

        static void AddToggle(GameObject submenu, string label, string parameter)
        {
            var go = new GameObject(label);
            go.transform.SetParent(submenu.transform, false);
            MenuItem(go, VRCExpressionsMenu.Control.ControlType.Toggle, label, parameter, 1f);
        }

        static void MenuItem(GameObject go, VRCExpressionsMenu.Control.ControlType type, string label, string parameter, float value)
        {
            var item = go.AddComponent<ModularAvatarMenuItem>();
            item.label = label;
            item.Control = new VRCExpressionsMenu.Control
            {
                name = label,
                type = type,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = parameter ?? "" },
                value = value,
            };
            if (type == VRCExpressionsMenu.Control.ControlType.SubMenu) item.MenuSource = SubmenuSource.Children;
        }

        /// <summary>Merges the controller into FX and declares the synced parameters.</summary>
        internal static void AddAnimatorAndParameters(GameObject host, RuntimeAnimatorController controller, RegionNames names, bool gravity, bool touchOthers, bool touchSelf, bool grabOthers = false)
        {
            var merge = host.AddComponent<ModularAvatarMergeAnimator>();
            merge.animator = controller;
            merge.layerType = VRCAvatarDescriptor.AnimLayerType.FX;
            merge.pathMode = MergeAnimatorPathMode.Absolute; // clip paths are relative to the avatar root
            merge.matchAvatarWriteDefaults = false;           // keep the component's Write Defaults option, do not let MA rewrite it

            var parameters = host.AddComponent<ModularAvatarParameters>();
            parameters.parameters.Add(SyncedBool(names.On, 1f));
            if (gravity)
            {
                parameters.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = AnimatorBuilder.ParamGravity,
                    syncType = ParameterSyncType.Bool,
                    defaultValue = 1f,
                    hasExplicitDefaultValue = true,
                    saved = true,
                });
            }
            foreach (var touchParam in new[] { touchOthers ? names.TouchOthers : null, touchSelf ? names.TouchSelf : null })
            {
                if (touchParam == null) continue;
                parameters.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = touchParam,
                    syncType = ParameterSyncType.Bool,
                    defaultValue = 1f,
                    hasExplicitDefaultValue = true,
                    saved = true,
                });
            }
            if (grabOthers)
            {
                parameters.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = names.GrabOthers,
                    syncType = ParameterSyncType.Bool,
                    defaultValue = 0f,
                    hasExplicitDefaultValue = true,
                    saved = true,
                });
            }
        }
    }
}
