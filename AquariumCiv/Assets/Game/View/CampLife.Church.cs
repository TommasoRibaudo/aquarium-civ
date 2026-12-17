// #861 (docs/design/animation-specs.md B83.a-e): CampLife's side of the church day and the town square. It keeps the church's view-only
// state (dressed for a big day until the next morning; the door open and the windows lit while people are inside), draws the dressing
// (ChurchDressing: the garland, the flowers, the bunting poles at the church square's front corners, the bunting from the tower, the door
// lanterns) and, while a feast is held at the church, the long table on the church square (the fire's table held back). The people's beats
// (the dressing, the service and the kid who slips out, the table carried out, the wedding rows) are pure builders in View/Beats/ChurchScenes.cs,
// started from here (CampLife.Church.Scenes). Cheats: the "#861" block in SliceDebugPanel.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        /// <summary>B83.c [est]: the long table stands this far out from the church square's middle (toward the camera's side of the door).</summary>
        public const float ChurchTableOut = 0.05f;
        /// <summary>B83.a [est]: the view hour the church is dressed on its day, and the next morning's hour it is taken down.</summary>
        public const float DressHour = 8f, UndressHour = 8.5f;

        /// <summary>#861: the view day the church was dressed (it stays dressed until <see cref="UndressHour"/> the next morning); MinValue: never.</summary>
        public static long DressedDay = long.MinValue;
        /// <summary>#861 cheat: the service is shown (the door open, the windows lit) until this real time.</summary>
        public static float CheatServiceUntil = -1f;
        /// <summary>#861 "Gather: show the spot": the spots drawn until this real time.</summary>
        public static float ShowSpotsUntil = -1f;

        /// <summary>People inside the church now (the service's Listen at the church, standing, hidden at the door).</summary>
        public int ChurchInside { get; private set; }
        float doorOpen; // 0 shut .. 1 open (B83.b: 80 degrees over 0.5 s)
        long tableHeldFor = -1;

        /// <summary>The church standing now (a town or a village), its door point on the ground, and the way out of it.</summary>
        bool ChurchNow(out Lot church, out Vector2 door, out Vector2 front)
        {
            church = null; door = default; front = Vector2.down;
            var st = sim?.Settlement;
            if (st == null) return false;
            church = st.Church();
            if (church == null) return false;
            church.Front(out float fx, out float fz);
            front = new Vector2(fx, fz);
            // #923: the look's door stands back in the lot (the log church's tower, the stave churches' walkway): the beats' door point keeps
            // its old distance in front of the door they see
            door = new Vector2(church.doorX, church.doorZ) - front * ChurchLooks.DoorBack(ChurchLookNow(), church.w, church.d);
            return true;
        }

        /// <summary>#923: the church look standing now (the box's lean, its era; the cheat's look over it), as SimLayout draws it.</summary>
        ChurchLook ChurchLookNow() => ChurchLooks.Of(sim.Settlement.Lean, sim.State.era);

        /// <summary>#935: the church door as a roof people step under (the shared fit-under rule): its room is the look's door height.</summary>
        void ChurchDoorRoof(CampScene s)
        {
            if (s == null || !ChurchNow(out var church, out var door, out var front)) return;
            var an = AnchorsOf(church);
            s.roofs.Add(CampRoof.Door(door, front, an.DoorW * 0.5f + 0.01f, an.DoorH));
        }

        /// <summary>#923: the dressing's anchors for <paramref name="church"/> in the look standing now.</summary>
        ChurchDressing.Anchors AnchorsOf(Lot church) => new ChurchDressing.Anchors(ChurchLookNow(), church.w, church.d);

        /// <summary>The church square (B83.0) standing now, the church door, and the way out of the door.</summary>
        bool ChurchSquareNow(out Lot square, out Vector2 door, out Vector2 front)
        {
            square = null;
            if (!ChurchNow(out _, out door, out front)) return false;
            square = sim.Settlement.ChurchSquare();
            return square != null;
        }

        /// <summary>The ground of a church day: the church square's middle, else a spot on the town square near the church (the fallback).</summary>
        bool ChurchDayGround(out Vector2 at, out Vector2 door, out Vector2 front)
        {
            at = default;
            if (ChurchSquareNow(out var sq, out door, out front)) { at = new Vector2(sq.x, sq.z); return true; }
            if (!ChurchNow(out _, out door, out front)) return false;
            at = sim.Settlement != null ? new Vector2(sim.Settlement.GreenX, sim.Settlement.GreenZ) : door + front * 0.5f;
            return true;
        }

        /// <summary>B83.a: is the church dressed now (from its day's morning to the next morning's taking down)?</summary>
        public bool ChurchDressed => DressedDay == now.day || DressedDay == now.day - 1 && Hour < UndressHour;

        /// <summary>B83.c: a feast is held at the church now (its long table on the church square).</summary>
        bool FeastAtChurch() => planner != null && planner.HasChurchSquare && StagedMoments.PlayingRitual(sim, out var sc, out _) && sc.plan?.RitualStaged == RitualKind.Feast;

        /// <summary>A big day at the church is on (a ritual held at the church, or a wedding, in a town with a church).</summary>
        bool ChurchDayOn()
        {
            if (planner == null || !planner.ChurchDays) return false;
            if (StagedMoments.PlayingRitual(sim, out var sc, out _) && sc.plan?.RitualStaged is string r && (r == RitualKind.Feast || r == RitualKind.Offering)) return true;
            var m = StagedMoments.PlayingMoment(sim);
            return m != null && m.kind == MomentKind.Wedding;
        }

        // ================================================================== each frame (called from StepVillage)
        void KeepChurch(IReadOnlyList<PersonActivity> acts, float time)
        {
            int inside = 0;
            if (ChurchNow(out var church, out _, out _))
                foreach (var a in acts)
                    if (a.kind == ActivityKind.Listen && a.place.kind == PlaceKind.Shrine && !a.moving && !a.enRoute && a.place.buildingId == church.buildingId) inside++;
            ChurchInside = inside + ChurchSceneInside(time);
            // B83.a: a big day at the church dresses it (the morning's beat when the day was known; at once when it starts unannounced)
            if (ChurchDayOn() && !ChurchDressed && Hour >= 6f) DressedDay = now.day;
            // B83.c: the feast's long table stands on the church square: the fire's table is held back while it does
            if (SupperTableNow(out _)) { tableHeldFor = -1; return; } // #986: the long table's place and hours are the supper table's (CampLife.SupperTable)
            bool has = PropOf(ConsequenceKind.LongTable, out var table);
            if (tableHeldFor >= 0 && (!has || table.id != tableHeldFor || !ChurchTableShown())) { ConsequencePropsView.HeldBack.Remove((int)tableHeldFor); tableHeldFor = -1; }
            if (has && ChurchTableShown()) { ConsequencePropsView.HeldBack.Add(table.id); tableHeldFor = table.id; }
        }

        /// <summary>B83.c: the long table is drawn on the church square now (a feast at the church, or carried out for one).</summary>
        bool ChurchTableShown() => FeastAtChurch() || ChurchTableCarriedOut(clock);

        bool ServiceShown() => ChurchInside > 0 || Time.unscaledTime < CheatServiceUntil || ChurchSceneDoorOpen(clock);

        // ================================================================== drawn
        Mesh ChurchMesh(int which, Lot church, bool winter)
        {
            var an = church != null ? AnchorsOf(church) : default;
            int key = 8610_000 + which * 4 + (winter ? 1 : 0) + (church != null ? church.id * 256 + (int)an.look * 64 : 0); // #923: per look
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            m = which switch
            {
                0 => ChurchDressing.Garland(an, winter),
                1 => ChurchDressing.Flowers(),
                2 => ChurchDressing.Pole(),
                3 => ChurchDressing.Lantern(),
                4 => ChurchDressing.Doorway(an),
                5 => ChurchDressing.DoorLeaf(an),
                6 => ChurchDressing.WindowsLit(an),
                7 => ConsequenceMeshes.Build(ConsequenceKind.LongTable, TableBoards(sim, false)),
                _ => ChurchDressing.Pole(),
            };
            m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        readonly Dictionary<int, Mesh> buntingMeshes = new();

        /// <summary>B83.a (the coordinator's call, 2026-12-01): the two bunting poles stand at the church square's front corners (the corners on the
        /// church's side, <see cref="PoleInset"/> in onto the paving), framing the square; with no church square, 0.4 u out from the door each side
        /// (the beat's own spots, <see cref="ChurchGeo.PoleOut"/>). Left and right as seen from the square.</summary>
        bool PoleSpots(out Vector2 left, out Vector2 right)
        {
            left = right = default;
            if (!ChurchNow(out _, out var door, out var front)) return false;
            var side = new Vector2(-front.y, front.x);
            if (planner != null && planner.HasChurchSquare && sim.Settlement.ChurchSquare() is Lot sq)
            {
                var near = new Vector2(sq.x, sq.z) - front * (sq.d * 0.5f - PoleInset);
                left = near - side * (sq.w * 0.5f - PoleInset);
                right = near + side * (sq.w * 0.5f - PoleInset);
                return true;
            }
            left = door - side * ChurchGeo.PoleOut + front * ChurchGeo.PoleFront;
            right = door + side * ChurchGeo.PoleOut + front * ChurchGeo.PoleFront;
            return true;
        }
        /// <summary>
        /// B83.a: where a bunting string meets the church: on the look's tie face (the tower's front; #923, the stave churches' front gable), at the
        /// corner on the pole's side (not its middle, so the string never runs through the tower), and no higher than <see cref="BuntingMaxSlope"/>
        /// over the pole's top allows. With the poles at the square's corners one can stand almost under the tower, and a string to the tower's top
        /// then ran straight up into the air (the sign-off shots).
        /// </summary>
        public static Vector3 BuntingAnchor(Vector3 churchAt, Quaternion churchRot, in ChurchDressing.Anchors a, Vector3 poleTop)
        {
            var local = Quaternion.Inverse(churchRot) * (poleTop - churchAt);
            var corner = new Vector3((local.x < 0f ? -1f : 1f) * a.BuntHalf * 0.9f, 0f, a.BuntFaceZ);
            float run = new Vector2(local.x - corner.x, local.z - corner.z).magnitude;
            corner.y = Mathf.Clamp(local.y + run * BuntingMaxSlope, local.y, a.BuntTop - 0.04f);
            return churchAt + churchRot * corner;
        }
        /// <summary>B83.a [est]: the steepest a bunting string climbs from its pole to the tower (rise over run, about 31 degrees).</summary>
        public const float BuntingMaxSlope = 0.6f;

        /// <summary>B83.a [est]: how far in from the square's edges a corner pole stands (on the paving, clear of its rim).</summary>
        public const float PoleInset = 0.06f;

        /// <summary>The dressing, the open door and lit windows, the church square's long table, the gathering spots (cheat).</summary>
        void DrawChurch(Transform root, Material material, ref int used, float time, System.Func<Vector2, float, Vector3> g3)
        {
            if (ShowSpotsUntil > Time.unscaledTime) DrawGatherSpots(root, material, ref used, g3);
            if (!ChurchNow(out var church, out var door, out var front)) return;
            bool winter = LifeClock.SeasonOf(now.day) == Season.Winter;
            var at = g3(new Vector2(church.x, church.z), 0f);
            var rot = Quaternion.Euler(0f, church.yaw, 0f);
            Transform P(Mesh mesh, Vector3 pos, Quaternion r, ref int n, float scale = 1f) { var t = VPiece(root, material, n++, mesh); t.localPosition = pos; t.localRotation = r; t.localScale = Vector3.one * scale; return t; }

            // B83.b: the door swings open while anyone is inside (0.5 s), the windows lit full
            bool open = ServiceShown();
            doorOpen = Mathf.MoveTowards(doorOpen, open ? 1f : 0f, Time.deltaTime * 2f);
            if (doorOpen > 0.01f)
            {
                P(ChurchMesh(4, church, false), at, rot, ref used);
                var hinge = at + rot * AnchorsOf(church).Hinge;
                P(ChurchMesh(5, church, false), hinge, rot * Quaternion.Euler(0f, ChurchDressing.DoorOpenDeg * CampPose.Smooth(doorOpen), 0f), ref used);
            }
            if (open) P(ChurchMesh(6, church, false), at, rot, ref used);

            // B83.a: the dressing, as far as the beat has put it up (all of it on a dressed day)
            var stage = ChurchDressStage(time);
            if (stage.garland) P(ChurchMesh(0, church, winter), at, rot, ref used);
            if (stage.flowers)
            {
                var fa = AnchorsOf(church);
                P(ChurchMesh(1, church, false), at + rot * (fa.Door + new Vector3(0f, fa.GarlandY - fa.GarlandSag - fa.Door.y, -0.02f)), rot, ref used);
            }
            if (stage.lanterns)
            {
                var across = new Vector2(-front.y, front.x);
                foreach (int s in new[] { -1, 1 })
                {
                    var p = door + across * (s * 0.13f) - front * 0.02f;
                    P(ChurchMesh(3, church, false), g3(p, 0f), Quaternion.LookRotation(new Vector3(-front.x, 0f, -front.y)) * Quaternion.Euler(0f, s < 0 ? 180f : 0f, 0f), ref used, 0.8f);
                }
            }
            if (PoleSpots(out var pl, out var pr))
            {
                for (int side = 0; side < 2; side++)
                {
                    float poleUp = side == 0 ? stage.poleL : stage.poleR;
                    if (poleUp <= 0f) continue;
                    var foot = g3(side == 0 ? pl : pr, 0f);
                    P(ChurchMesh(2, church, false), foot, Quaternion.identity, ref used, 1f).localScale = new Vector3(1f, Mathf.Max(0.05f, poleUp), 1f);
                    float share = side == 0 ? stage.buntL : stage.buntR;
                    if (share <= 0f) continue;
                    int q = Mathf.Clamp(Mathf.RoundToInt(share * 10f), 1, 10);
                    var ba = AnchorsOf(church);
                    int key = church.id * 1000 + side * 100 + q + (Mathf.RoundToInt(foot.x * 100f) * 7 + Mathf.RoundToInt(foot.z * 100f) * 13) * 10000 + (int)ba.look * 7919; // #923: per look
                    if (!buntingMeshes.TryGetValue(key, out var bm) || bm == null)
                    {
                        var top = foot + new Vector3(0f, ChurchDressing.PoleH, 0f);
                        buntingMeshes[key] = bm = ChurchDressing.Bunting(BuntingAnchor(at, rot, ba, top), top, q / 10f, side);
                    }
                    P(bm, Vector3.zero, Quaternion.identity, ref used);
                }
            }

            // B83.c: the long table on the church square (its long side across the church's front)
            if (ChurchTableShown() && !SupperTableNow(out _) /* #986: the supper table is the feast's */ && ChurchSquareNow(out var sq, out _, out var f2))
            {
                var mid = new Vector2(sq.x, sq.z) + f2 * ChurchTableOut;
                var acrossT = new Vector2(-f2.y, f2.x);
                P(ChurchMesh(7, church, false), g3(mid, 0f), Quaternion.FromToRotation(Vector3.right, new Vector3(acrossT.x, 0f, acrossT.y)), ref used, ConsequenceMeshes.Scale);
            }
        }

        /// <summary>B83.a: how far the dressing is up: all of it on a dressed day, else as the dressing or the taking-down beat has it.</summary>
        public struct DressStage { public bool garland, flowers, lanterns; public float poleL, poleR, buntL, buntR; }

        DressStage ChurchDressStage(float time)
        {
            var d = new DressStage();
            if (ChurchDressed) { d.garland = d.flowers = d.lanterns = true; d.poleL = d.poleR = d.buntL = d.buntR = 1f; }
            ChurchSceneDress(time, ref d);
            return d;
        }

        // "Gather: show the spot": a coloured pole at each gathering kind's spot today (evening, small groups, festival, ritual, wedding)
        void DrawGatherSpots(Transform root, Material material, ref int used, System.Func<Vector2, float, Vector3> g3)
        {
            if (planner == null) return;
            var (evening, small, festival, ritual, wedding) = planner.GatherSpots(now.day);
            var list = new[] { evening, small, festival, ritual, wedding };
            for (int i = 0; i < list.Length; i++)
            {
                if (!planner.Positions.TryGetPosition(list[i], out float x, out float z)) continue;
                var p = new Vector2(x, z);
                if (list[i] == LifePlanner.GrassEdge) p += Vector2.right * TownSquare.EdgeR(sim.State.population);
                var t = VPiece(root, material, used++, SpotMesh(i));
                t.localPosition = g3(p + new Vector2(0.03f * i, 0f), 0f); t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            }
        }

        Mesh SpotMesh(int i)
        {
            int key = 8619_000 + i;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(8619 + i) { jitter = 0f };
            mb.emission = 0.6f;
            mb.Box(new Vector3(0f, 0.15f, 0f), new Vector3(0.015f, 0.3f, 0.015f), Palette.Accents[i % Palette.Accents.Length]);
            mb.Ico(new Vector3(0f, 0.31f, 0f), 0.025f, Vector3.one, Palette.Accents[i % Palette.Accents.Length], 0.05f);
            m = mb.ToMesh("Church_Spot_" + i); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }
    }

    public static partial class CampCheats
    {
        static BoxView BoxNow() => Object.FindAnyObjectByType<BoxView>();

        /// <summary>#861 "Square: next size": the town's paving to the grown size and back (Sim.TownSquare.DebugGrown), the box redrawn.</summary>
        public static string SquareNextSize()
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null) return "no sim";
            bool grown = !TownSquare.Grown(sim.State.population);
            TownSquare.DebugGrown = grown;
            var box = BoxNow(); if (box != null) box.Rebuild();
            var cells = new List<int>();
            (float, float)? statue = sim.State.statueFor >= 0 && sim.FindStatueSite(out float sx, out float sz, out _) ? (sx, sz) : null;
            TownSquare.GrownCells(sim.Settlement, sim.State.population, statue, cells);
            return grown ? $"the grown square: {cells.Count} free cells paved out to {TownSquare.GrownR:0.00} u" + (sim.State.era != Era.Town ? " (not a town: 'Jump: a town box' first)" : "")
                         : $"the town's square (the green, {SiteMap.GreenR:0.00} u)";
        }

        /// <summary>#861 "Gather: show the spot": draws the spot each gathering kind picks today for 20 s and names them.</summary>
        public static string GatherShowSpot()
        {
            var pv = PeopleView.Find();
            if (pv == null || pv.Planner == null) return "no PeopleView";
            CampLife.ShowSpotsUntil = Time.unscaledTime + 20f;
            var (evening, small, festival, ritual, wedding) = pv.Planner.GatherSpots(pv.Now.day);
            return $"evening {evening} (red), small groups {small} (yellow), festival {festival} (blue), ritual {ritual} (teal), wedding {wedding} (pink)";
        }

        /// <summary>#861 "Gather: grass edge tonight": the small groups take the green's grass edge (a town, spring or summer) or never; again: by the roll.</summary>
        public static string GrassEdgeToggle()
        {
            LifePlanner.DebugGrassEdge = LifePlanner.DebugGrassEdge == null ? true : LifePlanner.DebugGrassEdge == true ? false : (bool?)null;
            var pv = PeopleView.Find(); if (pv != null) pv.Planner?.Invalidate();
            return LifePlanner.DebugGrassEdge == null ? "the grass edge by the roll (1 warm evening in 3)" : LifePlanner.DebugGrassEdge == true ? "the grass edge every warm town evening" : "never the grass edge";
        }

        /// <summary>#861 "Church square now": an old box's church gets its square (where the ground in front of the door is free).</summary>
        public static string ChurchSquareNow()
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null || sim.Settlement == null) return "no sim";
            var st = sim.Settlement;
            if (st.Church() == null) return "no church ('Jump: a town box' first)";
            if (st.ChurchSquare() is Lot have) return $"the church square stands (lot #{have.id}, {have.w:0.00} x {have.d:0.00})";
            var sq = st.EnsureChurchSquare();
            if (sq == null) return "no room in front of the church door: its days fall back to the town square";
            var pv = PeopleView.Find(); if (pv != null) pv.Planner?.Invalidate();
            var box = BoxNow(); if (box != null) box.Rebuild();
            return $"the church square placed (lot #{sq.id}, {sq.w:0.00} x {sq.d:0.00})";
        }
    }
}
