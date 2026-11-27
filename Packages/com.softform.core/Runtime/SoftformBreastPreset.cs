using UnityEngine;

namespace Softform
{
    /// <summary>A saved breast preset: one set of PhysBone values reusable on any avatar. Not part of the avatar build.</summary>
    [CreateAssetMenu(fileName = "New Breast Preset", menuName = "Softform/Breast Preset")]
    public class SoftformBreastPreset : ScriptableObject
    {
        public PresetData data = PresetData.Natural();
    }
}
