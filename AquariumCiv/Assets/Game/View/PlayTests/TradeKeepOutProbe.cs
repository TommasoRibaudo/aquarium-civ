using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>Tester 2026-12-07 probe: who stands inside the town workshop's house or the guildhall's body (the drawn verts above y 0.30,
    /// their lot-local box, its inner 80 %), and why (activity, place, plan spot). Logs [keepout] lines; shots in Temp/agent/keepout-*.png.</summary>
    [Explicit("probe: run by hand"), Category("TradeKeepOutProbe")]
    public class TradeKeepOutProbe : PlayTestBase
    {
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator LivingTown() { yield return Probe(true, 9f, "living"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator OldTown() { yield return Probe(false, 9.5f, "old"); }

        IEnumerator Probe(bool living, float hour, string tag)
        {
            yield return OpenBox(BoxStage.Town, 7, living);
            PeopleView.DebugSetHour(hour);
            yield return Frames(30);
            var bodies = new List<(PieceData p, Vector2 min, Vector2 max)>();
            var boxesOf = new Dictionary<PieceData, List<Vector4>>();
            foreach (var p in Box.layout.pieces)
            {
                if (p.era < Era.Village || !(p.kind == PieceKind.Workshop || p.kind == PieceKind.Guildhall || p.kind == PieceKind.Shop || p.kind == PieceKind.Bakery || p.kind == PieceKind.Smithy)) continue;
                var mb = new MeshBuilder(1);
                Pieces.Draw(mb, p, q => q);
                var mn = new Vector2(99, 99); var mx = new Vector2(-99, -99);
                foreach (var v in mb.verts) if (v.y > 0.30f) { mn = Vector2.Min(mn, new Vector2(v.x, v.z)); mx = Vector2.Max(mx, new Vector2(v.x, v.z)); }
                bodies.Add((p, mn, mx));
                var bx = new List<Vector4>(); PeopleView.TradeBodyBoxes(p, bx); boxesOf[p] = bx;
                Debug.Log($"[keepout] {tag} {p.kind} {p.era} lot {p.w:0.000}x{p.d:0.000} at ({p.x:0.00},{p.z:0.00}) yaw {p.yaw:0} body x {mn.x:0.000}..{mx.x:0.000} z {mn.y:0.000}..{mx.y:0.000}");
            }
            var pv = PeopleView.Find();
            int inBox = 0;
            var seen = new Dictionary<string, int>();
            var first = new Dictionary<string, string>();
            float t0 = Time.realtimeSinceStartup;
            int frames = 0; bool midShot = false;
            var hist = new Dictionary<int, Queue<string>>();
            while (Time.realtimeSinceStartup - t0 < 40f)
            {
                frames++;
                var acts = pv.Activities.ToList();
                foreach (var a in acts)
                {
                    if (frames % 3 == 0)
                    {
                        if (!hist.TryGetValue(a.who.Key, out var qh)) hist[a.who.Key] = qh = new Queue<string>();
                        bool shown = pv.TryGetDollFeet(a.who, out _);
                        string hk = "";
                        var aa = a;
                        if (PeopleView.StagedSpot != null && PeopleView.StagedSpot(aa, pv.Now, out float sx, out float sz, out _)) hk += $" staged({sx:0.00},{sz:0.00})";
                        if (PeopleView.LifeSpot != null && PeopleView.LifeSpot(aa, pv.Now, out sx, out sz, out _)) hk += $" life({sx:0.00},{sz:0.00})";
                        if (PeopleView.TellerSpot != null && PeopleView.TellerSpot(aa, pv.Now, out sx, out sz, out _)) hk += $" teller({sx:0.00},{sz:0.00})";
                        if (pv.Planner.PositionAt(a.who, pv.Now, out sx, out sz)) hk += $" planAt({sx:0.00},{sz:0.00})";
                        hk += $" tent {a.tent} hunt {a.hunt} enRoute {a.enRoute} moment {StagedMoments.PlayingMoment(GameClock.Instance.ActiveSim)?.kind}";
                        qh.Enqueue($"f{frames} shown {shown} mv {a.moving}{hk} {pv.DebugSpotOf(a.who)}"); if (qh.Count > 12) qh.Dequeue();
                    }
                    if (!pv.TryGetDollFeet(a.who, out var w)) continue;
                    var l = Box.Root.InverseTransformPoint(w);
                    foreach (var (p, mn, mx) in bodies)
                    {
                        foreach (var b in boxesOf[p])
                        {
                            var qb = Quaternion.Inverse(Quaternion.Euler(0f, p.yaw, 0f)) * new Vector3(l.x - b.x, 0f, l.z - b.y);
                            if (Mathf.Abs(qb.x) < b.z - 0.005f && Mathf.Abs(qb.z) < b.w - 0.005f) { inBox++; Debug.Log($"[keepout] {tag} INBOX {p.kind} {a.who.Key} {a.kind}@{a.place.kind} {pv.DebugSpotOf(a.who)}"); }
                        }
                        var q = Quaternion.Inverse(Quaternion.Euler(0f, p.yaw, 0f)) * new Vector3(l.x - p.x, 0f, l.z - p.z);
                        var c = (mn + mx) / 2f; var h = (mx - mn) * 0.4f;
                        if (Mathf.Abs(q.x - c.x) > h.x || Mathf.Abs(q.z - c.y) > h.y) continue;
                        string key = $"{p.kind}@({p.x:0.00},{p.z:0.00}) {a.who.Key} {a.kind}@{a.place.kind}";
                        seen.TryGetValue(key, out int n); seen[key] = n + 1;
                        if (n == 0) { first[key] = $"local ({q.x:0.000},{q.z:0.000}) moving {a.moving} | {pv.DebugSpotOf(a.who)}"; if (hist.TryGetValue(a.who.Key, out var hq)) Debug.Log($"[keepout] HIST {key} || " + string.Join(" || ", hq)); }
                    }
                }
                if (!midShot && Time.realtimeSinceStartup - t0 > 12f)
                {
                    midShot = true;
                    foreach (var (p, _, _) in bodies.Where(b => b.p.kind == PieceKind.Workshop || b.p.kind == PieceKind.Guildhall))
                        yield return Close($"keepout-{tag}-mid-{p.kind}-{p.x:0.00}", p, 0.16f);
                }
                yield return null;
            }
            Debug.Log($"[keepout] {tag}: {frames} frames, {seen.Count} inside the 80% box, {inBox} doll-frames inside a body box");
            foreach (var kv in seen.OrderByDescending(k => k.Value)) Debug.Log($"[keepout] {tag} IN {kv.Value} f: {kv.Key} :: {first[kv.Key]}");
            foreach (var (p, _, _) in bodies.Where(b => b.p.kind == PieceKind.Workshop || b.p.kind == PieceKind.Guildhall))
                yield return Close($"keepout-{tag}-{p.kind}-{p.x:0.00}", p, 0.16f);
        }

        IEnumerator Close(string name, PieceData at, float zoom)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom);
            rig.minZoom = 0.1f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.15f, at.z));
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name.Replace(',', '_'));
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
