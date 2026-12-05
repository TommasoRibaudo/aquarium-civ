using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#889 winter look: built things carry the built flag (UV1 = (0, MeshBuilder.BuiltFlag)) on their plain faces, so the
    /// Stylized shader can lay snow on their roofs, sills and tops; lamp windows, flames and water keep theirs, and the up-facing roof
    /// faces are among the flagged ones.</summary>
    public class WinterSnowTests
    {
        static MeshBuilder Draw(PieceKind k, Era e, int seed = 3)
        {
            var mb = new MeshBuilder();
            Pieces.Draw(mb, new PieceData { kind = k, era = e, w = 0.5f, d = 0.45f, seed = seed }, q => q);
            mb.FlagBuilt();
            return mb;
        }

        static bool Built(Vector2 l) => l.x == 0f && Mathf.Approximately(l.y, MeshBuilder.BuiltFlag);

        [Test]
        public void ACottagesRoof_IsFlaggedForSnow_AndItsWindowsStayLamps()
        {
            var mb = Draw(PieceKind.Home, Era.Village);
            Assert.AreEqual(mb.verts.Count, mb.lamps.Count);
            Assert.Greater(Enumerable.Range(0, mb.verts.Count).Count(i => Built(mb.lamps[i]) && mb.normals[i].y > 0.5f && mb.normals[i].y < 0.95f), 0, // #894: the wattle hut's thatch is steep (normal y ~0.59)
                "the pitched roof's up faces are flagged");
            Assert.IsFalse(mb.lamps.Any(l => l.x > 0.5f && Mathf.Approximately(l.y, MeshBuilder.BuiltFlag)), "no lamp turned into a built face");
            Assert.IsTrue(mb.lamps.Any(l => l.x > 0.5f && l.x < 1.5f), "the windows are still lamps");
        }

        [Test]
        public void AChurch_IsFlagged_AndATownWellsWater_IsNot()
        {
            Assert.IsTrue(Draw(PieceKind.Church, Era.Town).lamps.Any(Built), "the church takes snow");
            var well = Draw(PieceKind.Well, Era.Town);
            var water = Enumerable.Range(0, well.verts.Count).Where(i => well.colors[i].g > well.colors[i].r * 1.8f && well.colors[i].b > well.colors[i].r * 1.8f).ToList();
            Assert.Greater(water.Count, 0, "the fountain has water");
            Assert.IsTrue(water.All(i => !Built(well.lamps[i])), "no snow lies on the water");
        }

        [Test]
        public void FlagBuilt_OnlyFlagsFromTheGivenVertex()
        {
            var mb = new MeshBuilder();
            mb.Box(Vector3.zero, Vector3.one * 0.1f, Palette.Stone);
            int n = mb.VertexCount;
            mb.Box(Vector3.right, Vector3.one * 0.1f, Palette.Timber);
            mb.FlagBuilt(n);
            Assert.IsTrue(mb.lamps.Take(n).All(l => l == Vector2.zero));
            Assert.IsTrue(mb.lamps.Skip(n).All(Built));
        }
    }
}
