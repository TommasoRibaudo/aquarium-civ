using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #878 (B91): every B91.10 cheat name the panel shows maps to a beat (SmokeTanBeats.UseOf), BeatHook is set, and every use builds a scene
    /// of its own use on the bench lot from a full cast (SmokeTanDirector.Build, what CampLife.SmokeTanUses starts).
    /// </summary>
    public class SmokeTanBeatHookTests
    {
        static IEnumerable<string> PanelNames() => CampCheats.SmokehouseUses.Concat(CampCheats.TanneryUses).Append("Town comes: the racks move");

        [Test]
        public void EveryPanelNameMapsToABeat_AndTheHookIsSet()
        {
            Assert.IsNotNull(CampCheats.BeatHook, "BeatHook plays the beats");
            foreach (var name in PanelNames()) Assert.IsTrue(SmokeTanBeats.UseOf.ContainsKey(name), $"'{name}' has a beat");
            Assert.AreEqual(PanelNames().Count(), SmokeTanBeats.UseOf.Count, "no beat without its cheat");
            foreach (var use in SmokeTanBeats.UseOf.Values) Assert.IsTrue(SmokeTanDirector.IsSmokeTan(use), $"{use} is a B91 use");
        }

        static SmokeTanCast Cast(CampUse u, int which)
        {
            var lot = SmokeTanLot.Bench;
            return new SmokeTanCast
            {
                a = 1, b = 2, aAt = new Vector2(-0.5f, -0.5f), bAt = new Vector2(0.5f, -0.5f),
                kids = new[] { 11, 12, 13 }, kidsAt = new[] { new Vector2(-0.6f, -0.4f), new Vector2(-0.65f, -0.45f), new Vector2(-0.7f, -0.4f) },
                n = 4, which = which, store = new Vector2(0f, -0.8f), rack = new Vector2(-0.9f, 0.3f), along = Vector2.right, to = lot.At(0.42f, -0.34f),
            };
        }

        [Test]
        public void EveryUseBuildsItsScene()
        {
            foreach (var kv in SmokeTanBeats.UseOf)
                foreach (int which in kv.Value == CampUse.RacksGo ? new[] { 0, 1, 2 } : new[] { 0 })
                {
                    var u = SmokeTanDirector.Build(kv.Value, SmokeTanLot.Bench, Cast(kv.Value, which), 5f);
                    Assert.IsNotNull(u, $"'{kv.Key}' ({kv.Value}, {which}) builds");
                    Assert.AreEqual(kv.Value, u.scene.use, kv.Key);
                    Assert.Greater(u.scene.Length, 0.5f, $"'{kv.Key}' plays a while");
                    Assert.Greater(u.scene.keys.Count, 0, $"'{kv.Key}' has a cast");
                    var (grown, kids) = SmokeTanDirector.Needs(kv.Value, which);
                    Assert.GreaterOrEqual(u.scene.keys.Count, Mathf.Min(grown + kids, 2), $"'{kv.Key}' casts what it needs");
                }
        }
    }
}
