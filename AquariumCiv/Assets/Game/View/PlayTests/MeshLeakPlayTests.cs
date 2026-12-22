using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1091: a closed box takes its meshes with it. Camp life's own meshes are DontSave, so UnloadUnusedAssets never frees them:
    /// 18 stayed behind each time a village was opened.</summary>
    public class MeshLeakPlayTests : PlayTestBase
    {
        static HashSet<Mesh> Live() => new(Resources.FindObjectsOfTypeAll<Mesh>().Where(m => m != null));

        [UnityTest, Timeout(600000)]
        public IEnumerator ABoxOpenedAgain_LeavesNoMeshesOfTheOneBefore()
        {
            yield return OpenBox(BoxStage.Village); // fills the shared caches (props, straps), which rightly stay
            yield return Frames(120);
            var left = new List<string>[2];
            var counts = new List<int> { Live().Count };
            for (int i = 0; i < 2; i++)
            {
                var before = Live();
                yield return OpenBox(BoxStage.Village);
                yield return Frames(120);
                var own = Live(); own.ExceptWith(before);
                Assert.Greater(own.Count, 0, "the box made meshes of its own");
                yield return OpenBox(BoxStage.Village); // closes it
                yield return Resources.UnloadUnusedAssets();
                left[i] = own.Where(m => m != null).Select(m => m.name).OrderBy(n => n).ToList();
                counts.Add(Live().Count);
                Debug.Log($"[1091] closing {i + 1}: {own.Count} meshes were the box's own, {left[i].Count} still here: {string.Join(", ", left[i])}");
            }
            Debug.Log("[1091] all meshes: " + string.Join(" -> ", counts));
            // a shared mesh first drawn in one of the boxes is built once; a leak comes back with every box
            Assert.IsEmpty(left[0].Intersect(left[1]).ToList(), "meshes that stay behind each time a box closes");
        }
    }
}
