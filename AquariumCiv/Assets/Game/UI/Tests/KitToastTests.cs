using NUnit.Framework;

namespace AquariumCiv.GameUI.Tests
{
    /// <summary>p9-ui-polish (tester p9, run2/A10: "The village grew." over a five-person camp): the kit's gift toasts name the place as it is.</summary>
    public class KitToastTests
    {
        [Test]
        public void TheGrewToast_NamesThePlaceAsItIsNow()
        {
            Assert.AreEqual("The camp grew. A seed and a bush are ready in your kit.", GameHud.GrewToast("camp", true, true));
            Assert.AreEqual("The camp grew. A seed is ready in your kit.", GameHud.GrewToast("camp", true, false));
            Assert.AreEqual("The village grew. A bush is ready in your kit.", GameHud.GrewToast("village", false, true));
            Assert.AreEqual("The town grew. A seed is ready in your kit.", GameHud.GrewToast("town", true, false));
            StringAssert.StartsWith("The camp grew.", GameHud.GrewToast(null, true, false), "no name: the camp, never a village it isn't");
        }
    }
}
