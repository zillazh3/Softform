using System;
using UnityEngine;
using VRC.Dynamics;

namespace Softform
{
    /// <summary>PhysBone values of one preset (Polar limits; Simplified or Advanced integration, Advanced by default). Built-ins follow the Phase 6 table.</summary>
    [Serializable]
    public class PresetData
    {
        public string name = "Natural";
        [UnityEngine.Tooltip("Native VRC PhysBone integration. Each mode keeps its own values: Simplified uses Pull and Spring, Advanced uses Pull, Momentum and Stiffness.")]
        public VRCPhysBoneBase.IntegrationType integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
        public float pull = 0.35f;
        [UnityEngine.Tooltip("Simplified integration only.")]
        public float spring = 0.24f;
        public float momentum = 0.30f;
        public float stiffness = 0.20f;
        public float gravity = 0.10f;
        public float gravityFalloff = 1.00f;
        public float immobile = 0.50f;
        public float maxPitch = 25f;
        public float maxYaw = 18f;
        public float maxStretch = 0.10f;
        public float maxSquish = 0.20f;
        public float stretchMotion = 0.20f;
        [UnityEngine.Tooltip("Scales the splay angle and offset for this preset (firm < 1, soft > 1).")]
        public float splayFactor = 1f;

        public PresetData Clone() => (PresetData)MemberwiseClone();

        /// <summary>
        /// True when the integration type and every value that type builds match (the display name, and the values of the mode that is not
        /// selected, are ignored).
        /// </summary>
        public bool ValuesEqual(PresetData o) => o != null && integrationType == o.integrationType && ValuesEqualIn(o, integrationType);

        /// <summary>Like <see cref="ValuesEqual"/> but compares the integration-specific values of <paramref name="mode"/> and ignores each preset's own type (the picker uses it).</summary>
        public bool ValuesEqualIn(PresetData o, VRCPhysBoneBase.IntegrationType mode)
        {
            if (o == null || pull != o.pull) return false;
            bool integrationEqual = mode == VRCPhysBoneBase.IntegrationType.Simplified
                ? spring == o.spring
                : momentum == o.momentum && stiffness == o.stiffness;
            return integrationEqual
                   && gravity == o.gravity && gravityFalloff == o.gravityFalloff && immobile == o.immobile
                   && maxPitch == o.maxPitch && maxYaw == o.maxYaw && maxStretch == o.maxStretch
                   && maxSquish == o.maxSquish && stretchMotion == o.stretchMotion && splayFactor == o.splayFactor;
        }

        /// <summary>
        /// Copy with Pull and Momentum (and Spring, for Simplified) nudged by 3-5 % (at <paramref name="amount"/> 0.04), so the two sides never move perfectly mirrored.
        /// Deterministic: the same seed gives the same copy, so the source avatar, the build and every client agree.
        /// </summary>
        public static PresetData Varied(PresetData source, float amount, int seed)
        {
            var copy = source.Clone();
            if (amount <= 0f) return copy;
            copy.pull = Mathf.Clamp01(copy.pull * (1f + Factor(seed, 0) * amount));
            copy.momentum = Mathf.Clamp01(copy.momentum * (1f + Factor(seed, 1) * amount));
            copy.spring = Mathf.Clamp01(copy.spring * (1f + Factor(seed, 2) * amount));
            return copy;
        }

        /// <summary>Stable seed from an avatar name (FNV-1a; string.GetHashCode is not stable). A build clone's " (Clone)" suffix is ignored.</summary>
        public static int SeedFromName(string name)
        {
            const string suffix = "(Clone)";
            name = (name ?? "").Trim();
            if (name.EndsWith(suffix)) name = name.Substring(0, name.Length - suffix.Length).TrimEnd();
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in name) h = (h ^ c) * 16777619u;
                return (int)h;
            }
        }

        // -1.25..-0.75 or 0.75..1.25: always a visible variation, in a direction that depends on the seed
        static float Factor(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u + (uint)(salt + 1) * 40503u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                float magnitude = 0.75f + 0.5f * ((h & 0xFFFF) / 65535f);
                return ((h >> 16) & 1) == 0 ? magnitude : -magnitude;
            }
        }

        [UnityEngine.Tooltip("What the preset feels like. Shown in the preset picker; saved in JSON files.")]
        public string notes = "";

        // Spring (Simplified) and Momentum (Advanced) are the same SDK field (VRCPhysBone.spring: how much velocity the bones keep). Stiffness
        // exists only in Advanced and, per VRChat staff, "reduces the movement at all times", so it acts like damping that Simplified cannot
        // express. A built-in preset therefore folds it into Spring: the velocity Advanced keeps (Momentum) minus the share Stiffness takes
        // away. VRChat documents no conversion: this is a model, and StiffnessDamping (1 = Stiffness removes its full share) is the one
        // constant to tune in Play Mode against Advanced. The integrator difference (Simplified is "slower and less reactive") is not modelled.
        public const float StiffnessDamping = 1f;

        /// <summary>The Spring a built-in preset uses so its Simplified motion approximates its Advanced one.</summary>
        public static float SimplifiedSpring(float momentum, float stiffness) =>
            Mathf.Clamp01(momentum * (1f - StiffnessDamping * stiffness));

        // name, notes, then Pull, Momentum, Stiffness, Gravity, Immobile, Max Pitch / Yaw, Max Stretch / Squish, Stretch Motion, Splay factor.
        // Pull = how fast it returns (frequency), Momentum = wobble and lag, Stiffness = resists leaving rest, Immobile = how little the body's own motion moves it.
        // Max Stretch is EXTRA length as a fraction of the bone (0 = none, 1 = double): VRChat reads it that way.
        // Vertical motion dominates real breast motion and lags the trunk, so Max Pitch is about 1.5 x Max Yaw everywhere.
        static PresetData Make(string name, string notes, float pull, float momentum, float stiffness, float gravity, float immobile,
            float pitch, float yaw, float stretch, float squish, float stretchMotion, float splay, float falloff = 1.0f) => new PresetData
        {
            name = name, notes = notes, pull = pull, momentum = momentum, stiffness = stiffness, spring = SimplifiedSpring(momentum, stiffness), gravity = gravity, immobile = immobile,
            gravityFalloff = falloff, maxPitch = pitch, maxYaw = yaw, maxStretch = stretch, maxSquish = squish, stretchMotion = stretchMotion, splayFactor = splay,
        };

        public static PresetData Natural() => new PresetData { notes = "Everyday, believable motion. The default." };

        // Community tuning notes: Immobile stays high (0.7-0.9 is common for the chest) so walking does not whip it, only the
        // bouncy ones go lower; Momentum under 0.5 keeps the "plump" feel, above it wobbles like a spring (only the bouncy presets go there on purpose);
        // Gravity Falloff 1 keeps the modelled rest pose and lets gravity act only when the breast is displaced.

        // ---- supported / firm
        public static PresetData Sport() => Make("Sport", "Supported by a sports bra: barely moves, no bounce.", 0.80f, 0.08f, 0.55f, 0.03f, 0.90f, 8f, 5f, 0.02f, 0.05f, 0.05f, 0.4f);
        public static PresetData Firm() => Make("Firm", "Supported or very firm: small, quick, well damped.", 0.65f, 0.15f, 0.40f, 0.05f, 0.75f, 15f, 10f, 0.05f, 0.10f, 0.10f, 0.6f);
        public static PresetData Perky() => Make("Perky", "Firm and lifted: settles fast, little droop.", 0.55f, 0.20f, 0.35f, 0.04f, 0.65f, 18f, 12f, 0.06f, 0.12f, 0.12f, 0.7f);

        // ---- natural to soft
        public static PresetData ShortBounce() => Make("Short bounce", "One quick bounce, then it settles.", 0.45f, 0.35f, 0.10f, 0.08f, 0.45f, 28f, 20f, 0.10f, 0.25f, 0.25f, 0.9f);
        public static PresetData Soft() => Make("Soft", "Softer and looser: more lag and a longer settle.", 0.22f, 0.45f, 0.10f, 0.12f, 0.40f, 32f, 24f, 0.15f, 0.30f, 0.30f, 1.3f);
        // Gravity Falloff 1 = gravity does not move the rest pose, it only pulls once the breast is displaced (weight without sag). Higher Immobile = sluggish, less twitchy response to the body.
        public static PresetData Heavy() => Make("Heavy", "Large and heavy: sluggish, swings slowly, falls back down with weight and keeps moving a while before it settles.", 0.10f, 0.50f, 0.00f, 0.30f, 0.45f, 35f, 22f, 0.20f, 0.32f, 0.40f, 1.6f);
        public static PresetData Marshmallow() => Make("Marshmallow", "Very soft and squishy, slow to recover.", 0.15f, 0.50f, 0.05f, 0.15f, 0.35f, 38f, 28f, 0.20f, 0.40f, 0.40f, 1.5f);
        public static PresetData Anime() => Make("Anime", "Stylised: lots of follow-through, little gravity.", 0.40f, 0.60f, 0.00f, 0.05f, 0.40f, 30f, 20f, 0.10f, 0.25f, 0.30f, 1.0f);

        // ---- bouncy family: high Momentum is the extra wobble (0.65+), Pull stays below Perky's so it drifts back instead of snapping to rest.
        // Wide limits and a moderate Immobile (0.45-0.6) let the body's motion through so it moves freely, not stiff; a touch of Stiffness (0-0.08) damps it so repeated impulses fade out
        // instead of building up, and a Gravity Falloff of 0.9-0.95 keeps a hint of weight at rest. Bouncy / Heavy / Perky / Bouncy Jelly stay well under Super Bouncy in swing and stretch.
        public static PresetData BouncyPerky() => Make("Bouncy Perky", "Quick recovery and moderate firmness: small displacement, a few fast oscillations.", 0.34f, 0.70f, 0.08f, 0.02f, 0.60f, 28f, 19f, 0.05f, 0.09f, 0.15f, 0.7f, 1.00f);
        public static PresetData BouncyLight() => Make("Bouncy Light", "Playful, light bounce: quick wobble that dies out soon.", 0.28f, 0.70f, 0.00f, 0.05f, 0.50f, 30f, 20f, 0.10f, 0.25f, 0.25f, 0.9f);
        public static PresetData Bouncy() => Make("Bouncy", "Balanced elasticity: fluid movement and a natural recovery after a step or jump.", 0.22f, 0.78f, 0.04f, 0.06f, 0.50f, 36f, 24f, 0.08f, 0.12f, 0.30f, 1.1f, 0.95f);
        public static PresetData BouncyHeavy() => Make("Bouncy Heavy", "Large and heavy: more apparent mass, slower oscillations and a long inertia before it settles.", 0.14f, 0.85f, 0.02f, 0.14f, 0.45f, 40f, 26f, 0.10f, 0.18f, 0.35f, 1.6f, 0.90f);
        public static PresetData BouncyJelly() => Make("Bouncy Jelly", "Experimental. Soft viscoelastic motion: smooth secondary oscillations, subtle compression and controlled elasticity.", 0.22f, 0.86f, 0.00f, 0.06f, 0.45f, 38f, 25f, 0.10f, 0.18f, 0.40f, 1.3f, 0.95f);
        public static PresetData SuperBouncy() => Make("Super Bouncy", "Exaggerated cartoon bounce: wide, long-lasting oscillation.", 0.18f, 0.90f, 0.00f, 0.06f, 0.35f, 50f, 32f, 0.25f, 0.40f, 0.50f, 1.2f);
        public static PresetData Jelly() => Make("Jelly", "Wobbles like jelly: slow to start, slow to stop.", 0.10f, 0.85f, 0.00f, 0.10f, 0.40f, 42f, 30f, 0.20f, 0.40f, 0.45f, 1.4f);

        // ---- glutes (no motion studies were found: starting values, tune in Play mode)
        // Realism comes from three things: the response is proportional to how hard the body moves (a PhysBone is), the limits are wide enough
        // that a big landing is not clipped to a plateau, and Momentum is high enough for several oscillations that fade out. A glute is firmer than a breast,
        // so the amplitude is lowered with Pull and Immobile, not with small limits.
        public static PresetData GlutesNatural() => Make("Glute Natural", "Realistic: a hard or sudden move bounces more, the bounce fades out over a few swings, and it rests with a little sag instead of floating. The default.", 0.35f, 0.50f, 0.20f, 0.08f, 0.60f, 25f, 18f, 0.10f, 0.20f, 0.15f, 1f, 0.6f);
        public static PresetData GlutesFirm() => Make("Glute Firm", "Firm and toned: small, quick, well damped.", 0.65f, 0.20f, 0.35f, 0.03f, 0.75f, 15f, 10f, 0.05f, 0.10f, 0.10f, 0.6f, 0.85f);
        public static PresetData GlutesBouncy() => Make("Glute Bouncy", "Muscular bounce: a hard hit or a landing makes it bounce with weight, but it stays tighter than the chest and settles after a few swings.", 0.18f, 0.80f, 0.05f, 0.10f, 0.55f, 36f, 24f, 0.08f, 0.14f, 0.28f, 1.1f, 0.6f);

        /// <summary>The ready-made glute presets.</summary>
        public static PresetData[] GluteBuiltIns() => new[] { GlutesNatural(), GlutesFirm(), GlutesBouncy() };

        /// <summary>The ready-made presets, from the most supported to the bounciest.</summary>
        public static PresetData[] BuiltIns() => new[]
        {
            Sport(), Firm(), Perky(), Natural(), ShortBounce(), Soft(), Heavy(), Marshmallow(), Anime(),
            BouncyPerky(), BouncyLight(), Bouncy(), BouncyHeavy(), BouncyJelly(), SuperBouncy(), Jelly(),
        };
    }
}
