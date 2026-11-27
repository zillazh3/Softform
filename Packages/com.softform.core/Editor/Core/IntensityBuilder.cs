using System.Collections.Generic;
using UnityEngine;
using static Softform.Core.PostureLayout;

namespace Softform.Core
{
    /// <summary>What the animator needs for the intensity module (how strongly the breasts follow the physics).</summary>
    internal sealed class IntensityAnimatorInputs
    {
        /// <summary>Writes <see cref="IntensityBuilder.Raw"/> (0..1) every frame, from the avatar's state.</summary>
        public Motion raw;
        /// <summary>Raw -> <see cref="IntensityBuilder.Smoothed"/>, so a change eases in instead of snapping.</summary>
        public SmoothDef smoothing;
        public float factor;
        /// <summary>Parameters read but not owned: the VRChat built-ins in use and the bra parameter (declared in the controller, never synced by Softform).</summary>
        public readonly List<string> external = new List<string>();
    }

    /// <summary>
    /// Intensity: a 0..1 level that the preset weight of the constraints is blended by (0 = the rest pose, 1 = full physics). It comes from
    /// Seated, AFK, a bra parameter and the avatar's speed, all optional (a level of 1 means "no change"). Costs no synced bit and no PhysBone.
    /// When several apply the first wins: AFK, then seated, then bra, then speed.
    /// </summary>
    public static class IntensityBuilder
    {
        internal const string Raw = "BP/Intensity/Raw";
        internal const string Smoothed = "BP/Intensity";
        internal const string Factor = "BP/Intensity/_k";
        const float SmoothSeconds = 0.5f;

        /// <summary>Null when nothing changes the intensity (the build is then exactly the one without this module).</summary>
        internal static IntensityAnimatorInputs Build(SoftformBreast b)
        {
            bool bra = !string.IsNullOrWhiteSpace(b.braParameter) && b.braIntensity < 1f;
            bool seated = b.seatedIntensity < 1f, afk = b.afkIntensity < 1f, speed = b.idleIntensity < 1f;
            if (!bra && !seated && !afk && !speed) return null;

            var inputs = new IntensityAnimatorInputs
            {
                raw = RawTree(b.seatedIntensity, b.afkIntensity, b.idleIntensity, b.speedFullAt, bra ? b.braParameter.Trim() : null, b.braIntensity),
                smoothing = new SmoothDef { input = Raw, output = Smoothed, factorParam = Factor },
                factor = SmoothingFactor(SmoothSeconds),
            };
            if (afk) inputs.external.Add("AFK");
            if (seated) inputs.external.Add("Seated");
            if (bra) inputs.external.Add(b.braParameter.Trim());
            if (speed) inputs.external.Add("VelocityMagnitude");
            return inputs;
        }

        /// <summary>
        /// The tree that writes <see cref="Raw"/>. Built from the lowest priority up, so the highest one ends up at the root:
        /// speed (ramp on VelocityMagnitude), then bra, then seated, then AFK. A factor at 1 (or no bra parameter) adds no branch.
        /// </summary>
        public static Motion RawTree(float seatedLevel, float afkLevel, float idleLevel, float speedFullAt, string braParameter, float braLevel)
        {
            Motion level(string name, float value) => EffectGroup.AapClip($"SF_BP intensity {name}", Raw, value);

            Motion node = idleLevel < 1f
                ? (Motion)EffectGroup.Ramp("VelocityMagnitude", level("idle", idleLevel), level("full", 1f), speedFullAt)
                : level("full", 1f);
            if (!string.IsNullOrWhiteSpace(braParameter)) node = EffectGroup.Gate(braParameter, level("bra", braLevel), node);
            if (seatedLevel < 1f) node = EffectGroup.Gate("Seated", level("seated", seatedLevel), node);
            if (afkLevel < 1f) node = EffectGroup.Gate("AFK", level("afk", afkLevel), node);
            return node;
        }
    }
}
