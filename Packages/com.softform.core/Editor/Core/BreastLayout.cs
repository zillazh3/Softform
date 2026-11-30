using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform.Core
{
    /// <summary>The shapes built for one breast. Positions are in the deform bone's frame (meters, see <see cref="CapsuleFit"/>).</summary>
    public sealed class SideLayout
    {
        public Transform bone;
        public bool left;
        public bool fitted;       // measured from the body mesh; otherwise a sphere from the bone chain length
        public Vector3 center;    // bone frame: world = bone.position + bone.rotation x center
        public Vector3 axis;      // bone frame, unit: the capsule's axis
        public float fitRadius;   // radius as measured
        public float colliderRadius; // breast collider radius: as set or measured, never capped
        public float radius;      // PhysBone radius, limited so the two sides stay apart
        public float height;      // capsule total height (end caps included, never below 2 x radius)
        public float touchRadius; // touch receiver radius, limited the same way
        public bool sphere;       // the collider is a sphere (Collider shape), not a capsule
        public Vector3 hitOffsetWorld; // the slap (Hit) volume's offset from its default place, world
        public float hitScale = 1f;    // the slap (Hit) volume's size multiplier (base x size blendshapes)
        public float hitBaseRadius;    // the slap (Hit) volume's own radius in meters; 0 = automatic (the touch receiver radius)
        public float pbScale = 1f;     // size blendshapes' multiplier on a Manual PhysBone radius
        public Vector3 touchOffsetWorld; // the touch contact's offset from its default place, world
        public float touchScale = 1f;    // the touch contact's size multiplier (size blendshapes)
        public float touchBaseRadius;    // the touch contact's own radius in meters; 0 = automatic (touchRadius)

        public Vector3 CenterWorld => bone.position + bone.rotation * center;
        public Vector3 AxisWorld => bone.rotation * axis;

        /// <summary>Where the slap (Hit) receiver sits: on the side the hand comes from, half a radius from the centre, plus the Hit offset.</summary>
        public Vector3 HitCenter(Vector3 approach) => CenterWorld + approach * (0.5f * fitRadius) + hitOffsetWorld;
        /// <summary>An explicit Hit radius ignores Contact size and the neighbour limit; automatic is the touch receiver's radius.</summary>
        public float HitRadius => (hitBaseRadius > 0f ? hitBaseRadius : touchRadius) * hitScale;

        /// <summary>Where the touch receiver sits: on the side the hand comes from, half a radius from the centre, plus the Touch offset.</summary>
        public Vector3 TouchCenter(Vector3 approach) => CenterWorld + approach * (0.5f * fitRadius) + touchOffsetWorld;
        /// <summary>An explicit Touch radius ignores Contact size and the neighbour limit; automatic is <see cref="touchRadius"/>.</summary>
        public float TouchVolumeRadius => (touchBaseRadius > 0f ? touchBaseRadius : touchRadius) * touchScale;

        /// <summary>Meters to the bone's local units, so sizes stay right on a scaled armature.</summary>
        public float ToLocal(float meters)
        {
            float s = bone.lossyScale.x;
            return s > 1e-6f ? meters / s : meters;
        }
    }

    /// <summary>
    /// What gets built for the breasts: one capsule per side fitted to the body mesh, the radii of the PhysBone and the touch
    /// receiver, all limited so the two sides never overlap. The NDMF build and the editor preview both use this, so the preview
    /// shows exactly what is built. When the avatar changes the breast size with a parameter, the mesh is measured at each key of
    /// that parameter and the layout is interpolated between them.
    /// </summary>
    public sealed class BreastLayout
    {
        /// <summary>A radius never exceeds this fraction of the distance between the two breast centres.</summary>
        public const float MaxFractionOfDistance = 0.45f;

        public SideLayout left, right;
        public FitStatus status = FitStatus.Ok;
        public string message;
        /// <summary>Distance between the two breast centres, 0 when only one side is assigned.</summary>
        public float centerDistance;
        /// <summary>How the avatar changes the size (empty when static).</summary>
        public SizeSource source = new SizeSource();
        /// <summary>The size parameter value this layout was computed for.</summary>
        public float parameterValue;
        /// <summary>
        /// How much the per-blendshape size adjustments scale the shape at the weights this layout was computed for (1 = none). The glutes
        /// module grows its PhysBone radius by the same factor, so the PhysBone follows the size blendshapes too.
        /// </summary>
        public float shapeScale = 1f;
        /// <summary>Weight (0..100) of each size blendshape at the size this layout was computed for.</summary>
        public IDictionary<string, float> shapeWeights = new Dictionary<string, float>();
        /// <summary>
        /// Parameter values the mesh was measured at: the avatar's size keys plus any extra points where the fit is not linear
        /// between two keys (one value, 0, when the size is static). The animator tree uses these as its thresholds.
        /// </summary>
        public float[] samplePoints = { 0f };

        public IEnumerable<SideLayout> Sides
        {
            get
            {
                if (left != null) yield return left;
                if (right != null) yield return right;
            }
        }

        public static float LimitRadius(float radius, float centerDistance) =>
            centerDistance > 0f ? Mathf.Min(radius, MaxFractionOfDistance * centerDistance) : radius;

        /// <summary>Measurements of the mesh at each key of the size parameter (one key when the size is static).</summary>
        sealed class Samples
        {
            public string key;
            public SizeSource source;
            public float[] parameters;
            public FitResult[][] fits; // [key][bone]
        }

        static readonly Dictionary<int, Samples> Cache = new Dictionary<int, Samples>();

        /// <summary>Forgets the measurement and the detected size source, so the next <see cref="Compute"/> starts over.</summary>
        public static void ClearCache(SoftformRegion b) => Cache.Remove(b.GetInstanceID());

        /// <param name="parameterValue">Size parameter value to lay out for; NaN = the value the avatar loads with.</param>
        public static BreastLayout Compute(SoftformRegion b, BreastPlan plan, float parameterValue = float.NaN)
        {
            var layout = new BreastLayout();
            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>(true);
            float height = avatar && avatar.ViewPosition.y > 0.2f ? avatar.ViewPosition.y : 1.2f;
            float minRadius = 0.02f * height; // guards a degenerate measurement

            var chains = new List<List<Transform>>();
            var isLeft = new List<bool>();
            if (plan.leftChain != null) { chains.Add(plan.leftChain); isLeft.Add(true); }
            if (plan.rightChain != null) { chains.Add(plan.rightChain); isLeft.Add(false); }
            var bones = chains.Select(c => c[0]).ToList();

            var samples = GetSamples(b, bones);
            layout.source = samples.source;
            layout.samplePoints = samples.parameters;
            layout.parameterValue = float.IsNaN(parameterValue) ? (samples.source.Found ? samples.source.defaultValue : 0f) : parameterValue;

            var shapeWeights = ShapeWeights(b, samples.source, layout.parameterValue);
            layout.shapeWeights = shapeWeights;
            foreach (var a in b.shapeAdjustments)
                if (a != null && !string.IsNullOrEmpty(a.shape) && shapeWeights.TryGetValue(a.shape, out float w))
                    layout.shapeScale *= Mathf.Lerp(1f, a.sizeScale, Mathf.Clamp01(w / 100f));
            layout.shapeScale = Mathf.Clamp(layout.shapeScale, 0.1f, 8f);
            bool manual = b.colliderMode == ColliderMode.Manual;
            for (int i = 0; i < chains.Count; i++)
            {
                // Manual: nothing is measured, the shape comes from the component's own radius and height.
                var fit = manual ? new FitResult { status = FitStatus.Ok } : Interpolate(samples, layout.parameterValue, i);
                var side = manual ? ResolveManual(bones[i], chains[i], isLeft[i], b, minRadius) : Resolve(bones[i], chains[i], isLeft[i], fit, minRadius);
                Adjust(side, b, avatar ? avatar.transform : b.transform, minRadius, shapeWeights);
                if (fit.status != FitStatus.Ok && layout.status == FitStatus.Ok)
                {
                    layout.status = fit.status;
                    layout.message = fit.message;
                }
                if (isLeft[i]) layout.left = side; else layout.right = side;
            }

            if (layout.left != null && layout.right != null)
                layout.centerDistance = Vector3.Distance(layout.left.CenterWorld, layout.right.CenterWorld);

            float contactScale = Mathf.Max(0.1f, b.contactScale);
            foreach (var side in layout.Sides)
            {
                // The collider keeps the size the user set; only the PhysBone and the touch receiver are kept off the other breast.
                float distance = b.limitRadiusToNeighbour ? layout.centerDistance : 0f;
                side.colliderRadius = Mathf.Max(minRadius, side.fitRadius);
                side.touchRadius = Mathf.Max(minRadius, LimitRadius(side.fitRadius * contactScale, distance));
                side.radius = Mathf.Max(minRadius, LimitRadius(side.fitRadius, distance));
                side.height = Mathf.Max(side.height, 2f * side.colliderRadius);
                side.sphere = b.colliderShape == ColliderShape.Sphere;
                if (side.sphere) side.height = 2f * side.colliderRadius;
            }
            return layout;
        }

        /// <summary>
        /// The PhysBone collision radius of a side, in world meters: the collider-derived radius (Follow collider), or the one set on the
        /// component grown by <paramref name="shapeScale"/> (Manual) and, with Limit radius to neighbour, never more than 0.45 x the distance
        /// between the two base bones, so grabbing one side cannot move the other.
        /// </summary>
        public static float PhysBoneRadius(SoftformRegion r, bool left, SideLayout side, float shapeScale = 1f)
        {
            if (r.physBoneRadiusMode == PhysBoneRadiusMode.FollowCollider && side != null) return side.radius;
            float radius = r.CollisionFor(left).radius * (side != null ? side.pbScale : shapeScale); // pbScale carries this side's blendshape adjustments
            if (!r.limitRadiusToNeighbour || !r.leftBase || !r.rightBase) return radius;
            return Mathf.Max(0.02f, Mathf.Min(radius, MaxFractionOfDistance * Vector3.Distance(r.leftBase.position, r.rightBase.position)));
        }

        /// <summary>The measured capsule, or a sphere along the bone chain when there is no usable measurement.</summary>
        static SideLayout Resolve(Transform bone, List<Transform> chain, bool left, FitResult fit, float minRadius)
        {
            var side = new SideLayout { bone = bone, left = left };
            if (fit.status == FitStatus.Ok)
            {
                side.fitted = true;
                side.center = fit.capsule.center;
                side.axis = fit.capsule.axis;
                side.fitRadius = Mathf.Max(minRadius, fit.capsule.radius);
                side.height = fit.capsule.length;
                return side;
            }

            var dir = chain.Count > 1 ? chain[1].position - bone.position : bone.up;
            dir = dir.sqrMagnitude > 1e-10f ? dir.normalized : bone.up;
            float size = Mathf.Max(minRadius, BreastMetrics.ChainLength(chain));
            var inverse = Quaternion.Inverse(bone.rotation);
            side.center = inverse * (dir * (0.5f * size));
            side.axis = inverse * dir;
            side.fitRadius = size;
            side.height = 2f * size;
            return side;
        }

        /// <summary>Weight of each size blendshape: from the avatar's size curve at the parameter value, or what the mesh has now.</summary>
        static Dictionary<string, float> ShapeWeights(SoftformRegion b, SizeSource source, float parameterValue)
        {
            if (source.Found) return SizeSource.Evaluate(source.keys, parameterValue);
            var weights = new Dictionary<string, float>();
            var smr = b.targetMesh;
            if (!smr || !smr.sharedMesh) return weights;
            foreach (var shape in b.sizeBlendshapes)
            {
                int index = smr.sharedMesh.GetBlendShapeIndex(shape);
                if (index >= 0) weights[shape] = smr.GetBlendShapeWeight(index);
            }
            return weights;
        }

        /// <summary>
        /// The user's manual offset and size on top of the fit, plus each size blendshape's own adjustment in proportion to its weight.
        /// Applied after the cached measurement, so it never re-bakes.
        /// </summary>
        static void Adjust(SideLayout side, SoftformRegion b, Transform avatar, float minRadius, IDictionary<string, float> shapeWeights)
        {
            var c = b.CollisionFor(side.left);
            var offset = c.colliderOffset;
            var rotation = c.colliderRotation;
            var hit = c.hitOffset;
            var touch = c.touchOffset;
            float scale = Mathf.Clamp(c.colliderSizeScale, 0.25f, 4f);
            float hitScale = Mathf.Clamp(c.hitSizeScale, 0.25f, 4f);
            float touchScale = 1f;
            float physBone = 1f;
            foreach (var a in b.shapeAdjustments)
            {
                if (a == null || string.IsNullOrEmpty(a.shape) || !shapeWeights.TryGetValue(a.shape, out float weight)) continue;
                float f = Mathf.Clamp01(weight / 100f);
                var v = a.ValuesFor(side.left, b.mirrorCollision); // this side's adjustment (the right side's own when Mirror collision is off)
                offset += v.offset * f;
                rotation += v.rotation * f;
                hit += v.hitOffset * f;
                touch += v.touchOffset * f;
                scale *= Mathf.Lerp(1f, v.sizeScale, f);
                hitScale *= Mathf.Lerp(1f, v.hitSizeScale, f);
                touchScale *= Mathf.Lerp(1f, v.touchSizeScale, f);
                physBone *= Mathf.Lerp(1f, v.sizeScale, f) * Mathf.Lerp(1f, v.radiusScale, f);
            }
            scale = Mathf.Clamp(scale, 0.1f, 8f);

            if (!side.left) offset.x = -offset.x; // X is outward: the character's left is +X when it faces +Z
            side.center += Quaternion.Inverse(side.bone.rotation) * (avatar.rotation * offset);

            // Rotation is in the avatar's frame too; mirroring across the body flips the angles about Y and Z.
            if (rotation != Vector3.zero)
            {
                var e = rotation;
                if (!side.left) e = new Vector3(e.x, -e.y, -e.z);
                var turn = avatar.rotation * Quaternion.Euler(e) * Quaternion.Inverse(avatar.rotation);
                side.axis = Quaternion.Inverse(side.bone.rotation) * (turn * side.AxisWorld);
            }
            if (!side.left) hit.x = -hit.x;
            side.hitOffsetWorld = avatar.rotation * hit;
            side.hitScale = Mathf.Clamp(hitScale, 0.1f, 8f);
            side.hitBaseRadius = c.hitRadius;
            if (!side.left) touch.x = -touch.x;
            side.touchOffsetWorld = avatar.rotation * touch;
            side.touchScale = Mathf.Clamp(touchScale, 0.1f, 8f);
            side.touchBaseRadius = c.touchRadius;
            side.pbScale = Mathf.Clamp(physBone, 0.1f, 8f);

            side.fitRadius = Mathf.Max(minRadius, side.fitRadius * scale);
            side.height *= scale;
        }

        /// <summary>Manual mode: centred on the base bone, along the chain, with the radius and height set on the component.</summary>
        static SideLayout ResolveManual(Transform bone, List<Transform> chain, bool left, SoftformRegion b, float minRadius)
        {
            var dir = chain.Count > 1 ? chain[1].position - bone.position : bone.up;
            dir = dir.sqrMagnitude > 1e-10f ? dir.normalized : bone.up;
            var side = new SideLayout { bone = bone, left = left, fitted = true, center = Vector3.zero, axis = Quaternion.Inverse(bone.rotation) * dir };
            var c = b.CollisionFor(left);
            side.fitRadius = Mathf.Max(minRadius, c.manualRadius);
            side.height = 2f * side.fitRadius * (1f + Mathf.Max(0f, c.manualStretch)); // length follows the radius: enlarges, not stretches
            return side;
        }

        static FitResult Interpolate(Samples samples, float p, int bone)
        {
            SizeSource.Segment(samples.parameters, p, out int lower, out float t);
            int upper = Mathf.Min(lower + 1, samples.parameters.Length - 1);
            var a = samples.fits[lower][bone];
            var b = samples.fits[upper][bone];
            if (a.status == FitStatus.Ok && b.status == FitStatus.Ok)
                return new FitResult { status = FitStatus.Ok, capsule = BreastFit.Lerp(a.capsule, b.capsule, t) };
            return a.status == FitStatus.Ok ? a : b.status == FitStatus.Ok ? b : a;
        }

        static Samples GetSamples(SoftformRegion b, List<Transform> bones)
        {
            int id = b.GetInstanceID();
            Cache.TryGetValue(id, out var cached);

            // Manual mode never bakes the mesh; only the avatar's size curve is read (so the colliders can follow it).
            if (b.colliderMode == ColliderMode.Manual)
            {
                string manualKey = "manual|" + CacheKey(b, new List<Transform>(), false);
                if (cached != null && cached.key == manualKey) return cached;
                var found = UsesSizeSource(b) ? SizeSource.Detect(b) : new SizeSource();
                // the colliders are not measured, so the sample points are the size keys themselves
                var manual = new Samples
                {
                    source = found, key = manualKey, fits = new FitResult[0][],
                    parameters = found.Found ? found.keys.Select(k => k.parameter).ToArray() : new[] { 0f },
                };
                Cache[id] = manual;
                return manual;
            }

            // While the avatar's size is detected, the measurement applies the key weights itself, so the weights the mesh happens to
            // have (a preview in progress) do not matter. Without a detected size they do.
            string followKey = CacheKey(b, bones, false);
            if (cached != null && cached.source.Found && cached.key == followKey) return cached;
            string staticKey = CacheKey(b, bones, true);
            if (cached != null && !cached.source.Found && cached.key == staticKey) return cached;

            var source = UsesSizeSource(b) ? SizeSource.Detect(b) : new SizeSource();
            var samples = new Samples { source = source };
            if (source.Found)
            {
                samples.key = followKey;
                var points = source.keys.Select(k => (p: k.parameter, fits: BreastFit.Measure(b.targetMesh, bones, k.weights))).ToList();
                Refine(b, bones, source, points);
                samples.parameters = points.Select(x => x.p).ToArray();
                samples.fits = points.Select(x => x.fits).ToArray();
            }
            else
            {
                samples.key = staticKey;
                samples.parameters = new[] { 0f };
                samples.fits = new[] { BreastFit.Measure(b.targetMesh, bones, null) };
            }
            Cache[id] = samples;
            return samples;
        }

        // A manual size source is explicit, so it applies even when Follow Blendshapes is off.
        static bool UsesSizeSource(SoftformRegion b) => b.followBlendshapes || b.manualSizeSource;

        const int MaxRefinePasses = 2; // at most 5 points between two keys

        /// <summary>
        /// Adds a sample halfway through every segment whose capsule is not linear in the parameter (more than 2 mm off the straight
        /// interpolation), then looks again at the two new halves, once. Keeps the measured points sorted by parameter.
        /// </summary>
        static void Refine(SoftformRegion b, List<Transform> bones, SizeSource source, List<(float p, FitResult[] fits)> points)
        {
            var fresh = new HashSet<float>(points.Select(x => x.p)); // segments with an end in this set are still unchecked
            for (int pass = 0; pass < MaxRefinePasses; pass++)
            {
                var added = new List<(float p, FitResult[] fits)>();
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    var lo = points[i];
                    var hi = points[i + 1];
                    if (hi.p - lo.p < 1e-3f || !(fresh.Contains(lo.p) || fresh.Contains(hi.p))) continue;

                    float mid = 0.5f * (lo.p + hi.p);
                    var fits = BreastFit.Measure(b.targetMesh, bones, SizeSource.Evaluate(source.keys, mid));
                    bool needed = false;
                    for (int j = 0; j < fits.Length; j++)
                        needed |= lo.fits[j].status == FitStatus.Ok && fits[j].status == FitStatus.Ok && hi.fits[j].status == FitStatus.Ok
                                  && BreastFit.NeedsMidpoint(lo.fits[j].capsule, fits[j].capsule, hi.fits[j].capsule);
                    if (needed) added.Add((mid, fits));
                }
                if (added.Count == 0) break;
                points.AddRange(added);
                points.Sort((x, y) => x.p.CompareTo(y.p));
                fresh = new HashSet<float>(added.Select(x => x.p));
            }
        }

        // Everything the measurement depends on: when one of these changes, the mesh is baked again.
        static string CacheKey(SoftformRegion b, List<Transform> bones, bool includeCurrentWeights)
        {
            var parts = new List<string> { b.followBlendshapes ? "follow" : "static", string.Join(",", b.sizeBlendshapes) };
            if (b.manualSizeSource)
            {
                parts.Add($"manual:{b.sizeParameter}:{b.sizeMin}:{b.sizeDefault}:{b.sizeMax}");
                foreach (var m in b.manualSizeShapes)
                    if (m != null) parts.Add($"{m.shape}={m.atMin}/{m.atDefault}/{m.atMax}");
            }
            foreach (var bone in bones) parts.Add($"{bone.GetInstanceID()}:{bone.localPosition:F4}:{bone.localRotation:F4}");
            var smr = b.targetMesh;
            parts.Add(smr ? $"{smr.GetInstanceID()}:{(smr.sharedMesh ? smr.sharedMesh.GetInstanceID() : 0)}" : "nomesh");
            if (includeCurrentWeights && smr && smr.sharedMesh)
                foreach (var shape in b.sizeBlendshapes)
                {
                    int index = smr.sharedMesh.GetBlendShapeIndex(shape);
                    parts.Add($"{shape}={(index >= 0 ? smr.GetBlendShapeWeight(index) : -1f):F2}");
                }
            return string.Join("|", parts);
        }
    }
}
