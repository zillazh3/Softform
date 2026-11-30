using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;
using UnityEngine;

namespace Softform.Core
{
    public struct PerfStats
    {
        public int physBones;
        public int transforms;
        public int colliders;
        public int collisionChecks;
        public int contacts;
        public int constraints;
        public int syncedBits;
        public int audioSources;     // glutes: slap sound, one per glute
        public int particleSystems;  // glutes: slap flash and lines, two per glute
    }

    public struct PerfRanks
    {
        public PerformanceRating physBones, transforms, colliders, collisionChecks, contacts;
        public PerformanceRating Overall => Worst(Worst(Worst(physBones, transforms), Worst(colliders, collisionChecks)), contacts);

        static PerformanceRating Worst(PerformanceRating a, PerformanceRating b) => (int)a >= (int)b ? a : b;
    }

    /// <summary>Counts what a breast module costs and ranks it against the SDK's own PC / Quest level sets.</summary>
    public static class PerfCounter
    {
        const string PcLevels = "Validation/Performance/StatsLevels/Windows/AvatarPerformanceStatLevels_Windows";
        const string QuestLevels = "Validation/Performance/StatsLevels/Quest/AvatarPerformanceStatLevels_Quest";

        public static PerfStats Compute(SoftformBreast b)
        {
            var plan = BreastPlan.Create(b, out string error);
            return error != null || plan == null ? default : Compute(plan);
        }

        public static PerfStats Compute(BreastPlan plan)
        {
            var s = new PerfStats();
            // Allow Grab builds the preset a second time (the grab variant), so the chain sets double.
            for (int i = 0; i < plan.VirtualPresetCount; i++)
            {
                s.physBones += plan.splitSides ? 2 : 1;
                int presetTransforms = 0;
                if (plan.leftChain != null) presetTransforms += BreastPlan.ProxyCount(plan.leftChain);
                if (plan.rightChain != null) presetTransforms += BreastPlan.ProxyCount(plan.rightChain);
                s.transforms += presetTransforms;
                // every proxy against every collider in its PhysBone's list: own hands, the other breast's collider and the floor plane
                s.collisionChecks += presetTransforms * (plan.handColliders.Count + (plan.breastColliders ? 1 : 0) + (plan.floorPlane ? 1 : 0));
            }
            if (plan.breastColliders) s.colliders += 2; // one capsule per breast
            if (plan.floorPlane) s.colliders += 1;
            if (plan.leftChain != null) s.constraints += BreastPlan.ConstrainedCount(plan.leftChain);
            if (plan.rightChain != null) s.constraints += BreastPlan.ConstrainedCount(plan.rightChain);
            s.syncedBits = 1; // BP/On

            if (plan.Angle)
            {
                int axes = plan.sideReceivers ? 2 : 1; // front/back, and left/right with the side receivers
                s.physBones += axes;                         // one plumb PhysBone per axis, read through its Angle parameter
                s.transforms += 2 * axes;                    // root + tip each
            }
            else if (plan.Plumb)
            {
                s.physBones += 1;                            // plumb sensor
                s.transforms += 2;                           // plumb root + tip
                s.contacts += 1 + plan.ReceiverCount;        // sender + posture receivers
            }
            if (plan.gravityMode != GravityMode.Off) s.syncedBits += 1; // BP/Gravity
            if (plan.touch)
            {
                s.contacts += plan.SideCount; // one touch receiver per side
                // only the Menu mode is synced; Always costs no bit
                if (plan.TouchOthersMenu) s.syncedBits += 1; // BP/TouchOthers
                if (plan.TouchSelfMenu) s.syncedBits += 1;   // BP/TouchSelf
                if (plan.touchTop) s.contacts += plan.SideCount;
                if (plan.touchImpact) s.contacts += plan.SideCount;
                if (plan.touchMutual) s.contacts += plan.SideCount + 1; // one receiver per side + the chest sender
            }
            if (plan.allowOthersGrab) s.syncedBits += 1; // BP/GrabOthers
            return s;
        }

        /// <summary>
        /// The glutes module: one PhysBone per assigned side (twice with Allow Grab), the thigh capsules and the floor plane when they are on, the
        /// touch contacts, and the synced bits: GP/On, one per touch audience in Menu mode and one for Allow Grab.
        /// </summary>
        public static PerfStats Compute(SoftformGlutes g)
        {
            var plan = BreastPlan.CreateGlutes(g, out _);
            if (plan == null) return default;

            var s = new PerfStats { syncedBits = 1 };
            int sets = plan.VirtualPresetCount;
            int hands = plan.handColliders.Count;
            foreach (bool left in new[] { true, false })
            {
                var chain = left ? plan.leftChain : plan.rightChain;
                if (chain == null) continue;

                bool thigh = GluteColliderBuilder.WillBuildThigh(g, left, out _);
                int proxies = BreastPlan.ProxyCount(chain);
                s.physBones += sets;
                s.transforms += proxies * sets;
                s.constraints += BreastPlan.ConstrainedCount(chain);
                s.colliders += thigh ? 1 : 0;
                // every proxy against every collider in its PhysBone's list: own hands, its own thigh, the other glute's collider and the floor plane
                s.collisionChecks += proxies * sets * (hands + (thigh ? 1 : 0) + (plan.breastColliders ? 1 : 0) + (g.floorPlane ? 1 : 0));
            }
            if (g.floorPlane) s.colliders += 1;
            if (plan.breastColliders) s.colliders += 2;                // one capsule per glute
            if (plan.touch)
            {
                s.contacts += plan.SideCount;                         // one touch receiver per side
                if (plan.touchImpact)
                {
                    s.contacts += plan.SideCount;                     // one slap receiver per side
                    if (g.slapSound != SlapSound.Off && SlapFxBuilder.ResolveClip(g)) s.audioSources += plan.SideCount;
                    if (g.slapParticles) s.particleSystems += 2 * plan.SideCount;
                }
                if (plan.TouchOthersMenu) s.syncedBits += 1;          // GP/TouchOthers
                if (plan.TouchSelfMenu) s.syncedBits += 1;            // GP/TouchSelf
            }
            if (plan.allowOthersGrab) s.syncedBits += 1;              // GP/GrabOthers
            return s;
        }

        /// <summary>
        /// Synced bits every Softform module of the avatar uses together: each module's own plus SF/On, which exists once the avatar has two or more
        /// modules (see <c>BuildModulesPass</c>).
        /// </summary>
        public static int AvatarSyncedBits(GameObject avatarRoot)
        {
            int bits = 0, modules = 0;
            foreach (var b in avatarRoot.GetComponentsInChildren<SoftformBreast>(true)) { bits += Compute(b).syncedBits; modules++; }
            foreach (var g in avatarRoot.GetComponentsInChildren<SoftformGlutes>(true)) { bits += Compute(g).syncedBits; modules++; }
            return modules >= 2 ? bits + 1 : bits;
        }

        public static PerfRanks Rank(PerfStats s, bool quest)
        {
            var set = Resources.Load<AvatarPerformanceStatsLevelSet>(quest ? QuestLevels : PcLevels);
            if (!set) return default; // all None: SDK level set not found
            var e = set.excellent.physBone; var g = set.good.physBone; var m = set.medium.physBone; var p = set.poor.physBone;
            return new PerfRanks
            {
                physBones = RankOf(s.physBones, e.componentCount, g.componentCount, m.componentCount, p.componentCount),
                transforms = RankOf(s.transforms, e.transformCount, g.transformCount, m.transformCount, p.transformCount),
                colliders = RankOf(s.colliders, e.colliderCount, g.colliderCount, m.colliderCount, p.colliderCount),
                collisionChecks = RankOf(s.collisionChecks, e.collisionCheckCount, g.collisionCheckCount, m.collisionCheckCount, p.collisionCheckCount),
                contacts = RankOf(s.contacts, set.excellent.contactCount, set.good.contactCount, set.medium.contactCount, set.poor.contactCount),
            };
        }

        /// <summary>Rank of a value against the four limits (a value equal to a limit still earns that rank).</summary>
        public static PerformanceRating RankOf(int value, int excellent, int good, int medium, int poor)
        {
            if (value <= excellent) return PerformanceRating.Excellent;
            if (value <= good) return PerformanceRating.Good;
            if (value <= medium) return PerformanceRating.Medium;
            if (value <= poor) return PerformanceRating.Poor;
            return PerformanceRating.VeryPoor;
        }
    }
}
