// #926 (animation-specs B88.c, signed off by the owner 2026-12-08 with every ★): the town church's bell rope. At dawn the shrine-keeper's
// RingBell slot (5.6-5.9 h) plays ChurchBellScenes.BellRope in a town box whose church is the Norman or the tiered stave church (the village
// churches keep the hand bell: RingBell's DollStyle.Bell). The bell and the rope at rest are PiecesChurch's parts, drawn apart in play by
// DrawTradeParts (what 4) and left out while the beat plays; then the HouseUse's things carry the rope's end in the hands and swing the bell
// (DrawTrade). 1 dawn in 3, on dry spring and summer days, a kid of the keeper's house is woken to come along (hands over the ears) and goes
// back home after. Cheats: "Church: ring the bell rope now" and "... (kid along)" (SliceDebugPanel, beside the church rows). View-only: no save data.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        const int ThingChurchBell = ThingVillageBase + 604;
        /// <summary>B88.c: the RingBell slot's hours and the kid's share (★ Q5).</summary>
        public const float BellRopeFrom = 5.6f, BellRopeTo = 5.9f, BellKidShare = 1f / 3f;

        /// <summary>#926: the box's church rings by its rope (a town look): PeopleView draws no hand bell for RingBell then (the keeper stands at
        /// the church before and after the beat).</summary>
        public static bool BellByRope { get; private set; }
        long bellRopeDay = long.MinValue, bellNoonDay = long.MinValue; // #1009: the dawn ring and the lunch call's ring, once each a day
        /// <summary>The cheat's kid: null the dawn's roll, true / false forced.</summary>
        static bool? bellCheatKid;

        /// <summary>The shrine-keeper (the Priest role's holder) when drawn, and what the plan has them doing.</summary>
        int BellKeeper(IReadOnlyList<PersonActivity> acts, out ActivityKind doing, out PersonRef who)
        {
            doing = ActivityKind.Walk; who = PersonRef.None;
            var n = sim.HolderOf(RoleType.Priest);
            if (n == null || !n.alive || !At(n.id).HasValue) return Nobody;
            foreach (var a in acts)
                if (a.who.Key == n.id) { doing = a.kind; who = a.who; return n.id; }
            return Nobody;
        }

        bool BellRopeNow(out ChurchBellRope rope)
        {
            rope = default;
            if (!ChurchNow(out var church, out _, out var front)) return false;
            var look = ChurchLookNow();
            if (!ChurchBellRope.Has(look)) return false;
            rope = ChurchBellRope.Of(look, new Vector2(church.x, church.z), front, church.w, church.d);
            return true;
        }

        /// <summary>Each frame in a village or town (StepVillage, before its hour gate: the slot is before 6.5 h).</summary>
        void StepChurchBell(IReadOnlyList<PersonActivity> acts, float time)
        {
            BellByRope = sim?.Settlement != null && BellRopeNow(out _);
            if (!BellByRope || OnlyCheats || ThingBusy(ThingChurchBell)) return;
            float h = Hour;
            // #1009: the lunch call is the same ring a little before noon (the keeper's second RingBell slot); no kid along then
            var calls = planner.CallsOn(now.day);
            bool noon = calls.lunchCalled && h >= calls.lunch - LifePlanner.NoonRingHours && h < calls.lunch;
            if (noon ? bellNoonDay == now.day : bellRopeDay == now.day || h < BellRopeFrom || h >= BellRopeTo) return;
            int k = BellKeeper(acts, out var doing, out _);
            if (k == Nobody || doing != ActivityKind.RingBell || byKey.ContainsKey(k)) return;
            if (noon) bellNoonDay = now.day; else bellRopeDay = now.day;
            Tried(CampUse.ChurchBellRope, StartBellRope(acts, k, time, noon ? false : (bool?)null));
        }

        /// <summary>Is today a kid's dawn (★ Q5: 1 in 3, dry, spring or summer)?</summary>
        bool BellKidDay(int keeper)
        {
            var season = LifeClock.SeasonOf(now.day);
            var weather = planner.WeatherOn(now.day);
            bool wet = weather is Weather.KeeperRain or Weather.Storm or Weather.Snow;
            return !wet && season is Season.Spring or Season.Summer && BeatHash.U01((int)(now.day & 0x7fffffff), keeper, 9926) < BellKidShare;
        }

        /// <summary>A kid of the keeper's house (asleep at dawn: they are woken to come along) and where they start (their home's door when not
        /// drawn); <paramref name="force"/>: else the nearest kid.</summary>
        int BellKid(IReadOnlyList<PersonActivity> acts, int keeper, Vector2 near, bool force, out Vector2 from)
        {
            from = near;
            PersonRef kw = PersonRef.None;
            foreach (var a in acts) if (a.who.Key == keeper) { kw = a.who; break; }
            var home = kw.IsNone ? AquariumCiv.Life.Place.None : planner.HomeOf(kw);
            if (!home.IsNone)
                foreach (var a in acts)
                {
                    if (a.who.Key == keeper || !IsKid(a) || byKey.ContainsKey(a.who.Key) || HeldElsewhere(a) || a.hunt != HuntPhase.None || a.tent != TentPhase.None) continue;
                    if (!planner.HomeOf(a.who).Equals(home)) continue;
                    if (At(a.who.Key) is Vector2 p) from = p;
                    else if (planner.Positions.TryGetPosition(home, out float hx, out float hz)) from = new Vector2(hx, hz);
                    else continue;
                    return a.who.Key;
                }
            if (!force) return Nobody;
            int any = VKid(acts, near, true, new[] { keeper });
            if (any != Nobody) from = At(any).Value;
            return any;
        }

        /// <summary>B88.c: the keeper rings the bell by its rope; <paramref name="kidAlong"/> null: the dawn's roll.</summary>
        string StartBellRope(IReadOnlyList<PersonActivity> acts, int keeper, float time, bool? kidAlong)
        {
            if (!BellRopeNow(out var rope)) return $"the church is {ChurchLookNow()}: no rope (a town church: 'Church look: A town / C town')";
            if (!(At(keeper) is Vector2 at)) return "the keeper isn't shown";
            LabFace(rope.outward, 25f); // the rope hangs left of the door: the camera in front, a little to the right
            bool withKid = kidAlong ?? BellKidDay(keeper);
            int kid = Nobody; Vector2 kidAt = default;
            if (withKid) kid = BellKid(acts, keeper, rope.kidSpot, kidAlong == true, out kidAt);
            var after = rope.stand + rope.outward * 0.12f;
            var u = ChurchBellScenes.BellRope(keeper, at, rope, after, kid, kidAt, time, kid != Nobody ? kidAt : (Vector2?)null);
            AddHouse(u, ThingChurchBell);
            if (!scenes.Contains(u.scene)) return "refused (bedtime or a meal)";
            if (Hour < 9f) bellRopeDay = now.day; else bellNoonDay = now.day;
            return null;
        }

        string ForceBellRope()
        {
            var acts = pv.Activities; float time = clock;
            foreach (var s in new List<CampScene>(scenes))
                if (s.thing == ThingChurchBell) { foreach (int key in s.keys) byKey.Remove(key); scenes.Remove(s); }
            Index();
            if (!BellRopeNow(out var rope)) return $"the church is {(sim?.Settlement?.Church() == null ? "missing" : ChurchLookNow().ToString())}: no rope (a town box with a church; 'Church look: A town / C town')";
            int k = BellKeeper(acts, out _, out _);
            if (k == Nobody || byKey.ContainsKey(k)) k = VGrown(acts, rope.stand, true);
            if (k == Nobody) return "no shrine-keeper or grown-up to ring";
            bool? kid = bellCheatKid; bellCheatKid = null;
            return StartBellRope(acts, k, time, kid ?? false) ?? "ringing the bell rope" + (kid == true ? " (kid along)" : "");
        }

        /// <summary>The tests: the bell rope's state now (the parts drawn, the beat playing, the kid).</summary>
        public string BellRopeStatus()
        {
            if (!BellRopeNow(out var rope)) return "no rope";
            return $"{rope.look}: by rope {BellByRope}, playing {ThingBusy(ThingChurchBell)}, rang day {bellRopeDay}, at noon {bellNoonDay} (today {now.day})";
        }

        internal static void CheatBellKid(bool kid) => bellCheatKid = kid;

        /// <summary>#926 Editor phase: while the bell rope plays, the people not in it keep out of a circle on the door's wall line (the keeper's
        /// spot left of the door, the kid's right of it, the rope and the bell above), growing over 1.5 s so nobody is pushed in one frame
        /// (the #897 KeepUpgradeClear mechanism: the middle on the wall line, so KeepOut pushes away from the church, never into it).</summary>
        void KeepBellClear()
        {
            foreach (var s in scenes)
            {
                if (s.thing != ThingChurchBell || !BellRopeNow(out var rope)) continue;
                float grow = Mathf.Clamp01((clock - s.t0) / BellClearGrow);
                PeopleView.KeepClear.Add((new Solid(rope.door.x, rope.door.y, BellClearR * grow), new HashSet<int>(s.keys)));
            }
        }
        public const float BellClearR = 0.26f, BellClearGrow = 1.5f;

        // #926 Editor phase: the handover audit. Each village draw: the rest parts (the bell and the rope on the hook, PiecesChurch's parts)
        // and the beat's things (the rope in the hands: 1, the swinging bell: 2) must take turns: never both (a double), never neither (a gap).
        bool bellRestDrawn; int bellBeatParts;
        /// <summary>The town church piece's middle (box), where the chunk stands it: the beat's things are drawn on its ground.</summary>
        Vector2? bellBase;
        /// <summary>The tests: draws with the rest parts and the beat's things both drawn, with neither or half the beat's, and the beat's
        /// draws in all (since <see cref="BellHandoverReset"/>).</summary>
        public int BellDoubles { get; private set; }
        public int BellGaps { get; private set; }
        public int BellBeatDraws { get; private set; }
        public string BellHandoverLast { get; private set; } = "";
        public void BellHandoverReset() { BellDoubles = BellGaps = BellBeatDraws = 0; BellHandoverLast = ""; }
        void AuditBellHandover()
        {
            var box = LandBox;
            if (box == null || !box.TradePartsApart || !BellRopeNow(out _)) return;
            bool busy = ThingBusy(ThingChurchBell);
            if (bellBeatParts != 0) BellBeatDraws++;
            if (bellRestDrawn && bellBeatParts != 0) { BellDoubles++; BellHandoverLast = $"double at {clock:0.00} (busy {busy}, beat {bellBeatParts})"; }
            else if (!bellRestDrawn && bellBeatParts != 3) { BellGaps++; BellHandoverLast = $"gap at {clock:0.00} (busy {busy}, beat {bellBeatParts})"; }
        }

        /// <summary>The tests: the rope's end height (box space) and the bell's swing (deg) as last drawn, and when.</summary>
        public float BellRopeEndY { get; private set; }
        public float BellTiltNow { get; private set; }
        public float BellDrawnAt { get; private set; } = -1f;
        /// <summary>The tests: the rope's geometry in the box now (the door's face point and the way out), false without a rope.</summary>
        public bool BellRopeGeo(out ChurchBellRope rope) => BellRopeNow(out rope);
        /// <summary>The tests: the beat playing now, if any.</summary>
        public CampScene BellRopeScene { get { foreach (var s in scenes) if (s.thing == ThingChurchBell) return s; return null; } }
    }

    public static partial class CampCheats
    {
        /// <summary>#926 "Church: ring the bell rope now" (a town church; the village keeps the hand bell).</summary>
        public static string ChurchBellRopeNow() { CampLife.CheatBellKid(false); return Do(CampUse.ChurchBellRope); }
        /// <summary>#926 "Church: ring the bell rope (kid along)".</summary>
        public static string ChurchBellRopeKid() { CampLife.CheatBellKid(true); return Do(CampUse.ChurchBellRope); }
        /// <summary>#926: the bell rope's state (tests, the panel).</summary>
        public static string ChurchBellRopeStatus() => Camp == null ? "no PeopleView" : Camp.BellRopeStatus();
    }
}
