using System.Collections.Generic;

namespace Softform
{
    /// <summary>
    /// Which serialized fields each inspector tab and group shows, in order, and when a field is shown. Both inspectors draw from this
    /// (<see cref="RegionInspector"/>), and a test checks that every visible field of a component is listed exactly once.
    /// A basic group is always open under its title; an advanced group is a foldout that starts closed.
    /// The Info tab has no fields: the inspector adds it after these tabs.
    /// </summary>
    public static class InspectorLayout
    {
        /// <summary>The group both inspectors draw with <c>CollisionInspector</c> instead of field by field.</summary>
        public const string CollisionGroup = "collision";

        public readonly struct Group
        {
            public readonly string id;
            public readonly string titleKey;
            public readonly bool advanced;
            public readonly string[] fields;
            public Group(string id, string titleKey, bool advanced, params string[] fields)
            {
                this.id = id; this.titleKey = titleKey; this.advanced = advanced; this.fields = fields;
            }
        }

        public readonly struct Tab
        {
            public readonly string id;
            public readonly string titleKey;
            public readonly Group[] groups;
            public Tab(string id, string titleKey, params Group[] groups)
            {
                this.id = id; this.titleKey = titleKey; this.groups = groups;
            }
        }

        public static readonly Tab[] BreastTabs =
        {
            new Tab("setup", "tab.setup",
                new Group("bones", "g.bones", false, "leftBase", "rightBase", "targetMesh"),
                new Group("setupMore", "g.setupMore", true, "leftEnd", "rightEnd", "menuName", "writeDefaults"),
                new Group("shape", "g.shape", true,
                    "sizeBlendshapes", "followBlendshapes", "manualSizeSource", "sizeParameter", "sizeMin", "sizeDefault", "sizeMax")),
            new Tab("physics", "tab.physics",
                new Group("preset", "g.preset", false, "mirrorLR"),
                new Group("presetValues", "g.presetValues", true, "preset", "presetRight", "asymmetry"),
                new Group(CollisionGroup, "g.collision", false, "breastColliders", "mirrorCollision", "physBoneRadiusMode", "radius", "radiusCurve",
                    "colliderMode", "colliderShape", "manualRadius", "manualStretch", "colliderOffset", "colliderRotation", "colliderSizeScale",
                    "limitRadiusToNeighbour", "touchOffset", "touchRadius", "hitOffset", "hitRadius", "hitSizeScale", "collisionRight"),
                new Group("colliders", "g.colliders", false, "floorPlane"),
                new Group("collidersMore", "g.collidersMore", true, "floorOffset"),
                new Group("intensity", "g.intensity", true, "seatedIntensity", "afkIntensity", "idleIntensity", "speedFullAt", "braParameter", "braIntensity"),
                new Group("hands", "g.hands", true, "handColliders")),
            new Tab("effects", "tab.effects",
                new Group("gravity", "g.gravity", false, "gravityMode", "stretchAmount", "squashAmount", "spreadAmount"),
                new Group("gravityMore", "g.gravityMore", true,
                    "sideReceivers", "contactScale", "driveStretchShape", "driveSquashShape", "driveSpreadShape",
                    "sizeAffectsGravity", "gravityAtSmallest", "gravityAtLargest",
                    "splayAngle", "splayOffset", "splayAttackSeconds", "postureSmoothSeconds"),
                new Group("touch", "g.touch", false, "touchOthers", "touchSelf", "touchAmount"),
                new Group("touchMore", "g.touchMore", true, "touchTop", "touchImpact", "impactMinVelocity", "slapBounce", "touchMutual", "allowOthersGrab")),
        };

        public static readonly Tab[] GluteTabs =
        {
            new Tab("setup", "tab.setup",
                new Group("bones", "g.bones", false, "leftBase", "rightBase", "targetMesh"),
                new Group("setupMore", "g.setupMore", true, "leftEnd", "rightEnd", "menuName", "writeDefaults"),
                new Group("shape", "g.shape", true,
                    "sizeBlendshapes", "followBlendshapes", "manualSizeSource", "sizeParameter", "sizeMin", "sizeDefault", "sizeMax")),
            new Tab("physics", "tab.physics",
                new Group("preset", "g.preset", false, "mirrorLR"),
                new Group("presetValues", "g.presetValues", true, "preset", "presetRight", "asymmetry"),
                new Group(CollisionGroup, "g.collision", false, "gluteColliders", "mirrorCollision", "physBoneRadiusMode", "radius", "radiusCurve",
                    "colliderMode", "colliderShape", "manualRadius", "manualStretch", "colliderOffset", "colliderRotation", "colliderSizeScale",
                    "limitRadiusToNeighbour", "touchOffset", "touchRadius", "hitOffset", "hitRadius", "hitSizeScale", "collisionRight"),
                new Group("colliders", "g.colliders", false, "thighColliders", "floorPlane"),
                new Group("collidersMore", "g.collidersMore", true,
                    "leftThigh", "rightThigh", "thighRadius", "thighOffset", "thighLength", "thighRadiusRight", "thighOffsetRight", "thighLengthRight",
                    "thighKeepSize", "floorOffset"),
                new Group("hands", "g.hands", true, "handColliders")),
            new Tab("effects", "tab.effects",
                new Group("touch", "g.touch", false, "touchOthers", "touchSelf", "touchAmount"),
                new Group("touchMore", "g.touchMore", true, "touchImpact", "impactMinVelocity", "slapSound", "slapClip", "slapVolume", "slapParticles", "slapBounce", "allowOthersGrab", "contactScale"),
                new Group("volume", "g.volume", false, "volumeSquash", "volumeSpread"),
                new Group("volumeMore", "g.volumeMore", true, "squashShape", "spreadShape", "volumeAttackSeconds", "volumeReleaseSeconds")),
        };

        /// <summary>Every breast field name listed in any group.</summary>
        public static IEnumerable<string> AllFields() => FieldsOf(BreastTabs);

        /// <summary>Every glutes field name listed in any group.</summary>
        public static IEnumerable<string> AllGluteFields() => FieldsOf(GluteTabs);

        static IEnumerable<string> FieldsOf(Tab[] tabs)
        {
            foreach (var tab in tabs)
                foreach (var group in tab.groups)
                    foreach (var field in group.fields)
                        yield return field;
        }

        /// <summary>
        /// Whether a field is shown for the component's current settings. A dependent field stays visible while it holds a non-default
        /// "on" value, so a setting that has stopped doing anything can still be turned off.
        /// </summary>
        public static bool IsVisible(SoftformBreast b, string field)
        {
            bool touch = b.touchOthers != TouchMode.Off || b.touchSelf != TouchMode.Off;
            switch (field)
            {
                case "presetRight": return !b.mirrorLR;
                case "asymmetry": return b.mirrorLR;

                // gravity: Off hides everything else; the posture sensors and splay exist in the Plumb and Angle modes only (Contact size: Plumb only, the angle does not depend on it)
                case "stretchAmount": case "squashAmount": case "spreadAmount": case "driveStretchShape": case "driveSquashShape":
                case "driveSpreadShape": case "sizeAffectsGravity":
                    return b.gravityMode != GravityMode.Off;
                case "contactScale":
                    return b.gravityMode == GravityMode.Plumb;
                case "sideReceivers": case "splayAngle": case "postureSmoothSeconds":
                    return b.gravityMode == GravityMode.Plumb || b.gravityMode == GravityMode.Angle;
                case "splayOffset": case "splayAttackSeconds":
                    return (b.gravityMode == GravityMode.Plumb || b.gravityMode == GravityMode.Angle) && b.splayAngle > 0f;
                case "gravityAtSmallest": case "gravityAtLargest":
                    return b.gravityMode != GravityMode.Off && b.sizeAffectsGravity;

                case "touchTop": return touch || b.touchTop;
                case "touchImpact": return touch || b.touchImpact;
                case "impactMinVelocity": case "slapBounce": return touch && b.touchImpact;
                case "touchMutual": return b.touchOthers != TouchMode.Off || b.touchMutual;

                case "manualRadius": case "manualStretch": return b.colliderMode == ColliderMode.Manual;
                case "floorOffset": return b.floorPlane;
                case "sizeParameter": case "sizeMin": case "sizeDefault": case "sizeMax": return b.manualSizeSource;
                default: return true;
            }
        }

        /// <summary>Same rule for the glutes component.</summary>
        public static bool IsVisible(SoftformGlutes g, string field)
        {
            bool volume = g.volumeSquash > 0f || g.volumeSpread > 0f;
            bool touch = g.touchOthers != TouchMode.Off || g.touchSelf != TouchMode.Off;
            switch (field)
            {
                case "presetRight": return !g.mirrorLR;
                case "asymmetry": return g.mirrorLR;

                case "touchImpact": return touch || g.touchImpact;
                case "impactMinVelocity": return touch && g.touchImpact;
                case "slapSound": case "slapParticles": case "slapBounce": return touch && g.touchImpact;
                case "slapClip": return touch && g.touchImpact && g.slapSound == SlapSound.Custom;
                case "slapVolume": return touch && g.touchImpact && g.slapSound != SlapSound.Off;
                case "sizeParameter": case "sizeMin": case "sizeDefault": case "sizeMax": return g.manualSizeSource;

                case "leftThigh": case "rightThigh": case "thighOffset": case "thighLength": case "thighKeepSize": return g.thighColliders;
                case "thighRadius": return g.thighColliders && g.colliderMode == ColliderMode.Manual;
                // AutoDetect measures the thigh capsule's radius, so the radius fields are hidden there
                case "thighRadiusRight": return g.thighColliders && !g.mirrorCollision && g.colliderMode == ColliderMode.Manual;
                case "thighOffsetRight": case "thighLengthRight": return g.thighColliders && !g.mirrorCollision;
                case "contactScale": return touch;
                case "manualRadius": case "manualStretch": return g.colliderMode == ColliderMode.Manual;
                case "floorOffset": return g.floorPlane;

                case "squashShape": return g.volumeSquash > 0f || g.squashShape;
                case "spreadShape": return g.volumeSpread > 0f || g.spreadShape;
                case "volumeAttackSeconds": case "volumeReleaseSeconds": return volume;
                default: return true;
            }
        }
    }
}
