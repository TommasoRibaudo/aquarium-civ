using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AquariumCiv.Game;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>Probe (2026-12-14, test audit): watch a grown town live its days with no cheats, at the normal clock, and log what every
    /// person does (activity, place, source, where they stand) four times a second, plus frames. It asserts nothing: it is for reading
    /// life, not passing. Output: Temp/agent/townwatch[-close]/.</summary>
    [Category("TownLifeWatch")]
    public class TownLifeWatch : PlayTestBase
    {
        [UnityTest, Timeout(3000000)]
        [Explicit("probe: a long no-cheat watch, run by hand")]
        public IEnumerator WatchATownTwoDays() => Watch("townwatch", 660f, close: false);

        /// <summary>Close on the green and the plaza, as a player zooms in to watch: one view day at 10 frames a second.</summary>
        [UnityTest, Timeout(3000000)]
        [Explicit("probe: a long no-cheat watch, run by hand")]
        public IEnumerator WatchTheTownCentreCloseOneDay() => Watch("townwatch-close", 310f, close: true);

        IEnumerator Watch(string name, float seconds, bool close)
        {
            var inv = CultureInfo.InvariantCulture;
            string dir = Shots + name + "/";
            Directory.CreateDirectory(dir + "frames");
            foreach (var f in Directory.GetFiles(dir + "frames")) File.Delete(f);
            yield return OpenBox(BoxStage.Town, 7, livingLand: true, w: 720, h: 1560);
            CampLife.OnlyCheats = false;
            var pv = PeopleView.Find();
            pv.timeScale = 1f;
            if (close)
            {
                var box = Object.FindAnyObjectByType<BoxView>();
                var map = GameClock.Instance.ActiveSim.Settlement.Map;
                var cam = Camera.main.GetComponent<BoxCamera>();
                cam.EaseTo(box.transform.TransformPoint(box.land.OnGround(map.greenX, map.greenZ)), cam.yaw, 40f, Mathf.Max(cam.minZoom * 1.4f, 0.3f), 0.5f);
                yield return new WaitForSecondsRealtime(1f);
            }
            var mp = Object.FindAnyObjectByType<MomentPlayer>();
            var who = new System.Collections.Generic.List<PersonRef>(); var xs = new System.Collections.Generic.List<float>(); var zs = new System.Collections.Generic.List<float>();
            var log = new StringBuilder("t,day,hour,person,kind,place,moving,source,partner,x,z,moment\n");
            var scenes = new StringBuilder("t,day,hour,use,count\n");
            var seen = new System.Collections.Generic.Dictionary<CampUse, int>();
            long day0 = pv.Now.day;
            float t0 = Time.realtimeSinceStartup, nextLog = 0f, nextFrame = 0f;
            int frame = 0;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                float t = Time.realtimeSinceStartup - t0;
                if (t >= nextLog)
                {
                    if ((int)(nextLog / 60f) != (int)((nextLog + 0.25f) / 60f)) Debug.Log($"[townwatch] {t:0} s, view {pv.Now}, {pv.Activities.Count} people");
                    nextLog += 0.25f;
                    pv.StandingNow(who, xs, zs);
                    bool moment = mp != null && mp.Playing;
                    foreach (var a in pv.Activities)
                    {
                        int i = who.IndexOf(a.who);
                        string x = i >= 0 ? xs[i].ToString("0.000", inv) : "", z = i >= 0 ? zs[i].ToString("0.000", inv) : "";
                        log.Append(string.Format(inv, "{0:0.00},{1},{2:0.00},{3},{4},{5},{6},{7},{8},{9},{10},{11}\n", t, pv.Now.day - day0, pv.Now.hour, a.who.Key, a.kind, a.place.kind,
                            a.moving ? 1 : 0, a.source, a.partner.Equals(PersonRef.None) ? "" : a.partner.Key.ToString(), x, z, moment ? 1 : 0));
                    }
                    foreach (var kv in pv.Camp.Started)
                        if (!seen.TryGetValue(kv.Key, out int n) || n != kv.Value) { seen[kv.Key] = kv.Value; scenes.Append(string.Format(inv, "{0:0.00},{1},{2:0.00},{3},{4}\n", t, pv.Now.day - day0, pv.Now.hour, kv.Key, kv.Value)); }
                }
                bool burst = close || (t >= 60f && t < 120f); // close: the whole day at 10 fps; far: a minute of morning
                if (t >= nextFrame)
                {
                    nextFrame += burst ? 0.1f : 0.5f;
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes($"{dir}frames/{(burst ? "b" : "a")}{frame++:00000}.jpg", tex.EncodeToJPG(80));
                    Object.Destroy(tex);
                    continue;
                }
                yield return null;
            }
            File.WriteAllText(dir + "activities_fixed.csv", log.ToString());
            File.WriteAllText(dir + "scenes_fixed.csv", scenes.ToString());
            Debug.Log($"[townwatch] {name}: {frame} frames, {pv.Activities.Count} people, view {pv.Now}, scenes: {string.Join(", ", pv.Camp.Started.OrderBy(k => k.Key).Select(k => k.Key + " x" + k.Value))}");
            CloseSlice();
        }
    }
}
