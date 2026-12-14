using System.Collections;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>fb4 #566 on the real Slice scene: one feather pole however many feather answers, and whoever prays there faces it
    /// (#989: watched over a day as played, not sent by the "pray now" cheat). FeatherPoleShots is gone (#989: shots of a signed-off round).</summary>
    [Category("FeatherPolePlay")]
    public class FeatherPolePlayTests : PlayTestBase
    {
        static int PolesInScene() =>
            ConsequencePropsView.Instance.Standing.Count(kv => kv.Value != null && kv.Value.name.StartsWith("Consequence_feather"));

        /// <summary>#989 (tests watch life): one feather pole however many feather answers; then a view day as played, nobody sent (no
        /// PrayNow cheat). Whoever prays by the pole is judged on facing it; whether anyone prayed there today is logged.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator OnePole_AndWhoeverPraysThereFacesIt()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, seed: 4242);
            var sim = GameClock.Instance.ActiveSim;
            var pv = PeopleView.Find();
            Assert.IsNotNull(pv);

            ConsequenceCheats.PlaceEvery();
            yield return Frames(20);
            Assert.AreEqual(1, PolesInScene(), "exactly one feather pole stands after every answer asked for a feather");
            Assert.IsTrue(sim.FeatherPoleSpot(out float px, out float pz), "the pole has a spot");
            var pole = new Vector2(px, pz);
            PeopleView.DebugSetHour(8f);
            yield return Frames(4);

            int frames = 0, near = 0; bool faced = false; float bestDot = -9f; var who = new System.Collections.Generic.HashSet<int>();
            yield return WatchDays(1f, v =>
            {
                foreach (var a in v.Activities)
                {
                    if (a.kind != ActivityKind.Pray) continue;
                    frames++; who.Add(a.who.Key);
                    if (v.IsWalking(a.who) || !v.TryGetDollPosition(a.who, out var at) || (at - pole).magnitude > 1f) continue;
                    near++;
                    if (v.TryGetDollFacing(a.who, out var fwd)) { float dot = Vector2.Dot(fwd.normalized, (pole - at).normalized); bestDot = Mathf.Max(bestDot, dot); faced |= dot > 0.6f; }
                }
                return true;
            });
            Debug.Log($"[feather pole] a day as played: {who.Count} prayed ({frames} frames), {near} frames stopped by the pole, faced it {faced} (best dot {bestDot:0.00}){(near == 0 ? "; nobody prayed by the pole today (logged)" : "")}");
            if (near > 0) Assert.IsTrue(faced, $"whoever prays by the pole faces it (frames by it {near}, best facing dot {bestDot:0.00})");
            Assert.AreEqual(1, PolesInScene(), "still one pole");
            AssertNoErrors("feather pole");
        }
    }
}
