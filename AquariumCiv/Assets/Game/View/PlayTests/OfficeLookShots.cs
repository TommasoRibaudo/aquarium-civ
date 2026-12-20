using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1069 the office looks (docs/design/office-looks.md) in the game: a town's grown-up notables dressed in the ten offices by the
    /// debug cheat, holding their office's thing, shot close one by one and at the default zoom. Shots: Temp/agent/office-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("OfficeLookShots")]
    public class OfficeLookShots : PlayTestBase
    {
        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }
        public override void TearDown() { Time.timeScale = 1f; PeopleView.DressAs.Clear(); PeopleView.OfficeThingsAlways = false; base.TearDown(); }

        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Town7()
        {
            yield return OpenBox(BoxStage.Town, 7);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            var pv = PeopleView.Find();
            Debug.Log("[1069] " + pv.DressNotablesInOffices());
            PeopleView.OfficeThingsAlways = true;
            yield return new WaitForSecondsRealtime(0.8f);
            CampFrameView.Auto = true;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("office-town7-framed");
            var box = Box;
            foreach (var kv in new List<KeyValuePair<int, Office>>(PeopleView.DressAs))
            {
                var v = pv.ViewOf(kv.Key);
                if (v == null || !v.gameObject.activeInHierarchy) { Debug.Log($"[1069] {kv.Value}: notable {kv.Key} not drawn"); continue; }
                var p = box.transform.InverseTransformPoint(v.transform.position);
                Debug.Log($"[1069] {kv.Value}: notable {kv.Key} at ({p.x:0.00},{p.z:0.00}) prop {v.propKind}");
                yield return Look($"office-town7-{kv.Value.ToString().ToLowerInvariant()}", p.x, p.z, 0.035f, 28f, 24f);
                yield return Look($"office-town7-{kv.Value.ToString().ToLowerInvariant()}-wide", p.x, p.z, 0.42f, 28f, 34f);
            }
        }

        /// <summary>The ten office looks side by side (and a plain villager and today's sash for scale), built as dolls standing in a row on
        /// the green, each holding its office's thing: close from the default angle, and at the phone's default zoom.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Lineup()
        {
            yield return OpenBox(BoxStage.Town, 7);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(0.8f);
            var box = Box; var st = GameClock.Instance.Sim.Settlement;
            var root = new GameObject("OfficeLineup") { hideFlags = HideFlags.DontSave }.transform;
            root.SetParent(box.transform, false);
            float x0 = st.GreenX - 0.6f, z = st.GreenZ + 0.35f;
            var dolls = new List<PegDollView>();
            for (int i = 0; i < 12; i++)
            {
                var o = i < 2 ? Office.None : (Office)(i - 1);
                var look = PegDoll.PickLook(300 + i, false, false, -1);
                if (look.hairStyle == 3) look.hairStyle = 0;
                if (i == 1) { look.role = true; look.accent = Palette.RoleAccent(Sim.RoleType.Miller); }
                if (o != Office.None)
                {
                    look.role = true; look.office = o; look.accent = Palette.RoleAccent(PegDoll.RoleOf(o)); look.tunic = PegDoll.OfficeTunic(o, look.tunic);
                    look.camp = o == Office.Chief;
                }
                var v = PegDollView.Create(root, box.SolidMaterial, look, false, 300 + i);
                float x = x0 + i * 0.11f;
                v.transform.localPosition = new Vector3(x, box.land.Height(x, z), z);
                var (pk, ps) = PegDoll.OfficeProp(o);
                v.SetProp(pk, ps);
                dolls.Add(v);
            }
            yield return Look("office-lineup-close", st.GreenX, z, 0.2f, 0f, 22f);
            yield return Look("office-lineup-default", st.GreenX, z, 1f, 28f, 34f);
            Object.Destroy(root.gameObject);
        }

        /// <summary>The camera on (x, z) of the box (the player's limits lifted for the shot), as CentreShots.</summary>
        IEnumerator Look(string name, float x, float z, float zoom, float yaw, float pitch)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.01f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(x, box.land.Height(x, z) + 0.1f, z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + yaw); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return null; yield return null;
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
