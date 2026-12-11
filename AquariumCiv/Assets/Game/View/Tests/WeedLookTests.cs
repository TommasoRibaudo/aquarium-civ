using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#968 (owner pick C, feedback#133): the weed patch is a creeping mat: low and wide over the dirt, dull and half dead (no
    /// flower colours, nothing you'd keep), and in winter snow settles on part of it (the built flag the shader's snow reads), the plant showing through.</summary>
    public class WeedLookTests
    {
        const float DollHeight = 0.11f; // mesh units (x WeedScale 2.4): the tallest tuft stays under a doll's height in the box

        [Test]
        public void WeedPatch_IsALowWideMat()
        {
            for (int seed = 0; seed < 8; seed++)
            {
                var m = MessProps.WeedMesh(seed);
                try
                {
                    var b = m.bounds;
                    Assert.Greater(b.size.y, 0.035f, $"seed {seed}: the tufts stand up enough to see at the default zoom");
                    Assert.Less(b.max.y, DollHeight, $"seed {seed}: lower than a doll");
                    Assert.Greater(Mathf.Min(b.size.x, b.size.z), 0.15f, $"seed {seed}: it spreads over the ground both ways");
                    Assert.Less(m.vertexCount, 900, $"seed {seed}: mobile budget: about 850 a patch, 8 patches and the tree tufts under 10k (the #559 blades were near 600; the mat the owner picked needs its leaves)");
                    // most of it lies flat: the mat, not a bush
                    int low = 0; foreach (var p in m.vertices) if (p.y < 0.025f) low++;
                    Assert.GreaterOrEqual(low / (float)m.vertexCount, 0.6f, $"seed {seed}: most of the patch lies on the dirt");
                }
                finally { Object.DestroyImmediate(m); }
            }
        }

        [Test]
        public void WeedPatch_IsDull_NoFlowerColours()
        {
            var m = MessProps.WeedMesh(3);
            try
            {
                foreach (var c in m.colors)
                {
                    Color.RGBToHSV(c, out _, out float sat, out float val);
                    Assert.IsFalse(sat > 0.6f && val > 0.5f, "no bright flower colours (a dark, shaded vertex may be saturated): " + c);
                    Assert.Less(val, 0.7f, "nothing bright: " + c);
                    Assert.Less(c.b, c.r, "no purples or blues: " + c);
                }
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void WeedPatch_TakesTheSnow()
        {
            var m = MessProps.WeedMesh(5);
            try
            {
                var uv1 = new System.Collections.Generic.List<Vector2>(); m.GetUVs(1, uv1);
                Assert.AreEqual(m.vertexCount, uv1.Count, "the mesh carries UV1");
                int built = 0; foreach (var u in uv1) if (Mathf.Abs(u.y - MeshBuilder.BuiltFlag) < 0.01f) built++;
                float share = built / (float)m.vertexCount;
                Assert.Greater(share, 0.25f, "snow settles on a good part of it in winter");
                Assert.Less(share, 0.6f, "the plant still shows through the snow (owner: mixed with the weather)");
            }
            finally { Object.DestroyImmediate(m); }
        }
    }
}
