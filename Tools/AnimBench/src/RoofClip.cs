// #897 AnimBench: a clip-level "roofScene" block builds the dolls, the house, the ladder, the pile and every carried bundle from the game's
// own B85 builders (View/Beats/HouseUpgradeScenes*.cs), so the bench plays exactly the CampScene the box will play. The parts become 0.1 s
// segments the way PeopleView drives a CampPart (DuckClip's rule). The house is drawn by render.py's "house" kind from the plan's marks
// (strips, panels, the storey, the walls); the ladder by "ladder"; the pile by "pile"; each bundle is an "item" riding the legs of the plan
// (on the pile, in someone's hands, passed hand to hand: each pass is an arc event the arcs principle checks).
//
//   "roofScene": { "step": "Roofing" | "TentToHut" | "CampBand" | "UpAStorey" | "FirstRoof",
//                  "shape": "Hut" | "Frame" | "Jetty" | "Stone",  "to": (R.d) the shape it becomes,
//                  "set": "A" | "C", "house": [x, z], "front": [x, z] (toward the camera), "side": 1 | -1, "stone": false (town A),
//                  "roofer": [x, z], "hander": [x, z], "household": ["grown", "kid", ...],
//                  "kids": [[x, z], ...] + "fence": [[x0, z0], [x1, z1]] (L.a), "neighbours": [[x, z], ...], "lineKids": [[x, z], ...],
//                  "eldest": [x, z], "dotKid": [x, z] (R.c),
//                  "look": { "roofOld": "ThatchOld", "roofNew": "Thatch", "wallOld": "Daub", "wallNew": "Plaster", "item": "Thatch" } }
//
// Doll ids: roofer, hander, home1.., kid1.. (L.a), n1.. (the line), lk1.. (the line's kids), eldest, painter / dotkid (R.c).
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using AquariumCiv.Life;
using AquariumCiv.View;
using UnityEngine;
using PropSlot = AquariumCiv.View.PropSlot;

namespace AnimBench
{
    /// <summary>#897: where a carried thing is (one leg of a plan's <see cref="RoofItem"/>, with doll ids).</summary>
    public sealed class CarryLeg
    {
        public float T0, T1;
        public RoofLegKind Kind;
        public string Doll, To;
        public Vector3 Point;
        public float Height;
    }

    public static class RoofClip
    {
        const float Sample = 0.1f;
        const int Roofer = 1, Hander = 2, Home = 100, Kid = 200, Line = 300, LineKid = 400, Eldest = 500, DotKid = 600;

        public static void Expand(Clip c, JsonObject o, bool setDuration)
        {
            var step = Clip.Enum<RoofStep>(Clip.Str(o, "step") ?? "Roofing", "roofScene.step");
            var shape = Clip.Enum<RoofShape>(Clip.Str(o, "shape") ?? "Hut", "roofScene.shape");
            var centre = o["house"] != null ? Clip.XZ(o["house"], "roofScene.house") : Vector2.zero;
            var front = o["front"] != null ? Clip.XZ(o["front"], "roofScene.front") : Vector2.down;
            int side = Clip.Int(o, "side", 1);
            bool setC = (Clip.Str(o, "set") ?? "A") == "C";
            // #897 Editor prep: "lot": {"era": "Village" | "Town", "look": 0 | 1, "w", "d"} draws the house as the game's looks do on dev (set A/C,
            // the lot's fit, #935's walls, the roof lift: HouseLookFrames); without it, the approved houses.py shapes (RoofHouse.Of).
            var lot = o["lot"] as JsonObject;
            var hset = setC ? AquariumCiv.Sim.Settle.HouseSet.C : AquariumCiv.Sim.Settle.HouseSet.A;
            var lotEra = lot != null ? Clip.Enum<AquariumCiv.Sim.Era>(Clip.Str(lot, "era") ?? "Village", "roofScene.lot.era") : AquariumCiv.Sim.Era.Village;
            int lotLook = lot != null ? Clip.Int(lot, "look", 0) : 0;
            float lotW = lot != null ? Clip.Num(lot, "w", 0.41f) : 0f, lotD = lot != null ? Clip.Num(lot, "d", 0.46f) : 0f;
            var house = lot != null ? HouseLookFrames.House(hset, lotEra, lotLook, lotW, lotD, centre, front, side) : RoofHouse.Of(shape, centre, front, side);
            var cast = new RoofCast { roofer = Roofer, hander = Hander, seed = Clip.Int(o, "seed", 897) };
            var starts = new Dictionary<int, Vector2>();
            var kids = new HashSet<int>();
            cast.rooferAt = o["roofer"] != null ? Clip.XZ(o["roofer"], "roofScene.roofer") : house.Ground(-0.2f, 0.4f);
            cast.handerAt = o["hander"] != null ? Clip.XZ(o["hander"], "roofScene.hander") : house.Ground(0.3f, 0.4f);
            starts[Roofer] = cast.rooferAt; starts[Hander] = cast.handerAt;
            if (o["household"] is JsonArray hh)
                foreach (var x in hh)
                {
                    int k = Home + cast.household.Count; bool kid = x.GetValue<string>() == "kid";
                    cast.household.Add(k); cast.householdKid.Add(kid); starts[k] = house.DoorAt; if (kid) kids.Add(k);
                }
            if (o["kids"] is JsonArray ks)
                foreach (var x in ks) { int k = Kid + cast.kids.Count; var at = Clip.XZ(x, "roofScene.kids[]"); cast.kids.Add(k); cast.kidSeats.Add(at); starts[k] = at; kids.Add(k); }
            if (o["neighbours"] is JsonArray ns)
                foreach (var x in ns) { int k = Line + cast.neighbours.Count; var at = Clip.XZ(x, "roofScene.neighbours[]"); cast.neighbours.Add(k); cast.neighboursAt.Add(at); starts[k] = at; }
            if (o["lineKids"] is JsonArray lk)
                foreach (var x in lk) { int k = LineKid + cast.lineKids.Count; var at = Clip.XZ(x, "roofScene.lineKids[]"); cast.lineKids.Add(k); cast.lineKidsAt.Add(at); starts[k] = at; kids.Add(k); }
            if (o["eldest"] != null) { cast.eldest = Eldest; cast.eldestAt = Clip.XZ(o["eldest"], "roofScene.eldest"); starts[Eldest] = cast.eldestAt; }
            if (o["dotKid"] != null) { cast.dotKid = DotKid; cast.dotKidAt = Clip.XZ(o["dotKid"], "roofScene.dotKid"); starts[DotKid] = cast.dotKidAt; kids.Add(DotKid); }
            JsonArray fence = o["fence"] as JsonArray;
            if (fence != null && fence.Count == 2)
            {
                var a = Clip.XZ(fence[0], "roofScene.fence[0]"); var b = Clip.XZ(fence[1], "roofScene.fence[1]");
                cast.fenceFace = house.RoofXZ(house.StandU, 0.4f);
                c.Objects.Add(new ObjectSpec { Id = "fence", Kind = "fence", Pos = new Vector3(a.x, 0f, a.y), Radius = 0.01f, State = { ["x1"] = b.x, ["z1"] = b.y, ["top"] = VillageGeo.FenceTop } });
            }

            CampScene s; RoofPlan plan;
            switch (step)
            {
                case RoofStep.Roofing: s = HouseUpgradeScenes.Roofing(cast, house, Clip.Bool(o, "stone", false), 0f, out plan); break;
                case RoofStep.TentToHut: s = HouseUpgradeScenes.TentToHut(cast, house, setC, 0f, out plan); break;
                case RoofStep.CampBand: s = HouseUpgradeScenes.CampBand(cast, house.centre, house.front, 0f, out plan); break;
                case RoofStep.UpAStorey:
                    var to = Clip.Enum<RoofShape>(Clip.Str(o, "to") ?? "Jetty", "roofScene.to");
                    s = HouseUpgradeScenes.UpAStorey(cast, house, lot != null ? HouseLookFrames.House(hset, AquariumCiv.Sim.Era.Town, 0, lotW, lotD, centre, front, side) : RoofHouse.Of(to, centre, front, side), 0f, out plan); break;
                default: s = HouseUpgradeScenes.FirstRoof(cast, house, 0f, out plan); break;
            }
            if (setDuration) c.Duration = s.Length + 0.5f;
            c.Roof = plan;

            // the dolls, in the scene's member order
            var ids = new string[s.Count];
            for (int m = 0; m < s.Count; m++) ids[m] = IdOf(s.keys[m], step);
            for (int m = 0; m < s.Count; m++)
            {
                int key = s.keys[m];
                var d = new DollSpec { Id = ids[m], Role = ids[m], Kid = kids.Contains(key), Seed = 897 * 7 + key * 13, Camp = step == RoofStep.CampBand || step == RoofStep.TentToHut };
                d.Phase = Bench.Hash01(d.Seed, 5) * 37f;
                Fill(c, s, plan, m, starts.TryGetValue(key, out var st) ? st : house.DoorAt, d);
                c.Dolls.Add(d);
            }

            // the house and its look
            var look = new Dictionary<string, string>();
            if (o["look"] is JsonObject lk2) foreach (var kv in lk2) look[kv.Key] = kv.Value.GetValue<string>();
            AddHouse(c, plan, step, look);
            AddLadder(c, plan);
            if (plan.pileStart > 0 || step != RoofStep.CampBand) AddPile(c, plan, look);
            for (int i = 0; i < plan.items.Count; i++) AddItem(c, plan, plan.items[i], i, ids, look);
            // the hits' targets: a marker each, there from the hit on (a strip, a wall panel, a stone panel, a post, an arc of the band)
            for (int i = 0; i < plan.hits.Count; i++)
            {
                var h = plan.hits[i];
                string id = TargetId(h);
                if (c.Object(id) != null) continue;
                c.Objects.Add(new ObjectSpec { Id = id, Kind = "marker", Pos = h.at, Radius = 0.035f, ShowAt = h.time });
            }
        }

        static string IdOf(int key, RoofStep step)
        {
            if (key == Roofer) return step == RoofStep.CampBand ? "painter" : "roofer";
            if (key == Hander) return "hander";
            if (key >= DotKid) return "dotkid";
            if (key >= Eldest) return "eldest";
            if (key >= LineKid) return "lk" + (key - LineKid + 1);
            if (key >= Line) return "n" + (key - Line + 1);
            if (key >= Kid) return "kid" + (key - Kid + 1);
            return "home" + (key - Home + 1);
        }

        public static string TargetId(RoofHit h) => h.what switch
        {
            UpgradeFx.Strip => "strip" + h.index, UpgradeFx.Panel => "panel" + h.index, UpgradeFx.Stone => "stone" + h.index,
            UpgradeFx.Storey => "storey" + h.index, UpgradeFx.BandArc => "arc" + h.index, UpgradeFx.Dot => "dot" + h.index,
            UpgradeFx.WallPart => "wall" + h.index, UpgradeFx.Daub => "daub" + h.index, UpgradeFx.StripOff => "off" + h.index,
            _ => h.what.ToString().ToLowerInvariant() + h.index,
        };

        static void AddHouse(Clip c, RoofPlan plan, RoofStep step, Dictionary<string, string> look)
        {
            var h = plan.house; var a = plan.after;
            var spec = new ObjectSpec { Id = step == RoofStep.CampBand ? "tent" : "house", Kind = step == RoofStep.CampBand ? "camptent" : "house", Pos = new Vector3(h.centre.x, 0f, h.centre.y), Radius = 0.2f };
            spec.Yaw = Mathf.Atan2(h.front.x, h.front.y) * Mathf.Rad2Deg;
            foreach (var kv in look) spec.Look[kv.Key] = kv.Value;
            var st = spec.State;
            st["w"] = h.w; st["d"] = h.d; st["eave"] = h.eave; st["rise"] = h.rise; st["over"] = h.over; st["thick"] = h.thick + h.lift; st["doorU"] = h.doorU;
            st["e1"] = a.eave; st["rise1"] = a.rise; st["thick1"] = a.thick + a.lift; st["over1"] = a.over;
            st["mode"] = step switch { RoofStep.TentToHut => 1f, RoofStep.UpAStorey => 2f, _ => 0f };
            spec.Drive = (t, state) =>
            {
                state["strips"] = plan.Count(UpgradeFx.Strip, t);
                state["oldOff"] = plan.Count(UpgradeFx.StripOff, t);
                state["panels"] = plan.Count(UpgradeFx.Panel, t);
                for (int i = 0; i < 3; i++) { float at = plan.When(UpgradeFx.Panel, i); state["wipe" + i] = at < 0f || t < at ? 0f : Mathf.Clamp01((t - at) / RoofGeo.Wipe); } // each panel's colour wipes top to bottom
                state["stone"] = plan.Count(UpgradeFx.Stone, t);
                state["storey"] = plan.Count(UpgradeFx.Storey, t);
                state["walls"] = plan.Count(UpgradeFx.WallPart, t);
                state["daub"] = plan.Count(UpgradeFx.Daub, t);
                for (int k = 0; k < 2; k++) { float at = plan.When(UpgradeFx.Daub, k); state["daub" + k] = at >= 0f && t >= at ? 1f : 0f; } // each half by its own mark
                state["done"] = plan.doneAt >= 0f && t >= plan.doneAt ? 1f : 0f;
                state["arcs"] = plan.Count(UpgradeFx.BandArc, t);
                state["pelt"] = plan.Count(UpgradeFx.PeltUp, t);
                state["hurdle"] = plan.Count(UpgradeFx.HurdleUp, t);
                state["dots"] = plan.Count(UpgradeFx.Dot, t);
                float slump = plan.When(UpgradeFx.TentSlump);
                state["slump"] = slump < 0f ? 0f : Mathf.Clamp01((t - slump) / 0.8f);
                state["tentGone"] = plan.Count(UpgradeFx.TentGone, t);
                // the insides (owner 2026-12-04): render.py draws the rafters and the dark inside from these alone
                var sh = plan.Shell(t);
                state["rafters"] = sh.rafters;
                state["inside"] = (float)sh.inside;
                state["roofOn"] = sh.roof;
                state["popBand"] = sh.popBand;
                state["popScale"] = sh.popScale;
                return true;
            };
            c.Objects.Add(spec);
            if (step == RoofStep.TentToHut)
            {   // R.b: the camp tent that stood here (it slumps, is rolled up and is gone)
                var tent = new ObjectSpec { Id = "tent", Kind = "camptent", Pos = spec.Pos, Yaw = spec.Yaw, Radius = HouseUpgradeScenes.TentR };
                tent.Drive = (t, state) =>
                {
                    float slump = plan.When(UpgradeFx.TentSlump);
                    state["slump"] = slump < 0f ? 0f : Mathf.Clamp01((t - slump) / 0.8f);
                    state["tentGone"] = plan.Count(UpgradeFx.TentGone, t);
                    return state["tentGone"] < 0.5f;
                };
                c.Objects.Add(tent);
            }
        }

        static void AddLadder(Clip c, RoofPlan plan)
        {
            if (plan.ladderUp < 0f) return;
            var h = plan.house;
            var spec = new ObjectSpec { Id = "ladder", Kind = "ladder", Pos = new Vector3(plan.ladderFoot.x, 0f, plan.ladderFoot.y), Radius = 0.02f };
            float len = new Vector2(plan.ladderTopY, (plan.ladderFoot - plan.ladderTop).magnitude).magnitude;
            // lying on the pile (along the wall) before it is lifted
            var l0 = plan.ladderLies - h.Along * (len * 0.5f); var l1 = plan.ladderLies + h.Along * (len * 0.5f);
            var st = spec.State;
            st["tx"] = plan.ladderTop.x; st["ty"] = plan.ladderTopY; st["tz"] = plan.ladderTop.y;
            st["lx0"] = l0.x; st["lz0"] = l0.y; st["lx1"] = l1.x; st["lz1"] = l1.y; st["ly"] = 0.075f;
            st["rungs"] = Mathf.Max(2, Mathf.RoundToInt(plan.ladderTopY / RoofGeo.RungUp));
            spec.Drive = (t, state) =>
            {
                state["raise"] = plan.ladderLift < 0f || t < plan.ladderLift ? 0f : Mathf.Clamp01((t - plan.ladderLift) / Mathf.Max(0.05f, plan.ladderUp - plan.ladderLift));
                return true;
            };
            c.Objects.Add(spec);
        }

        static void AddPile(Clip c, RoofPlan plan, Dictionary<string, string> look)
        {
            var spec = new ObjectSpec { Id = "pile", Kind = "pile", Pos = new Vector3(plan.pileAt.x, 0f, plan.pileAt.y), Radius = 0.05f };
            spec.Yaw = Mathf.Atan2(plan.house.front.x, plan.house.front.y) * Mathf.Rad2Deg;
            foreach (var kv in look) spec.Look[kv.Key] = kv.Value;
            spec.Drive = (t, state) => { state["n"] = plan.PileAt(t); return true; };
            c.Objects.Add(spec);
        }

        static void AddItem(Clip c, RoofPlan plan, RoofItem it, int i, string[] ids, Dictionary<string, string> look)
        {
            var spec = new ObjectSpec { Id = "item" + (i + 1), Kind = "item", Radius = 0.025f * it.scale, Legs = new List<CarryLeg>() };
            foreach (var kv in look) spec.Look[kv.Key] = kv.Value;
            spec.State["kind"] = it.kind; spec.State["scale"] = it.scale;
            foreach (var l in it.legs)
            {
                string to = l.kind == RoofLegKind.Pass && l.toMember >= 0 ? ids[l.toMember] : null;
                spec.Legs.Add(new CarryLeg { T0 = l.from, T1 = l.to, Kind = l.kind, Doll = l.kind is RoofLegKind.Held or RoofLegKind.Pass ? ids[l.member] : null, To = to, Point = l.at, Height = l.h });
                if (l.kind == RoofLegKind.Pass) c.ArcEvents.Add(new ArcEvent { Object = spec.Id, By = ids[l.member], Target = to ?? "pile", T0 = l.from, T1 = l.to }); // R.d's old bundles land on the pile
            }
            if (it.legs.Count > 0 && it.legs[0].kind == RoofLegKind.Pile) spec.Pos = it.legs[0].at;
            c.Objects.Add(spec);
        }

        /// <summary>The member's parts as 0.1 s segments (DuckClip.Fill's rule); a segment over one of the member's hits aims at its marker.</summary>
        static void Fill(Clip c, CampScene s, RoofPlan plan, int m, Vector2 start, DollSpec d)
        {
            var pos = start;
            float end = Math.Max(c.Duration, s.Length) + 1f;
            var parts = s.parts[m];
            CampPart last = null;
            var cuts = new List<float>();
            for (float t = 0f; t < end - 1e-4f; t += Sample) cuts.Add(t);
            foreach (var p in parts) { cuts.Add(p.from); cuts.Add(p.to); }
            var hits = plan.hits.FindAll(h => h.member == m);
            foreach (var h in hits) { cuts.Add(h.time - 0.05f); cuts.Add(h.time + h.len + 0.05f); }
            cuts.Add(end);
            cuts.Sort();
            for (int ci = 0; ci + 1 < cuts.Count; ci++)
            {
                float t = cuts[ci], b = cuts[ci + 1];
                if (b - t < 1e-4f) continue;
                CampPart part = null;
                foreach (var p in parts) if (t + 1e-4f >= p.from && t + 1e-4f < p.to) { part = p; break; }
                part ??= last;
                if (part == null) { d.Segments.Add(Still(t, b, pos)); continue; }
                last = part;
                var to = Vector2.MoveTowards(pos, part.pos, part.speed * (b - t));
                bool moving = (to - pos).sqrMagnitude > 1e-10f;
                var seg = new Segment { T0 = t, T1 = b, From = pos, To = to, Steps = 1, StepSeconds = 4f, Prop = part.prop, Slot = part.slot };
                if (moving) { seg.Activity = part.run ? ActivityKind.RunOver : ActivityKind.Walk; seg.Style = part.style == DollStyle.Hidden ? DollStyle.Hidden : DollStyle.Walk; }
                else { seg.Activity = ActivityKind.Watch; seg.Style = part.style; }
                if (part.style == DollStyle.Hidden) seg.Hidden = true;
                seg.Face = new FaceSpec { Kind = FaceKind.Point, Point = part.face };
                if (part.pose != null && (!moving || part.poseWalking))
                {
                    var fn = part.pose; float off = t - part.from, len = part.Len;
                    seg.Pose = (ref DollPose p, float into, float l) => fn(ref p, into + off, len);
                }
                foreach (var h in hits) if (t < h.time + h.len + 0.04f && b > h.time - 0.04f) seg.Target = TargetId(h);
                if (Math.Abs(part.from - t) < 1e-3f) seg.Label = part.style + (part.pose != null ? "+pose" : "");
                d.Segments.Add(seg);
                pos = to;
            }
            if (d.Segments.Count > 0) d.Segments[d.Segments.Count - 1].EndBeat = true;
        }

        static Segment Still(float a, float b, Vector2 at) => new Segment { T0 = a, T1 = b, From = at, To = at, Activity = ActivityKind.Watch, Style = DollStyle.Stand, Steps = 1, StepSeconds = 4f };
    }
}
