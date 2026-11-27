using System;
using System.Collections.Generic;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>
    /// A capsule fitted to a breast, in the frame of the bone it was measured against: the bone's position and rotation, in meters
    /// (no scale). World position = bone.position + bone.rotation x center.
    /// </summary>
    public struct CapsuleFit
    {
        public bool valid;
        public Vector3 center;
        public Vector3 axis;     // unit vector along the capsule
        public float radius;
        public float length;     // extent of the points along the axis (the capsule's total height, end caps included)
        public int count;        // vertices used
    }

    public enum FitStatus { Ok, NoMesh, BakeFailed, NoVertices }

    public struct FitResult
    {
        public FitStatus status;
        public CapsuleFit capsule;
        public string message;
    }

    /// <summary>
    /// Measures the real breast from the body mesh. The vertices that follow a bone are found by displacing the bone a few
    /// millimetres and baking the mesh again, so no bone weights are read and the mesh does not need Read/Write.
    /// </summary>
    public static class BreastFit
    {
        const float Displacement = 0.005f; // meters the bone is moved for the second bake
        const float MinWeight = 0.3f;      // vertices that follow the bone less than this are not part of the breast
        const int MinVertices = 12;

        /// <summary>
        /// Weighted capsule fit: centroid, principal axis of the covariance (power iteration), radius = 90th percentile of the
        /// distance to the axis, length = extent along the axis. <paramref name="weights"/> may be null (all 1).
        /// </summary>
        public static CapsuleFit FitCapsule(IList<Vector3> points, IList<float> weights)
        {
            var fit = new CapsuleFit();
            int n = points.Count;
            if (n < 3) return fit;

            float sum = 0f;
            var centroid = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                float w = weights == null ? 1f : Mathf.Max(0f, weights[i]);
                sum += w;
                centroid += points[i] * w;
            }
            if (sum <= 1e-8f) return fit;
            centroid /= sum;

            float xx = 0f, xy = 0f, xz = 0f, yy = 0f, yz = 0f, zz = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = weights == null ? 1f : Mathf.Max(0f, weights[i]);
                var d = points[i] - centroid;
                xx += w * d.x * d.x; xy += w * d.x * d.y; xz += w * d.x * d.z;
                yy += w * d.y * d.y; yz += w * d.y * d.z; zz += w * d.z * d.z;
            }

            var axis = new Vector3(1f, 0.8f, 0.6f).normalized; // any start that is not orthogonal to the main axis in practice
            for (int it = 0; it < 32; it++)
            {
                var next = new Vector3(xx * axis.x + xy * axis.y + xz * axis.z,
                    xy * axis.x + yy * axis.y + yz * axis.z,
                    xz * axis.x + yz * axis.y + zz * axis.z);
                if (next.sqrMagnitude < 1e-20f) break; // no spread at all: keep the start axis
                axis = next.normalized;
            }
            // deterministic sign: the largest component is positive
            float ax = Mathf.Abs(axis.x), ay = Mathf.Abs(axis.y), az = Mathf.Abs(axis.z);
            float major = ax >= ay && ax >= az ? axis.x : ay >= az ? axis.y : axis.z;
            if (major < 0f) axis = -axis;

            float min = float.MaxValue, max = float.MinValue;
            var distances = new List<float>(n);
            for (int i = 0; i < n; i++)
            {
                var d = points[i] - centroid;
                float t = Vector3.Dot(d, axis);
                min = Mathf.Min(min, t);
                max = Mathf.Max(max, t);
                distances.Add((d - axis * t).magnitude);
            }
            distances.Sort();

            fit.valid = true;
            fit.axis = axis;
            fit.radius = distances[Mathf.Min(n - 1, (int)(0.9f * n))];
            fit.length = max - min;
            fit.center = centroid + axis * (0.5f * (min + max));
            fit.count = n;
            return fit;
        }

        /// <summary>Linear interpolation between two fits (the axis is flipped if needed so they point the same way).</summary>
        public static CapsuleFit Lerp(CapsuleFit a, CapsuleFit b, float t)
        {
            var axisB = Vector3.Dot(a.axis, b.axis) < 0f ? -b.axis : b.axis;
            var axis = Vector3.Lerp(a.axis, axisB, t);
            return new CapsuleFit
            {
                valid = a.valid && b.valid,
                center = Vector3.Lerp(a.center, b.center, t),
                axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : a.axis,
                radius = Mathf.Lerp(a.radius, b.radius, t),
                length = Mathf.Lerp(a.length, b.length, t),
                count = Mathf.Min(a.count, b.count),
            };
        }

        /// <summary>Largest deviation (meters) from the straight line between two samples that is still accepted without a sample in between.</summary>
        public const float LinearTolerance = 0.002f;

        /// <summary>
        /// True when the capsule measured halfway between <paramref name="a"/> and <paramref name="b"/> is more than 2 mm away from the
        /// straight interpolation of the two (centre, radius or half the length), so the segment needs the extra sample.
        /// </summary>
        public static bool NeedsMidpoint(CapsuleFit a, CapsuleFit mid, CapsuleFit b)
        {
            var line = Lerp(a, b, 0.5f);
            float deviation = Mathf.Max(Vector3.Distance(line.center, mid.center),
                Mathf.Max(Mathf.Abs(line.radius - mid.radius), 0.5f * Mathf.Abs(line.length - mid.length)));
            return deviation > LinearTolerance;
        }

        /// <summary>
        /// Fits one capsule per bone. The listed blendshapes are applied while measuring and restored afterwards; everything the
        /// method touches (blendshape weights, bone positions) is put back exactly, even if the bake fails.
        /// </summary>
        public static FitResult[] Measure(SkinnedMeshRenderer smr, IList<Transform> bones, IDictionary<string, float> weights)
        {
            var results = new FitResult[bones.Count];
            if (!smr || !smr.sharedMesh)
            {
                for (int i = 0; i < results.Length; i++) results[i] = new FitResult { status = FitStatus.NoMesh, message = "No target mesh." };
                return results;
            }

            var restoreWeights = new List<(int index, float value)>();
            var baked = new Mesh { name = "SoftformBake" };
            try
            {
                if (weights != null)
                    foreach (var kv in weights)
                    {
                        int index = smr.sharedMesh.GetBlendShapeIndex(kv.Key);
                        if (index < 0) continue;
                        restoreWeights.Add((index, smr.GetBlendShapeWeight(index)));
                        smr.SetBlendShapeWeight(index, kv.Value);
                    }

                var rest = Bake(smr, baked);
                if (rest.Count == 0)
                {
                    for (int i = 0; i < results.Length; i++) results[i] = new FitResult { status = FitStatus.BakeFailed, message = "BakeMesh returned no vertices." };
                    return results;
                }

                for (int i = 0; i < bones.Count; i++) results[i] = MeasureBone(smr, baked, rest, bones[i]);
            }
            catch (Exception e)
            {
                for (int i = 0; i < results.Length; i++) results[i] = new FitResult { status = FitStatus.BakeFailed, message = e.Message };
            }
            finally
            {
                foreach (var (index, value) in restoreWeights) smr.SetBlendShapeWeight(index, value);
                UnityEngine.Object.DestroyImmediate(baked);
            }
            return results;
        }

        static FitResult MeasureBone(SkinnedMeshRenderer smr, Mesh baked, List<Vector3> rest, Transform bone)
        {
            // The bone's frame in meters: its position and rotation without scale, so radius and length come out in world units.
            var toBone = Matrix4x4.TRS(bone.position, bone.rotation, Vector3.one).inverse;
            var original = bone.localPosition;
            List<Vector3> moved;
            try
            {
                bone.position += Vector3.up * Displacement;
                moved = Bake(smr, baked);
            }
            finally
            {
                bone.localPosition = original;
            }

            var local = smr.transform.localToWorldMatrix;
            var points = new List<Vector3>();
            var weights = new List<float>();
            for (int i = 0; i < rest.Count && i < moved.Count; i++)
            {
                var a = local.MultiplyPoint3x4(rest[i]);
                var b = local.MultiplyPoint3x4(moved[i]);
                float w = Mathf.Min(1f, (b - a).magnitude / Displacement); // how much this vertex follows the bone and its children
                if (w < MinWeight) continue;
                points.Add(toBone.MultiplyPoint3x4(a));
                weights.Add(w);
            }

            if (points.Count < MinVertices)
                return new FitResult { status = FitStatus.NoVertices, message = $"Only {points.Count} vertices follow '{bone.name}'." };
            var capsule = FitCapsule(points, weights);
            return new FitResult { status = capsule.valid ? FitStatus.Ok : FitStatus.NoVertices, capsule = capsule };
        }

        static List<Vector3> Bake(SkinnedMeshRenderer smr, Mesh baked)
        {
            smr.BakeMesh(baked);
            var vertices = new List<Vector3>();
            baked.GetVertices(vertices);
            return vertices;
        }
    }
}
