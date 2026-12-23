using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>B98 (docs/design/animation-specs.md): the one pot over the camp's fire, stood in the real box for the owner to pick a look.
    /// A mock: today's pots are hidden and the new one is only placed, nobody uses it. Shots: Temp/agent/soup-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("SoupLookShots")]
    public class SoupLookShots : PlayTestBase
    {
        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        static GameObject Stand(string name, Mesh mesh, Vector2 at, float tip = 0f)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Box.transform, false);
            go.transform.localPosition = new Vector3(at.x, Box.land.Height(at.x, at.y), at.y);
            go.transform.localRotation = Quaternion.Euler(tip, 0f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Box.SolidMaterial;
            return go;
        }

        /// <summary>Three poles from outside the fire's stones, tied at the top, and the pot on a cord under the tie.</summary>
        static Mesh Hung(float potBase, float r, float h, float apex)
        {
            var mb = new MeshBuilder(9800) { jitter = 0.01f };
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.094f + 0.5f;
                var foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.2f;
                var dir = new Vector3(0f, apex, 0f) - foot;
                mb.Prism(foot, 0.009f, 0.007f, dir.magnitude + 0.04f, 5, Palette.Bark, Quaternion.FromToRotation(Vector3.up, dir.normalized));
            }
            mb.Ico(new Vector3(0f, apex, 0f), 0.016f, Vector3.one, Palette.WoodLight, 0.1f);
            float rim = potBase + h, bow = rim + 0.045f;
            mb.Box(new Vector3(0f, (apex + bow) * 0.5f, 0f), new Vector3(0.005f, apex - bow, 0.005f), Palette.WoodLight);
            foreach (int s in new[] { -1, 1 })
            {
                var from = new Vector3(s * r, rim, 0f); var d = new Vector3(0f, bow, 0f) - from;
                mb.Prism(from, 0.0035f, 0.0035f, d.magnitude, 4, Palette.Bark, Quaternion.FromToRotation(Vector3.up, d.normalized));
            }
            MealDirector.AddStewPot(mb, potBase, r * 0.77f, r, h, 3651);
            return mb.ToMesh("SoupMock_Hung");
        }

        static Mesh Bare(float r, float h)
        {
            var mb = new MeshBuilder(9801) { jitter = 0.01f };
            MealDirector.AddStewPot(mb, 0f, r * 0.77f, r, h, 3651, MealDirector.EmptyStewLook);
            return mb.ToMesh("SoupMock_Bare");
        }

        /// <summary>Today's pot and its bowls (DontSave objects, which the scene searches skip).</summary>
        static void HideTodaysPots(MealDirector meals)
        {
            foreach (var f in new[] { "potGo", "stackGo" })
                if (typeof(MealDirector).GetField(f, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(meals) is GameObject go && go != null)
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator OverTheFire()
        {
            yield return OpenBox(BoxStage.Camp, 7);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(18.8f);
            yield return new WaitForSecondsRealtime(3f);
            var pv = PeopleView.Find();
            var meals = (MealDirector)typeof(PeopleView).GetField("meals", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(pv);
            Assert.IsTrue(meals.HasFire, "the camp's fire burns");
            var fire = meals.Fire; var away = meals.PotColdSpot;
            yield return Both("soup-0-today", fire);
            HideTodaysPots(meals);
            const float r = 0.066f, h = 0.078f;
            var pot = Stand("SoupMock", Hung(0.10f, r, h, 0.36f), fire);
            yield return Both("soup-1-supper", fire);
            PeopleView.DebugSetHour(11f); yield return new WaitForSecondsRealtime(1f); HideTodaysPots(meals);
            yield return Both("soup-2-day", fire);
            Object.Destroy(pot);
            var over = Stand("SoupMockAway", Bare(r, h), away, 180f);
            over.transform.localPosition += Vector3.up * h;
            yield return Both("soup-3-away", fire);
            Object.Destroy(over);
        }

        IEnumerator Both(string name, Vector2 at)
        {
            yield return Look(name + "-close", at, 0.05f);
            yield return Look(name + "-play", at, 0.21f);
        }

        IEnumerator Look(string name, Vector2 at, float zoom)
        {
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            float min = rig.minZoom;
            rig.minZoom = 0.01f;
            for (int i = 0; i < 6; i++) // held on the fire: the game's own framing may still be easing
            {
                rig.target = Box.transform.TransformPoint(new Vector3(at.x, Box.land.Height(at.x, at.y) + 0.1f, at.y));
                rig.zoom = zoom; rig.Apply();
                yield return null;
            }
            yield return Shot(name);
            rig.minZoom = min;
        }
    }
}
