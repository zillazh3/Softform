namespace Softform.Core
{
    /// <summary>
    /// The names one region module builds with: its parameter prefix, layer and controller. Breast keeps the names it always had
    /// (<c>BP/On</c>, layer "SF_Breast"), so avatars that use them are unaffected.
    /// </summary>
    internal sealed class RegionNames
    {
        /// <summary>Synced master toggle. It only exists when the avatar has more than one Softform module.</summary>
        internal const string MasterOn = "SF/On";

        internal readonly string prefix;
        internal readonly string layer;
        internal readonly string controller;
        /// <summary>Name prefix of the generated clips, states and objects ("SF_BP").</summary>
        internal readonly string obj;

        internal string One => prefix + "/One";
        internal string On => prefix + "/On";
        internal string TouchOthers => prefix + "/TouchOthers"; // 1 = other players' hands touch this region
        internal string TouchSelf => prefix + "/TouchSelf";     // 1 = the avatar's own hands touch this region
        internal string GrabOthers => prefix + "/GrabOthers";   // 1 = the chain set that others can grab is live
        internal string Ready => prefix + "/Ready";             // 0 right after load, 1 once the load protection timer is done

        RegionNames(string prefix, string layer, string controller)
        {
            this.prefix = prefix;
            this.layer = layer;
            this.controller = controller;
            obj = "SF_" + prefix;
        }

        internal static readonly RegionNames Breast = new RegionNames("BP", "SF_Breast", "Softform Breast");
        internal static readonly RegionNames Glutes = new RegionNames("GP", "SF_Glutes", "Softform Glutes");
    }
}
