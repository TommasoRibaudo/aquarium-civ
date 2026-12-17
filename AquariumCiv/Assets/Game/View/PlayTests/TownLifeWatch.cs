using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>Probe (2026-12-14, test audit; #993): watch a grown town live its days with no cheats, at the normal clock, and log what every
    /// person does (activity, place, source, where they stand) four times a second, plus frames; and (#993) what a player is shown and told:
    /// who everyone is, the lines on the caption and the cards, the chatter and ritual marks over heads, held moments and B11 stories starting
    /// and ending, and the chronicle. It asserts nothing: it is for reading life, not passing. Output: Temp/agent/townwatch[-close]/; read it
    /// with Tools/lifewatch/report.py (docs/tooling.md, 2026-12-14). Copy the folder out before the Editor closes: Unity clears Temp/.</summary>
    [Category("TownLifeWatch")]
    public class TownLifeWatch : PlayTestBase
    {
        [UnityTest, Timeout(3000000)]
        [Explicit("probe: a long no-cheat watch, run by hand")]
        public IEnumerator WatchATownTwoDays() => Watch("townwatch", 660f, close: false);

        /// <summary>#1007: the measuring watch, as a player gets it (OpenBoxAsPlayed: the lean, the framing and the evening talk on), opened half
        /// way through a sim month (not on a month boundary, as a grown box always is), three view days long. Writes everything the report's
        /// lenses need: the drawn body next to the plan, who is in frame, the held-moment flag, the sim state each month, and who everyone is
        /// at the start and at the end.</summary>
        [UnityTest, Timeout(3000000)]
        [Explicit("probe: a long no-cheat watch, run by hand")]
        public IEnumerator WatchATownThreeDaysAsPlayed() => Watch("townwatch-played", 960f, close: false, asPlayed: true);

        /// <summary>Close on the green and the plaza, as a player zooms in to watch: one view day at 10 frames a second.</summary>
        [UnityTest, Timeout(3000000)]
        [Explicit("probe: a long no-cheat watch, run by hand")]
        public IEnumerator WatchTheTownCentreCloseOneDay() => Watch("townwatch-close", 310f, close: true);

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Csv(string s) => s == null ? "" : "\"" + s.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";

        IEnumerator Watch(string name, float seconds, bool close, bool asPlayed = false)
        {
            string dir = Shots + name + "/";
            Directory.CreateDirectory(dir + "frames");
            foreach (var f in Directory.GetFiles(dir + "frames")) File.Delete(f);
            if (asPlayed) yield return OpenBoxAsPlayed(BoxStage.Town, 7, w: 720, h: 1560);
            else yield return OpenBox(BoxStage.Town, 7, livingLand: true, w: 720, h: 1560);
            CampLife.OnlyCheats = false;
            var pv = PeopleView.Find();
            pv.timeScale = 1f;
            var sim = GameClock.Instance.ActiveSim;
            // #1007: a grown box opens on a month boundary, so its first view day is played twice (#1001). A player's box is part way in.
            if (asPlayed) sim.Advance(sim.Config.StepHours * 0.5);
            if (close)
            {
                var box = Object.FindAnyObjectByType<BoxView>();
                var map = sim.Settlement.Map;
                var cam = Camera.main.GetComponent<BoxCamera>();
                cam.EaseTo(box.transform.TransformPoint(box.land.OnGround(map.greenX, map.greenZ)), cam.yaw, 40f, Mathf.Max(cam.minZoom * 1.4f, 0.3f), 0.5f);
                yield return new WaitForSecondsRealtime(1f);
            }
            var mp = Object.FindAnyObjectByType<MomentPlayer>();
            var who = new List<PersonRef>(); var xs = new List<float>(); var zs = new List<float>();
            var log = new StringBuilder("t,day,hour,person,kind,place,moving,source,partner,x,z,moment,walking,drawn,inframe,step\n");
            var simLog = new StringBuilder("t,day,hour,month,population,housing,food,foodcap,wood,mood,foodlow,crowded,want,stop,homes,fullest\n");
            long lastMonth = -1;
            var boxView = Object.FindAnyObjectByType<BoxView>();
            var camera = Camera.main;
            var scenes = new StringBuilder("t,day,hour,use,count\n");
            var said = new StringBuilder("t,day,hour,channel,who,text\n");
            var moments = new StringBuilder("t,day,hour,event,kind,who,detail\n");
            var chron = new StringBuilder("t,month,kind,text\n");
            var seen = new Dictionary<CampUse, int>();
            long day0 = pv.Now.day;
            float t0 = Time.realtimeSinceStartup, nextLog = 0f, nextFrame = 0f;
            int frame = 0;
            float Now() => Time.realtimeSinceStartup - t0;
            string Stamp() => string.Format(Inv, "{0:0.00},{1},{2:0.00}", Now(), pv.Now.day - day0, pv.Now.hour);

            // #993: what is said. Every caption line, choice, held moment and staged ritual writes a tagged log line; the tags are the channel.
            void OnLog(string msg, string trace, LogType type)
            {
                if (msg == null) return;
                if (msg.StartsWith("[ShowMe] line ("))
                {
                    // "[ShowMe] line ({kind}) on the caption for {speaker}: {text}"
                    int k0 = msg.IndexOf('(') + 1, k1 = msg.IndexOf(')', k0), c = msg.IndexOf(": ", k1);
                    string kind = k1 > k0 ? msg.Substring(k0, k1 - k0) : "", rest = c > 0 ? msg.Substring(c + 2) : msg;
                    string speaker = c > 0 && msg.IndexOf(" for ", k1) is int f && f > 0 && f < c ? msg.Substring(f + 5, c - f - 5) : "";
                    string labels = ""; // #1014: "notable 5 [doing:Dance scene]": the line's labels after the speaker
                    int lb = speaker.IndexOf(" [");
                    if (lb >= 0) { labels = speaker.Substring(lb + 2).TrimEnd(']'); speaker = speaker.Substring(0, lb); }
                    said.Append(Stamp()).Append(",caption,").Append(Csv(speaker + "|" + kind + "|" + labels)).Append(',').Append(Csv(rest)).Append('\n');
                }
                else if (msg.StartsWith("[Choice]") || msg.StartsWith("[HeldMomentStage]") || msg.StartsWith("[Moment]") || msg.StartsWith("[StoryMoment]"))
                    said.Append(Stamp()).Append(",line,,").Append(Csv(msg)).Append('\n');
            }
            Application.logMessageReceived += OnLog;
            void OnChron(ChronicleEntry e) => chron.Append(string.Format(Inv, "{0:0.00},{1},", Now(), e.month)).Append(Csv(e.kind)).Append(',').Append(Csv(e.text)).Append('\n');
            sim.Chronicled += OnChron;

            // #993: who everyone is (written at the start: the town has the same people for the watch, give or take a birth).
            var people = new StringBuilder("key,name,stage,job,role,notable,partner,friend,rival,trait,age\n");
            var planner = pv.Planner;
            foreach (var p in planner.People)
            {
                string nm, role = "", trait = "", partner = "", friend = "", rival = "";
                if (p.IsNotable)
                {
                    var n = sim.FindNotable(p.notableId);
                    nm = n?.FullName ?? ("#" + p.notableId);
                    if (n != null)
                    {
                        role = sim.RoleOf(n) ?? ""; trait = n.trait ?? "";
                        partner = n.partnerId >= 0 ? n.partnerId.ToString(Inv) : ""; friend = n.friendId >= 0 ? n.friendId.ToString(Inv) : ""; rival = n.rivalId >= 0 ? n.rivalId.ToString(Inv) : "";
                    }
                }
                else nm = sim.CrowdName(p.crowdIndex);
                people.Append(p.Key.ToString(Inv)).Append(',').Append(Csv(nm)).Append(',').Append(planner.StageOf(p)).Append(',').Append(Csv(planner.JobOf(p))).Append(',').Append(Csv(role))
                      .Append(',').Append(p.IsNotable ? 1 : 0).Append(',').Append(partner).Append(',').Append(friend).Append(',').Append(rival).Append(',').Append(Csv(trait))
                      .Append(',').Append(planner.AgeOf(p).ToString("0", Inv)).Append('\n');
            }
            File.WriteAllText(dir + "people.csv", people.ToString());
            string PeopleTable()
            {
                var sb = new StringBuilder("key,name,notable,partner,friend,rival,home\n");
                foreach (var p in planner.People)
                {
                    string partner = "", friend = "", rival = "", nm = p.IsNotable ? (sim.FindNotable(p.notableId)?.FullName ?? "#" + p.notableId) : sim.CrowdName(p.crowdIndex);
                    var n = p.IsNotable ? sim.FindNotable(p.notableId) : null;
                    if (n != null) { partner = n.partnerId >= 0 ? n.partnerId.ToString(Inv) : ""; friend = n.friendId >= 0 ? n.friendId.ToString(Inv) : ""; rival = n.rivalId >= 0 ? n.rivalId.ToString(Inv) : ""; }
                    var home = planner.HomeOf(p);
                    sb.Append(p.Key.ToString(Inv)).Append(',').Append(Csv(nm)).Append(',').Append(p.IsNotable ? 1 : 0).Append(',').Append(partner).Append(',').Append(friend).Append(',').Append(rival)
                      .Append(',').Append(home.Equals(Place.None) ? "" : Csv(home.ToString())).Append('\n');
                }
                return sb.ToString();
            }
            File.WriteAllText(dir + "people_start.csv", PeopleTable());

            var marksUp = new HashSet<(int, ChatterMark)>(); var symbolsUp = new HashSet<(int, RitualSymbol)>();
            var playing = new HashSet<int>(); int storiesStarted = StoryDirectorView.Instance != null ? StoryDirectorView.Instance.Director.Started : 0;
            string lastPeek = null;
            try
            {
                while (Now() < seconds)
                {
                    float t = Now();
                    if (t >= nextLog)
                    {
                        if ((int)(nextLog / 60f) != (int)((nextLog + 0.25f) / 60f)) Debug.Log($"[townwatch] {t:0} s, view {pv.Now}, {pv.Activities.Count} people");
                        nextLog += 0.25f;
                        pv.StandingNow(who, xs, zs);
                        // #1007: the flag read only the story-card player, which held moments (the welcome festival) never set: 0 in every row
                        bool moment = (mp != null && mp.Playing) || sim.PlayingMoments().Any();
                        if (sim.State.month != lastMonth)
                        {
                            lastMonth = sim.State.month;
                            var w = sim.NextWant();
                            var homes = new Dictionary<string, int>();
                            foreach (var p in planner.People) { var h = planner.HomeOf(p); if (!h.Equals(Place.None)) { string k = h.ToString(); homes[k] = homes.TryGetValue(k, out int c) ? c + 1 : 1; } }
                            simLog.Append(Stamp()).Append(string.Format(Inv, ",{0},{1},{2},{3:0.0},{4:0.0},{5:0.0},{6:0.00},{7},{8},{9},{10},{11},{12}\n", sim.State.month, sim.State.population, sim.Housing,
                                sim.State.food, sim.FoodCap, sim.State.wood, sim.State.mood, w.foodLow ? 1 : 0, w.crowded ? 1 : 0, w.building ?? "", w.stop, homes.Count, homes.Count > 0 ? homes.Values.Max() : 0));
                        }
                        foreach (var a in pv.Activities)
                        {
                            int i = who.IndexOf(a.who);
                            string x = i >= 0 ? xs[i].ToString("0.000", Inv) : "", z = i >= 0 ? zs[i].ToString("0.000", Inv) : "";
                            // #1007: what the eye sees: the body walking or not, the pose drawn, and whether it is on screen at all
                            string inFrame = "";
                            if (i >= 0 && boxView != null && camera != null)
                            {
                                var vp = camera.WorldToViewportPoint(boxView.transform.TransformPoint(boxView.land.OnGround(xs[i], zs[i])));
                                inFrame = vp.z > 0f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f ? "1" : "0";
                            }
                            string step = StagedMoments.StepOf(a, pv.Now, out var sk) ? sk.ToString() : ""; // #1014: a staged moment's step (the dance, the meal)
                            log.Append(string.Format(Inv, "{0:0.00},{1},{2:0.00},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15}\n", t, pv.Now.day - day0, pv.Now.hour, a.who.Key, a.kind, a.place.kind,
                                a.moving ? 1 : 0, a.source, a.partner.Equals(PersonRef.None) ? "" : a.partner.Key.ToString(), x, z, moment ? 1 : 0,
                                i >= 0 ? (pv.IsWalking(a.who) ? "1" : "0") : "", i >= 0 ? pv.StyleOf(a.who.Key).ToString() : "", inFrame, step));
                        }
                        foreach (var kv in pv.Camp.Started)
                            if (!seen.TryGetValue(kv.Key, out int n) || n != kv.Value) { seen[kv.Key] = kv.Value; scenes.Append(string.Format(Inv, "{0:0.00},{1},{2:0.00},{3},{4}\n", t, pv.Now.day - day0, pv.Now.hour, kv.Key, kv.Value)); }

                        // #993: marks over heads (wordless chatter, ritual symbols): a line when one appears over someone.
                        var ch = ShowMeDirector.Instance != null ? ShowMeDirector.Instance.Chatter : null;
                        var nowMarks = new HashSet<(int, ChatterMark)>();
                        if (ch != null) for (int i = 0; i < ch.DrawnOver.Count && i < ch.DrawnMarks.Count; i++) nowMarks.Add((ch.DrawnOver[i].Key, ch.DrawnMarks[i]));
                        foreach (var m in nowMarks) if (!marksUp.Contains(m)) said.Append(Stamp()).Append(",mark,").Append(m.Item1).Append(',').Append(m.Item2).Append('\n');
                        marksUp = nowMarks;
                        var rb = RitualBubbleView.Instance;
                        var nowSym = new HashSet<(int, RitualSymbol)>();
                        if (rb != null) foreach (var d in rb.Drawn) nowSym.Add((d.who.Key, d.symbol));
                        foreach (var m in nowSym) if (!symbolsUp.Contains(m)) said.Append(Stamp()).Append(",symbol,").Append(m.Item1).Append(',').Append(m.Item2).Append('\n');
                        symbolsUp = nowSym;
                        // the card peek and an open card
                        var cs = CardStackView.Instance;
                        if (cs != null && cs.Model != null)
                        {
                            var pk = cs.Model.Peek;
                            string peek = pk.visible ? pk.text : null;
                            var face = cs.Model.Face;
                            if (face != null) peek = face.headline;
                            if (peek != lastPeek && !string.IsNullOrEmpty(peek)) said.Append(Stamp()).Append(face != null ? ",card," : ",peek,").Append(pk.notableId).Append(',').Append(Csv(peek)).Append('\n');
                            lastPeek = peek;
                        }
                        // held moments: start and end
                        var now = new HashSet<int>();
                        foreach (var m in sim.PlayingMoments())
                        {
                            now.Add(m.id);
                            if (!playing.Contains(m.id)) moments.Append(Stamp()).Append(",start,").Append(m.kind).Append(',').Append(m.personA).Append(',').Append(m.welcome ? "welcome" : "").Append('\n');
                        }
                        foreach (int id in playing) if (!now.Contains(id)) moments.Append(Stamp()).Append(",end,,").Append(id).Append(",\n");
                        playing = now;
                        // B11 stories
                        var sd = StoryDirectorView.Instance;
                        if (sd != null && sd.Director.Started != storiesStarted)
                        {
                            storiesStarted = sd.Director.Started;
                            var plan = sd.LastPlan;
                            if (plan != null) moments.Append(Stamp()).Append(",start,Story.").Append(plan.kind).Append(',').Append(plan.members.Count > 0 ? plan.members[0] : 0).Append(',').Append(plan.members.Count).Append('\n');
                        }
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
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                sim.Chronicled -= OnChron;
            }
            File.WriteAllText(dir + "activities_fixed.csv", log.ToString());
            File.WriteAllText(dir + "scenes_fixed.csv", scenes.ToString());
            File.WriteAllText(dir + "said.csv", said.ToString());
            File.WriteAllText(dir + "moments.csv", moments.ToString());
            File.WriteAllText(dir + "chronicle.csv", chron.ToString());
            File.WriteAllText(dir + "sim.csv", simLog.ToString());
            File.WriteAllText(dir + "people_end.csv", PeopleTable());
            Debug.Log($"[townwatch] {name}: {frame} frames, {pv.Activities.Count} people, view {pv.Now}, scenes: {string.Join(", ", pv.Camp.Started.OrderBy(k => k.Key).Select(k => k.Key + " x" + k.Value))}");
            CloseSlice();
        }
    }
}
