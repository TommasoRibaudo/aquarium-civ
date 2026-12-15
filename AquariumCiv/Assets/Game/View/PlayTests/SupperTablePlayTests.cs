// #986 (animation-specs B93, signed off 2026-12-12): the village supper at the long table in the real box (PlayMode; the ticket tier:
// bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.SupperTablePlayTests||b93").
// - PotNight_SomeEatAtTheLongTable (#989, watched): the village as played, its pick the pot, two view days: some eat at the long table;
//   the seats, the fire and the embers are logged.
// - TheTableIsPutAway_AndComesOutForItsCarry: owner 2026-12-13 "the table needs to be put away": on a plain day it is in (a long table
//   the camp chose is held back; the village's own life on, #989); the carry-out cheat sets it at its place (the camp's long table stands at that same spot); the put-away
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
            CampLife.OnlyCheats = false; // #989: the cheats play in a village that lives
            PeopleView.DebugSetHour(10f);
            yield return Frames(3);
        }

        /// <summary>#989 (was: the clock jumped to 18.5 h, then "at least 3 at the table, none at a fire" within 30 s): the village as played,
        /// its supper pick set to the pot this morning (the state, not a scene), watched two view days. Over the pot nights watched some eat at
        /// the long table; how many, how many settle on a seat and how many eat at a fire is logged.</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator PotNight_SomeEatAtTheLongTable()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village);
            var sim = GameClock.Instance.Sim;
            if (!SupperTable.For(sim, out var t)) Assert.Inconclusive("the village box has no room for the long table");
            var pv = PeopleView.Find(); var camp = pv.Camp;
            PeopleView.DebugSetHour(8f);
            sim.DebugSupper(SupperPick.Pot);
            int potFrames = 0, maxAtTable = 0, settled = 0, onSeat = 0, atFire = 0, tableOut = 0;
            float maxEmbers = 0f;
            yield return WatchDays(2f, v =>
            {
                if (sim.SupperOn(sim.State.month) != SupperPick.Pot) return true;
                int atTable = 0;
                foreach (var a in v.Activities)
                {
                    if (a.kind != ActivityKind.Eat) continue;
                    if (a.place.kind == PlaceKind.Fire) atFire++;
                    if (a.place.kind != PlaceKind.SupperTable) continue;
                    atTable++;
                    if (a.moving || a.enRoute || !v.TryGetDollPosition(a.who, out var pos)) continue; // the doll's stand spot, not its feet
                    settled++;
                    for (int i = 0; i < SupperTable.Rows(t) * 2 + 12; i++)
                    {
                        SupperTable.Seat(t, i, out float x, out float z, out _, out _, out _);
                        if ((new Vector2(x, z) - pos).magnitude < 0.06f) { onSeat++; break; }
                    }
                }
                if (atTable > 0) { potFrames++; if (camp.SupperTableStandingNow) tableOut++; }
                maxAtTable = Mathf.Max(maxAtTable, atTable);
                maxEmbers = Mathf.Max(maxEmbers, camp.SupperEmbers);
                return true;
            });
            Debug.Log($"[B93] pot nights watched: up to {maxAtTable} eat at the table at once over {potFrames} frames (table out in {tableOut}); " +
                $"settled eater-frames {settled}, on a seat {onSeat}; eater-frames at a fire {atFire}; embers up to {maxEmbers:0.00}");
            Assert.Greater(maxAtTable, 0, "some eat at the long table over the pot nights watched");
            AssertNoErrors("pot nights");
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
