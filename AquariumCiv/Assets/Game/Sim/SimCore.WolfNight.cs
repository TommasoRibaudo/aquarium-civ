using AquariumCiv.Sim.Eco;

namespace AquariumCiv.Sim
{
    /// <summary>#441 (B21): the sim's side of the howl, the eyes, the knock and the white wolf: where the white wolf stands, and the cheat's
    /// replay. The rest of B21 is the view's (View/WolfNightView.cs, View/WolfView.cs) over <see cref="WolfNight"/>'s pure numbers.</summary>
    public partial class SimCore
    {
        /// <summary>B21.d: the highest ground at the wood's edge by the den, where the white wolf stands at dusk (box x, z). False without
        /// wolves or such a spot.</summary>
        public bool WhiteWolfSpot(out float x, out float z)
        {
            x = z = 0f;
            if (!WolvesPlaced) return false;
            var map = Settlement?.Map;
            return WolfNight.WhiteWolfSpot(State.eco.cover, map?.height, WolfGroundNow(), State.eco.wolfDen, out x, out z);
        }

        /// <summary>Debug ("White wolf now", #441): the white wolf howls now, even when it has been seen already (it comes once per box; the
        /// cheat forgets that). False without wolves.</summary>
        public bool DebugWhiteWolfAgain()
        {
            if (!WolvesPlaced) return false;
            State.eco.whiteWolfMonth = -1;
            return DebugWhiteWolfNow();
        }
    }
}
