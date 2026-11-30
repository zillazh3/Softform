using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>What the animator needs of the slap effects: one object per side (inactive until the slap) and how long it stays on.</summary>
    internal sealed class SlapFxInputs
    {
        internal struct Side
        {
            public string label;         // "L" or "R"
            public Transform fx;         // the sound and particle object the animator switches on (null when neither is built)
            public string hitParam;      // the slap contact's value of that side: a one-frame 0 / 1 pulse (already gated by the audience toggles)
            public string bounceParam;   // the floats the animator writes the damped bounce into (null when the bounce is off)
            public string reboundParam;
            public List<Transform> swingPivots; // breasts: the pivots above each preset's proxy chain that the bounce rocks (null = none)
            public Vector3 swingAxis;           // world axis they rotate about
            public float swingDegrees;          // peak angle at full bounce
        }

        public readonly List<Side> sides = new List<Side>();
        public float playSeconds;
    }

    /// <summary>
    /// The slap sound and the shock particle: per glute one inactive object with an AudioSource and two ParticleSystems (sparks thrown outward
    /// and an expanding shock ring), put where the slap receiver is and facing away from the body. An avatar cannot run scripts, so the animator
    /// switches the object on when the slap contact fires (<see cref="AnimatorBuilder"/>); both components play on enable. Built at upload
    /// only, nothing is synced.
    /// </summary>
    internal static class SlapFxBuilder
    {
        internal const string AudioFolder = "Packages/com.softform.core/Audio/";
        const float MinPlaySeconds = 0.35f; // long enough for the particles to finish
        const string AdditiveShader = "Legacy Shaders/Particles/Additive";

        /// <summary>The clip the slap plays: one of the packaged clips, the user's own, or null (no sound).</summary>
        internal static AudioClip ResolveClip(SoftformGlutes g)
        {
            switch (g.slapSound)
            {
                case SlapSound.Off: return null;
                case SlapSound.Custom: return g.slapClip;
                default: return AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}SF_Slap_{(int)g.slapSound}.wav");
            }
        }

        const float SwingDegrees = 30f; // breasts: peak rock of the chain at Slap bounce 1 (the default 0.5 gives 15)

        /// <summary>The slap contact of one side (raw, or gated by the audience toggles), or null when that side has no slap receiver.</summary>
        static string HitInput(TouchAnimatorInputs touch, RegionNames names, string side) =>
            touch.smoothing.FirstOrDefault(d => d.output == $"{names.prefix}/Hit/{side}")?.input;

        /// <summary>
        /// Breasts: the animated slap bounce only (no sound or particles). The animator writes the damped oscillation into the bounce floats that
        /// squash and shove the bone (<see cref="TouchBuilder"/>), and rocks the swing pivots, which the rotation constraints copy onto the real
        /// bone. Null when the slap is off or the bounce is 0.
        /// </summary>
        internal static SlapFxInputs Bounce(BreastPlan plan, BreastLayout layout, TouchAnimatorInputs touch, RegionNames names, float amount,
            List<Transform> pivotsL, List<Transform> pivotsR, Vector3 axis)
        {
            if (!plan.touchImpact || amount <= 0f) return null;
            var result = new SlapFxInputs();
            foreach (var side in layout.Sides)
            {
                string s = side.left ? "L" : "R";
                string hit = HitInput(touch, names, s);
                if (hit == null) continue;
                result.sides.Add(new SlapFxInputs.Side
                {
                    label = s,
                    hitParam = hit,
                    bounceParam = TouchBuilder.BounceParam(names, s, false),
                    reboundParam = TouchBuilder.BounceParam(names, s, true),
                    swingPivots = side.left ? pivotsL : pivotsR,
                    swingAxis = axis,
                    swingDegrees = SwingDegrees * amount,
                });
            }
            return result.sides.Count == 0 ? null : result;
        }

        /// <summary>Null when the slap is off or the sound, the particles and the bounce all are.</summary>
        internal static SlapFxInputs Build(BuildContext ctx, SoftformGlutes g, BreastPlan plan, BreastLayout layout, TouchAnimatorInputs touch, RegionNames names)
        {
            if (!plan.touchImpact) return null;
            var clip = ResolveClip(g);
            bool objects = clip != null || g.slapParticles;
            bool bounce = g.slapBounce > 0f;
            if (!objects && !bounce) return null;

            var result = new SlapFxInputs { playSeconds = Mathf.Max(MinPlaySeconds, clip ? clip.length : 0f) };
            Material spark = null, shock = null;
            if (g.slapParticles) MakeMaterials(ctx, out spark, out shock);

            var avatarRoot = ctx.AvatarRootTransform;
            var outward = Quaternion.LookRotation(-avatarRoot.forward, avatarRoot.up); // where the hand comes from: away from the glute
            foreach (var side in layout.Sides)
            {
                string s = side.left ? "L" : "R";
                // the slap contact of this side (raw, or gated by the audience toggles) is what switches the effect on
                string hitInput = HitInput(touch, names, s);
                if (hitInput == null) continue;

                Transform fx = null;
                if (objects)
                {
                    // under the glute bone but not under the Hit receiver: the animator may disable the receivers
                    var hit = side.bone.Find($"{names.obj}_Hit_{s}");
                    fx = ProxyChainBuilder.NewChild($"{names.obj}_SlapFX_{s}", side.bone);
                    fx.position = hit ? hit.position : side.CenterWorld;
                    fx.rotation = outward;
                    fx.gameObject.SetActive(false);

                    if (clip) AddSound(fx.gameObject, clip, g.slapVolume);
                    if (g.slapParticles) AddParticles(fx, spark, shock);
                }
                result.sides.Add(new SlapFxInputs.Side
                {
                    label = s,
                    fx = fx,
                    hitParam = hitInput,
                    bounceParam = bounce ? TouchBuilder.BounceParam(names, s, false) : null,
                    reboundParam = bounce ? TouchBuilder.BounceParam(names, s, true) : null,
                });
            }
            return result.sides.Count == 0 ? null : result;
        }

        static void AddSound(GameObject go, AudioClip clip, float volume)
        {
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = true; // plays each time the animator switches the object on
            source.loop = false;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0f;
            source.maxDistance = 8f;
            // VRChat adds its spatial audio component to avatar AudioSources by itself
        }

        // ---- particles

        /// <summary>
        /// Additive materials (the effect glows instead of looking like a flat sprite): the sparks use Unity's soft round particle, the shock a ring with a
        /// bright core that is drawn into a small texture here. Falls back to Unity's default particle material when the shader is missing.
        /// </summary>
        static void MakeMaterials(BuildContext ctx, out Material spark, out Material shock)
        {
            var fallback = AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
            var shader = Shader.Find(AdditiveShader);
            spark = shock = fallback;
            if (!shader) return;

            if (fallback && fallback.mainTexture)
            {
                spark = new Material(shader) { name = "SF_Slap_Spark", mainTexture = fallback.mainTexture };
                ctx.AssetSaver.SaveAsset(spark);
            }
            var ring = RingTexture();
            ctx.AssetSaver.SaveAsset(ring);
            shock = new Material(shader) { name = "SF_Slap_Shock", mainTexture = ring };
            ctx.AssetSaver.SaveAsset(shock);
        }

        /// <summary>A thin bright ring around a soft core, white with the shape in the alpha channel.</summary>
        static Texture2D RingTexture()
        {
            const int n = 64;
            var pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.09f, 2f));
                    float core = 0.55f * Mathf.Exp(-Mathf.Pow(r / 0.3f, 2f));
                    pixels[y * n + x] = new Color(1f, 1f, 1f, r < 1f ? Mathf.Clamp01(ring + core) : 0f);
                }
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "SF_Slap_Ring", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        static void AddParticles(Transform fx, Material spark, Material shock)
        {
            // Sparks: a burst thrown away from the body in a cone, stretched along their motion into short lines that slow down quickly.
            var sparks = fx.gameObject.AddComponent<ParticleSystem>();
            Common(sparks, new ParticleSystem.MinMaxCurve(0.12f, 0.3f), new ParticleSystem.MinMaxCurve(1.8f, 3.4f), new ParticleSystem.MinMaxCurve(0.012f, 0.026f), 14);
            var main = sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.85f, 1f), new Color(1f, 0.55f, 0.75f, 1f));
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.01f;
            var drag = sparks.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = new ParticleSystem.MinMaxCurve(0.4f);
            drag.dampen = 0.2f;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var sparkRenderer = fx.GetComponent<ParticleSystemRenderer>();
            sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            sparkRenderer.lengthScale = 2.5f;
            sparkRenderer.velocityScale = 0.04f;
            if (spark) sparkRenderer.sharedMaterial = spark;

            // Shock: one ring with a bright core that pops out fast and fades, facing the camera.
            var shockObject = ProxyChainBuilder.NewChild("Shock", fx);
            var ring = shockObject.gameObject.AddComponent<ParticleSystem>();
            Common(ring, new ParticleSystem.MinMaxCurve(0.2f), new ParticleSystem.MinMaxCurve(0f), new ParticleSystem.MinMaxCurve(0.3f), 1);
            var ringMain = ring.main;
            ringMain.startColor = new Color(1f, 0.85f, 0.92f, 1f);
            var ringShape = ring.shape;
            ringShape.enabled = false;
            var grow = ring.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.4f, 0.85f), new Keyframe(1f, 1f)));
            var ringFade = ring.colorOverLifetime;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
            ringFade.color = new ParticleSystem.MinMaxGradient(fade);
            if (shock) shockObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = shock;
        }

        /// <summary>One short burst at the start, in world space so the effect stays where the slap landed, fading out.</summary>
        static void Common(ParticleSystem ps, ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size, int count)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // the duration can only be set while it is not playing
            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.gravityModifier = 0f;
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local; // the glute bone is squashed by the touch effects: do not squash the effect
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.7f, 0.8f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(fade);
        }
    }
}
