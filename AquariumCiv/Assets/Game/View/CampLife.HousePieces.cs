// B86 (docs/design/animation-specs.md B86, approved by the owner 2026-12-04; all 8 AnimBench clips approved): CampLife's side of the house
// pieces people use. In a village or a town box it finds the pieces as the house looks draw them (Pieces.HouseSpotsOf: the tavern benches,
// the ale stake, the barrels, the mead hall's porch, the inn's gallery, a home's woodpile, the wattle hut's hurdle), decides which use
// starts (B86.1: life uses take free time, the chores borrow the people the plan already put there; at most one beat per piece; hours and
// weather as the spec's), and draws what the beats move about (the mugs, the bush, a log, the cloths, a barrel, the spigot, the trestle, a
// hurdle panel) and what the pieces keep between beats (the ale bush browning since brew day, the mugs left on a bench, the day's extra
// barrel, the cloths on the gallery rail, the wattle hut's veg patch with its hurdle sides and the leaning middle stake). The scenes are
// pure builders in View/Beats/HousePieceScenes.cs. Cheats: the "House pieces (B86)" block in SliceDebugPanel (CampCheats.HousePiece).
//
// The veg patch (owner 2026-12-04): a wattle hut's lot has no room beside the hut (#919 pulled the hurdle in to the lot's side), so the
// patch is drawn here, beside the lot on the hurdle's side, only where that ground is free (no other lot, no path, no field, no tree, no
// water, inside the box); else the hut keeps #894's hurdle line alone and the patch uses don't play there.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsHouseUse(CampUse u) => u >= CampUse.TavernBench && u <= CampUse.GalleryKids;
        const int ThingHouseBase = 80000;

        /// <summary>B86: a house piece as the director sees it: the lot's piece, its spots (lot-local), its front in the box.</summary>
        sealed class HouseSite
        {
            public PieceData p;
            public AquariumCiv.Sim.Settle.HouseSet set; public int look; public float w;
            public HouseSpots s;
            public HouseFront front;
            /// <summary>The wattle hut's veg patch (world): the hut side's back and front ends, outward from the hut, its width; width 0: none.</summary>
            public Vector2 patchBack, patchFront, patchOut;
            public float patchW;
            public int Id => Mathf.Abs(p.seed) % 997;
            public Vector2 W(Vector2 local) => LotPoint(p, local.x, local.y);
            public bool Tavern => p.kind == PieceKind.Tavern;
            public bool Patch => patchW > 0f;
            /// <summary>The street side's middle (where they lean, mend and hop), and the patch's middle.</summary>
            public Vector2 PatchStreetMid => patchFront + patchOut * (patchW * 0.5f);
            public Vector2 PatchMid => (patchBack + patchFront) * 0.5f + patchOut * (patchW * 0.5f);
            public HouseSeat Bench(int i)
            {
                var at = W(i == 0 ? s.bench0 : s.bench1);
                return new HouseSeat(at, front.Right, front.outward, i == 0 ? s.benchHalf0 : s.benchHalf1, s.benchTop);
            }
            public float X(Vector2 world) => Vector2.Dot(world - front.mid, front.Right);
            public float O(Vector2 world) => Vector2.Dot(world - front.mid, front.outward);
        }

        readonly Dictionary<PieceData, HouseSite> houseSites = new();
        BoxLayout houseSitesOf; int houseSitesCount = -1;
        readonly Dictionary<CampScene, (HouseUse use, HouseSite site)> houseUses = new();
        /// <summary>The beats that undo a piece's state (the cloths taken in, the trestle carried in).</summary>
        readonly HashSet<CampScene> houseReverse = new();

        // ---- what the pieces keep between beats (view only, not saved [est]; B86.1: only the bush's colour is "state", read from the day)
        /// <summary>Each tavern's last brew day played or forced (its seed → the day and the hour the fresh bush was tied on).</summary>
        readonly Dictionary<int, (long day, float hour)> bushHung = new();
        /// <summary>"Ale stake: brown bush": the season's end shown on every stake (until the next brew day).</summary>
        bool bushBrownForced;
        readonly Dictionary<int, List<Vector2>> mugsLeft = new();
        readonly Dictionary<int, long> extraBarrel = new();
        readonly Dictionary<int, long> clothsOut = new();
        readonly Dictionary<int, long> trestleOut = new();
        /// <summary>A wattle hut's middle stake leans (by its seed: the season it leant in); mended this season (the season index).</summary>
        readonly Dictionary<int, long> stakeLeans = new(), stakeMended = new();
        readonly Dictionary<(int site, CampUse use), long> houseOnce = new();
        /// <summary>The cheat's variant ("set" or "clear" the mugs, "out" or "in" the trestle...), read by <see cref="ForceHouse"/>.</summary>
        string houseVariant;

        static long SeasonIndex(long day) => (long)Mathf.Floor((day + 1) / 3f);

        // ================================================================== the sites
        List<HouseSite> sitesNow = new(); int sitesFrame = -1;
        List<HouseSite> HouseSites()
        {
            if (sitesFrame == Time.frameCount) return sitesNow;
            sitesFrame = Time.frameCount;
            var L = Layout;
            var r = sitesNow; r.Clear();
            if (L == null || sim == null) return r;
            if (houseSitesOf != L || houseSitesCount != L.pieces.Count) { houseSites.Clear(); houseSitesOf = L; houseSitesCount = L.pieces.Count; }
            foreach (var p in L.pieces)
            {
                if (p.kind != PieceKind.Tavern && p.kind != PieceKind.Home || p.era == Era.Camp || p.grow < 0.95f) continue;
                if (!houseSites.TryGetValue(p, out var site) || site != null && (site.set != p.houseSet || site.look != p.houseLook || site.w != p.w))
                {
                    site = null;
                    if (Pieces.HouseSpotsOf(p, out var s))
                    {
                        site = new HouseSite { p = p, s = s, set = p.houseSet, look = p.houseLook, w = p.w };
                        var outward = LotDir(p, 0f, -1f);
                        float midX = s.gallery ? s.galleryDoorX : 0f; // the inn's front is centred on the gallery (its door and rail spots)
                        site.front = new HouseFront(LotPoint(p, midX, s.frontZ), outward, s.doorX - midX);
                        if (s.hurdle) PlacePatch(site);
                    }
                    houseSites[p] = site;
                }
                if (site != null && Terrain.InBox(p.x, p.z, 0.3f)) r.Add(site);
            }
            return r;
        }

        /// <summary>The veg patch beside the wattle hut's hurdle line, outward from the hut: as wide as the free ground lets it (0.2, 0.16, 0.12 u),
        /// else none.</summary>
        void PlacePatch(HouseSite site)
        {
            var back = site.W(site.s.hurdleBack); var front = site.W(site.s.hurdleFront);
            var side = (back + front) * 0.5f - site.p.Pos; var fwd = LotDir(site.p, 0f, -1f); side -= fwd * Vector2.Dot(side, fwd);
            var outward = side.sqrMagnitude > 1e-6f ? side.normalized : LotDir(site.p, -1f, 0f); // away from the hut, on the hurdle's side (a look may be mirrored)
            foreach (float w in new[] { 0.2f, 0.16f, 0.12f })
            {
                bool ok = true;
                for (int i = 0; i <= 4 && ok; i++)
                    for (int j = 1; j <= 4 && ok; j++)
                    {
                        var q = Vector2.Lerp(back, front, i / 4f) + outward * (w * j / 4f);
                        ok = PatchGroundFree(q, site.p);
                    }
                if (!ok) continue;
                site.patchBack = back; site.patchFront = front; site.patchOut = outward; site.patchW = w;
                return;
            }
        }

        bool PatchGroundFree(Vector2 q, PieceData self)
        {
            if (!Terrain.InBox(q.x, q.y, 0.12f)) return false;
            var st = sim != null ? sim.Settlement : null;
            if (st != null)
            {
                foreach (var l in st.Lots)
                {
                    if (l.retired || Mathf.Abs(l.x - self.x) < 1e-3f && Mathf.Abs(l.z - self.z) < 1e-3f) continue;
                    float r = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
                    float lx = q.x - l.x, lz = q.y - l.z, u = lx * c - lz * s, v = lx * s + lz * c;
                    if (Mathf.Abs(u) < l.w * 0.5f + 0.02f && Mathf.Abs(v) < l.d * 0.5f + 0.02f) return false;
                }
                var map = st.Map;
                int cell = AquariumCiv.Sim.Settle.SiteMap.CellAt(q.x, q.y);
                if (map != null && cell >= 0 && (map.Water(cell) || (map.flags[cell] & (AquariumCiv.Sim.Settle.SiteMap.FLaid | AquariumCiv.Sim.Settle.SiteMap.FGreen | AquariumCiv.Sim.Settle.SiteMap.FRock)) != 0)) return false;
            }
            if (StreetDist(q) < 0.05f || InAnyField(q, 0.03f) || UnderTree(q, 0.02f)) return false;
            var L = Layout;
            if (L != null) foreach (var p in L.pieces) if (p != self && p.era != Era.Camp && p.kind != PieceKind.Home && p.kind != PieceKind.Tavern && (p.Pos - q).magnitude < Mathf.Max(p.w, p.d) * 0.5f + 0.02f) return false;
            return true;
        }

        HouseSite SiteOf(CampScene s) => houseUses.TryGetValue(s, out var u) ? u.site : null;

        int HThing(HouseSite site, int part) => ThingHouseBase + site.Id * 8 + part;
        const int PartBench = 0, PartStake = 1, PartBarrels = 2, PartPorch = 3, PartGallery = 4, PartPile = 5, PartPatch = 6;

        string StartH(HouseUse u, HouseSite site, int part, CampUse use)
        {
            if (u == null || u.scene == null) return "no scene";
            u.scene.kind = site.p.seed;
            houseUses[u.scene] = (u, site);
            Add(Thing(u.scene, HThing(site, part)));
            if (!scenes.Contains(u.scene)) { houseUses.Remove(u.scene); return "refused (bedtime or a meal)"; }
            doneToday.Add(use);
            houseOnce[(site.Id, use)] = now.day;
            return null;
        }

        bool OnceToday(HouseSite site, CampUse use) => houseOnce.TryGetValue((site.Id, use), out long d) && d == now.day;

        // ---- who
        /// <summary>Evening drinkers at this tavern (planned there, arrived, not in a scene), nearest the door first.</summary>
        List<int> DrinkersAt(IReadOnlyList<PersonActivity> acts, HouseSite site, int max, ICollection<int> not = null)
        {
            var cand = new List<(float, int)>();
            foreach (var a in acts)
            {
                if (a.kind != ActivityKind.Drink || a.place.kind != PlaceKind.Tavern || a.moving || byKey.ContainsKey(a.who.Key) || HeldElsewhere(a)) continue;
                if (not != null && not.Contains(a.who.Key)) continue;
                if (!(At(a.who.Key) is Vector2 p) || (p - site.front.Door()).magnitude > 0.9f) continue;
                cand.Add(((p - site.front.Door()).magnitude, a.who.Key));
            }
            cand.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            var r = new List<int>();
            for (int i = 0; i < cand.Count && r.Count < max; i++) r.Add(cand[i].Item2);
            return r;
        }

        /// <summary>The tavern's server (or the brewer) at its door now, else nobody.</summary>
        int ServerAt(IReadOnlyList<PersonActivity> acts, HouseSite site)
        {
            foreach (var a in acts)
                if ((a.kind == ActivityKind.Serve || a.kind == ActivityKind.SweepStep || a.kind == ActivityKind.RollBarrel) && a.place.kind == PlaceKind.Tavern && !a.moving && !byKey.ContainsKey(a.who.Key) && !HeldElsewhere(a)
                    && At(a.who.Key) is Vector2 p && (p - site.front.Door()).magnitude < 0.9f) return a.who.Key;
            return Nobody;
        }

        /// <summary>A grown-up for a chore at this piece: the one the plan put there (<paramref name="kinds"/>), else (a cheat, or a borrowed free
        /// grown-up) the nearest.</summary>
        int ChoreWho(IReadOnlyList<PersonActivity> acts, Vector2 near, bool force, ICollection<int> not, params ActivityKind[] kinds)
        {
            foreach (var a in acts)
            {
                if (byKey.ContainsKey(a.who.Key) || a.moving || HeldElsewhere(a) || not != null && not.Contains(a.who.Key)) continue;
                bool kind = false; foreach (var k in kinds) kind |= a.kind == k;
                if (kind && At(a.who.Key) is Vector2 p && (p - near).magnitude < 0.8f) return a.who.Key;
            }
            return VGrown(acts, near, force, not);
        }

        Vector2 Away(HouseSite site, float x, float o) => site.front.At(x, o);

        // ================================================================== each frame in a village or a town (from StepVillage)
        void KeepHouse(IReadOnlyList<PersonActivity> acts)
        {
            // the endings: what a beat leaves on its piece
            List<CampScene> ended = null;
            foreach (var kv in houseUses) if (!scenes.Contains(kv.Key) || clock - kv.Key.t0 >= kv.Key.Length) (ended ??= new List<CampScene>()).Add(kv.Key);
            if (ended != null)
                foreach (var sc in ended)
                {
                    var (u, site) = houseUses[sc];
                    houseUses.Remove(sc);
                    bool reverse = houseReverse.Remove(sc);
                    if (site == null) continue;
                    int key = site.p.seed;
                    switch (sc.use)
                    {
                        case CampUse.TavernMugs:
                        case CampUse.TavernBench:
                        {
                            var left = new List<Vector2>();
                            foreach (var th in u.things)
                                if (th.kind == HouseThingKind.Mug && th.path.Count > 0 && th.path[^1].grip == HouseGrip.Ground) left.Add(new Vector2(th.path[^1].at.x, th.path[^1].at.z));
                            mugsLeft[key] = left;
                            if (sc.use == CampUse.TavernMugs && !reverse && pendingClear == site && left.Count > 0) clearNext = site; // B86.10: "set, then clear"
                            break;
                        }
                        case CampUse.BarrelIn: extraBarrel[key] = now.day; break;
                        case CampUse.BarrelOut: extraBarrel.Remove(key); break;
                        case CampUse.GalleryAir: if (!houseReverse.Contains(sc)) clothsOut[key] = now.day; else clothsOut.Remove(key); break;
                        case CampUse.TavernTrestle: if (!houseReverse.Contains(sc)) trestleOut[key] = now.day; else trestleOut.Remove(key); break;
                        case CampUse.HurdleMend: stakeLeans.Remove(key); stakeMended[key] = SeasonIndex(now.day); break;
                        case CampUse.BrewDay: bushHung[key] = (now.day, Hour); bushBrownForced = false; break;
                    }
                }
            if (clearNext != null)
            {
                var site = clearNext; clearNext = null; pendingClear = null;
                bool was = forcing; forcing = true;
                try { TryMugs(acts, clock, site, true, true); } finally { forcing = was; }
            }
            // the day's leftovers go in at night
            if (Hour < 6.5f || Hour >= 22.5f) { extraBarrel.Clear(); mugsLeft.Clear(); clothsOut.Clear(); trestleOut.Clear(); }
            foreach (var kv in new List<KeyValuePair<int, long>>(clothsOut)) if (kv.Value != now.day || Hour >= 13.5f) clothsOut.Remove(kv.Key);
            foreach (var kv in new List<KeyValuePair<int, long>>(extraBarrel)) if (kv.Value != now.day) extraBarrel.Remove(kv.Key);
            // the gallery's floor height (the poses lift a gallery doll by it)
            foreach (var site in HouseSites()) if (site.s.gallery) { HousePieceScenes.GalleryLift = site.s.galleryFloor; break; }
        }

        /// <summary>Starts a house-piece use when one is due (true: started). B86.9's cadence, B86.1's hours and weather.</summary>
        bool TryHouse(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            var sites = HouseSites();
            if (sites.Count == 0) return false;
            var season = LifeClock.SeasonOf(now.day);
            var weather = planner.WeatherOn(now.day);
            bool wet = weather is Weather.KeeperRain or Weather.Storm or Weather.Snow;
            bool winter = season == Season.Winter;
            bool town = sim.State.era == Era.Town;
            float R(HouseSite site, int salt) => BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8690 + salt);
            bool Ready(HouseSite site, int part, CampUse use) => !ThingBusy(HThing(site, part)) && LifeOk(use) && !(triedAt.TryGetValue(use, out float tr) && clock - tr < 3f && clock >= tr);
            bool Mark(CampUse use) { triedAt[use] = clock; return true; }
            foreach (var site in sites)
            {
                var k = site.s.kind;
                if (site.Tavern)
                {
                    // c.1-c.2 + d.3: brew day at a village tavern with a stake, 17.2 h, once
                    if (!town && site.s.stake && BrewDays.IsBrewDay(now.day) && !wet && h >= 17.2f && h < 18.2f && !BushHungToday(site) && Ready(site, PartStake, CampUse.BrewDay) && Mark(CampUse.BrewDay)
                        && Tried(CampUse.BrewDay, TryBrewDay(acts, time, site, false))) return true;
                    // a.3: the server sets out the mugs at 18.0-18.3 (often); a.4: clears them at 21.5-22
                    if (site.s.benches > 0 && h >= 18f && h < 18.4f && !OnceToday(site, CampUse.TavernMugs) && R(site, 1) < Often && Ready(site, PartBench, CampUse.TavernMugs) && Mark(CampUse.TavernMugs)
                        && Tried(CampUse.TavernMugs, TryMugs(acts, time, site, false, false))) return true;
                    if (site.s.benches > 0 && h >= 21.4f && h < 22.2f && mugsLeft.TryGetValue(site.p.seed, out var ml) && ml.Count > 0 && Ready(site, PartBench, CampUse.TavernMugs) && Mark(CampUse.TavernMugs)
                        && Tried(CampUse.TavernMugs, TryMugs(acts, time, site, false, true))) return true;
                    // a.5: the trestle out on a warm dry summer evening (1 in 3), in at closing
                    if (k == HouseSpotKind.HallA && season == Season.Summer && !wet && h >= 17.5f && h < 18f && !trestleOut.ContainsKey(site.p.seed) && !OnceToday(site, CampUse.TavernTrestle) && R(site, 2) < Sometimes
                        && Ready(site, PartBench, CampUse.TavernTrestle) && Mark(CampUse.TavernTrestle) && Tried(CampUse.TavernTrestle, TryTrestle(acts, time, site, false, true))) return true;
                    if (trestleOut.ContainsKey(site.p.seed) && h >= 21.4f && Ready(site, PartBench, CampUse.TavernTrestle) && Mark(CampUse.TavernTrestle)
                        && Tried(CampUse.TavernTrestle, TryTrestle(acts, time, site, false, false))) return true;
                    // a.1-a.2: drinkers fill the bench (every evening with drinkers), 17-20.5, dry
                    if (site.s.benches > 0 && h >= 17f && h < 20.5f && !wet && Ready(site, PartBench, CampUse.TavernBench) && Mark(CampUse.TavernBench)
                        && Tried(CampUse.TavernBench, TryBench(acts, time, site, false))) return true;
                    // d.4: a drinker perches on a barrel when the bench is full (1 evening in 3), dry, not winter
                    if (site.s.barrels > 0 && h >= 17.5f && h < 20.5f && !wet && !winter && ThingBusy(HThing(site, PartBench)) && !OnceToday(site, CampUse.BarrelPerch) && R(site, 3) < Sometimes
                        && Ready(site, PartBarrels, CampUse.BarrelPerch) && Mark(CampUse.BarrelPerch) && Tried(CampUse.BarrelPerch, TryPerch(acts, time, site, false))) return true;
                    // b.2: a drinker leans on a porch post (often); b.4: kids on the step (sometimes, early evening)
                    if (site.s.porch && h >= 17f && h < 20.5f && !wet && Ready(site, PartPorch, CampUse.PorchLean) && R(site, 4) < Often && Mark(CampUse.PorchLean)
                        && Tried(CampUse.PorchLean, TryPorchLean(acts, time, site, false))) return true;
                    if (site.s.porch && h >= 17f && h < 18.5f && !wet && !OnceToday(site, CampUse.PorchKids) && R(site, 5) < Sometimes && Ready(site, PartPorch, CampUse.PorchKids) && Mark(CampUse.PorchKids)
                        && Tried(CampUse.PorchKids, TryPorchKids(acts, time, site, false))) return true;
                    // b.3: rain: whoever is outside shelters under the porch (once a wet day)
                    if (site.s.porch && wet && h >= 8f && h < 18f && !OnceToday(site, CampUse.PorchShelter) && Ready(site, PartPorch, CampUse.PorchShelter) && Mark(CampUse.PorchShelter)
                        && Tried(CampUse.PorchShelter, TryPorchShelter(acts, time, site, false))) return true;
                    // b.1: the morning sweep under the porch (most mornings)
                    if (site.s.porch && h >= 7.5f && h < 10f && !OnceToday(site, CampUse.PorchSweep) && R(site, 6) < Often && Ready(site, PartPorch, CampUse.PorchSweep) && Mark(CampUse.PorchSweep)
                        && Tried(CampUse.PorchSweep, TryPorchSweep(acts, time, site, false))) return true;
                    // d.2: the day's extra barrel rolled in at the door in the morning; d.1: a full one rolled in by day (the brewer's days)
                    if (site.s.barrels > 0 && h >= 8f && h < 10.5f && extraBarrel.ContainsKey(site.p.seed) && Ready(site, PartBarrels, CampUse.BarrelOut) && Mark(CampUse.BarrelOut)
                        && Tried(CampUse.BarrelOut, TryBarrelOut(acts, time, site, false))) return true;
                    if (site.s.barrels > 0 && h >= 10f && h < 15f && !extraBarrel.ContainsKey(site.p.seed) && !OnceToday(site, CampUse.BarrelIn) && R(site, 7) < Often && Ready(site, PartBarrels, CampUse.BarrelIn) && Mark(CampUse.BarrelIn)
                        && Tried(CampUse.BarrelIn, TryBarrelIn(acts, time, site, false))) return true;
                    // d.5: kids hide behind the barrels; c.3: kids jump for the bush (sometimes, once a view day each)
                    if (site.s.barrels > 0 && h >= 9f && h < 17f && !wet && !OnceToday(site, CampUse.BarrelHide) && R(site, 8) < Sometimes && Ready(site, PartBarrels, CampUse.BarrelHide) && Mark(CampUse.BarrelHide)
                        && Tried(CampUse.BarrelHide, TryBarrelHide(acts, time, site, false))) return true;
                    if (site.s.stake && h >= 9f && h < 18.5f && !wet && !OnceToday(site, CampUse.BushJump) && R(site, 9) < Sometimes && Ready(site, PartStake, CampUse.BushJump) && Mark(CampUse.BushJump)
                        && Tried(CampUse.BushJump, TryBushJump(acts, time, site, false))) return true;
                    // g.1: the blankets aired (1 morning in 2, dry), taken in at noon; g.2-g.3: the first two drinkers up on the gallery; g.4: kids wave down
                    if (site.s.gallery && h >= 9f && h < 11f && !wet && !OnceToday(site, CampUse.GalleryAir) && R(site, 10) < 0.5f && Ready(site, PartGallery, CampUse.GalleryAir) && Mark(CampUse.GalleryAir)
                        && Tried(CampUse.GalleryAir, TryGalleryAir(acts, time, site, false, false))) return true;
                    if (site.s.gallery && h >= 12f && h < 13.4f && clothsOut.ContainsKey(site.p.seed) && Ready(site, PartGallery, CampUse.GalleryAir) && Mark(CampUse.GalleryAir)
                        && Tried(CampUse.GalleryAir, TryGalleryAir(acts, time, site, false, true))) return true;
                    if (site.s.gallery && h >= 17f && h < 19.5f && !wet && !winter && R(site, 11) < Often && Ready(site, PartGallery, CampUse.GalleryLean) && Mark(CampUse.GalleryLean)
                        && Tried(CampUse.GalleryLean, TryGallery(acts, time, site, false))) return true;
                    continue;
                }
                // ---- homes: the woodpile (e.*) and the wattle hut's hurdle round the veg patch (f.*)
                if (site.s.pile)
                {
                    // e.1: an armful fetched at the evening chore (every winter evening and cold or wet days often, else sometimes)
                    float fetch = winter || wet ? Often : Sometimes;
                    if (h >= 17.5f && h < 18.2f && !OnceToday(site, CampUse.WoodFetch) && R(site, 20) < fetch && Ready(site, PartPile, CampUse.WoodFetch) && Mark(CampUse.WoodFetch)
                        && Tried(CampUse.WoodFetch, TryWoodFetch(acts, time, site, false))) return true;
                    // e.2: the chopper stacks the split logs after ChopKindling (often)
                    if (h >= 7f && h < 17f && Ready(site, PartPile, CampUse.WoodStackHome) && ChopperAt(acts, site) != Nobody && !OnceToday(site, CampUse.WoodStackHome) && R(site, 21) < Often && Mark(CampUse.WoodStackHome)
                        && Tried(CampUse.WoodStackHome, TryWoodStack(acts, time, site, false))) return true;
                    // e.3: sit on it at the evening sit-out (sometimes, dry, open piles); e.4: kids climb it (sometimes, dry, by day, open piles)
                    if (site.s.pileOpen && !wet && h >= 17f && h < 18.2f && !OnceToday(site, CampUse.WoodSit) && R(site, 22) < Sometimes && Ready(site, PartPile, CampUse.WoodSit) && Mark(CampUse.WoodSit)
                        && Tried(CampUse.WoodSit, TryPileSit(acts, time, site, false))) return true;
                    if (site.s.pileOpen && !wet && h >= 9f && h < 16.5f && !OnceToday(site, CampUse.WoodClimb) && R(site, 23) < Sometimes && Ready(site, PartPile, CampUse.WoodClimb) && Mark(CampUse.WoodClimb)
                        && Tried(CampUse.WoodClimb, TryPileClimb(acts, time, site, false))) return true;
                }
                if (site.Patch && !wet && h >= 8f && h < 17.5f)
                {
                    // f.1: the leaning stake mended (sometimes, by day); f.2: a new panel (spring, rare); f.3: a chat over it (often); f.4: kids hop in (sometimes)
                    if (StakeLeans(site) && h < 12f && R(site, 30) < Sometimes && Ready(site, PartPatch, CampUse.HurdleMend) && Mark(CampUse.HurdleMend) && Tried(CampUse.HurdleMend, TryHurdleMend(acts, time, site, false))) return true;
                    if (season == Season.Spring && !OnceToday(site, CampUse.HurdlePanel) && R(site, 31) < Rare * 0.5f && Ready(site, PartPatch, CampUse.HurdlePanel) && Mark(CampUse.HurdlePanel) && Tried(CampUse.HurdlePanel, TryHurdlePanel(acts, time, site, false))) return true;
                    if (!OnceToday(site, CampUse.HurdleChat) && R(site, 32) < Often && Ready(site, PartPatch, CampUse.HurdleChat) && Mark(CampUse.HurdleChat) && Tried(CampUse.HurdleChat, TryHurdleChat(acts, time, site, false))) return true;
                    if (h >= 9f && h < 16.5f && !OnceToday(site, CampUse.HurdleClimb) && R(site, 33) < Sometimes && Ready(site, PartPatch, CampUse.HurdleClimb) && Mark(CampUse.HurdleClimb) && Tried(CampUse.HurdleClimb, TryHurdleClimb(acts, time, site, false))) return true;
                }
            }
            return false;
        }

        bool BushHungToday(HouseSite site) => bushHung.TryGetValue(site.p.seed, out var b) && b.day == now.day;

        /// <summary>f.1: about one hut in three has its middle stake leaning each season [est] until it is mended (the cheat leans it).</summary>
        bool StakeLeans(HouseSite site)
        {
            if (!site.Patch) return false;
            if (stakeLeans.ContainsKey(site.p.seed)) return true;
            long season = SeasonIndex(now.day);
            if (stakeMended.TryGetValue(site.p.seed, out long m) && m == season) return false;
            return BeatHash.U01((int)(season & 0x7fffffff), site.Id, 8697) < 0.34f;
        }

        int ChopperAt(IReadOnlyList<PersonActivity> acts, HouseSite site)
        {
            var end = site.W(site.s.pileEnd);
            foreach (var a in acts)
                if ((a.kind == ActivityKind.ChopKindling || a.kind == ActivityKind.StackWood) && a.place.kind == PlaceKind.Home && !a.moving && !byKey.ContainsKey(a.who.Key) && At(a.who.Key) is Vector2 p && (p - end).magnitude < 0.35f) return a.who.Key;
            return Nobody;
        }

        /// <summary>B86.e: a house look with a woodpile: the Block spot (ChopKindling, StackWood) moves to the pile's open end, facing it (PeopleView asks).</summary>
        public bool HomeBlockAt(float lotX, float lotZ, out Vector2 at, out Vector2 face)
        {
            at = face = default;
            foreach (var site in HouseSites())
            {
                if (site.Tavern || !site.s.pile || Mathf.Abs(site.p.x - lotX) > 1e-3f || Mathf.Abs(site.p.z - lotZ) > 1e-3f) continue;
                var end = site.W(site.s.pileEnd); var along = LotDir(site.p, site.s.pileAlong.x, site.s.pileAlong.y);
                at = end + along * 0.06f; face = end;
                return true;
            }
            return false;
        }

        // ================================================================== starting each use (null = started, else why not)
        string TryBench(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            int bi = site.s.benches > 1 ? (int)(BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8701) * 2f) % 2 : 0;
            var bench = site.Bench(bi);
            int seats = site.s.kind == HouseSpotKind.MeadC ? 1 : 2; // B86.a: one grown-up per mead hall bench
            var who = DrinkersAt(acts, site, seats);
            if (force && who.Count < seats) foreach (int g in VPick(acts, bench.at, a => IsGrown(a), seats - who.Count, true, who)) who.Add(g);
            if (who.Count == 0) return "no drinkers at the tavern";
            int kid = Nobody; Vector2 kidAt = default;
            if (who.Count == 2 && (force && houseVariant == "kid" || !force && BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8702) < Sometimes && Hour < 18.5f))
            {
                kid = VKid(acts, bench.at, force);
                if (kid != Nobody) kidAt = At(kid).Value;
            }
            if (force && houseVariant == "kid" && kid == Nobody) return "a kid needed ('Two kids join the camp' first)";
            List<Vector2> mugs = mugsLeft.TryGetValue(site.p.seed, out var ml) && ml.Count >= who.Count ? ml : null;
            float sitFor = force ? 14f : BeatHash.Range(25f, 45f, (int)(now.day & 0x7fffffff), site.Id, 8703);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            var u = HousePieceScenes.BenchDrink(who, AtAll(who), bench, site.front, sitFor, time, mugs, kid, kidAt);
            if (mugs != null) mugsLeft.Remove(site.p.seed);
            return StartH(u, site, PartBench, CampUse.TavernBench);
        }

        string TryMugs(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force, bool clear)
        {
            if (site.s.benches == 0) return "this tavern has no bench";
            var bench = site.Bench(0);
            int server = ServerAt(acts, site);
            if (server == Nobody) server = ChoreWho(acts, site.front.Door(), force, null);
            if (server == Nobody) return "no server";
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            HouseUse u;
            if (clear)
            {
                if (!mugsLeft.TryGetValue(site.p.seed, out var ml) || ml.Count == 0) { if (!force) return "no mugs left on the bench"; ml = new List<Vector2>(HousePieceScenes.MugSpots(bench)); }
                u = HousePieceScenes.ClearMugs(server, ml, bench, site.front, time);
                mugsLeft.Remove(site.p.seed);
            }
            else u = HousePieceScenes.SetOutMugs(server, bench, site.front, time);
            return StartH(u, site, PartBench, CampUse.TavernMugs);
        }

        string TryTrestle(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force, bool carryOut)
        {
            if (site.s.kind != HouseSpotKind.HallA && !force) return "only the set A village hall carries its trestle out";
            if (site.s.benches == 0) return "this tavern has no bench";
            var bench = site.Bench(0);
            var table = bench.Before(0f, 0.12f);
            if (carryOut && StreetDist(table) < 0.04f) return "the front is a path tonight (B86.a.5: no table on a path)";
            int server = ServerAt(acts, site);
            if (server == Nobody) server = ChoreWho(acts, site.front.Door(), force, null);
            if (server == Nobody) return "no server";
            var helpers = DrinkersAt(acts, site, 1, new[] { server });
            int helper = helpers.Count > 0 ? helpers[0] : VGrown(acts, site.front.Door(), force, new[] { server });
            if (helper == Nobody) return "no drinker to help carry";
            var u = HousePieceScenes.Trestle(server, helper, At(helper).Value, bench, site.front, carryOut, time);
            if (!carryOut) houseReverse.Add(u.scene);
            return StartH(u, site, PartBench, CampUse.TavernTrestle);
        }

        string TryPorchSweep(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.porch) return "not the mead hall (set C village tavern)";
            int who = ChoreWho(acts, site.front.Door(), force, null, ActivityKind.SweepStep, ActivityKind.Serve);
            if (who == Nobody) return "no one to sweep";
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.PorchSweep(who, site.front, time), site, PartPorch, CampUse.PorchSweep);
        }

        string TryPorchLean(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.porch) return "not the mead hall (set C village tavern)";
            var d = DrinkersAt(acts, site, 2);
            if (force && d.Count < 2) foreach (int g in VPick(acts, site.front.Door(), a => IsGrown(a), 2 - d.Count, true, d)) d.Add(g);
            if (d.Count == 0) return "no drinkers at the mead hall";
            int side = BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8711) < 0.5f ? -1 : 1;
            var bench = site.Bench(side < 0 ? 0 : 1);
            int sitter = d.Count > 1 ? d[1] : Nobody;
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.PorchLean(d[0], At(d[0]).Value, sitter, sitter != Nobody ? At(sitter).Value : default, bench, site.front, side, time), site, PartPorch, CampUse.PorchLean);
        }

        string TryPorchShelter(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.porch) return "not the mead hall (set C village tavern)";
            var who = VPick(acts, site.front.Door(), a => true, 3, force);
            if (who.Count == 0) return "nobody outside within reach";
            // owner 2026-12-07 round 2: only a kid fits under the porch roof (the middle spot); the cheat brings one in if the three are grown-ups
            var kidKeys = new HashSet<int>();
            foreach (var a in acts) if (IsKid(a)) kidKeys.Add(a.who.Key);
            if (force && who.Count == 3 && !who.Exists(kidKeys.Contains))
            {
                var k = VKids(acts, site.front.Door(), 1, true, who.GetRange(0, 2));
                if (k.Count > 0) who[2] = k[0];
            }
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.PorchShelter(who, AtAll(who), site.front, force ? 5f : 9f, time, who.ConvertAll(kidKeys.Contains)), site, PartPorch, CampUse.PorchShelter);
        }

        string TryPorchKids(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.porch) return "not the mead hall (set C village tavern)";
            var kids = VKids(acts, site.front.Door(), 2, force);
            if (kids.Count == 0) return "no kid free ('Two kids join the camp' first)";
            var d = DrinkersAt(acts, site, 1);
            int passer = d.Count > 0 ? d[0] : VGrown(acts, site.front.Door(), force, kids);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.PorchKids(kids, AtAll(kids), passer, passer != Nobody ? At(passer).Value : default, site.front, force ? 7f : 12f, time), site, PartPorch, CampUse.PorchKids);
        }

        string TryBrewDay(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.stake) return "no ale stake here (the village hall in set A, the mead hall in set C)";
            int keeper = ServerAt(acts, site);
            if (keeper == Nobody) keeper = ChoreWho(acts, site.front.Door(), force, null);
            if (keeper == Nobody) return "no innkeeper";
            var bush = site.W(site.s.bush);
            var passers = VPick(acts, bush, a => IsGrown(a), 3, force, new[] { keeper });
            var from = AtAll(passers); var to = new List<Vector2>();
            for (int i = 0; i < passers.Count; i++) to.Add(site.front.Door(0.2f + 0.04f * (i % 2)) + site.front.Right * ((i - 1) * 0.1f));
            var tapAt = site.front.At(site.front.doorX + site.s.doorHalf + 0.03f, 0.04f);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            var u = HousePieceScenes.BrewDay(keeper, site.front, bush, site.s.bushLow, tapAt, passers, from, to, time);
            return StartH(u, site, PartStake, CampUse.BrewDay);
        }

        string TryBushJump(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.stake) return "no ale stake here (the village hall in set A, the mead hall in set C)";
            var bush = site.W(site.s.bush);
            var kids = VKids(acts, bush, 2, force);
            if (kids.Count == 0) return "no kid free ('Two kids join the camp' first)";
            int kidB = kids.Count > 1 ? kids[1] : Nobody;
            int helper = kidB != Nobody ? VGrown(acts, bush, force, kids) : Nobody;
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            var u = HousePieceScenes.BushJump(kids[0], At(kids[0]).Value, kidB, kidB != Nobody ? At(kidB).Value : default, helper, helper != Nobody ? At(helper).Value : default, bush, site.s.bushLow, site.front, time);
            return StartH(u, site, PartStake, CampUse.BushJump);
        }

        /// <summary>d.1's spot: the day's extra barrel stands beside the stack, toward the door.</summary>
        Vector2 ExtraSpot(HouseSite site)
        {
            var stack = site.W(site.s.stack);
            float x = site.X(stack) - (site.s.stacked ? 0.075f : 0.065f), o = site.O(stack) + 0.012f;
            return site.front.At(x, o);
        }

        string TryBarrelIn(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (site.s.barrels == 0) return "no barrels at this tavern";
            var spot = ExtraSpot(site);
            int who = ChoreWho(acts, spot, force, null, ActivityKind.RollBarrel);
            if (who == Nobody) return "no brewer";
            var from = site.front.At(site.X(spot) + 0.5f, 0.35f);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.BarrelRollIn(who, from, spot, site.front, time), site, PartBarrels, CampUse.BarrelIn);
        }

        string TryBarrelOut(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (site.s.barrels == 0) return "no barrels at this tavern";
            if (!extraBarrel.ContainsKey(site.p.seed) && !force) return "no extra barrel out";
            int who = ServerAt(acts, site);
            if (who == Nobody) who = ChoreWho(acts, site.front.Door(), force, null);
            if (who == Nobody) return "no innkeeper";
            extraBarrel.Remove(site.p.seed);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.BarrelToDoor(who, ExtraSpot(site), site.front, time), site, PartBarrels, CampUse.BarrelOut);
        }

        string TryPerch(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (site.s.barrels == 0) return "no barrels at this tavern";
            var d = DrinkersAt(acts, site, 1);
            int who = d.Count > 0 ? d[0] : force ? VGrown(acts, site.front.Door(), true) : Nobody;
            if (who == Nobody) return "no drinker";
            var barrel = site.W(site.s.perch);
            Vector2 mugAt; float mugH;
            if (site.s.stacked) { mugAt = site.W(site.s.stack); mugH = site.s.barrelTop * 2f; }
            else { var b = site.Bench(1); mugAt = b.Seat(b.halfLong - 0.015f); mugH = site.s.benchTop; }
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.BarrelPerch(who, At(who).Value, barrel, mugAt, mugH, site.front, force ? 9f : 20f, time), site, PartBarrels, CampUse.BarrelPerch);
        }

        string TryBarrelHide(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (site.s.barrels == 0) return "no barrels at this tavern";
            var cover = site.W(site.s.hide);
            var kids = VKids(acts, cover, 2, force);
            if (kids.Count < 2) return "two kids needed ('Two kids join the camp' first)";
            var countAt = site.front.At(site.X(cover) - 0.45f, 0.35f);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            return StartH(HousePieceScenes.BarrelHide(kids[0], At(kids[0]).Value, kids[1], At(kids[1]).Value, cover, countAt, site.front, time), site, PartBarrels, CampUse.BarrelHide);
        }

        string TryGallery(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.gallery) return "not the board inn (set C town tavern)";
            var d = DrinkersAt(acts, site, 2);
            if (force && d.Count < 2) foreach (int g in VPick(acts, site.front.Door(), a => IsGrown(a), 2 - d.Count, true, d)) d.Add(g);
            if (d.Count == 0) return "no drinkers at the inn";
            int friend = force ? (houseVariant == "friend" ? VGrown(acts, site.front.Door(), true, d) : Nobody) : BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8721) < Sometimes ? VGrown(acts, site.front.Door(), false, d) : Nobody;
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            var u = HousePieceScenes.GalleryEvening(d, AtAll(d), friend, friend != Nobody ? At(friend).Value : default, site.front, force ? 16f : 40f, time);
            return StartH(u, site, PartGallery, CampUse.GalleryLean);
        }

        string TryGalleryAir(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force, bool takeIn)
        {
            if (!site.s.gallery) return "not the board inn (set C town tavern)";
            int who = ServerAt(acts, site);
            if (who == Nobody) who = ChoreWho(acts, site.front.Door(), force, null);
            if (who == Nobody) return "no innkeeper";
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            var u = takeIn ? HousePieceScenes.ClothsIn(who, At(who).Value, site.front, time) : HousePieceScenes.GalleryAir(who, At(who).Value, site.front, time);
            if (takeIn) houseReverse.Add(u.scene);
            if (takeIn) clothsOut.Remove(site.p.seed);
            return StartH(u, site, PartGallery, CampUse.GalleryAir);
        }

        string TryGalleryKids(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.gallery) return "not the board inn (set C town tavern)";
            var kids = VKids(acts, site.front.Door(), 2, force);
            if (kids.Count == 0) return "no kid free ('Two kids join the camp' first)";
            int parent = VGrown(acts, site.front.Door(), force, kids);
            if (LabYaw.HasValue) LabCamYaw = YawFor(site.front.outward);
            var u = HousePieceScenes.GalleryKids(kids, AtAll(kids), parent, 1, site.front, time);
            return StartH(u, site, PartGallery, CampUse.GalleryKids);
        }

        // ---- the woodpile
        /// <summary>AnimLab: the camera on the woodpile's side of the house, a little to the front (the look may be mirrored).</summary>
        Vector2 PileCam(HouseSite site) { var side = site.W(site.s.pileMid) - site.front.mid; side -= site.front.outward * Vector2.Dot(side, site.front.outward); return (side.normalized * 0.9f + site.front.outward * 0.6f).normalized; }

        Vector2 PileInto(HouseSite site) => -LotDir(site.p, site.s.pileAlong.x, site.s.pileAlong.y);

        int HouseholdAt(IReadOnlyList<PersonActivity> acts, HouseSite site, bool kid, bool force, ICollection<int> not = null)
        {
            var door = site.front.Door(0.1f);
            foreach (var a in acts)
            {
                if (a.place.kind != PlaceKind.Home || a.moving || byKey.ContainsKey(a.who.Key) || HeldElsewhere(a) || not != null && not.Contains(a.who.Key)) continue;
                if (kid ? !IsKid(a) : !IsGrown(a)) continue;
                if (!force && !VFree(a) && !(a.kind is ActivityKind.SitOut or ActivityKind.ChopKindling or ActivityKind.StackWood or ActivityKind.Chat)) continue;
                if (At(a.who.Key) is Vector2 p && (p - door).magnitude < 0.5f) return a.who.Key;
            }
            return kid ? VKid(acts, door, force, not) : VGrown(acts, door, force, not);
        }

        string TryWoodFetch(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.pile) return "this home has no woodpile";
            int who = HouseholdAt(acts, site, false, force);
            if (who == Nobody) return "nobody at home";
            if (LabYaw.HasValue) LabCamYaw = YawFor(PileCam(site));
            return StartH(HousePieceScenes.WoodFetch(who, At(who).Value, site.W(site.s.pileEnd), PileInto(site), site.front, time), site, PartPile, CampUse.WoodFetch);
        }

        string TryWoodStack(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.pile) return "this home has no woodpile";
            int who = ChopperAt(acts, site);
            if (who == Nobody) who = HouseholdAt(acts, site, false, force);
            if (who == Nobody) return "no chopper";
            var end = site.W(site.s.pileEnd); var along = LotDir(site.p, site.s.pileAlong.x, site.s.pileAlong.y);
            var block = end + along * 0.1f + new Vector2(-along.y, along.x) * 0.06f;
            if (LabYaw.HasValue) LabCamYaw = YawFor(PileCam(site));
            return StartH(HousePieceScenes.WoodStack(who, At(who).Value, block, end, PileInto(site), time), site, PartPile, CampUse.WoodStackHome);
        }

        string TryPileSit(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.pile) return "this home has no woodpile";
            if (!site.s.pileOpen) return "the pile is under the lean-to (no sitting on it)";
            int who = HouseholdAt(acts, site, false, force);
            if (who == Nobody) return "nobody at home";
            int partner = HouseholdAt(acts, site, false, false, new[] { who });
            if (partner != Nobody && (At(partner).Value - site.front.Door()).magnitude > 0.5f) partner = Nobody;
            if (LabYaw.HasValue) LabCamYaw = YawFor(PileCam(site));
            return StartH(HousePieceScenes.PileSit(who, At(who).Value, site.W(site.s.pileMid), site.front.outward, partner, site.front, force ? 10f : 25f, time), site, PartPile, CampUse.WoodSit);
        }

        string TryPileClimb(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.s.pile) return "this home has no woodpile";
            if (!site.s.pileOpen) return "the pile is under the lean-to (no climbing it)";
            int kid = HouseholdAt(acts, site, true, force);
            if (kid == Nobody) return "no kid free ('Two kids join the camp' first)";
            bool rolls = force ? houseVariant != "steady" : BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8731) < 0.34f;
            if (LabYaw.HasValue) LabCamYaw = YawFor(PileCam(site));
            var away = site.s.pileGap > 0f ? site.W(site.s.pileMid + site.s.pileAway) - site.W(site.s.pileMid) : Vector2.zero;
            return StartH(HousePieceScenes.PileClimb(kid, At(kid).Value, site.W(site.s.pileMid), site.front.outward, site.front, rolls, time, away, site.s.pileGap > 0f ? site.s.pileGap : float.PositiveInfinity), site, PartPile, CampUse.WoodClimb);
        }

        // ---- the hurdle round the veg patch
        string NoPatch(HouseSite site) => site.s.hurdle ? "no free ground beside this hut for its veg patch" : "this home has no hurdle (set A's wattle hut has)";

        string TryHurdleMend(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.Patch) return NoPatch(site);
            if (force) stakeLeans[site.p.seed] = SeasonIndex(now.day);
            int who = HouseholdAt(acts, site, false, force);
            if (who == Nobody) return "nobody at home";
            if (LabYaw.HasValue) LabCamYaw = YawFor((site.patchOut * 0.9f + site.front.outward * 0.7f).normalized);
            return StartH(HousePieceScenes.HurdleMend(who, At(who).Value, site.PatchStreetMid, site.front.outward, time), site, PartPatch, CampUse.HurdleMend);
        }

        string TryHurdlePanel(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.Patch) return NoPatch(site);
            int who = HouseholdAt(acts, site, false, force);
            if (who == Nobody) return "nobody at home";
            var middle = (site.patchBack + site.patchFront) * 0.5f;
            var pile = site.s.pile ? site.W(site.s.pileMid) : site.front.At(site.X(middle), 0.25f);
            if (LabYaw.HasValue) LabCamYaw = YawFor((site.patchOut * 0.9f + site.front.outward * 0.7f).normalized);
            return StartH(HousePieceScenes.HurdlePanel(who, At(who).Value, middle, site.front.outward, -site.patchOut, pile, time), site, PartPatch, CampUse.HurdlePanel);
        }

        string TryHurdleChat(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.Patch) return NoPatch(site);
            int weeder = HouseholdAt(acts, site, false, force);
            if (weeder == Nobody) return "nobody at home to weed the patch";
            int passer = VGrown(acts, site.PatchStreetMid, force, new[] { weeder });
            if (passer == Nobody) return "nobody passing";
            var weedAt = site.PatchMid + site.front.outward * 0.02f;
            if (LabYaw.HasValue) LabCamYaw = YawFor((site.patchOut * 0.9f + site.front.outward * 0.7f).normalized);
            return StartH(HousePieceScenes.HurdleChat(weeder, weedAt, passer, At(passer).Value, site.PatchStreetMid, -site.front.outward, force ? 7f : BeatHash.Range(6f, 10f, (int)(now.day & 0x7fffffff), site.Id, 8741), time, true), site, PartPatch, CampUse.HurdleChat);
        }

        string TryHurdleClimb(IReadOnlyList<PersonActivity> acts, float time, HouseSite site, bool force)
        {
            if (!site.Patch) return NoPatch(site);
            var point = site.PatchStreetMid + site.patchOut * Mathf.Min(0.06f, site.patchW * 0.3f);
            var kids = VKids(acts, point, 2, force);
            if (kids.Count == 0) return "no kid free ('Two kids join the camp' first)";
            int kidB = kids.Count > 1 ? kids[1] : Nobody;
            bool clips = force ? houseVariant != "clean" : BeatHash.U01((int)(now.day & 0x7fffffff), site.Id, 8751) < 0.25f;
            int waver = HouseholdAt(acts, site, false, false, kids);
            Vector2 waverAt = default;
            if (waver != Nobody && (At(waver).Value - site.PatchMid).magnitude < 0.6f) waverAt = site.PatchMid + site.front.outward * 0.02f; else waver = Nobody;
            if (LabYaw.HasValue) LabCamYaw = YawFor((site.patchOut * 0.9f + site.front.outward * 0.7f).normalized);
            var u = HousePieceScenes.HurdleClimb(kids[0], At(kids[0]).Value, kidB, kidB != Nobody ? At(kidB).Value : default, point, site.front.outward, clips, force ? 3f : 5f, time, waver, waverAt);
            return StartH(u, site, PartPatch, CampUse.HurdleClimb);
        }

        // ================================================================== cheats (B86.10)
        /// <summary>The nearest site that has what <paramref name="has"/> asks, the camera flown to it (a Show-me fly-to).</summary>
        HouseSite CheatSite(System.Func<HouseSite, bool> has)
        {
            HouseSite best = null; float bd = float.MaxValue;
            var mid = VillageMiddle();
            foreach (var s in HouseSites()) if (has(s)) { float d = (s.p.Pos - mid).sqrMagnitude; if (d < bd) { bd = d; best = s; } }
            return best;
        }

        void FlyTo(HouseSite site, float up = 0.1f)
        {
            if (site == null || pv == null) return;
            var cam = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : UnityEngine.Object.FindAnyObjectByType<BoxCamera>();
            if (cam == null || LabYaw.HasValue) return;
            var at = site.front.At(site.X(site.p.Pos), 0.05f);
            cam.FlyTo(pv.transform.TransformPoint(new Vector3(at.x, up, at.y)), 0.3f);
        }

        string ForceHouse(CampUse use)
        {
            var acts = pv.Activities; float time = clock;
            string variant = houseVariant;
            try { return ForceHouseAt(use, variant, acts, time); } finally { houseVariant = null; }
        }

        string ForceHouseAt(CampUse use, string variant, IReadOnlyList<PersonActivity> acts, float time)
        {
            HouseSite site;
            string Need(string what) => what + " ('Jump: a village box' / 'a town box', then 'Flip the box's lean (A/C)' or 'All homes: first look')";
            switch (use)
            {
                case CampUse.TavernBench:
                    site = CheatSite(s => s.Tavern && s.s.benches > 0); if (site == null) return Need("no tavern in the box");
                    FlyTo(site);
                    return Named(site, TryBench(acts, time, site, true));
                case CampUse.TavernMugs:
                    site = CheatSite(s => s.Tavern && s.s.benches > 0); if (site == null) return Need("no tavern in the box");
                    FlyTo(site);
                    if (variant == "clear") return Named(site, TryMugs(acts, time, site, true, true));
                    pendingClear = site; // B86.10: "set, then clear": the clearing follows when the setting out ends
                    return Named(site, TryMugs(acts, time, site, true, false));
                case CampUse.TavernTrestle:
                    site = CheatSite(s => s.Tavern && s.s.benches > 0 && s.s.kind is HouseSpotKind.HallA or HouseSpotKind.InnA); if (site == null) return Need("no set A tavern in the box");
                    FlyTo(site);
                    return Named(site, TryTrestle(acts, time, site, true, !trestleOut.ContainsKey(site.p.seed)));
                case CampUse.PorchSweep:
                case CampUse.PorchLean:
                case CampUse.PorchShelter:
                case CampUse.PorchKids:
                    site = CheatSite(s => s.s.porch); if (site == null) return Need("no mead hall (set C village tavern)");
                    FlyTo(site);
                    return Named(site, use switch
                    {
                        CampUse.PorchSweep => TryPorchSweep(acts, time, site, true),
                        CampUse.PorchLean => TryPorchLean(acts, time, site, true),
                        CampUse.PorchShelter => TryPorchShelter(acts, time, site, true),
                        _ => TryPorchKids(acts, time, site, true),
                    });
                case CampUse.BrewDay:
                    site = CheatSite(s => s.s.stake); if (site == null) return Need("no ale stake (a village tavern)");
                    FlyTo(site, 0.15f);
                    if (variant == "brown") { bushBrownForced = true; bushHung.Remove(site.p.seed); return Named(site, null, "the bush shows the season's end"); }
                    bushBrownForced = true; // the old bush is brown before the fresh one goes up
                    return Named(site, TryBrewDay(acts, time, site, true));
                case CampUse.BushJump:
                    site = CheatSite(s => s.s.stake); if (site == null) return Need("no ale stake (a village tavern)");
                    FlyTo(site, 0.15f);
                    return Named(site, TryBushJump(acts, time, site, true));
                case CampUse.BarrelIn:
                case CampUse.BarrelOut:
                case CampUse.BarrelPerch:
                case CampUse.BarrelHide:
                    site = CheatSite(s => s.s.barrels > 0); if (site == null) return Need("no tavern with barrels");
                    FlyTo(site);
                    return Named(site, use switch
                    {
                        CampUse.BarrelIn => TryBarrelIn(acts, time, site, true),
                        CampUse.BarrelOut => TryBarrelOut(acts, time, site, true),
                        CampUse.BarrelPerch => TryPerch(acts, time, site, true),
                        _ => TryBarrelHide(acts, time, site, true),
                    });
                case CampUse.WoodFetch:
                case CampUse.WoodStackHome:
                case CampUse.WoodSit:
                case CampUse.WoodClimb:
                    site = CheatSite(s => s.s.pile && (s.s.pileOpen || use is CampUse.WoodFetch or CampUse.WoodStackHome)); if (site == null) return Need("no home with an open woodpile (set A wattle hut, set C turf hut)");
                    FlyTo(site);
                    return Named(site, use switch
                    {
                        CampUse.WoodFetch => TryWoodFetch(acts, time, site, true),
                        CampUse.WoodStackHome => TryWoodStack(acts, time, site, true),
                        CampUse.WoodSit => TryPileSit(acts, time, site, true),
                        _ => TryPileClimb(acts, time, site, true),
                    });
                case CampUse.HurdleMend:
                case CampUse.HurdlePanel:
                case CampUse.HurdleChat:
                case CampUse.HurdleClimb:
                    site = CheatSite(s => s.Patch); if (site == null) return Need("no wattle hut with its veg patch (set A, village, first look)");
                    FlyTo(site);
                    return Named(site, use switch
                    {
                        CampUse.HurdleMend => TryHurdleMend(acts, time, site, true),
                        CampUse.HurdlePanel => TryHurdlePanel(acts, time, site, true),
                        CampUse.HurdleChat => TryHurdleChat(acts, time, site, true),
                        _ => TryHurdleClimb(acts, time, site, true),
                    });
                case CampUse.GalleryLean:
                case CampUse.GalleryAir:
                case CampUse.GalleryKids:
                    site = CheatSite(s => s.s.gallery); if (site == null) return Need("no board inn (set C town tavern)");
                    FlyTo(site, 0.2f);
                    return Named(site, use switch
                    {
                        CampUse.GalleryLean => TryGallery(acts, time, site, true),
                        CampUse.GalleryAir => TryGalleryAir(acts, time, site, true, variant == "in"),
                        _ => TryGalleryKids(acts, time, site, true),
                    });
            }
            return "not a house-piece use: " + use;
        }

        HouseSite pendingClear, clearNext;

        string Named(HouseSite site, string r, string done = null) => r != null ? r + $" ({PieceName(site)})" : done != null ? $"{done} ({PieceName(site)})" : $"started at the {PieceName(site)} ({VillageCast()})";

        static string PieceName(HouseSite s) => s.s.kind switch
        {
            HouseSpotKind.HallA => "set A village hall", HouseSpotKind.InnA => "set A town inn", HouseSpotKind.MeadC => "set C mead hall",
            HouseSpotKind.InnC => "set C board inn", HouseSpotKind.WattleA => "set A wattle hut", HouseSpotKind.FrameA => "set A timber frame",
            HouseSpotKind.TurfC => "set C turf hut", _ => "a house",
        } + $" at {s.p.x:0.00},{s.p.z:0.00}";

        /// <summary>The cheat: start <paramref name="use"/> with <paramref name="variant"/> (null, "kid", "clear", "brown", "steady", "clean", "in").</summary>
        public string ForceHousePiece(CampUse use, string variant)
        {
            houseVariant = variant;
            return Force(use);
        }

        /// <summary>Shots and tests: the piece of this kind nearest the village's middle (its front's middle, outward, the patch's middle if any).</summary>
        public bool DebugHouseSite(HouseSpotKind kind, out Vector2 front, out Vector2 outward, out Vector2 patch)
        {
            front = outward = patch = default;
            var site = CheatSite(s => s.s.kind == kind && (kind != HouseSpotKind.WattleA || s.Patch));
            if (site == null) site = CheatSite(s => s.s.kind == kind);
            if (site == null) return false;
            front = site.front.mid; outward = site.front.outward; patch = site.Patch ? site.PatchMid : front;
            return true;
        }

        /// <summary>B86's state for the debug panel and the tests.</summary>
        public string HouseStatus()
        {
            var sites = HouseSites();
            var sb = new System.Text.StringBuilder($"B86: {sites.Count} pieces;");
            foreach (var s in sites) sb.Append(' ').Append(s.s.kind).Append(s.Patch ? $"(patch {s.patchW:0.00})" : "").Append(s.s.stake ? $"(bush {BushBrown(s):0.00})" : "");
            sb.Append($"; brew day {(BrewDays.IsBrewDay(now.day) ? "today" : "not today")}; playing:");
            foreach (var kv in houseUses) sb.Append(' ').Append(kv.Key.use);
            return sb.ToString();
        }

        /// <summary>The use playing now at a B86 piece for this person ("-" none): tests.</summary>
        public int HouseUsesPlaying => houseUses.Count;

        // ================================================================== drawn
        /// <summary>The ale bush's brown at this tavern now (0 fresh, 1 the season's end).</summary>
        float BushBrown(HouseSite site)
        {
            if (bushHung.TryGetValue(site.p.seed, out var hung)) return BrewDays.Brown(now.day, Hour, hung.day, hung.hour);
            if (bushBrownForced) return 1f;
            long last = BrewDays.LastOnOrBefore(now.day);
            return BrewDays.Brown(now.day, Hour, last, 17.4f);
        }

        Mesh HouseMesh(int which, int tint = 0)
        {
            int key = 3000 + which * 32 + tint;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(8686 + key);
            switch (which)
            {
                case 0: // a mug standing (foot at the origin): the doll's prop mesh, its grip moved so the mug's foot is on the origin
                    mb.Prism(new Vector3(0f, 0f, 0f), 0.0125f, 0.0135f, 0.034f, 8, Palette.WoodLight, topCol: new Color(0.95f, 0.9f, 0.74f));
                    mb.Prism(new Vector3(0f, 0.01f, 0f), 0.0143f, 0.0143f, 0.005f, 8, Palette.Iron);
                    mb.Box(new Vector3(0.016f, 0.017f, 0f), new Vector3(0.006f, 0.022f, 0.005f), Palette.Timber);
                    break;
                case 1: // the ale bush (its middle at the origin), tint = brown in eighths
                {
                    float b = tint / 8f;
                    var dry = Color.Lerp(Palette.Thatch, Palette.Bark, 0.45f);
                    mb.Ico(new Vector3(0f, 0f, 0f), 0.032f, new Vector3(1f, 0.9f, 1f), Color.Lerp(Palette.LeafB, dry, b), 0.1f);
                    mb.Ico(new Vector3(0f, 0.008f, -0.015f), 0.022f, Vector3.one, Color.Lerp(Palette.LeafA, dry, b * 0.9f), 0.1f);
                    break;
                }
                case 2: Pieces.Log(mb, new Vector3(0f, 0.014f, 0f), 0.014f, 0.1f, 0f, Palette.Bark); break; // a log along +z
                case 3: mb.Box(new Vector3(0f, 0.006f, 0f), new Vector3(0.05f, 0.012f, 0.04f), Palette.Tunics[tint % Palette.Tunics.Length]); break; // a folded cloth
                case 4: mb.Box(new Vector3(0f, -0.03f, 0f), new Vector3(0.055f, 0.06f, 0.004f), Palette.Tunics[tint % Palette.Tunics.Length]); break; // a cloth hung (its top at the origin, down the front)
                case 5: // a barrel standing (foot at the origin); tilted by the caller
                    mb.Prism(Vector3.zero, HousePieceGeo.BarrelR * 0.92f, HousePieceGeo.BarrelR * 0.92f, HousePieceGeo.BarrelH, 8, Palette.WoodLight, topCol: Palette.Timber, capBottom: true);
                    foreach (float f in new[] { 0.18f, 0.78f }) mb.Prism(new Vector3(0f, HousePieceGeo.BarrelH * f, 0f), HousePieceGeo.BarrelR, HousePieceGeo.BarrelR, 0.007f, 8, Palette.Iron, capTop: false);
                    break;
                case 6: mb.Box(Vector3.zero, new Vector3(0.008f, 0.008f, 0.024f), Palette.Timber); break; // the spigot (along +z)
                case 7: // the trestle (its top 0.06 up), long along x
                    mb.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.2f, 0.012f, 0.07f), Palette.WoodLight);
                    foreach (float x in new[] { -0.075f, 0.075f }) mb.Box(new Vector3(x, 0.028f, 0f), new Vector3(0.012f, 0.056f, 0.05f), Palette.Timber);
                    break;
                case 8: // a hurdle panel (woven, standing on its foot, along x); tint 1: old and dark
                {
                    var c = tint == 1 ? Color.Lerp(Palette.Bark, Palette.Thatch, 0.2f) : Color.Lerp(Palette.Thatch, Palette.WoodLight, 0.4f);
                    for (int r = 0; r < 3; r++) mb.Box(new Vector3(0f, 0.015f + r * 0.022f, 0f), new Vector3(0.09f, 0.014f, 0.007f), r % 2 == 1 ? c : Color.Lerp(c, Palette.Bark, 0.25f));
                    foreach (float x in new[] { -0.04f, 0f, 0.04f }) mb.Box(new Vector3(x, 0.035f, 0f), new Vector3(0.006f, 0.07f, 0.006f), Palette.Bark);
                    break;
                }
                case 9: mb.Box(new Vector3(0f, 0.065f, 0f), new Vector3(0.022f, 0.13f, 0.004f), new Color(0.06f, 0.05f, 0.05f)); break; // the gallery door open: the dark inside
                case 10: mb.Prism(Vector3.zero, 0.006f, 0.005f, HousePieceGeo.HurdleTop + 0.015f, 5, Palette.Bark); break; // a hurdle stake
            }
            m = mb.ToMesh("House_Use_" + key); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>The veg patch (lot-free ground beside the wattle hut): dark soil, cabbage and bean rows, the hurdle's far, street and back sides
        /// (the hut side is #894's own run, in the house's mesh). Built in the patch's frame: x outward from the hut side (0..w), z from the back
        /// (0) to the front (len). The street side's middle stake is drawn on its own (it leans).</summary>
        Mesh PatchMesh(float w, float len, bool streetAtZero)
        {
            int key = 5000 + Mathf.RoundToInt(w * 100f) * 128 + Mathf.RoundToInt(len * 100f) * 2 + (streetAtZero ? 1 : 0);
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(8687);
            var soil = Color.Lerp(Palette.Loam, Palette.Bark, 0.35f);
            mb.Box(new Vector3(w * 0.5f, 0.003f, len * 0.5f), new Vector3(w - 0.012f, 0.006f, len - 0.012f), soil);
            int rows = Mathf.Max(2, Mathf.RoundToInt((w - 0.03f) / 0.045f));
            for (int r = 0; r < rows; r++)
            {
                float x = 0.025f + (w - 0.05f) * (rows == 1 ? 0.5f : r / (rows - 1f));
                bool beans = r % 2 == 1;
                for (float z = 0.03f; z < len - 0.025f; z += beans ? 0.034f : 0.042f)
                {
                    if (beans)
                    {
                        mb.Box(new Vector3(x, 0.03f, z), new Vector3(0.003f, 0.06f, 0.003f), Palette.Bark); // the bean pole
                        mb.Ico(new Vector3(x, 0.03f, z), 0.009f, new Vector3(1f, 2.4f, 1f), Palette.LeafA, 0.15f);
                    }
                    else mb.Ico(new Vector3(x, 0.012f, z), 0.014f, new Vector3(1f, 0.75f, 1f), Color.Lerp(Palette.Sprout, Palette.LeafB, 0.4f), 0.12f); // a cabbage
                }
            }
            float top = HousePieceGeo.HurdleTop;
            void Run(Vector3 a, Vector3 b, bool skipMid)
            {
                var d = b - a; float l = d.magnitude; int n = Mathf.Max(2, (int)(l / 0.06f) + 1);
                for (int k = 0; k < n; k++)
                {
                    if (skipMid && k == n / 2) continue;
                    var p = a + d * (k / (float)(n - 1));
                    mb.Prism(p, 0.006f, 0.005f, top + 0.015f, 5, Palette.Bark);
                }
                var q = Quaternion.LookRotation(d.normalized);
                for (int r = 0; r < 3; r++) mb.Box((a + b) * 0.5f + Vector3.up * (0.017f + r * top * 0.31f), new Vector3(0.007f, 0.014f, l), r % 2 == 1 ? Color.Lerp(Palette.Bark, Palette.Thatch, 0.35f) : Color.Lerp(Palette.Bark, Palette.Thatch, 0.2f), q);
            }
            float zs = streetAtZero ? 0f : len, zb = streetAtZero ? len : 0f;
            Run(new Vector3(w, 0f, 0f), new Vector3(w, 0f, len), false);       // the far side
            Run(new Vector3(0f, 0f, zs), new Vector3(w, 0f, zs), true);         // the street side (its middle stake drawn on its own)
            Run(new Vector3(0f, 0f, zb), new Vector3(w, 0f, zb), false);        // the back side
            m = mb.ToMesh("House_Patch_" + key); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>B86 d: each drawn barrel's last ground point, how far it has rolled (u) and the way it last faced (it turns as it rolls).</summary>
        readonly Dictionary<HouseThing, (Vector3 last, float rolled, Vector3 facing)> barrelRoll = new();
        readonly HashSet<HouseThing> barrelSeen = new();

        Vector3 HandL(Transform root, PegDollView v) => root.InverseTransformPoint(v.armL.TransformPoint(new Vector3(0f, -PegDoll.ArmLen * v.scale, 0f)));

        /// <summary>Where a <see cref="HouseThing"/> is at scene second <paramref name="u"/> (false: not drawn), with its tilt.</summary>
        bool ThingAt(Transform root, CampScene s, HouseThing th, float u, System.Func<Vector2, float, Vector3> g3, System.Func<CampScene, int, PegDollView> v, System.Func<PegDollView, Vector3> hand, out Vector3 pos, out float tilt, out Vector3 fwd)
        {
            pos = default; tilt = 0f; fwd = Vector3.forward;
            int idx = -1;
            for (int i = 0; i < th.path.Count; i++) if (th.path[i].t <= u + 1e-4f) idx = i;
            if (idx < 0) return false;
            bool Where(HouseHold h, out Vector3 p, out Vector3 f)
            {
                p = default; f = Vector3.forward;
                switch (h.grip)
                {
                    case HouseGrip.Gone: return false;
                    case HouseGrip.Ground: p = g3(new Vector2(h.at.x, h.at.z), h.at.y); return true;
                }
                var dv = v(s, h.member);
                if (dv == null) return false;
                f = root.InverseTransformDirection(-dv.transform.forward); f.y = 0f; f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward; // the doll's front: local -z
                var body = root.InverseTransformPoint(dv.transform.position);
                switch (h.grip)
                {
                    case HouseGrip.HandR: p = hand(dv); return true;
                    case HouseGrip.HandL: p = HandL(root, dv); return true;
                    case HouseGrip.Hands: p = (hand(dv) + HandL(root, dv)) * 0.5f + f * 0.01f; return true;
                    case HouseGrip.Pair:
                        var d2 = v(s, h.member2);
                        p = d2 != null ? (hand(dv) + HandL(root, d2)) * 0.5f : hand(dv); return true;
                    case HouseGrip.Front: p = HousePieceGeo.RolledAt(body, f); return true; // the ground point under it, ahead of them
                    case HouseGrip.Back: p = body + Vector3.up * 0.11f * dv.scale - f * 0.035f; return true;
                }
                return false;
            }
            var cur = th.path[idx];
            if (!Where(cur, out var to, out fwd)) return false;
            tilt = cur.tilt;
            if (idx > 0 && cur.move > 1e-3f && u < cur.t + cur.move && Where(th.path[idx - 1], out var from, out _))
            {
                float k = CampPose.Smooth(Mathf.Clamp01((u - cur.t) / cur.move));
                pos = Vector3.Lerp(from, to, k) + Vector3.up * (cur.arc * 4f * k * (1f - k));
                tilt = Mathf.Lerp(th.path[idx - 1].tilt, cur.tilt, k);
                return true;
            }
            pos = to;
            return true;
        }

        void DrawHouse(Transform root, Material material, ref int used, float time, System.Func<Vector2, float, Vector3> g3, System.Func<CampScene, int, PegDollView> v, System.Func<PegDollView, Vector3> hand, System.Func<float, float, float> groundAt)
        {
            Transform P(Mesh mesh, Vector3 at, Quaternion rot, float scale, ref int n) { var t = VPiece(root, material, n++, mesh); t.localPosition = at; t.localRotation = rot; t.localScale = Vector3.one * scale; return t; }
            var sites = HouseSites();
            if (sites.Count == 0) return;
            barrelSeen.Clear();
            // what the beats playing now hold (and which pieces they draw themselves)
            var drawsBush = new HashSet<int>(); var drawsMugs = new HashSet<int>(); var drawsBarrel = new HashSet<int>(); var drawsCloths = new HashSet<int>(); var drawsTable = new HashSet<int>();
            var bob = new Dictionary<int, float>(); var stakeLean = new Dictionary<int, float>(); var wobble = new Dictionary<int, float>(); var doorOpen = new HashSet<int>();
            foreach (var kv in houseUses)
            {
                var s = kv.Key; var (hu, site) = kv.Value;
                if (site == null || !scenes.Contains(s)) continue;
                float u = time - s.t0;
                int key = site.p.seed;
                foreach (var th in hu.things)
                {
                    if (th.kind == HouseThingKind.Bush) drawsBush.Add(key);
                    if (th.kind == HouseThingKind.Mug && s.use is CampUse.TavernMugs or CampUse.TavernBench) drawsMugs.Add(key);
                    if (th.kind == HouseThingKind.Barrel && s.use is CampUse.BarrelOut) drawsBarrel.Add(key);
                    if (th.kind == HouseThingKind.Cloth && s.use == CampUse.GalleryAir) drawsCloths.Add(key);
                    if (th.kind == HouseThingKind.Table) drawsTable.Add(key);
                    if (!ThingAt(root, s, th, u, g3, v, hand, out var pos, out float tilt, out var fwd)) continue;
                    var yawQ = Quaternion.LookRotation(fwd);
                    switch (th.kind)
                    {
                        case HouseThingKind.Mug: P(HouseMesh(0), pos + Vector3.down * 0.006f, yawQ, 1f, ref used); break;
                        case HouseThingKind.Bush: P(HouseMesh(1, Mathf.RoundToInt(th.brown * 8f)), pos, Quaternion.identity, 1f, ref used); break;
                        case HouseThingKind.Log: P(HouseMesh(2), pos + Vector3.down * 0.01f, yawQ * Quaternion.Euler(0f, 90f, 0f), 1f, ref used); break;
                        case HouseThingKind.Cloth:
                        {
                            bool hung = th.path[Mathf.Max(0, th.path.Count - 1)].grip == HouseGrip.Ground && pos.y - groundAt(pos.x, pos.z) > 0.15f && u >= th.path[^1].t;
                            int tint = Mathf.Abs(key + hu.things.IndexOf(th) * 3) % 6;
                            if (hung) P(HouseMesh(4, tint), pos + Vector3.up * 0.03f, Quaternion.LookRotation(new Vector3(site.front.outward.x, 0f, site.front.outward.y)), 1f, ref used);
                            else P(HouseMesh(3, tint), pos, yawQ, 1f, ref used);
                            break;
                        }
                        case HouseThingKind.Barrel:
                        {   // owner 2026-12-07: rolled AHEAD of the pusher, on its side with its axis across the way they go, turning as it rolls
                            // (pos: the ground point under it; HousePieceGeo.BarrelRot / BarrelMid / BarrelFoot, the same as AnimBench)
                            var cur = th.path[Mathf.Max(0, IndexAt(th, u))];
                            barrelSeen.Add(th);
                            if (!barrelRoll.TryGetValue(th, out var br)) br = (pos, 0f, cur.grip == HouseGrip.Ground ? new Vector3(-site.front.outward.x, 0f, -site.front.outward.y) : fwd);
                            if (cur.grip != HouseGrip.Ground) { br.rolled += Vector3.Dot(pos - br.last, fwd); br.facing = fwd; } // on the ground: it keeps the way it last faced
                            br.last = pos; barrelRoll[th] = br;
                            var rot = HousePieceGeo.BarrelRot(br.facing, tilt, br.rolled);
                            P(HouseMesh(5), HousePieceGeo.BarrelFoot(HousePieceGeo.BarrelMid(pos, tilt), rot), rot, 1f, ref used);
                            break;
                        }
                        case HouseThingKind.Spigot: P(HouseMesh(6), pos, Quaternion.LookRotation(new Vector3(site.front.outward.x, 0f, site.front.outward.y)), 1f, ref used); break;
                        case HouseThingKind.Table: P(HouseMesh(7), pos.y - groundAt(pos.x, pos.z) > 0.03f ? pos + Vector3.down * 0.06f : pos, Quaternion.LookRotation(new Vector3(site.front.outward.x, 0f, site.front.outward.y)), 1f, ref used); break;
                        case HouseThingKind.Panel: P(HouseMesh(8, th.brown > 0.5f ? 1 : 0), pos + Vector3.down * 0.03f, yawQ, 1f, ref used); break;
                    }
                }
                foreach (var f in s.fx)
                {
                    var k = HousePieceScenes.FxOf(f);
                    if (k == HouseFx.BushBob) bob[key] = Mathf.Max(bob.TryGetValue(key, out float b0) ? b0 : 0f, u >= f.time ? 1f - Mathf.Clamp01((u - f.time) / 0.5f) : 0f);
                    if (k == HouseFx.HurdleWobble) wobble[key] = Mathf.Max(wobble.TryGetValue(key, out float w0) ? w0 : 0f, u >= f.time ? 1f - Mathf.Clamp01((u - f.time) / 0.6f) : 0f);
                    if (k == HouseFx.StakeStraight) stakeLean[key] = u < f.time ? 12f : Mathf.Lerp(12f, 0f, Mathf.Clamp01((u - f.time) / 0.4f));
                }
                // the gallery door stands open between each GalleryDoorOpen and the next GalleryDoorShut
                float open = -1f;
                foreach (var f in s.fx)
                {
                    var k = HousePieceScenes.FxOf(f);
                    if (k == HouseFx.GalleryDoorOpen && u >= f.time) open = f.time;
                    if (k == HouseFx.GalleryDoorShut && u >= f.time && f.time >= open) open = -1f;
                }
                if (open >= 0f) doorOpen.Add(key);
            }
            if (barrelRoll.Count > barrelSeen.Count) // a barrel's roll is kept while its use draws it
                foreach (var th in new List<HouseThing>(barrelRoll.Keys)) if (!barrelSeen.Contains(th)) barrelRoll.Remove(th);
            foreach (var site in sites)
            {
                int key = site.p.seed;
                float yaw = Mathf.Atan2(site.front.outward.x, site.front.outward.y) * Mathf.Rad2Deg;
                var outQ = Quaternion.Euler(0f, yaw, 0f);
                if (site.s.stake && !drawsBush.Contains(key))
                {   // the ale bush at the stake's tip, browning since brew day; it bobs where a kid touched it
                    var c = g3(site.W(site.s.bush), site.s.bushLow + 0.032f * 0.9f * site.s.k / 0.85f);
                    float b = bob.TryGetValue(key, out float bb) ? bb : 0f;
                    P(HouseMesh(1, Mathf.RoundToInt(BushBrown(site) * 8f)), c, outQ * Quaternion.Euler(10f * b * Mathf.Sin(time * 18f), 0f, 0f), site.s.k / 0.85f, ref used);
                }
                if (site.s.benches > 0 && !drawsMugs.Contains(key) && mugsLeft.TryGetValue(key, out var ml))
                    foreach (var mp in ml) P(HouseMesh(0), g3(mp, site.s.benchTop), outQ, 1f, ref used);
                if (site.s.barrels > 0 && !drawsBarrel.Contains(key) && extraBarrel.ContainsKey(key) && !ThingBusyUse(site, CampUse.BarrelIn))
                    P(HouseMesh(5), g3(ExtraSpot(site), 0f), outQ, 1f, ref used);
                if (site.s.gallery)
                {
                    if (!drawsCloths.Contains(key) && clothsOut.ContainsKey(key))
                        for (int i = 0; i < 2; i++)
                        {
                            var at = HousePieceScenes.RailSpot(site.front, i == 0 ? -1 : 1) + site.front.outward * (HousePieceGeo.GalleryDeep - HousePieceGeo.GalleryStand + 0.005f);
                            P(HouseMesh(4, Mathf.Abs(key + i * 3) % 6), g3(at, site.s.galleryFloor + HousePieceGeo.RailUp), outQ, 1f, ref used);
                        }
                    if (doorOpen.Contains(key)) P(HouseMesh(9), g3(site.front.At(0f, 0.004f), site.s.galleryFloor), outQ, site.s.k / 0.85f * 1.4f, ref used);
                }
                if (!drawsTable.Contains(key) && trestleOut.ContainsKey(key) && site.s.benches > 0)
                    P(HouseMesh(7), g3(site.Bench(0).Before(0f, 0.12f), 0f), outQ, 1f, ref used);
                if (site.Patch)
                {   // the veg patch and its hurdle sides; the street side's middle stake leans until it is mended
                    float len = (site.patchFront - site.patchBack).magnitude;
                    var along = (site.patchFront - site.patchBack) / Mathf.Max(1e-4f, len);
                    var right = new Vector2(along.y, -along.x); // LookRotation(along)'s +x
                    bool flip = Vector2.Dot(right, site.patchOut) < 0f; // then the frame runs from the front back, so +x is still outward
                    var origin = flip ? site.patchFront : site.patchBack;
                    var fwd2 = flip ? -along : along;
                    float ground = groundAt(site.p.x, site.p.z);
                    var rot = Quaternion.LookRotation(new Vector3(fwd2.x, 0f, fwd2.y), Vector3.up);
                    float wob = wobble.TryGetValue(key, out float wb) ? wb : 0f;
                    if (wob > 0f) rot *= Quaternion.Euler(0f, 0f, 1.2f * wob * Mathf.Sin(time * 25f));
                    P(PatchMesh(site.patchW, len, flip), new Vector3(origin.x, ground, origin.y), rot, 1f, ref used);
                    float lean = stakeLean.TryGetValue(key, out float sl) ? sl : StakeLeans(site) ? 12f : 0f;
                    var mid = site.PatchStreetMid;
                    var axis = new Vector3(site.patchOut.x, 0f, site.patchOut.y); // the stake leans out over the street
                    P(HouseMesh(10), new Vector3(mid.x, groundAt(mid.x, mid.y), mid.y), Quaternion.AngleAxis(-lean, axis) , 1f, ref used);
                }
            }
        }

        static int IndexAt(HouseThing th, float u) { int idx = -1; for (int i = 0; i < th.path.Count; i++) if (th.path[i].t <= u + 1e-4f) idx = i; return idx; }

        bool ThingBusyUse(HouseSite site, CampUse use) { foreach (var kv in houseUses) if (kv.Value.site == site && kv.Key.use == use && scenes.Contains(kv.Key)) return true; return false; }
    }

    public static partial class CampCheats
    {
        /// <summary>B86.10 "House pieces (B86)": start a house-piece use now (<paramref name="variant"/>: see <see cref="CampLife.ForceHousePiece"/>).</summary>
        public static string HousePiece(CampUse use, string variant = null) { var c = PeopleView.Find()?.Camp; return c == null ? "no PeopleView" : c.ForceHousePiece(use, variant); }
        /// <summary>AnimLab and shots: every home (first look) and every tavern in house set A (0) or C (1); <paramref name="kids"/> kids join.</summary>
        public static string HouseSetAll(int set, int kids = 2)
        {
            var gc = AquariumCiv.Game.GameClock.Instance;
            if (gc == null || gc.Sim == null) return "no box";
            var sim = gc.Sim; var hs = set == 0 ? AquariumCiv.Sim.Settle.HouseSet.A : AquariumCiv.Sim.Settle.HouseSet.C;
            string lean = sim.Settlement.Lean != hs ? FlipHouseLean() + "; " : ""; // the taverns follow the box's lean (SimLayout)
            string looks = lean + AllHomesToLook(0);
            int n = 0;
            foreach (var l in sim.Settlement.Lots)
            {
                if (l.retired) continue;
                if (AquariumCiv.Sim.Settle.Encyclopedia.IsHome(l.kind) && l.lookMonth >= 0) { sim.DebugSetHouseSet(l.id, hs); n++; }
                else if (l.kind == AquariumCiv.Sim.Settle.LotKind.Tavern) n++;
            }
            if (kids > 0) sim.DebugAddKids(kids);
            var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
            if (box != null) box.Refresh();
            return $"{n} houses in set {hs} ({looks}); {kids} kids";
        }
        public static string HouseStatus() { var c = PeopleView.Find()?.Camp; return c == null ? "no PeopleView" : c.HouseStatus(); }
    }
}
