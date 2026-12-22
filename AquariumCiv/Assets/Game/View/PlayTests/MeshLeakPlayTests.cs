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
            yield return OpenBox(BoxStage.Village); // fills the shared caches (dolls, props), which rightly stay
            yield return Frames(120);
            var shared = Live();
            yield return OpenBox(BoxStage.Village);
            yield return Frames(120);
            var second = Live(); second.ExceptWith(shared);
            Assert.Greater(second.Count, 0, "the second box made meshes of its own");
            yield return OpenBox(BoxStage.Village);
            yield return Resources.UnloadUnusedAssets();
            var now = Live();
            var left = second.Where(m => m != null).ToList();
            Debug.Log($"[1091] meshes: {shared.Count} with the first box, {now.Count} with the third; {second.Count} were the second box's own, {left.Count} of them still here: "
                + string.Join(", ", left.Select(m => m.name).OrderBy(n => n)));
            var campNames = new[] { "SupperStand_", "SupperTable_", "Consequence_", "Upgrade_", "House_Use_", "House_Patch_", "TradeParts", "Trade_Thing_", "Village_Use_", "Camp_", "Church_", "Market_Use_", "Berry430_", "Statue_", "Story_", "Ritual_", "Goat " };
            var leaked = left.Where(m => campNames.Any(n => m.name.StartsWith(n))).Select(m => m.name).ToList();
            Assert.IsEmpty(leaked, "meshes of the closed box still here");
        }
    }
}
