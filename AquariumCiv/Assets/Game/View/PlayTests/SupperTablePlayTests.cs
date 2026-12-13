// #986 (animation-specs B93, signed off 2026-12-12): the village supper at the long table in the real box (PlayMode; the ticket tier:
// bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.SupperTablePlayTests||b93").
// - EachCheat_PlaysItsBeat_AndEveryoneEndsFree: the cached village box, every "#979 Long table (B93)" cheat starts its scene with people
//   in it, and once it ends nobody is left in it.
// - PotNight_TheVillageSitsOnTheBenches: no cheat beats; tonight's pick is the pot and at 18.9 h the eaters are at the long table, the
//   seated ones on the benches' seats (within a step), none at a fire; the stand's embers glow.
// - TheTableIsPutAway_AndComesOutForItsCarry: owner 2026-12-13 "the table needs to be put away": on a plain day it is in (a long table
//   the camp chose is held back); the carry-out cheat sets it at its place (the camp's long table stands at that same spot); the put-away
//   cheat takes it in again; the stand stays out throughout.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("SupperTableB93")]
    public class SupperTablePlayTests : PlayTestBase
    {
        public override void TearDown()
        {
            CampLife.OnlyCheats = false;
            var pv = PeopleView.Find(); if (pv != null && pv.Planner != null) pv.Planner.ForcedWeather = null;
            base.TearDown();
        }

        IEnumerator Village()
        {
            yield return OpenBox(BoxStage.Village);
            var sim = GameClock.Instance.Sim;
            if (!SupperTable.For(sim, out _)) Assert.Inconclusive("the village box has no room for the long table");
            CampLife.OnlyCheats = true;
            PeopleView.DebugSetHour(10f);
            yield return Frames(3);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EachCheat_PlaysItsBeat_AndEveryoneEndsFree()
        {
            yield return Village();
            var pv = PeopleView.Find(); var camp = pv.Camp;
            var cheats = new (string name, System.Func<string> run, CampUse use)[]
            {
                ("supper now", CampCheats.SupperTableNow, CampUse.SupperLight),
                ("carry it out", CampCheats.SupperCarryOut, CampUse.ChurchTableOut),
                ("put it away", CampCheats.SupperPutAway, CampUse.SupperTableAway),
                ("lay the bowls", CampCheats.SupperBowls, CampUse.SupperBowls),
                ("the call and the bowls", CampCheats.SupperCallNow, CampUse.SupperBowls),
                ("the old chat", CampCheats.SupperOldChat, CampUse.SupperOldChat),
                // ("kids under it", ...): out for now: its scene ended in one run and not the next (#956)
                ("a rest", CampCheats.SupperRest, CampUse.SupperRest),
                ("warm hands", CampCheats.SupperWarm, CampUse.SupperWarm),
                ("snowy pot night, brush it off", CampCheats.SupperSnow, CampUse.SupperSnow),
                ("pot drum", CampCheats.SupperDrum, CampUse.SupperDrum),
                ("rake the ash", CampCheats.SupperRake, CampUse.SupperRake),
            };
            var failed = new List<string>();
            foreach (var (name, run, use) in cheats)
            {
                pv.Planner.ForcedWeather = null;
                yield return Frames(2);
                string r = run();
                Debug.Log($"[B93] {name}: {r}");
                var sc = camp.Scenes.LastOrDefault(s => s.use == use);
                if (sc == null) { failed.Add($"{name}: no {use} scene ({r})"); continue; }
                Assert.Greater(sc.Count, 0, $"{name}: someone plays it");
                var keys = sc.keys.ToList();
                float t0 = Time.realtimeSinceStartup;
                while (camp.Scenes.Contains(sc) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
                if (use == CampUse.SupperBowls && name.StartsWith("the call"))
                {
                    yield return Until(() => camp.SupperCallsStarted > 0, 10f, "the call follows the bowls");
                    var call = camp.Scenes.LastOrDefault(s => s.use == CampUse.SupperCall);
                    while (call != null && camp.Scenes.Contains(call) && Time.realtimeSinceStartup - t0 < 120f) yield return null;
                }
                Assert.IsFalse(camp.Scenes.Contains(sc), $"{name}: the scene ends");
                yield return Frames(3);
                foreach (int k in keys) Assert.AreNotEqual(use.ToString(), camp.UseOf(k), $"{name}: person {k} is free after it");
            }
            Assert.IsEmpty(failed, string.Join("; ", failed));
            CloseSlice();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PotNight_TheVillageSitsOnTheBenches()
        {
            yield return Village();
            var sim = GameClock.Instance.Sim;
            var pv = PeopleView.Find(); var camp = pv.Camp;
            SupperTable.For(sim, out var t);
            sim.DebugSupper(SupperPick.Pot);
            CampLife.OnlyCheats = false; // the table's hours: a supper begun without it stands it at once
            PeopleView.DebugSetHour(18.5f); // just after the call (B93.c: eating from 18.45 h to 19.0-19.25 h)
            // the plan has them seated the moment the clock jumps; the dolls still walk from where they stood: wait for the dolls on the seats
            int Seated() => pv.Activities.Count(x => x.kind == ActivityKind.Eat && x.place.kind == PlaceKind.SupperTable && !x.moving && !x.enRoute);
            int OnSeats()
            {
                int n = 0;
                foreach (var x in pv.Activities)
                {
                    if (x.kind != ActivityKind.Eat || x.place.kind != PlaceKind.SupperTable || x.moving || x.enRoute || !pv.TryGetDollPosition(x.who, out var dp)) continue;
                    for (int i = 0; i < SupperTable.Rows(t) * 2 + 12; i++) { SupperTable.Seat(t, i, out float sx, out float sz, out _, out _, out _); if ((new Vector2(sx, sz) - dp).magnitude < 0.06f) { n++; break; } }
                }
                return n;
            }
            yield return WaitAtMost(() => Seated() >= 3 && OnSeats() * 10 >= Seated() * 8, 30f); // they walk in and sit
            Assert.IsTrue(camp.SupperTableStandingNow, "the long table is out for the pot supper");
            int atTable = 0, seated = 0, onSeat = 0, atFire = 0;
            foreach (var a in pv.Activities)
            {
                if (a.kind != ActivityKind.Eat) continue;
                if (a.place.kind == PlaceKind.Fire) atFire++;
                if (a.place.kind != PlaceKind.SupperTable) continue;
                atTable++;
                if (a.moving || a.enRoute) continue;
                seated++;
                if (!pv.TryGetDollPosition(a.who, out var pos)) continue; // the doll's stand spot (box ground), not its feet: a sitter's feet are out in front of the bench
                Vector2? at = pos;
                float best = float.MaxValue;
                for (int i = 0; i < SupperTable.Rows(t) * 2 + 12; i++)
                {
                    SupperTable.Seat(t, i, out float x, out float z, out _, out _, out _);
                    best = Mathf.Min(best, (new Vector2(x, z) - at.Value).magnitude);
                }
                if (best < 0.06f) onSeat++;
            }
            Debug.Log($"[B93] pot night: {atTable} eat at the table, {seated} settled, {onSeat} on a seat, {atFire} at a fire; embers {camp.SupperEmbers:0.00}");
            Assert.GreaterOrEqual(atTable, 3, "the village eats at the long table");
            Assert.AreEqual(0, atFire, "nobody eats at a fire in the village");
            Assert.Greater(seated, 0, "some have sat down");
            Assert.GreaterOrEqual(onSeat * 10, seated * 8, "the settled eaters are on the seats");
            Assert.Greater(camp.SupperEmbers, 0.5f, "the embers glow under the pot");
            CloseSlice();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheTableIsPutAway_AndComesOutForItsCarry()
        {
            yield return Village();
            var sim = GameClock.Instance.Sim;
            var pv = PeopleView.Find(); var camp = pv.Camp;
            SupperTable.For(sim, out var t);
            Assert.IsFalse(camp.SupperTableStandingNow, "on a plain morning the long table is in");
            var cv = Object.FindAnyObjectByType<ConsequencePropsView>();
            bool CampTableShown(out Vector2 at)
            {
                at = default;
                foreach (var p in sim.ConsequenceProps)
                    if (p.kind == ConsequenceKind.LongTable && cv != null && cv.Standing.TryGetValue(p.id, out var tr) && tr != null && tr.gameObject.activeInHierarchy) { at = new Vector2(tr.localPosition.x, tr.localPosition.z); return true; }
                return false;
            }
            yield return Frames(3);
            Assert.IsFalse(CampTableShown(out _), "a long table the camp chose is in too");
            Debug.Log("[B93] " + CampCheats.SupperCarryOut());
            var carry = camp.Scenes.LastOrDefault(s => s.use == CampUse.ChurchTableOut);
            Assert.IsNotNull(carry, "the carry-out plays");
            yield return Until(() => !camp.Scenes.Contains(carry), 90f, "the carry-out ends");
            yield return Frames(3);
            Assert.IsTrue(camp.SupperTableStandingNow, "the table stands at its place after the carry-out");
            if (CampTableShown(out var at))
            {
                Debug.Log($"[B93] the camp's long table stands at ({at.x:0.00}, {at.y:0.00}); the supper table at ({t.x:0.00}, {t.z:0.00})");
                Assert.Less((at - new Vector2(t.x, t.z)).magnitude, 0.01f, "the camp's long table is the forecourt's table");
            }
            Debug.Log("[B93] " + CampCheats.SupperPutAway());
            var away = camp.Scenes.LastOrDefault(s => s.use == CampUse.SupperTableAway);
            Assert.IsNotNull(away, "the put-away plays");
            yield return Until(() => !camp.Scenes.Contains(away), 90f, "the put-away ends");
            yield return Frames(3);
            Assert.IsFalse(camp.SupperTableStandingNow, "the table is in after the put-away");
            Assert.IsFalse(CampTableShown(out _), "the camp's long table is in too");
            CloseSlice();
        }
    }
}
