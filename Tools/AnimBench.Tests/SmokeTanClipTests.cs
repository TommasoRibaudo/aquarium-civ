// #878 (B91, signed off 2026-12-09 with B91.11's option B of both buildings): the smokehouse and the tannery used, on the game's own builders
// (View/Beats/SmokehouseScenes.cs, TanneryScenes.cs, RackGoScenes.cs), and their AnimBench clips (878-*). The clips are written FROM the builders
// by WriteSmokeTanClips (dotnet test Tools/AnimBench.Tests --filter Name=WriteSmokeTanClips after changing a builder), and ClipsMatchTheBuilders
// keeps them in step. The buildings are not ported yet: they stand here as simple boxes at B91.11's spots (SmokehouseB, TanneryB: the proposal
// build's numbers), the lot's middle at the origin, its front toward -z.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;
using static AnimBenchTests.TradeClipKit;
using SH = AquariumCiv.View.SmokehouseB;
using TB = AquariumCiv.View.TanneryB;

namespace AnimBenchTests
{
    public class SmokeTanClipTests
    {
        static readonly SmokeTanLot Lot = SmokeTanLot.Bench;
        const int Nobody = VillageScenes.Nobody;

        static JsonObject Box(string id, Vector2 at, float w, float d, float h, int col, float h0 = 0f, float bias = 0f)
        {
            var st = new JsonObject { ["w"] = R(w), ["d"] = R(d), ["h"] = R(h), ["col"] = col };
            if (h0 > 0f) st["h0"] = R(h0);
            if (Mathf.Abs(bias) > 1e-4f) st["bias"] = R(bias);
            return Obj(id, "box", at, 0f, Mathf.Max(w, d) * 0.5f, 180f, st);
        }
        static JsonObject Rod(string id, Vector3 a, Vector3 b, int col, float wd)
        {
            var o = Obj(id, "rod", new Vector2(a.x, a.z), a.y, 0.01f, 0f, new JsonObject { ["tx"] = R(b.x), ["ty"] = R(b.y), ["tz"] = R(b.z), ["col"] = col, ["wd"] = R(wd) });
            return o;
        }
        static JsonObject Spot(string id, Vector2 at, float y, float r) => Obj(id, "spot", at, y, r, 0f, new JsonObject { ["jolt"] = 1 });
        static JsonObject Sized(JsonObject o, float w, float d = 0f) { o["size"] = new JsonArray(R(w), R(d > 0f ? d : 0.04f)); return o; }

        // ---------------------------------------------------------------- the stand-in buildings
        /// <summary>Smokehouse B as boxes: the limewashed hut and its roof, the door, the chimney's hearth block and stack, the hearth hatch, the
        /// slatted lean-to with the berry tray, the fish table, the salt barrel, the alder logs, the rods on the wall, the chimney's smoke, the
        /// warm-wall bench (b.3: not drawn yet in the build). The hit targets (spots) at the table, basket, salt, embers, rods and tray.</summary>
        static void Smokehouse(Stage st)
        {
            st.Objects.Add(Box("hut", new Vector2(-0.045f, 0.07f), 0.2f, 0.18f, 0.2f, 0, 0f, 0.08f));
            st.Objects.Add(Box("hutRoof", new Vector2(-0.045f, 0.07f), 0.23f, 0.2f, 0.32f, 5, 0.2f, 0.08f));
            st.Objects.Add(Box("door", SH.Door + new Vector2(0f, -0.001f), SH.DoorHalf * 2f, 0.004f, SH.DoorTop, 3, 0f, 0f));
            st.Objects.Add(Box("hearth", new Vector2(0.125f, 0.065f), 0.15f, 0.15f, 0.22f, 0, 0f, 0.08f));
            st.Objects.Add(Box("stack", new Vector2(0.125f, 0.065f), 0.063f, 0.063f, SH.ChimneyTop, 0, 0.22f, 0.08f));
            st.Objects.Add(Box("hatch", SH.Hatch + new Vector2(0f, -0.002f), 0.1f, 0.004f, 0.18f, 3, 0.03f, 0f));
            for (int i = 0; i < 3; i++)
            {
                float h = i == 0 ? SH.RodTop : i == 1 ? SH.RodMid : SH.RodLow;
                st.Objects.Add(Rod("hatchRod" + i, new Vector3(SH.Hatch.x - SH.RodHalf, h, SH.Hatch.y - 0.012f), new Vector3(SH.Hatch.x + SH.RodHalf, h, SH.Hatch.y - 0.012f), 2, 0.004f));
            }
            st.Objects.Add(Box("leanTo", new Vector2(-0.175f, 0.075f), 0.06f, 0.15f, 0.16f, 2, 0f, 0.08f));
            st.Objects.Add(Box("tray", new Vector2(SH.Loft.x, SH.Loft.y - 0.004f), 0.056f, 0.012f, SH.TrayMid + 0.006f, 9, SH.TrayMid - 0.004f, -0.02f));
            st.Objects.Add(Box("table", SH.Table, 0.12f, 0.055f, SH.TableTop, 4, SH.TableTop - 0.012f));
            st.Objects.Add(Box("tableLegs", SH.Table, 0.1f, 0.02f, SH.TableTop - 0.012f, 2));
            st.Objects.Add(Obj("salt", "barrel", SH.Salt, 0f, 0.027f));
            st.Objects.Add(Box("logs", SH.Logs, 0.035f, 0.075f, 0.04f, 2));
            for (int i = 0; i < 3; i++) st.Objects.Add(Rod("wallRod" + i, new Vector3(-0.108f + 0.012f * i, 0f, -0.055f), new Vector3(-0.103f + 0.012f * i, 0.16f, -0.024f), 2, 0.004f));
            st.Objects.Add(Obj("smoke", "smoke", SH.Chimney, SH.ChimneyTop, 0.03f));
            st.Objects.Add(Sized(Obj("warmBench", "bench", SH.WarmBench, SH.WarmSeat, 0.06f, 90f), SH.WarmHalf * 2f));
            st.Objects.Add(Spot("tableTop", SH.Table, SH.TableTop, 0.06f));
            st.Objects.Add(Spot("basketSpot", SH.BasketAt, 0.02f, 0.03f));
            st.Objects.Add(Spot("saltTop", SH.Salt, SH.SaltTop, 0.03f));
            st.Objects.Add(Spot("embers", SH.Hatch + new Vector2(0f, -0.01f), SH.Embers, 0.05f));
            st.Objects.Add(Spot("rodTop", SH.Hatch + new Vector2(0f, -0.012f), SH.RodTop, SH.RodHalf));
            st.Objects.Add(Spot("rodMid", SH.Hatch + new Vector2(0f, -0.012f), SH.RodMid, SH.RodHalf));
            st.Objects.Add(Spot("rodLow", SH.Hatch + new Vector2(0f, -0.012f), SH.RodLow, SH.RodHalf));
            st.Objects.Add(Spot("trayMid", SH.Loft, SH.TrayMid, 0.035f));
        }

        /// <summary>Tannery B as boxes: the tall house (ground floor, the slatted loft, the roof), the door, the loft's rail, the two vats with their
        /// tops, the beam (a rod from its low end to its high end), the bark heap, the bench by the door, the water behind the lot.</summary>
        static void Tannery(Stage st)
        {
            var c = new Vector2(-0.072f, 0.045f);
            st.Objects.Add(Box("house", c, 0.25f, 0.19f, 0.36f, 0, 0f, 0.08f));
            st.Objects.Add(Box("loft", c, 0.25f, 0.19f, 0.47f, 2, 0.36f, 0.08f));
            st.Objects.Add(Box("roof", c, 0.27f, 0.2f, 0.6f, 5, 0.47f, 0.08f));
            st.Objects.Add(Box("door", TB.Door + new Vector2(0f, -0.001f), TB.DoorHalf * 2f, 0.004f, TB.DoorTop, 3, 0f, 0f));
            st.Objects.Add(Rod("rail", new Vector3(-0.2f, TB.RailUp, TB.RailZ), new Vector3(0.055f, TB.RailUp, TB.RailZ), 2, 0.006f));
            st.Objects.Add(Obj("limeVat", "barrel", TB.LimeVat, 0f, TB.LimeR));
            st.Objects.Add(Box("limeTop", TB.LimeVat, TB.LimeR * 1.5f, TB.LimeR * 1.5f, TB.LimeRim + 0.002f, 7, TB.LimeRim - 0.004f, -0.01f));
            st.Objects.Add(Obj("barkVat", "barrel", TB.BarkVat, 0f, TB.BarkR));
            st.Objects.Add(Box("barkTop", TB.BarkVat, TB.BarkR * 1.5f, TB.BarkR * 1.5f, TB.BarkRim + 0.002f, 8, TB.BarkRim - 0.004f, -0.01f));
            st.Objects.Add(Rod("beam", new Vector3(TB.BeamLow.x, TB.BeamLowUp, TB.BeamLow.y), new Vector3(TB.BeamHigh.x, TB.BeamHighUp, TB.BeamHigh.y), 4, 0.02f));
            st.Objects.Add(Rod("beamLeg", new Vector3(TB.BeamHigh.x, 0f, TB.BeamHigh.y + 0.01f), new Vector3(TB.BeamHigh.x, TB.BeamHighUp, TB.BeamHigh.y), 2, 0.006f));
            st.Objects.Add(Box("barkHeap", TB.BarkHeap, 0.07f, 0.05f, TB.HeapTop, 6));
            st.Objects.Add(Sized(Obj("bench", "bench", TB.Bench, TB.BenchSeat, 0.06f, 180f), TB.BenchHalf * 2f));
            st.Objects.Add(Sized(Obj("water", "pond", new Vector2(0.05f, TB.WaterZ + 0.15f), 0f, 0.3f), 0.8f, 0.3f));
            var beamTop = Vector2.Lerp(TB.BeamLow, TB.BeamHigh, 0.8f);
            st.Objects.Add(Spot("limeTopSpot", TB.LimeVat, TB.LimeRim, TB.LimeR));
            st.Objects.Add(Spot("barkTopSpot", TB.BarkVat, TB.BarkRim, TB.BarkR));
            st.Objects.Add(Spot("beamSpot", beamTop, Mathf.Lerp(TB.BeamLowUp, TB.BeamHighUp, 0.8f) + 0.01f, 0.05f));
            st.Objects.Add(Spot("slab", TB.BarkHeap + new Vector2(0.03f * 0.857f, -0.03f * 0.514f), 0.025f, 0.03f));
            st.Objects.Add(Spot("leatherSpot", TB.Leather, 0.01f, 0.03f));
        }

        /// <summary>Hit targets: a hanging fish's own thing ("@fish") for the hang / take / hang-back, else the stage's spot nearest what they face.</summary>
        static void Targets(Stage st)
        {
            var spots = st.Objects.Where(o => (string)o["kind"] == "spot").Select(o => ((string)o["id"], new Vector2((float)(double)o["pos"][0], (float)(double)o["pos"][2]))).ToList();
            st.Target = (k, p) =>
            {
                var f = p.pose;
                if (f == null) return null;
                if (f == (CampPoseFn)MarketPartScenes.TakeFishPose && !st.Name.Contains("racks")) return "@fish";
                if (f == (CampPoseFn)MarketPartScenes.HangFishPose || f == (CampPoseFn)SmokehouseScenes.HangBackPose) return "rodTop";
                if (f == (CampPoseFn)SmokehouseScenes.HangStripPose) return "rodMid";
                if (f == (CampPoseFn)RackGoScenes.SetRodPose) return "rodLow";
                var ground = spots.Where(s => !s.Item1.StartsWith("rod")).ToList();
                if (ground.Count == 0) return null;
                return ground.OrderBy(s => (s.Item2 - p.face).sqrMagnitude).First().Item1;
            };
        }

        /// <summary>The chimney's smoke thickens for its ThickFor after each feed (a.5): a thick plume shown from the fx on.</summary>
        static void ThickSmoke(Stage st)
        {
            int n = 0;
            foreach (var (u, off) in st.Uses)
                foreach (var f in u.scene.fx)
                    if (SmokehouseScenes.FxOf(f) == SmokeTanFx.SmokeThick)
                    {
                        var o = Obj("smokeThick" + (++n), "smoke", SH.Chimney, SH.ChimneyTop, 0.03f, 0f, new JsonObject { ["thick"] = 1 });
                        o["showAt"] = R(f.time + off); o["hideAt"] = R(f.time + off + f.scale);
                        st.Objects.Add(o);
                    }
        }

        static Stage New(string name, string notes, bool tannery, Vector2 focus, float span = 0.85f)
        {
            var st = new Stage { Name = name, Notes = notes + " (Stand-in boxes at B91.11's spots: the building is not ported yet.)", Focus = focus, Span = span };
            if (tannery) Tannery(st); else Smokehouse(st);
            return st;
        }
        static Stage Done(Stage st) { ThickSmoke(st); Targets(st); return st; }

        static readonly Vector2 Shore = new Vector2(0.55f, -0.45f), Street = new Vector2(-0.6f, -0.45f), Store = new Vector2(-0.6f, -0.3f);

        // ---------------------------------------------------------------- the smokehouse clips
        static Stage SmokeCatch()
        {
            var st = New("878-smoke-catch", "B91 a.1-a.3: the fisher walks the basket from the shore to the fish table and sets it down; the smoker takes the fish out one by one, lays each on the table and splits it (three quick strokes: it pops open), a hand into the salt barrel and the salt sprinkled over the row.", false, new Vector2(0.05f, -0.15f));
            st.Who(1, "fisher"); st.Who(2, "smoker");
            var c = st.Add(SmokehouseScenes.CatchIn(1, Shore, Lot, 0f));
            st.Add(SmokehouseScenes.SplitAndSalt(2, Lot.At(SH.TableStand), Lot, 3, 0f), c.scene.a + 0.6f);
            return Done(st);
        }
        static Stage SmokeHang()
        {
            var st = New("878-smoke-hang", "B91 a.4 (R HangFish at the hearth hatch, B91.11): the smoker picks up the basket, gathers the split fish off the table into it, carries it to the hatch on the chimney's front and hangs them on the top rod one by one (each sways).", false, new Vector2(0.06f, -0.08f));
            st.Who(2, "smoker");
            st.Add(SmokehouseScenes.HangAtHatch(2, Lot.At(SH.TableStand), Lot, 3, 0f));
            return Done(st);
        }
        static Stage SmokeFeed()
        {
            var st = New("878-smoke-feed", "B91 a.5 + a.6: the smoker takes an alder log, crouches at the hatch and pushes it into the embers (sparks), then a handful of chips (the chimney's smoke thickens), stands and fans; then lifts a fish off the rod, presses it with a thumb, sniffs it, nods and hangs it back.", false, new Vector2(0.1f, -0.05f), 0.95f);
            st.Who(2, "smoker");
            var f = st.Add(SmokehouseScenes.FeedTheSmoke(2, Lot.At(SH.TableStand), Lot, 0f));
            st.Add(SmokehouseScenes.CheckAFish(2, Lot.At(SH.HatchStand), Lot, 3, false, 0f), f.scene.Length + 0.3f);
            return Done(st);
        }
        static Stage SmokeTakeDown()
        {
            var st = New("878-smoke-takedown", "B91 a.7 + b.4: the smoker takes the smoked fish down from the hatch into the basket; then holds one out to a neighbour sitting on the warm-wall bench, who tears it in two and gives half back; both eat.", false, new Vector2(0.14f, -0.02f), 0.8f);
            st.Who(2, "smoker"); st.Who(3, "sitter");
            var td = st.Add(SmokehouseScenes.TakeDown(2, Lot.At(SH.TableStand), Lot, 3, Lot.At(SH.HatchStand) + new Vector2(0.03f, -0.06f), 0f));
            var w = st.Add(SmokehouseScenes.WarmWall(new[] { 3 }, new[] { new Vector2(0.45f, -0.3f) }, Nobody, Lot, td.scene.Length, 0f));
            st.Add(SmokehouseScenes.ShareAFish(2, Lot.At(SH.HatchStand) + new Vector2(0.03f, -0.06f), 3, 0, Lot, 0f), Mathf.Max(td.scene.Length, w.scene.Length) + 0.1f);
            return Done(st);
        }
        static Stage SmokeMeat()
        {
            var st = New("878-smoke-meat", "B91 a.8: a hunter brings meat strips over the shoulder to the hatch and hangs them on the middle rod beside the fish (each sways).", false, new Vector2(0.15f, -0.12f));
            st.Who(4, "hunter");
            st.Add(SmokehouseScenes.MeatIn(4, Shore, Lot, 3, 0f));
            return Done(st);
        }
        static Stage SmokeBerries()
        {
            var st = New("878-smoke-berries", "B91 a.9 (B91.11: in the slatted lean-to, no ladder): late summer, the gatherer tips the berry basket onto the middle tray and spreads it flat with both hands; then (autumn) fills a sack off the trays, shoulders it and carries it off.", false, new Vector2(-0.2f, -0.12f), 0.9f);
            st.Who(5, "gatherer");
            var a = st.Add(SmokehouseScenes.BerriesToLoft(5, Street, Lot, 0f));
            st.Add(SmokehouseScenes.SackTheLoft(5, Street, Lot, Store, 0f), a.scene.Length + 0.4f);
            return Done(st);
        }
        static Stage SmokeSneak()
        {
            var st = New("878-smoke-sneak", "B91 b.1 (R B42.d, moved): the take-down basket stands by the hatch while the smoker works at it; a kid tiptoes up, grabs a fish and runs behind the hut; the smoker turns, points, chases a little, gives up hands on hips and laughs; the kid shares it with a friend behind the hut.", false, new Vector2(-0.02f, -0.02f), 1.0f);
            st.Who(2, "smoker"); st.Who(6, "kid", true); st.Who(7, "friend", true);
            st.Add(SmokehouseScenes.SneakFish(2, 6, new Vector2(-0.35f, -0.4f), 7, new Vector2(-0.55f, 0.3f), Lot, 0f));
            return Done(st);
        }
        static Stage SmokePlume()
        {
            var st = New("878-smoke-plume", "B91 b.2 (B91.11 B: kids watch the plume, the smoke thick) and b.5: two kids run up before the yard, necks back, one points up at the tall plume, both laugh and run on; then a passer-by stops, lifts the head, sniffs three times, smiles and walks on.", false, new Vector2(0.02f, -0.1f), 1.1f);
            st.Who(6, "kidA", true); st.Who(7, "kidB", true); st.Who(8, "passer");
            st.Objects.Add(Obj("smokeThick", "smoke", SH.Chimney, SH.ChimneyTop, 0.03f, 0f, new JsonObject { ["thick"] = 1 }));
            var p = st.Add(SmokehouseScenes.WatchThePlume(6, new Vector2(0.55f, -0.5f), 7, new Vector2(0.6f, -0.4f), Lot, 0f));
            st.Add(SmokehouseScenes.SniffTheSmoke(8, new Vector2(0.6f, -0.32f), new Vector2(-0.6f, -0.32f), Lot, 0f), p.scene.Length - 1.5f);
            return Done(st);
        }
        static Stage SmokeWarmWall()
        {
            var st = New("878-smoke-warmwall", "B91 b.3 (B91.11: the chimney's foot; a bench added there): two grown-ups sit on the warm-wall bench, backs to the warm stones; each turns round and lays the palms flat on the chimney; the old one dozes off.", false, new Vector2(0.17f, 0.0f), 0.75f);
            st.Who(3, "neighbour"); st.Who(9, "old");
            st.Add(SmokehouseScenes.WarmWall(new[] { 3, 9 }, new[] { new Vector2(0.5f, -0.3f), new Vector2(0.55f, -0.15f) }, 9, Lot, 6f, 0f));
            return Done(st);
        }
        static Stage Pup()
        {
            var st = New("878-pup", "B91 b.6 (R B56 + B90.d's shoo; d.9 the same at the beam): the smoker splits fish at the table; the town dog (a brown stand-in: the game's dog plays B56) creeps up, front paws up; the smoker turns and shoos it, it trots off; back to work.", false, new Vector2(0.06f, -0.15f));
            st.Who(2, "smoker");
            st.Add(SmokehouseScenes.PupShooed(2, Lot.At(SH.TableStand), Lot.At(SH.Table), SmokehouseScenes.SprinklePose, new Vector2(0.45f, -0.45f), Lot.At(SH.Table), new Vector2(0.5f, -0.6f), Lot, 0f));
            return Done(st);
        }

        // ---------------------------------------------------------------- the tannery clips
        static Stage TanHideIn()
        {
            var st = New("878-tan-hidein", "B91 c.1 + c.2 (B91.11: round vats): a hunter carries a rolled hide on the shoulder to the lime vat and drops it in (a ring); the tanner takes the long pole from the house's corner and stirs the hides (1 Hz, a ring each push), and leans it back.", true, new Vector2(0.1f, -0.12f), 0.9f);
            st.Who(4, "hunter"); st.Who(10, "tanner");
            var h = st.Add(TanneryScenes.HideIn(4, Shore, Lot, 0f));
            st.Add(TanneryScenes.StirTheLime(10, new Vector2(-0.3f, -0.3f), Lot, 0f), h.scene.a + 0.5f);
            return Done(st);
        }
        static Stage TanBeam()
        {
            var st = New("878-tan-beam", "B91 c.3 + c.4 (R ScrapeHide at the beam): the pole hooks a hide out of the lime (it drips), the tanner carries it to the beam, hauls it over the high end and scrapes down the slope with the two-handed knife, 6 s (tufts fall).", true, new Vector2(0.14f, 0.0f), 0.85f);
            st.Who(10, "tanner");
            st.Add(TanneryScenes.BeamWork(10, new Vector2(-0.3f, -0.3f), Lot, 0f));
            return Done(st);
        }
        static Stage TanBark()
        {
            var st = New("878-tan-bark", "B91 c.5 (B91.11: no pit, no tread): a helper kneels at the bark heap, breaks a slab with the mallet (chips), gathers the pieces in an armful and tips them into the bark vat.", true, new Vector2(0.0f, -0.12f), 0.9f);
            st.Who(11, "helper");
            st.Add(TanneryScenes.BarkIn(11, new Vector2(-0.5f, -0.4f), Lot, 0f));
            return Done(st);
        }
        static Stage TanLoft()
        {
            var st = New("878-tan-loft", "B91 c.7 + c.8 (B91.11: indoors): the tanner lifts a hide out of the bark liquor with the pole, carries it in at the door, and it shows on the loft's rail; later, in again: it leaves the rail and they come out with it folded and lay it on the pile by the door.", true, new Vector2(0.02f, 0.0f), 1.0f);
            st.Who(10, "tanner");
            var a = st.Add(TanneryScenes.StretchInTheLoft(10, new Vector2(0.3f, -0.35f), Lot, 1, 0f));
            st.Add(TanneryScenes.LeatherDown(10, Lot.At(TB.Door) + Lot.outward * 0.07f, Lot, 1, 1, 0f), a.scene.Length + 0.8f);
            return Done(st);
        }
        static Stage TanNoses()
        {
            var st = New("878-tan-noses", "B91 d.1 (fond, never at the tanner): two kids walk along the yard, pinch their noses with both hands and run past, stop beyond it and laugh; a grown-up only walks a little faster, head turned away.", true, new Vector2(0.0f, -0.3f), 1.2f);
            st.Who(6, "kidA", true); st.Who(7, "kidB", true); st.Who(8, "grownup");
            st.Add(TanneryScenes.NosesPinched(new[] { 6, 7 }, new[] { new Vector2(0.6f, -0.35f), new Vector2(0.65f, -0.4f) }, 8, new Vector2(0.6f, -0.45f), new Vector2(-0.5f, -0.32f), Lot, 0f));
            return Done(st);
        }
        static Stage TanDare()
        {
            var st = New("878-tan-dare", "B91 d.2 (R B31.b; B91.11: the peek at a vat's rim): the tanner scrapes at the beam; a kid creeps to the lime vat and peers in; the tanner turns; the kid jumps back and runs off giggling while the other two cheer.", true, new Vector2(0.1f, -0.12f), 1.0f);
            st.Who(10, "tanner"); st.Who(6, "dare", true); st.Who(7, "kidB", true); st.Who(12, "kidC", true);
            st.Add(TanneryScenes.TheDare(10, 6, new[] { 7, 12 }, new Vector2(0.3f, -0.45f), Lot, 0f));
            return Done(st);
        }
        static Stage TanWash()
        {
            var st = New("878-tan-wash", "B91 d.5: at the end of the work day the tanner kneels at the bank behind the yard, scrubs the arms (droplets), sniffs one arm, pulls a face (a head shake), scrubs again and goes.", true, new Vector2(0.12f, 0.15f), 0.8f);
            st.Who(10, "tanner");
            st.Add(TanneryScenes.TannerWashes(10, Lot.At(TB.BeamStand) + new Vector2(0f, -0.06f), Lot, 0f));
            return Done(st);
        }
        static Stage TanRest()
        {
            var st = New("878-tan-rest", "B91 d.6 (R B57.i) and d.8 (R B7.a): midday the tanner and a helper sit on the bark heap with a cup each and chat; in the evening two of the household sit on the bench by the door and chat (one laughs).", true, new Vector2(-0.12f, -0.12f), 0.8f);
            st.Who(10, "tanner"); st.Who(11, "helper"); st.Who(13, "spouse"); st.Who(15, "cousin");
            var a = st.Add(TanneryScenes.SitAndChat(10, new Vector2(0.15f, -0.3f), 11, new Vector2(-0.4f, -0.35f), false, Lot, 6f, 0f));
            st.Add(TanneryScenes.SitAndChat(13, new Vector2(-0.45f, -0.3f), 15, new Vector2(0.3f, -0.4f), true, Lot, 5f, 0f), a.scene.Length + 0.5f);
            return Done(st);
        }
        static Stage TanShow()
        {
            var st = New("878-tan-show", "B91 d.7 (R B58's show-off): the tanner comes out of the door with a finished piece of leather and holds it up; a neighbour passing stops, feels it (a rub) and nods; the tanner nods back and goes in.", true, new Vector2(0.0f, -0.12f), 0.8f);
            st.Who(10, "tanner"); st.Who(3, "neighbour");
            st.Add(TanneryScenes.ShowTheLeather(10, 3, new Vector2(0.5f, -0.4f), new Vector2(-0.5f, -0.4f), Lot, 0f));
            return Done(st);
        }

        // ---------------------------------------------------------------- B91.e the racks go
        static readonly Vector2 CampRack = new Vector2(-0.62f, -0.3f);
        static Stage RacksFish()
        {
            var st = New("878-racks-fish", "B91.e (the first day): two grown-ups take the last fish off the camp's fish rack into the basket, pull a post each, carry the bar between them to the smokehouse and set it up as the low rod in the hearth hatch.", false, new Vector2(-0.25f, -0.18f), 1.3f);
            st.Who(2, "smoker"); st.Who(14, "helper");
            var u = st.Add(RackGoScenes.FishRackGoes(2, new Vector2(-0.9f, -0.5f), 14, new Vector2(-0.95f, -0.15f), CampRack, Vector2.right, Lot, 0f));
            var rack = Obj("campRack", "rack", CampRack, 0f, 0.09f, 90f, new JsonObject { ["bar"] = R(RackGoScenes.BarUp), ["half"] = R(RackGoScenes.BarHalf) }); rack["hideAt"] = R(u.scene.a);
            st.Objects.Add(rack);
            st.Objects.Add(Spot("postA", CampRack + Vector2.right * RackGoScenes.BarHalf, 0.06f, 0.03f));
            st.Objects.Add(Spot("postB", CampRack - Vector2.right * RackGoScenes.BarHalf, 0.06f, 0.03f));
            var w = u.things.First(t => t.kind == HouseThingKind.Basket).path[0].at;
            st.Objects.Add(Spot("basketRack", new Vector2(w.x, w.z), 0.02f, 0.03f));
            return Done(st);
        }
        static Stage RacksHide()
        {
            var st = New("878-racks-hide", "B91.e (another day; B91.11: the hides dry indoors): one lifts the pelts off the camp's hide rack onto the shoulder, the other pulls the pole; both carry them to the tannery and in at the door; the pelts show on the loft's rail; they come out.", true, new Vector2(-0.25f, -0.1f), 1.3f);
            st.Who(10, "tanner"); st.Who(11, "helper");
            var u = st.Add(RackGoScenes.HideRackGoes(10, new Vector2(-0.9f, -0.5f), 11, new Vector2(-0.95f, -0.1f), CampRack, Vector2.right, 2, Lot, 0f));
            var rack = Obj("campRack", "rack", CampRack, 0f, 0.09f, 90f, new JsonObject { ["bar"] = R(RackGoScenes.BarUp), ["half"] = R(RackGoScenes.BarHalf) }); rack["hideAt"] = R(u.scene.a);
            st.Objects.Add(rack);
            st.Objects.Add(Spot("rackPelts", CampRack, RackGoScenes.BarUp - 0.03f, 0.06f));
            st.Objects.Add(Spot("postB", CampRack - Vector2.right * RackGoScenes.BarHalf, 0.06f, 0.03f));
            return Done(st);
        }
        static Stage RacksMat()
        {
            var st = New("878-racks-mat", "B91.e (the third day; B91.11: to the slatted lean-to, no ladder): the gatherer rolls up the camp's drying mat, shoulders the roll, carries it to the smokehouse's lean-to and lays it on the low tray.", false, new Vector2(-0.35f, -0.15f), 1.2f);
            st.Who(5, "gatherer");
            var mat = new Vector2(-0.65f, -0.25f);
            st.Add(RackGoScenes.MatGoes(5, new Vector2(-0.95f, -0.45f), mat, Vector2.right, Lot, 0f));
            st.Objects.Add(Spot("matSpot", mat + Vector2.left * 0.03f, 0.01f, 0.07f));
            st.Objects.Add(Spot("trayLow", SH.Loft, SH.TrayLow, 0.04f));
            return Done(st);
        }

        static IEnumerable<Stage> All()
        {
            yield return SmokeCatch(); yield return SmokeHang(); yield return SmokeFeed(); yield return SmokeTakeDown(); yield return SmokeMeat();
            yield return SmokeBerries(); yield return SmokeSneak(); yield return SmokePlume(); yield return SmokeWarmWall(); yield return Pup();
            yield return TanHideIn(); yield return TanBeam(); yield return TanBark(); yield return TanLoft(); yield return TanNoses(); yield return TanDare();
            yield return TanWash(); yield return TanRest(); yield return TanShow();
            yield return RacksFish(); yield return RacksHide(); yield return RacksMat();
        }

        [Test, Explicit("writes the 878 clips from the builders")]
        public void WriteSmokeTanClips() { foreach (var st in All()) File.WriteAllText(PathOf(st.Name), Json(st)); }

        [Test]
        public void ClipsMatchTheBuilders()
        {
            foreach (var st in All())
            {
                Assert.IsTrue(File.Exists(PathOf(st.Name)), $"{st.Name}.json: run WriteSmokeTanClips");
                Assert.AreEqual(Json(st), File.ReadAllText(PathOf(st.Name)).Replace("\r\n", "\n"), $"{st.Name}.json is behind the builders: run WriteSmokeTanClips");
            }
        }

        [Test]
        public void EveryClip_PassesEveryPrinciple()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out var clip);
                Assert.Greater(t.Count, 30, st.Name);
                foreach (var r in Principles.CheckAll(t))
                    if (r.Applies && !clip.KnownGaps.Contains(r.Id)) Assert.IsTrue(r.Pass, $"{st.Name} {r.Id}: {string.Join("; ", r.Findings)}");
            }
        }

        // ---------------------------------------------------------------- the motion happens
        static ObjectTrack ObjT(Track t, string id) => t.Objects.First(o => o.Spec.Id == id);

        [Test]
        public void Hang_EveryFishEndsOnTheHatchRod_FromTheSmokersHand()
        {
            var t = Run("878-smoke-hang", out _);
            var fish = t.Objects.Where(o => o.Spec.Kind == "fishh").ToList();
            Assert.AreEqual(3, fish.Count);
            foreach (var f in fish)
            {
                var last = f.Frames[t.Count - 1];
                Assert.IsTrue(last.Visible, f.Spec.Id);
                Assert.AreEqual(SH.RodTop, last.Pos.y, 0.005f, $"{f.Spec.Id} on the top rod");
                Assert.Less(Mathf.Abs(last.Pos.x - SH.Hatch.x), SH.RodHalf + 0.005f, $"{f.Spec.Id} in the hatch");
                Assert.IsTrue(Enumerable.Range(0, t.Count).Any(i => f.Frames[i].Act == "held"), $"{f.Spec.Id} was in a hand");
            }
        }

        [Test]
        public void Feed_TheSmokeThickensAfterTheChips()
        {
            var t = Run("878-smoke-feed", out _);
            var thick = ObjT(t, "smokeThick1");
            int first = Enumerable.Range(0, t.Count).First(i => thick.Frames[i].Visible);
            Assert.Greater(first, 30, "thin before the feed");
        }

        [Test]
        public void Loft_TheHideGoesInAtTheDoor_AndShowsOnTheRail_ThenComesDownFolded()
        {
            var t = Run("878-tan-loft", out _);
            var hides = t.Objects.Where(o => o.Spec.Kind == "hide").ToList();
            Assert.IsTrue(hides.Any(h => Enumerable.Range(0, t.Count).Any(i => h.Frames[i].Visible && Mathf.Abs(h.Frames[i].Pos.y - (TB.RailUp - 0.03f)) < 0.005f)), "a hide on the rail");
            var tanner = t.Doll("tanner");
            Assert.IsTrue(Enumerable.Range(0, t.Count).Any(i => tanner.Frames[i].Style == DollStyle.Hidden), "the tanner goes indoors");
            Assert.IsTrue(hides.Any(h => h.Frames[t.Count - 1].Visible && h.Frames[t.Count - 1].Pos.y < 0.03f && (new Vector2(h.Frames[t.Count - 1].Pos.x, h.Frames[t.Count - 1].Pos.z) - TB.Leather).magnitude < 0.01f), "the folded leather on the pile by the door");
        }

        [Test]
        public void Racks_TheBarEndsAsTheHatchRod()
        {
            var t = Run("878-racks-fish", out _);
            var bar = t.Objects.First(o => o.Spec.Kind == "pole");
            var last = bar.Frames[t.Count - 1];
            Assert.AreEqual(SH.RodLow, last.Pos.y, 0.005f);
            Assert.Less((new Vector2(last.Pos.x, last.Pos.z) - SH.Hatch).magnitude, 0.03f);
            Assert.IsFalse(ObjT(t, "campRack").Frames[t.Count - 1].Visible, "the camp rack is gone");
        }

        [Test]
        public void Kids_NeverAtTheHatch_OrInTheVats()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out var clip);
                foreach (var d in t.Dolls.Where(d => d.Spec.Kid))
                    for (int f = 0; f < t.Count; f++)
                    {
                        var p = d.Frames[f].Pos;
                        if (d.Frames[f].Style == DollStyle.Hidden) continue;
                        Assert.Greater((p - SH.HatchStand).magnitude + (st.Name.Contains("tan") ? 1f : 0f), 0.04f, $"{st.Name}: {d.Spec.Id} at the hatch at {t.Times[f]:0.00}s");
                        if (st.Name.Contains("tan"))
                        {
                            Assert.Greater((p - TB.LimeVat).magnitude, TB.LimeR, $"{st.Name}: {d.Spec.Id} in the lime at {t.Times[f]:0.00}s");
                            Assert.Greater((p - TB.BarkVat).magnitude, TB.BarkR, $"{st.Name}: {d.Spec.Id} in the bark vat at {t.Times[f]:0.00}s");
                        }
                    }
            }
        }
    }
}
