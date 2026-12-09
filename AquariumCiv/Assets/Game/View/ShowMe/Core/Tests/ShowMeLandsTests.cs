using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.View.ShowMe.Tests
{
    /// <summary>
    /// #688 option A (owner 2026-12-09: the weak part was where it lands): Show me only on a card whose story plays an echo (none for the
    /// weather, an era, a death, a job or age), the echo staged first and the camera landing where it plays with its people in the frame
    /// (<see cref="ShowMeFrame"/>), never on empty ground. Pure: the sim, the planner and the frame maths, no Unity.
    /// </summary>
    public class ShowMeLandsTests
    {
        static SimCore town;
        static SimCore Town => town ??= ShowMeTests.SimIn(Era.Town, 1234);

        static Notable Grown(SimCore sim, int skip = 0) =>
            sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge).OrderBy(n => n.id).Skip(skip).First();

        static ChronicleEntry Entry(SimCore sim, string kind, int a = -1, int b = -1, int building = -1) =>
            new ChronicleEntry { id = -7, month = sim.State.month, kind = kind, text = kind, salience = 0.8f, notableId = a, otherNotableId = b, buildingId = building };

        static Building Standing(SimCore sim) =>
            sim.State.buildings.First(b => b.lotId > 0 && sim.State.settle.lots.Find(l => l.id == b.lotId)?.retired == false);

        /// <summary>The phone the owner tests on (1179 x 2556), BoxCamera's fit distance for it, Show me's pitch.</summary>
        static FrameLens Phone(float yaw = 0f, float pitch = 52f)
        {
            float aspect = 1179f / 2556f, fov = 22f;
            double halfH = Math.Atan(Math.Tan(fov * 0.5 * Math.PI / 180.0) * Math.Min(1f, aspect));
            float fit = (float)(Math.Sqrt(3.3 * 3.3 + 1.7 * 1.7 + 3.3 * 3.3) / Math.Tan(halfH));
            return new FrameLens { yaw = yaw, pitch = pitch, fov = fov, aspect = aspect, fitDistance = fit, pivotAbove = 0.2f, minZoom = 0.2f, maxZoom = 1f };
        }

        // ------------------------------------------------------------------ hidden where nothing plays

        static readonly string[] NoEcho = { "storm", "fog", "snow", "rainbow", "era", "death", "role_death", "job_change", "job_fill", "coming_of_age", "retired", "role_stepdown" };
        static readonly string[] WithEcho = { "wedding", "friendship", "rivalry", "reconcile", "keeper", "invention", "role_won", "song", "lost" };

        [Test]
        public void ShowMeIsHiddenOnStoriesWithNoEcho([ValueSource(nameof(NoEcho))] string kind)
        {
            var sim = Town;
            var e = Entry(sim, kind, Grown(sim).id);
            Assert.IsTrue(ShowMeCore.Hides(EchoScenes.For(sim, e).skip), $"{kind}: no echo");
            Assert.IsFalse(new ShowMeCore(sim).Offers(e), $"{kind}: no Show me on its card");
        }

        [Test]
        public void ShowMeIsOfferedWhereAnEchoPlays([ValueSource(nameof(WithEcho))] string kind)
        {
            var sim = Town;
            var e = Entry(sim, kind, Grown(sim).id, Grown(sim, 1).id, kind == "keeper" ? Standing(sim).id : -1);
            Assert.IsTrue(new ShowMeCore(sim).Offers(e), $"{kind}: Show me");
            Assert.IsTrue(new ShowMeCore(sim).Plan(e).HasEcho, $"{kind}: something plays where it lands");
        }

        [Test]
        public void NobodyLeftToPlayItHidesShowMeButAnOldStoryKeepsItsFlyTo()
        {
            var sim = Town;
            var dead = sim.State.notables.Where(n => !n.alive).Take(2).ToList();
            Assume.That(dead.Count, Is.EqualTo(2), "two of the dead");
            var show = new ShowMeCore(sim);
            Assert.IsFalse(show.Offers(Entry(sim, "wedding", dead[0].id, dead[1].id)), "a wedding of two who died: nothing would play");
            var old = Entry(sim, "friendship", Grown(sim).id, Grown(sim, 1).id);
            old.month = sim.State.month - EchoScenes.MaxAgeMonths - 1;
            Assert.IsTrue(show.Offers(old), "older than 5 years: the fly-to stays (owner, research 26 §4 Q7)");
        }

        [Test]
        public void EveryReturnCardOffersShowMeOnlyWithAnEcho()
        {
            var sim = Town;
            var show = new ShowMeCore(sim);
            var stack = sim.ReturnCardsCapped(Math.Max(0, sim.State.month - 60), 7);
            Assume.That(stack.cards.Count, Is.GreaterThan(0));
            int offered = 0, hidden = 0;
            foreach (var c in stack.cards.Concat(stack.also))
            {
                var plan = show.Plan(c);
                bool offers = show.Offers(c);
                Assert.AreEqual(plan.target.hasPoint && !ShowMeCore.Hides(plan.echo.skip), offers, $"{c.lead.kind}");
                if (offers) offered++; else hidden++;
                if (offers && plan.echo.skip != EchoSkip.TooOld) Assert.IsTrue(plan.HasEcho, $"{c.lead.kind}: offered means an echo plays");
            }
            TestContext.WriteLine($"{offered} cards offer Show me, {hidden} hide it");
        }

        [Test]
        public void NoCardLandsOnAnotherStorysSpot()
        {
            var sim = Town;
            var show = new ShowMeCore(sim);
            foreach (var e in sim.State.chronicle)
            {
                var t = show.Target(e);
                if (t.subject != ShowMeSubject.YearSpot) continue;
                Assert.IsTrue(t.place.kind == PlaceKind.Fire, $"{e.kind} #{e.id}: the year's spot is the gathering place, never another story's ({t})");
            }
        }

        [Test]
        public void TheEchoIsTheDecisionsLongest()
        {
            var sim = Town;
            var plan = new ShowMeCore(sim).Plan(Entry(sim, "wedding", Grown(sim).id, Grown(sim, 1).id));
            Assert.AreEqual(EchoScenes.MaxSeconds, plan.echo.Seconds, 1e-4f, "staged before the flight: the flight eats up to 1.2 s of it");
            Assert.That(plan.echo.Seconds, Is.InRange(EchoScenes.MinSeconds, EchoScenes.MaxSeconds), "3-5 s (2026-10-29)");
        }

        // ------------------------------------------------------------------ where it lands

        /// <summary>Where each of the cast stands at <paramref name="t"/> (walking: between where they came from and where they go).</summary>
        static List<FramePoint> CastAt(LifePlanner planner, RelicMomentInfo info, ViewTime t, out int lead)
        {
            var acts = new List<PersonActivity>();
            planner.PlanAll(t, acts);
            var pts = new List<FramePoint>();
            lead = -1;
            foreach (var (who, role) in info.cast)
            {
                var a = acts.FirstOrDefault(x => x.who.Equals(who));
                if (!planner.Positions.TryGetPosition(a.place, out float px, out float pz)) continue;
                float x = px, z = pz;
                if (a.moving && planner.Positions.TryGetPosition(a.from, out float fx, out float fz))
                { float k = Math.Max(0f, Math.Min(1f, a.progress)); x = fx + (px - fx) * k; z = fz + (pz - fz) * k; }
                if (role == RelicCast.Owner && lead < 0) lead = pts.Count;
                pts.Add(new FramePoint(x, 1f, z));
            }
            return pts;
        }

        [Test]
        public void ItLandsWhereTheEchoPlaysWithItsPeopleInFrame([ValueSource(nameof(WithEcho))] string kind)
        {
            var sim = Town;
            var e = Entry(sim, kind, Grown(sim).id, Grown(sim, 1).id, kind == "keeper" ? Standing(sim).id : -1);
            var plan = new ShowMeCore(sim).Plan(e);
            Assume.That(plan.HasEcho, kind);
            var planner = LifePlanner.Wired(sim);
            long day = sim.State.month;
            while (planner.IsRestDay(day)) day++;
            var at = new ViewTime(day, 10.5f);
            var info = planner.StageEcho(plan.echo, at);
            Assert.IsNotNull(info, $"{kind}: staged before the flight");
            Assert.IsTrue(planner.Positions.TryGetPosition(info.spot, out float sx, out float sz), $"{kind}: the echo's spot is a place");
            var spot = new FramePoint(sx, 1f, sz);
            var lens = Phone();

            // At the flight: the spot and the people as they stand when it's staged.
            var cast = CastAt(planner, info, new ViewTime(day, at.hour + 0.0005f), out int lead);
            Assert.GreaterOrEqual(lead, 0, $"{kind}: the lead is in the cast");
            var shot = ShowMeFrame.Shot(spot, cast, lead, lens);
            Assert.IsNotNull(shot);
            Assert.Contains(lead, shot.framed, "the lead is always framed");
            Assert.IsTrue(shot.fits, $"{kind}: {shot}");
            Assert.IsTrue(ShowMeFrame.AllIn(shot, spot, cast, shot.zoom, lens, 0f), $"{kind}: the people framed stand in the band");
            var sv = ShowMeFrame.Viewport(shot.aim, shot.zoom, lens, spot, 0f);
            Assert.IsTrue(sv.front && sv.x > 0f && sv.x < 1f && sv.y > 0f && sv.y < 1f, $"{kind}: the echo's spot is on screen ({sv.x:0.00}, {sv.y:0.00})");
            Assert.That(shot.zoom, Is.InRange(lens.minZoom, lens.maxZoom));

            // While it plays: each second's look keeps them in frame (the camera follows the shot it asks for).
            var aimNow = shot.aim; float zoomNow = shot.zoom;
            int looks = 0;
            for (float h = at.hour; h < info.end; h += 0.01f)
            {
                var c = CastAt(planner, info, new ViewTime(day, h), out int l);
                if (l < 0) continue;
                var next = ShowMeFrame.Shot(spot, c, l, lens);
                if (ShowMeFrame.NeedsReaim(aimNow, zoomNow, next, spot, c, lens)) { aimNow = next.aim; zoomNow = next.zoom; }
                var lv = ShowMeFrame.Viewport(aimNow, zoomNow, lens, c[l], 0f);
                Assert.IsTrue(ShowMeFrame.InBand(lv, 0.03f), $"{kind} at {h:0.000}: the lead in frame ({lv.x:0.00}, {lv.y:0.00})");
                looks++;
            }
            Assert.Greater(looks, 0);
            TestContext.WriteLine($"{kind}: echo at {info.spot} ({sx:0.00}, {sz:0.00}), cast {cast.Count}; {shot}; {looks} looks");
        }

        [Test]
        public void AWeddingLandsOnTheBenchNotOnTheLead()
        {
            var sim = Town;
            Notable a = Grown(sim), b = Grown(sim, 1);
            var plan = new ShowMeCore(sim).Plan(Entry(sim, "wedding", a.id, b.id));
            Assert.AreEqual(EchoWhere.Bench, plan.echo.where);
            var planner = LifePlanner.Wired(sim);
            long day = sim.State.month;
            while (planner.IsRestDay(day)) day++;
            var info = planner.StageEcho(plan.echo, new ViewTime(day, 10.5f));
            Assert.IsNotNull(info);
            Assert.IsTrue(planner.Positions.TryGetPosition(info.spot, out float sx, out float sz));
            var spot = new FramePoint(sx, 1f, sz);
            var cast = CastAt(planner, info, new ViewTime(day, 10.5005f), out int lead);
            var shot = ShowMeFrame.Shot(spot, cast, lead, Phone());
            // The aim is the middle of the bench and the couple (so between the lead and the bench while the lead walks in).
            float spread = cast.Select(p => (float)Math.Sqrt((p.x - sx) * (p.x - sx) + (p.z - sz) * (p.z - sz))).DefaultIfEmpty(0f).Max();
            float off = (float)Math.Sqrt((shot.aim.x - sx) * (shot.aim.x - sx) + (shot.aim.z - sz) * (shot.aim.z - sz));
            Assert.LessOrEqual(off, spread * 0.5f + 0.75f, $"the aim stays with the bench ({shot}, spot ({sx:0.00}, {sz:0.00}), spread {spread:0.00})");
        }

        // ------------------------------------------------------------------ the frame maths

        [Test]
        public void NeverAFrameWithNobodyInItWhenTheEchoHasCast()
        {
            var rnd = new Random(688);
            for (int run = 0; run < 400; run++)
            {
                var lens = Phone((float)(rnd.NextDouble() * 60 - 30), 52f + (float)rnd.NextDouble() * 14f);
                int n = 1 + rnd.Next(5);
                var cast = new List<FramePoint>();
                for (int i = 0; i < n; i++) cast.Add(new FramePoint((float)(rnd.NextDouble() * 5.6 - 2.8), 1f + (float)rnd.NextDouble() * 0.2f, 0.8f + (float)(rnd.NextDouble() * 5.6 - 2.8)));
                FramePoint? spot = rnd.Next(4) == 0 ? (FramePoint?)null : new FramePoint((float)(rnd.NextDouble() * 5 - 2.5), 1f, 0.8f + (float)(rnd.NextDouble() * 5 - 2.5));
                int lead = rnd.Next(n);
                var shot = ShowMeFrame.Shot(spot, cast, lead, lens);
                Assert.IsNotNull(shot, $"run {run}");
                Assert.IsNotEmpty(shot.framed, $"run {run}: somebody framed");
                Assert.Contains(lead, shot.framed, $"run {run}: the lead framed");
                var v = ShowMeFrame.Viewport(shot.aim, shot.zoom, lens, cast[lead], 0f);
                Assert.IsTrue(v.front && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f, $"run {run}: the lead on screen ({v.x:0.00}, {v.y:0.00}) {shot}");
                if (shot.fits) Assert.IsTrue(ShowMeFrame.AllIn(shot, spot, cast, shot.zoom, lens, 0f), $"run {run}: fits means in the band");
            }
        }

        [Test]
        public void TheAimSitsAtTheMiddleOfTheScreen()
        {
            var lens = Phone(20f, 55f);
            var aim = new FramePoint(0.7f, 1.1f, 1.3f);
            var v = ShowMeFrame.Viewport(aim, 0.4f, lens, aim, 0f);
            Assert.AreEqual(0.5f, v.x, 1e-3f);
            Assert.AreEqual(ShowMeFrame.AnchorY, v.y, 1e-3f);
            var head = ShowMeFrame.Viewport(aim, 0.4f, lens, aim, 0.213f);
            Assert.Greater(head.y, v.y, "up is up");
        }

        [Test]
        public void APairCloseTogetherIsFramedCloseAndAFarLeadWidensIt()
        {
            var lens = Phone();
            var spot = new FramePoint(0f, 1f, 0.8f);
            var near = new List<FramePoint> { new FramePoint(0.1f, 1f, 0.8f), new FramePoint(-0.1f, 1f, 0.85f) };
            var a = ShowMeFrame.Shot(spot, near, 0, lens);
            Assert.AreEqual(lens.minZoom, a.zoom, 0.01f, "two by the bench: as close as the player may go");
            var far = new List<FramePoint> { new FramePoint(2.4f, 1f, 2.6f), new FramePoint(-0.1f, 1f, 0.85f) };
            var b = ShowMeFrame.Shot(spot, far, 0, lens);
            Assert.Greater(b.zoom, a.zoom, "a lead still walking in from far: wider, both in frame");
            Assert.IsTrue(b.fits);
            Assert.Greater(b.aim.x, 0.3f, "the aim between the bench and the lead");
        }

        [Test]
        public void ACrowdStragglerFarFromTheSpotIsNotWaitedFor()
        {
            var lens = Phone();
            var spot = new FramePoint(0f, 1f, 0.8f);
            var cast = new List<FramePoint> { new FramePoint(0.1f, 1f, 0.8f), new FramePoint(2.8f, 1f, 3.4f) };
            var shot = ShowMeFrame.Shot(spot, cast, 0, lens);
            CollectionAssert.AreEqual(new[] { 0 }, shot.framed, "only the lead and those near the spot");
            Assert.AreEqual(lens.minZoom, shot.zoom, 0.01f);
        }

        [Test]
        public void ItReaimsWhenThePeopleLeaveTheBandOrGather()
        {
            var lens = Phone();
            var spot = new FramePoint(0f, 1f, 0.8f);
            var cast = new List<FramePoint> { new FramePoint(0.05f, 1f, 0.8f) };
            var shot = ShowMeFrame.Shot(spot, cast, 0, lens);
            Assert.IsFalse(ShowMeFrame.NeedsReaim(shot.aim, shot.zoom, ShowMeFrame.Shot(spot, cast, 0, lens), spot, cast, lens), "still: no move");
            var walked = new List<FramePoint> { new FramePoint(1.1f, 1f, 0.8f) };
            Assert.IsTrue(ShowMeFrame.NeedsReaim(shot.aim, shot.zoom, ShowMeFrame.Shot(spot, walked, 0, lens), spot, walked, lens), "the lead walked off: follow");
            Assert.IsTrue(ShowMeFrame.NeedsReaim(shot.aim, 0.8f, ShowMeFrame.Shot(spot, cast, 0, lens), spot, cast, lens), "they've gathered: come closer");
        }
    }
}
