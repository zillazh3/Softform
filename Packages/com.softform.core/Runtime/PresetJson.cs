using System;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// Versioned JSON form of a preset, kept generic (no Softform-only layout besides the "softform" block) so a separate PhysBone
    /// presets tool can read it. Unknown fields are ignored and missing ones keep their defaults.
    /// </summary>
    public static class PresetJson
    {
        public const int SchemaVersion = 1;

        [Serializable] class PhysBoneBlock { public float pull = 0.35f, momentum = 0.30f, stiffness = 0.20f, gravity = 0.10f, gravityFalloff = 1.00f, immobile = 0.50f; }
        [Serializable] class LimitsBlock { public float maxPitch = 25f, maxYaw = 18f, maxStretch = 1.10f, maxSquish = 0.20f, stretchMotion = 0.20f; }
        [Serializable] class SoftformBlock { public float splayFactor = 1f; }

        [Serializable]
        class File
        {
            public int schemaVersion = SchemaVersion;
            public string name = "Preset";
            public string integrationType = "Advanced";
            public PhysBoneBlock physBone = new PhysBoneBlock();
            public LimitsBlock limits = new LimitsBlock();
            public SoftformBlock softform = new SoftformBlock();
            public string notes = "";
        }

        public static string ToJson(PresetData d, string notes = null)
        {
            var file = new File
            {
                name = d.name,
                notes = notes ?? d.notes ?? "",
                physBone = new PhysBoneBlock
                {
                    pull = d.pull, momentum = d.momentum, stiffness = d.stiffness, gravity = d.gravity,
                    gravityFalloff = d.gravityFalloff, immobile = d.immobile,
                },
                limits = new LimitsBlock
                {
                    maxPitch = d.maxPitch, maxYaw = d.maxYaw, maxStretch = d.maxStretch, maxSquish = d.maxSquish, stretchMotion = d.stretchMotion,
                },
                softform = new SoftformBlock { splayFactor = d.splayFactor },
            };
            return JsonUtility.ToJson(file, true);
        }

        /// <summary>Parses a preset file. Values are clamped to the ranges the PhysBone accepts; a newer schema version is refused.</summary>
        public static bool TryParse(string json, out PresetData preset, out string error)
        {
            preset = null;
            error = null;
            File file;
            try
            {
                file = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<File>(json);
            }
            catch (Exception e)
            {
                error = "Not valid JSON: " + e.Message;
                return false;
            }
            if (file == null || file.physBone == null || file.limits == null)
            {
                error = "Not a Softform preset file.";
                return false;
            }
            if (file.schemaVersion < 1 || file.schemaVersion > SchemaVersion)
            {
                error = $"Unsupported schemaVersion {file.schemaVersion} (this version reads up to {SchemaVersion}).";
                return false;
            }

            var p = file.physBone;
            var l = file.limits;
            preset = new PresetData
            {
                name = string.IsNullOrWhiteSpace(file.name) ? "Imported" : file.name,
                notes = file.notes ?? "",
                pull = Mathf.Clamp01(p.pull),
                momentum = Mathf.Clamp01(p.momentum),
                stiffness = Mathf.Clamp01(p.stiffness),
                gravity = Mathf.Clamp(p.gravity, -1f, 1f),
                gravityFalloff = Mathf.Clamp01(p.gravityFalloff),
                immobile = Mathf.Clamp01(p.immobile),
                maxPitch = Mathf.Clamp(l.maxPitch, 0f, 180f),
                maxYaw = Mathf.Clamp(l.maxYaw, 0f, 180f),
                maxStretch = Mathf.Clamp(l.maxStretch, 0f, 5f),
                maxSquish = Mathf.Clamp(l.maxSquish, 0f, 1f),
                stretchMotion = Mathf.Clamp01(l.stretchMotion),
                splayFactor = Mathf.Clamp(file.softform != null ? file.softform.splayFactor : 1f, 0f, 3f),
            };
            return true;
        }
    }
}
