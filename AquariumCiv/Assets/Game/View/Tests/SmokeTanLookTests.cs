using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #878 (B91): the town's smokehouse B and tannery B (PiecesSmokeTan.cs), in set A and set C colours, stay inside every lot the
    /// encyclopedia gives them, light their windows at night (dark by day), keep to the town trade budget, and every B91.11 spot the beats
    /// stand at lies on the lot. The same sweep runs offline: <c>Tools/HouseBench</c> <c>smoketan</c>.
    /// </summary>
    public class SmokeTanLookTests
    {
        const float Margin = 0.004f;

        static IEnumerable<(Pieces.SmokeTanLook look, LotKind kind, HouseSet set)> Every()
        {
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
            {
                yield return (Pieces.SmokeTanLook.Smokehouse, LotKind.Smokehouse, set);
                yield return (Pieces.SmokeTanLook.Tannery, LotKind.Tannery, set);
            }
        }

        static IEnumerable<(float w, float d)> Corners(LotKind k)
        {
            var s = Encyclopedia.Of(k);
            foreach (float w in new[] { s.wMin, s.wMax })
                foreach (float d in new[] { s.dMin, s.dMax })
                    yield return (w, d);
        }

        [Test]
        public void BothBuildingsStayInsideTheirLots()
        {
            var fails = new List<string>();
            int drawn = 0;
            foreach (var (look, kind, set) in Every())
                foreach (var (w, d) in Corners(kind))
                {
                    var mb = new MeshBuilder();
                    Pieces.DrawSmokeTan(mb, look, set, w, d, 11);
                    drawn++;
                    float worst = 0f; Vector3 at = default;
                    foreach (var v in mb.verts)
                    {
                        if (v.y < 0.001f) continue; // the footing under the ground
                        float past = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(v.z - d / 2f, -d / 2f - v.z));
                        if (past > worst) { worst = past; at = v; }
                    }
                    if (worst > Margin) fails.Add($"{look} set {set} on {w:0.000} x {d:0.000}: {worst:0.000} u past the lot at {at}");
                    if (mb.VertexCount > Pieces.TownTradeVertexBudget) fails.Add($"{look} set {set}: {mb.VertexCount} vertices (budget {Pieces.TownTradeVertexBudget})");
                }
            Assert.AreEqual(16, drawn);
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        [Test]
        public void WindowsAreDarkByDayAndLitAtNight()
        {
            foreach (var (look, _, set) in Every())
            {
                var mb = new MeshBuilder();
                Pieces.DrawSmokeTan(mb, look, set, 0.46f, 0.40f, 11);
                int windows = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                    if (mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f) windows++;
                Assert.Greater(windows, 0, $"{look} set {set}: a window dark by day, lit at night");
            }
        }

        [Test]
        public void EverySpotIsOnTheLot()
        {
            foreach (SmokeTanSpots.Smoke s in System.Enum.GetValues(typeof(SmokeTanSpots.Smoke)))
            {
                var p = SmokeTanSpots.Of(s);
                Assert.That(Mathf.Abs(p.x) <= SmokeTanSpots.DesignW / 2f && Mathf.Abs(p.z) <= SmokeTanSpots.DesignD / 2f, $"smokehouse {s} at {p.x}, {p.z}");
            }
            foreach (SmokeTanSpots.Tan s in System.Enum.GetValues(typeof(SmokeTanSpots.Tan)))
            {
                var p = SmokeTanSpots.Of(s);
                Assert.That(Mathf.Abs(p.x) <= SmokeTanSpots.DesignW / 2f && Mathf.Abs(p.z) <= SmokeTanSpots.DesignD / 2f, $"tannery {s} at {p.x}, {p.z}");
            }
        }
    }
}
