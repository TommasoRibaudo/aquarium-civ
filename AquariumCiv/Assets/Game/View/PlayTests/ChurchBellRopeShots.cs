// #926 (B88.c) Editor phase look-first shots, 750×1334: each town church at rest and mid-pull (the bell out at +40°, back at −32°), a wide
// shot and a close one on the belfry, at 10 h (to judge the clipping) and at 6.0 h (the dawn light AnimLab renders in).
//   bash Tools/shot.sh ChurchBellRopeShots.Looks
// Files: F:/GameDev-media/anims-1209/926/shots/<look>-<hour>-<what>.png; "[B88c shot]" log lines say the tilt and the rope's end each shot.
using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: bash Tools/shot.sh ChurchBellRopeShots.Looks")]
    public class ChurchBellRopeShots : PlayTestBase
    {
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();
        static string Dir => "F:/GameDev-media/anims-1209/926/shots/"; // the keep folder (Media resolves beside the worktrees in a worktree Editor)

        public override void Setup() { base.Setup(); ShowMeDirector.BubblesOn = false; }
        public override void TearDown() { CampLife.OnlyCheats = false; CampCheats.SetChurchLook(-1); base.TearDown(); }

        [UnityTest, Timeout(1500000)]
        public IEnumerator Looks()
        {
            yield return OpenBox(BoxStage.Town, w: 750, h: 1334);
            if (GameClock.Instance.Sim.Settlement.Church() == null) Assert.Inconclusive("the town box has no church");
            CampLife.OnlyCheats = true;
            var camp = PeopleView.Find().Camp;
            foreach (var look in new[] { ChurchLook.ATown, ChurchLook.CTown })
                foreach (float hour in new[] { 10f, 6.0f })
                {
                    Debug.Log("[B88c shot] " + CampCheats.SetChurchLook((int)look));
                    PeopleView.DebugSetHour(hour);
                    yield return new WaitForSecondsRealtime(1f);
                    var church = Box.layout.pieces.FirstOrDefault(q => q.kind == PieceKind.Church);
                    Assert.IsNotNull(church, "the church piece");
                    Assert.IsTrue(camp.BellRopeGeo(out var rope), $"{look}: a rope");
                    string tag = $"{look}-{hour.ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)}h";
                    yield return Pair(tag + "-rest", rope);
                    camp.BellHandoverReset();
                    Debug.Log($"[B88c shot] {tag}: " + CampCheats.ChurchBellRopeNow());
                    var sc = camp.BellRopeScene;
                    Assert.IsNotNull(sc, "the beat plays");
                    yield return Until(() => camp.BellTiltNow > 37f, 20f, "the bell out at +40");
                    PeopleView.DebugSpeed(0f);
                    yield return Pair(tag + "-out40", rope);
                    PeopleView.DebugSpeed(1f);
                    yield return Until(() => camp.BellTiltNow < -29f, 20f, "the bell back at -32");
                    PeopleView.DebugSpeed(0f);
                    yield return Pair(tag + "-back32", rope);
                    PeopleView.DebugSpeed(1f);
                    yield return Until(() => !camp.Scenes.Contains(sc), 30f, "the beat ends");
                    yield return Frames(3);
                    Debug.Log($"[B88c shot] {tag}: handover doubles {camp.BellDoubles}, gaps {camp.BellGaps}, beat draws {camp.BellBeatDraws} {camp.BellHandoverLast}");
                    yield return Pair(tag + "-after", rope);
                }
            CloseSlice();
        }

        /// <summary>Where the kid stands while the bell rings (cheat "kid along"), against the kid's spot: a probe, logged.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator KidProbe()
        {
            yield return OpenBox(BoxStage.Town, w: 750, h: 1334);
            CampLife.OnlyCheats = true;
            var pv = PeopleView.Find(); var camp = pv.Camp;
            foreach (var look in new[] { ChurchLook.ATown, ChurchLook.CTown })
            {
                CampCheats.SetChurchLook((int)look);
                PeopleView.DebugSetHour(6.0f);
                yield return new WaitForSecondsRealtime(0.6f);
                camp.BellRopeGeo(out var rope);
                Debug.Log($"[B88c kid] {look}: " + CampCheats.ChurchBellRopeKid());
                var sc = camp.BellRopeScene;
                Assert.IsNotNull(sc);
                if (sc.keys.Count < 2) { Debug.Log("[B88c kid] no kid"); continue; }
                int kid = sc.keys[1];
                float t0 = Time.realtimeSinceStartup; int n = 0;
                while (camp.Scenes.Contains(sc))
                {
                    yield return null;
                    if (++n % 20 != 0) continue;
                    var a = pv.Activities.FirstOrDefault(x => x.who.Key == kid);
                    if (!pv.TryGetDollFeet(a.who, out var w)) { Debug.Log("[B88c kid] not drawn"); continue; }
                    var l = Box.Root.InverseTransformPoint(w);
                    var at = new Vector2(l.x, l.z);
                    Debug.Log($"[B88c kid] {look} +{Time.realtimeSinceStartup - t0:0.0}s use {camp.UseOf(kid)} at ({at.x:0.000},{at.y:0.000}) spot ({rope.kidSpot.x:0.000},{rope.kidSpot.y:0.000}) off {(at - rope.kidSpot).magnitude:0.000}, door {(at - rope.door).magnitude:0.000}, plan {a.kind}");
                }
            }
            CloseSlice();
        }

        /// <summary>The church's front (from a little right of the door), the belfry close, and the rope side-on (the eaves it lies over).</summary>
        IEnumerator Pair(string name, ChurchBellRope rope)
        {
            var camp = PeopleView.Find().Camp;
            Debug.Log($"[B88c shot] {name}: tilt {camp.BellTiltNow:0.0}, rope end {camp.BellRopeEndY:0.000}, {CampCheats.ChurchBellRopeStatus()}");
            var mid = (rope.door + new Vector2(rope.top.x, rope.top.z)) * 0.5f;
            yield return Aim(name + "-wide", rope.door, 0.3f, 0.75f, 18f, 25f);
            yield return Aim(name + "-bell", new Vector2(rope.bell.x, rope.bell.z), rope.bell.y, 0.16f, 10f, 20f);
            yield return Aim(name + "-side", mid, (rope.top.y + 0.1f) * 0.5f, 0.42f, 30f, -55f);
        }

        /// <summary>The camera put by hand (the rig's zoom stops short of a close-up): it looks at (<paramref name="at"/>, ground +
        /// <paramref name="y"/>) across <paramref name="span"/> box units of the frame's width, from <paramref name="pitch"/> up and
        /// <paramref name="side"/> degrees round from straight in front of the door.</summary>
        IEnumerator Aim(string name, Vector2 at, float y, float span, float pitch, float side)
        {
            var box = Box;
            var cam = Camera.main;
            var rig = cam.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            rig.enabled = false;
            var keepPos = cam.transform.position; var keepRot = cam.transform.rotation; float keepNear = cam.nearClipPlane;
            PeopleView.Find().Camp.BellRopeGeo(out var rope);
            var target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.y) + y, at.y));
            var outW = box.transform.TransformDirection(new Vector3(rope.outward.x, 0f, rope.outward.y)).normalized;
            var dir = Quaternion.AngleAxis(side, Vector3.up) * outW; // from the target toward the camera
            dir = (dir * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad)).normalized;
            float hfov = 2f * Mathf.Atan(Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f) * cam.aspect);
            float dist = span * box.transform.lossyScale.x * 0.5f / Mathf.Tan(hfov * 0.5f);
            cam.transform.position = target + dir * dist;
            cam.transform.LookAt(target);
            cam.nearClipPlane = Mathf.Max(0.01f, dist - span * box.transform.lossyScale.x * 0.6f); // what stands well in front of the target (a neighbour's roof) is cut
            yield return null; yield return null;
            yield return Shot(Dir + name);
            cam.transform.SetPositionAndRotation(keepPos, keepRot); cam.nearClipPlane = keepNear;
            rig.enabled = true;
            CampFrameView.Auto = true;
        }
    }
}
