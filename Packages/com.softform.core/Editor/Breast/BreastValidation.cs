using System.Collections.Generic;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    public enum IssueLevel { Info, Warning, Error }

    public readonly struct ValidationIssue
    {
        public readonly IssueLevel level;
        /// <summary>Localization key of the message ("v.*") and its arguments; the inspector shows <see cref="Text"/>.</summary>
        public readonly string key;
        public readonly object[] args;
        /// <summary>English text: what the build log and the tests use.</summary>
        public readonly string message;
        /// <summary>Optional one-click fix: localization key of the button ("fix.*"), its arguments, and the action (null = no fix).</summary>
        public readonly string fixKey;
        public readonly object[] fixArgs;
        public readonly System.Action<SoftformRegion> fix;

        public ValidationIssue(IssueLevel level, string key, object[] args, string fixKey = null, object[] fixArgs = null, System.Action<SoftformRegion> fix = null)
        {
            this.level = level;
            this.key = key;
            this.args = args ?? new object[0];
            message = Loc.English(key, this.args);
            this.fixKey = fixKey;
            this.fixArgs = fixArgs ?? new object[0];
            this.fix = fix;
        }

        public string Text => Loc.F(key, args);
        public string FixLabel => fixKey == null ? null : Loc.F(fixKey, fixArgs);
    }

    /// <summary>Setup checks for a <see cref="SoftformBreast"/>. Pure reads: never modifies the scene.</summary>
    public static class BreastValidation
    {
        /// <summary>Maximum L/R mirror error before a warning (spec: 5 mm).</summary>
        public const float SymmetryToleranceMeters = 0.005f;

        public static List<ValidationIssue> Validate(SoftformBreast b)
        {
            var issues = new List<ValidationIssue>();
            void Add(IssueLevel l, string key, params object[] args) => issues.Add(new ValidationIssue(l, key, args));
            void AddFix(IssueLevel l, string key, object[] args, string fixKey, object[] fixArgs, System.Action<SoftformRegion> fix) =>
                issues.Add(new ValidationIssue(l, key, args, fixKey, fixArgs, fix));

            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (!avatar) Add(IssueLevel.Error, "v.noAvatar");

            if (!b.leftBase && !b.rightBase)
            {
                AddFix(IssueLevel.Error, "v.noBase", null, "fix.suggestBones", null, RegionTools.SuggestBones);
                return issues;
            }
            if (!b.leftBase || !b.rightBase)
                Add(IssueLevel.Info, "v.oneSide");

            ValidateBonePair(b, avatar, issues);

            string chainError = null;
            var plan = BreastPlan.Create(b, out chainError);
            if (chainError != null) Add(IssueLevel.Error, "v.chain", chainError);
            else if (plan != null)
            {
                foreach (var chain in new[] { plan.leftChain, plan.rightChain })
                {
                    if (chain == null) continue;
                    for (int i = 0; i < BreastPlan.ConstrainedCount(chain); i++)
                        if (chain[i].GetComponent<VRC.SDK3.Dynamics.Constraint.Components.VRCRotationConstraint>())
                            Add(IssueLevel.Error, "v.constraint", chain[i].name);
                }
            }

            if (avatar && !string.IsNullOrWhiteSpace(b.braParameter) && !AvatarHasParameter(avatar, b.braParameter.Trim()))
                Add(IssueLevel.Info, "v.braMissing", b.braParameter.Trim());
            if (b.manualSizeSource && string.IsNullOrWhiteSpace(b.sizeParameter))
                AddFix(IssueLevel.Warning, "v.sizeParamEmpty", null, "fix.manualOff", null, TurnOffManualSize);
            if (b.touchMutual && b.touchOthers == TouchMode.Off)
                Add(IssueLevel.Info, "v.mutual");
            if (b.touchOthers == TouchMode.Off && b.touchSelf == TouchMode.Off && (b.touchTop || b.touchImpact))
                Add(IssueLevel.Info, "v.extras");

            if (b.gravityMode == GravityMode.Plumb || b.gravityMode == GravityMode.Angle)
            {
                if (avatar && avatar.ViewPosition.y <= 0.2f)
                    Add(IssueLevel.Warning, "v.viewPosition");
            }
            if (b.gravityMode == GravityMode.Angle)
                Add(IssueLevel.Info, "v.angle");
            else if (b.gravityMode == GravityMode.UprightOnly)
                Add(IssueLevel.Info, "v.upright");

            // The Grav_* blendshapes are optional (the bones do the deformation): only a shape the user turned on and the mesh lacks is reported.
            if (b.gravityMode != GravityMode.Off && b.targetMesh && b.targetMesh.sharedMesh)
            {
                var wanted = new[] { ("Grav_Stretch", b.driveStretchShape), ("Grav_Squash", b.driveSquashShape), ("Grav_Spread", b.driveSpreadShape) };
                foreach (var (shape, on) in wanted)
                    if (on && b.targetMesh.sharedMesh.GetBlendShapeIndex(shape) < 0)
                        AddFix(IssueLevel.Info, "v.noShape", new object[] { shape, b.targetMesh.name }, "fix.gravShapesOff", null, TurnOffGravShapes);
            }

            if (b.targetMesh)
            {
                foreach (var bone in new[] { b.leftBase, b.rightBase })
                    if (bone && !SubtreeHasWeights(b.targetMesh, bone))
                        Add(IssueLevel.Warning, "v.noWeights", bone.name, b.targetMesh.name);

                bool noShapes = b.sizeBlendshapes == null || b.sizeBlendshapes.TrueForAll(string.IsNullOrEmpty);
                if (noShapes)
                {
                    int count = BreastSuggest.FindSizeShapes(b.targetMesh.sharedMesh).Count;
                    if (count > 0)
                        AddFix(IssueLevel.Info, "v.noShapesSet", new object[] { b.targetMesh.name, count }, "fix.suggestShapes", null, RegionTools.SuggestSizeShapes);
                }
            }
            else if (avatar)
            {
                var body = BreastSuggest.FindBodyMesh(avatar.transform, b.leftBase, b.rightBase);
                if (body)
                    AddFix(IssueLevel.Info, "v.noMesh", new object[] { body.name }, "fix.useMesh", new object[] { body.name }, c =>
                    {
                        Undo.RecordObject(c, "Assign Softform target mesh");
                        c.targetMesh = body;
                        EditorUtility.SetDirty(c);
                    });
            }

            if (avatar)
            {
                foreach (var pb in ExistingPhysBones(avatar.gameObject, b.leftBase, b.rightBase))
                    Add(IssueLevel.Warning, "v.existingPb", pb.name);

                // only the push of your own hands is lost; touch and slap do not need colliders
                if (plan != null && plan.handColliders.Count == 0)
                    Add(IssueLevel.Info, "v.noHands");
                CheckWriteDefaults(b, avatar, issues);
            }

            if (plan != null)
            {
                // all Softform modules of the avatar share one budget (SF/On included)
                int bits = avatar ? PerfCounter.AvatarSyncedBits(avatar.gameObject) : PerfCounter.Compute(plan).syncedBits;
                if (bits > SyncedBitBudget)
                {
                    if (b.allowOthersGrab)
                        AddFix(IssueLevel.Warning, "v.bits", new object[] { bits, SyncedBitBudget }, "fix.grabOff", null, TurnOffGrab);
                    else
                        Add(IssueLevel.Warning, "v.bits", bits, SyncedBitBudget);
                }
            }

            return issues;
        }

        /// <summary>The checks on the two base bones that every region module shares: inside the avatar, not nested, same parent, mirrored position.</summary>
        static void ValidateBonePair(SoftformRegion r, VRCAvatarDescriptor avatar, List<ValidationIssue> issues)
        {
            void Add(IssueLevel l, string key, params object[] args) => issues.Add(new ValidationIssue(l, key, args));

            foreach (var t in new[] { r.leftBase, r.rightBase, r.leftEnd, r.rightEnd })
                if (t && avatar && !t.IsChildOf(avatar.transform))
                    Add(IssueLevel.Error, "v.outside", t.name);

            if (r.leftBase && r.rightBase)
            {
                if (r.leftBase == r.rightBase || r.leftBase.IsChildOf(r.rightBase) || r.rightBase.IsChildOf(r.leftBase))
                    Add(IssueLevel.Error, "v.nested");
                else if (r.leftBase.parent != r.rightBase.parent)
                    Add(IssueLevel.Error, "v.parent");
                else
                {
                    var p = r.leftBase.parent;
                    float err = MirrorErrorMeters(p.InverseTransformPoint(r.leftBase.position),
                        p.InverseTransformPoint(r.rightBase.position), p.lossyScale);
                    if (err > SymmetryToleranceMeters)
                        Add(IssueLevel.Warning, "v.symmetry", err * 1000f, SymmetryToleranceMeters * 1000f);
                }
            }
        }

        /// <summary>
        /// Setup checks for a <see cref="SoftformGlutes"/>. The glute bones must already exist and carry vertex weights (created in Blender):
        /// Softform does not create or weight them, so unweighted bones are an error.
        /// </summary>
        public static List<ValidationIssue> ValidateGlutes(SoftformGlutes g)
        {
            var issues = new List<ValidationIssue>();
            void Add(IssueLevel l, string key, params object[] args) => issues.Add(new ValidationIssue(l, key, args));
            void AddFix(IssueLevel l, string key, object[] args, string fixKey, object[] fixArgs, System.Action<SoftformRegion> fix) =>
                issues.Add(new ValidationIssue(l, key, args, fixKey, fixArgs, fix));

            var avatar = g.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (!avatar) Add(IssueLevel.Error, "v.noAvatar");

            if (!g.leftBase && !g.rightBase)
            {
                AddFix(IssueLevel.Error, "v.gluteNoBase", null, "fix.suggestBones", null, RegionTools.SuggestBones);
                return issues;
            }
            if (!g.leftBase || !g.rightBase)
                Add(IssueLevel.Info, "v.oneSide");
            ValidateBonePair(g, avatar, issues);

            foreach (var (bone, end) in new[] { (g.leftBase, g.leftEnd), (g.rightBase, g.rightEnd) })
            {
                if (!bone) continue;
                var chain = BreastPlan.ResolveChain(bone, end, out string chainError);
                if (chainError != null)
                {
                    Add(IssueLevel.Error, "v.chain", chainError);
                    continue;
                }
                for (int i = 0; i < BreastPlan.ConstrainedCount(chain); i++)
                    if (chain[i].GetComponent<VRC.SDK3.Dynamics.Constraint.Components.VRCRotationConstraint>())
                        Add(IssueLevel.Error, "v.constraint", chain[i].name);
            }

            if (avatar)
            {
                var meshes = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var bone in new[] { g.leftBase, g.rightBase })
                {
                    if (!bone) continue;
                    bool weighted = false;
                    foreach (var smr in meshes) weighted |= SubtreeHasWeights(smr, bone);
                    // only a warning: a mesh merged later (Merge Armature) is not seen here, and the root may be unweighted when its children are not
                    if (!weighted) Add(IssueLevel.Warning, "v.gluteNoWeights", bone.name);
                }
                foreach (var pb in ExistingPhysBones(avatar.gameObject, g.leftBase, g.rightBase))
                    Add(IssueLevel.Warning, "v.existingPb", pb.name);
                if (HandColliders.Resolve(g).Count == 0)
                    Add(IssueLevel.Info, "v.noHands"); // only the push of your own hands is lost; touch and slap do not need colliders
                CheckWriteDefaults(g, avatar, issues);
            }

            if (g.manualSizeSource && string.IsNullOrWhiteSpace(g.sizeParameter))
                AddFix(IssueLevel.Warning, "v.sizeParamEmpty", null, "fix.manualOff", null, TurnOffManualSize);

            // the same suggestions the breast module makes: a body mesh, and its size blendshapes
            if (g.targetMesh)
            {
                bool noShapes = g.sizeBlendshapes == null || g.sizeBlendshapes.TrueForAll(string.IsNullOrEmpty);
                int count = noShapes ? BreastSuggest.FindGluteSizeShapes(g.targetMesh.sharedMesh).Count : 0;
                if (count > 0)
                    AddFix(IssueLevel.Info, "v.noShapesSetGlute", new object[] { g.targetMesh.name, count }, "fix.suggestShapes", null, RegionTools.SuggestSizeShapes);
            }
            else if (avatar)
            {
                var body = BreastSuggest.FindGluteBodyMesh(avatar.transform, g.leftBase, g.rightBase);
                if (body)
                    AddFix(IssueLevel.Info, "v.noMesh", new object[] { body.name }, "fix.useMesh", new object[] { body.name }, c =>
                    {
                        Undo.RecordObject(c, "Assign Softform target mesh");
                        c.targetMesh = body;
                        EditorUtility.SetDirty(c);
                    });
            }

            if (g.thighColliders)
                foreach (var (left, glute) in new[] { (true, g.leftBase), (false, g.rightBase) })
                {
                    if (!glute) continue;
                    if (!GluteColliderBuilder.ThighBone(g, left))
                    {
                        Add(IssueLevel.Warning, "v.gluteNoThigh", glute.name);
                        continue;
                    }
                    if (g.thighKeepSize)
                    {
                        // built at exactly the requested size: tell the user when that holds the glute displaced at rest
                        if (GluteColliderBuilder.Overlaps(g, left)) Add(IssueLevel.Warning, "v.gluteThighForced", glute.name);
                        continue;
                    }
                    float requested = GluteColliderBuilder.RequestedRadius(g, left);
                    if (!GluteColliderBuilder.WillBuildThigh(g, left, out float built))
                        Add(IssueLevel.Warning, "v.gluteThighNoRoom", glute.name);
                    else if (built < requested - 1e-4f)
                        Add(IssueLevel.Info, "v.gluteThighShrunk", glute.name, built.ToString("0.000"), requested.ToString("0.000"));
                }

            // the Glute_ blendshapes are optional (the bones do the effect): only a shape that was turned on and is missing is reported
            if (g.targetMesh && g.targetMesh.sharedMesh)
                foreach (var (shape, on) in new[] { ("Glute_Squash", g.squashShape), ("Glute_Spread", g.spreadShape) })
                    if (on && g.targetMesh.sharedMesh.GetBlendShapeIndex(shape) < 0)
                        Add(IssueLevel.Info, "v.noShape", shape, g.targetMesh.name);

            // a slap sound that cannot be loaded is not built (the particles still are)
            bool touch = g.touchOthers != TouchMode.Off || g.touchSelf != TouchMode.Off;
            if (touch && g.touchImpact && g.slapSound != SlapSound.Off && !SlapFxBuilder.ResolveClip(g))
                Add(IssueLevel.Warning, "v.slapNoClip");

            if (avatar)
            {
                int bits = PerfCounter.AvatarSyncedBits(avatar.gameObject);
                if (bits > SyncedBitBudget)
                {
                    if (g.allowOthersGrab) AddFix(IssueLevel.Warning, "v.bits", new object[] { bits, SyncedBitBudget }, "fix.grabOff", null, TurnOffGrab);
                    else Add(IssueLevel.Warning, "v.bits", bits, SyncedBitBudget);
                }
            }
            return issues;
        }

        static void TurnOffManualSize(SoftformRegion r)
        {
            Undo.RecordObject(r, "Turn off Softform manual size source");
            r.manualSizeSource = false;
            EditorUtility.SetDirty(r);
        }

        static void TurnOffGravShapes(SoftformRegion r)
        {
            if (!(r is SoftformBreast b)) return;
            Undo.RecordObject(b, "Turn off Softform Grav_ blendshapes");
            b.driveStretchShape = b.driveSquashShape = b.driveSpreadShape = false;
            EditorUtility.SetDirty(b);
        }

        static void TurnOffGrab(SoftformRegion r)
        {
            Undo.RecordObject(r, "Turn off Softform Allow Others Grab");
            if (r is SoftformBreast b) b.allowOthersGrab = false;
            else if (r is SoftformGlutes g) g.allowOthersGrab = false;
            EditorUtility.SetDirty(r);
        }

        /// <summary>
        /// Warns when every state of the avatar's FX controller uses the opposite Write Defaults to this module's option. A controller that
        /// mixes both gives no clear answer, so it is not reported. Reads the controller only: nothing is changed.
        /// </summary>
        static void CheckWriteDefaults(SoftformRegion r, VRCAvatarDescriptor avatar, List<ValidationIssue> issues)
        {
            UnityEditor.Animations.AnimatorController fx = null;
            foreach (var layer in avatar.baseAnimationLayers)
                if (layer.type == VRCAvatarDescriptor.AnimLayerType.FX && !layer.isDefault) fx = layer.animatorController as UnityEditor.Animations.AnimatorController;
            if (!fx) return;

            int on = 0, off = 0;
            foreach (var layer in fx.layers) CountWriteDefaults(layer.stateMachine, ref on, ref off);
            bool avatarUses = on > 0;
            if (on + off == 0 || (on > 0 && off > 0) || avatarUses == r.writeDefaults) return;

            issues.Add(new ValidationIssue(IssueLevel.Warning, "v.writeDefaults", new object[] { r.writeDefaults ? "On" : "Off", avatarUses ? "On" : "Off", on + off },
                "fix.writeDefaults", new object[] { avatarUses ? "On" : "Off" }, c =>
                {
                    Undo.RecordObject(c, "Match Softform Write Defaults");
                    c.writeDefaults = avatarUses;
                    EditorUtility.SetDirty(c);
                }));
        }

        static void CountWriteDefaults(UnityEditor.Animations.AnimatorStateMachine machine, ref int on, ref int off)
        {
            if (!machine) return;
            foreach (var s in machine.states)
            {
                if (s.state.writeDefaultValues) on++;
                else off++;
            }
            foreach (var sub in machine.stateMachines) CountWriteDefaults(sub.stateMachine, ref on, ref off);
        }

        const int SyncedBitBudget = 8; // every Softform module of the avatar together, SF/On included

        /// <summary>True when the avatar's expression parameters or one of its base animator controllers declares the parameter.</summary>
        static bool AvatarHasParameter(VRCAvatarDescriptor avatar, string name)
        {
            var expression = avatar.expressionParameters;
            if (expression != null && expression.parameters != null)
                foreach (var p in expression.parameters)
                    if (p != null && p.name == name) return true;
            foreach (var layer in avatar.baseAnimationLayers)
                if (layer.animatorController is UnityEditor.Animations.AnimatorController controller)
                    foreach (var p in controller.parameters)
                        if (p.name == name) return true;
            return false;
        }

        /// <summary>
        /// Distance in meters between the left bone and the right bone mirrored across the parent's local YZ plane.
        /// Positions are in the parent's local space; <paramref name="lossyScale"/> converts the error to meters.
        /// </summary>
        public static float MirrorErrorMeters(Vector3 localLeft, Vector3 localRight, Vector3 lossyScale)
        {
            var mirrored = new Vector3(-localRight.x, localRight.y, localRight.z);
            return Vector3.Scale(localLeft - mirrored, lossyScale).magnitude;
        }

        /// <summary>True when any vertex of the mesh has a non-zero weight on <paramref name="bone"/>.</summary>
        public static bool MeshHasWeights(SkinnedMeshRenderer smr, Transform bone)
        {
            var mesh = smr.sharedMesh;
            if (!mesh) return false;
            if (!mesh.isReadable) return true; // weights can't be read; don't raise a false warning
            int index = System.Array.IndexOf(smr.bones, bone);
            if (index < 0) return false;
            foreach (var w in mesh.GetAllBoneWeights())
                if (w.boneIndex == index && w.weight > 0f) return true;
            return false;
        }

        /// <summary>
        /// True when the bone or any bone below it has a non-zero vertex weight in the mesh. A rig may leave the root of a chain unweighted and
        /// weight its secondary bones: they follow the root's rotation through the hierarchy, so the physics still moves them.
        /// </summary>
        public static bool SubtreeHasWeights(SkinnedMeshRenderer smr, Transform bone)
        {
            var mesh = smr.sharedMesh;
            if (!mesh) return false;
            if (!mesh.isReadable) return true; // weights can't be read; don't raise a false warning
            var bones = smr.bones;
            var indices = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] && (bones[i] == bone || bones[i].IsChildOf(bone))) indices.Add(i);
            if (indices.Count == 0) return false;
            foreach (var w in mesh.GetAllBoneWeights())
                if (w.weight > 0f && indices.Contains(w.boneIndex)) return true;
            return false;
        }

        /// <summary>Enabled PhysBones that affect a base bone: their root is the bone, above it or below it, and it is not ignored.</summary>
        public static List<VRCPhysBoneBase> ExistingPhysBones(GameObject avatarRoot, params Transform[] bones)
        {
            var found = new List<VRCPhysBoneBase>();
            foreach (var pb in avatarRoot.GetComponentsInChildren<VRCPhysBoneBase>(true))
            {
                if (!pb.enabled) continue;
                var root = pb.rootTransform ? pb.rootTransform : pb.transform;
                foreach (var bone in bones)
                {
                    if (!bone) continue;
                    bool related = root == bone || root.IsChildOf(bone) || bone.IsChildOf(root);
                    if (related && !(pb.ignoreTransforms != null && pb.ignoreTransforms.Contains(bone)))
                    {
                        found.Add(pb);
                        break;
                    }
                }
            }
            return found;
        }
    }
}
