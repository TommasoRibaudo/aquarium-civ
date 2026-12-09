// #926 (B88.c): where the town churches' bell rope, its hook and the swinging bell are, in ChurchLooks' design space. Its own file so
// the offline HouseBench (PiecesChurch without the beats) compiles it; ChurchBellScenes builds the beat from it.
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>B88.c: the rope and the bell in the church design's own space (ChurchLooks: x right, y back with the front at −y, z up),
    /// before the lot's fit, and the pull's timing [est].</summary>
    public static class ChurchBellGeo
    {
        /// <summary>The Norman church (PiecesChurch.NormanChurch): the tower's front face (the door's), the round window over the door (its sill),
        /// the hook beside the door (left of it, the camera's side), the swinging bell (the front belfry pair's left one, ChurchLooks' bell).</summary>
        public const float NormanFace = -0.345f, NormanWindowZ = 0.375f, NormanHookU = -0.058f;
        /// <summary>The tiered stave church (PiecesChurch.TieredStaveChurch): the nave's front gable (its slit 0.35 up); at rest the rope lies over
        /// the aisle roof's eave and hangs to its hook on the door frame's left post (y: just out of the walkway's face).</summary>
        public const float StaveSlitY = -0.176f, StaveSlitZ = 0.35f, StaveHookY = -0.27f, StaveHookU = -0.055f;
        /// <summary>The rope's end at rest (on its hook), how far out of the tower's face it hangs.</summary>
        public const float HookH = 0.13f, RopeOut = 0.008f;
        /// <summary>The swinging bell's hanger (PiecesChurch's Bell centre): Norman the front belfry's left bell 0.613 up; the tiered church's is
        /// ChurchLooks' bell. #926 (★ Q3): it is drawn 1.4× its #923 size (Norman r 0.0095, tiered 0.011) so the swing reads.</summary>
        public const float NormanBellZ = 0.613f, BellScale = 1.4f, NormanBellR = 0.0095f * BellScale, StaveBellR = 0.011f * BellScale;

        /// <summary>The rope at rest in the design's space (x right, y back, z up): from where it hangs to its end on the hook (the stave church's
        /// bends over the aisle roof's eave).</summary>
        public static Vector3[] RestPath(ChurchLook look) => look == ChurchLook.CTown
            ? new[] { new Vector3(0f, StaveSlitY, StaveSlitZ), new Vector3(-0.03f, -0.228f, 0.25f), new Vector3(StaveHookU, StaveHookY, HookH) }
            : new[] { new Vector3(0f, NormanFace - RopeOut, NormanWindowZ), new Vector3(NormanHookU, NormanFace - RopeOut, HookH) };
        /// <summary>The hook (design space): Norman on the tower's face, the stave church on the door frame's left post.</summary>
        public static Vector3 Hook(ChurchLook look) => look == ChurchLook.CTown ? new Vector3(StaveHookU - 0.003f, StaveHookY + 0.008f, HookH + 0.004f) : new Vector3(NormanHookU, NormanFace - 0.004f, HookH + 0.004f);
        /// <summary>The swinging bell's hanger (design space) and its radius.</summary>
        public static Vector3 BellAt(ChurchLook look) { var s = ChurchLooks.SpecOf(look); return look == ChurchLook.CTown ? new Vector3(s.bellX, s.bellY, s.bellZ) : new Vector3(s.bellX, NormanFace, NormanBellZ); }
        public static float BellR(ChurchLook look) => look == ChurchLook.CTown ? StaveBellR : NormanBellR;
        /// <summary>Where the keeper stands to pull: left of the door (the hook's side), a little out from its face, side-on to the wall and
        /// facing along it toward the rope (the pull is seen in profile, the rope never behind the body); the kid's spot right of the door.</summary>
        public const float StandOut = 0.05f, StandU = -0.1f, KidOut = 0.1f, KidU = 0.14f;
        /// <summary>The tiered stave church: its walkway roof's eave reaches 0.025 past the door's face at 0.1 up (head height): the keeper stands
        /// clear of it.</summary>
        public const float StaveStandOut = 0.075f;
        /// <summary>★ Q2: four pulls; each: down (the bell swings out, the ring) and the rope's rise (arms up to a full stretch on tiptoe).</summary>
        public const int Pulls = 4;
        public const float PullDown = 0.4f, PullRise = 0.6f, Pull = PullDown + PullRise;
        /// <summary>★ Q3: the bell's swing (deg each way), its swing back on the rise and the settle after the last pull.</summary>
        public const float Swing = 40f, SwingBack = -32f;
        /// <summary>★ Q4: the last rise lifts the keeper this high off the ground (a little hang on the rope), over the last rise.</summary>
        public const float Lift = 0.022f;
    }
}
