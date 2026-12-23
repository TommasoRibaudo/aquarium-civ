// #1101 (docs/design/animation-specs.md B98): the camp's one soup pot. Life/Soup.cs says what the soup should be at this hour; while somebody
// watches, it only changes in somebody's hands: this starts the scenes (View/Beats/SoupScenes.cs) that bring it there, remembers what the last
// one left, and hands MealDirector the frame to draw. After a jump of the clock (or a new box) the pot is at once as the rules say.
using System;
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        /// <summary>Where the pot is: turned over by the stash, over the fire, or set down beside it (meat on the spit).</summary>
        public enum SoupPlace { Away, OverFire, Beside }
        enum SoupJob { None, Fill, Back, Stir, Serve, Peek, Away, Aside }

        public SoupPlace SoupIsAt { get; private set; } = SoupPlace.Away;
        /// <summary>How full it is (0..1) when no scene plays, and what the rules ask for now.</summary>
        public float SoupLevel { get; private set; }
        public SoupNow SoupWanted { get; private set; }
        /// <summary>The camp fire (box x, z): the shots look at it.</summary>
        public Vector2 FireAt => meals != null ? meals.Fire : Vector2.zero;
        /// <summary>Tests: times the pot was set straight to the rules' answer (a new box, a jump), never while the clock runs on.</summary>
        public int SoupJumps { get; private set; }

        SoupScenes.Plan soupPlan; SoupJob soupJob; float soupTo; int soupCook = VillageScenes.Nobody;
        bool soupReady;
        double soupClock;
        long soupFilledDay = long.MinValue, soupServedDay = long.MinValue;
        float soupTryAt, soupStirAt, soupStirRest;

        /// <summary>The camera's side of the fire as the box opens: the poles, the block and the bowls keep it, whichever way it is turned after.</summary>
        static readonly Vector2 SoupToCam = new Vector2(-Mathf.Sin(28f * Mathf.Deg2Rad), -Mathf.Cos(28f * Mathf.Deg2Rad));
        const float StirRest = 5f, StirRestKept = 40f, StirRestAnybody = 20f, SoupRetry = 2.5f, SoupReach = 1.4f;
        const int MostServed = 5;
        /// <summary>Supper calls people from this far (the fire's own ring is <see cref="SoupReach"/>); a bowl takes this much of the pot; with nobody
        /// served yet they may still come until <see cref="SupperLast"/>. From <see cref="ManyEat"/> seated eaters on, the meal director serves them.</summary>
        const float SupperReach = 3.5f, BowlOfPot = 0.2f, SupperLast = 19.8f;
        const int ManyEat = 3;
        /// <summary>Who has had their bowl this evening.</summary>
        readonly HashSet<int> soupHad = new();
        public int SoupBowlsToday => soupHad.Count;
        /// <summary>Who ate at the fire with the many: they don't come up again.</summary>
        readonly HashSet<int> soupAte = new();
        /// <summary>The bowls are out and the pot is free, while the last ones still eat; and whether they do so by the fire (nobody carries a pot through them).</summary>
        CampScene soupEating; bool soupEatAtFire;

        /// <summary>The pot is being carried, filled or scraped: a held moment waits for it (HeldMomentStage.BusyReason).</summary>
        public static bool SoupInHands { get; private set; }

        static bool IsSoupUse(CampUse u) => u is CampUse.PotFill or CampUse.PotOff or CampUse.PotPeek or CampUse.PotSniff or CampUse.Ladle or CampUse.BigPot or CampUse.PotDrum;
        /// <summary>This person is at the pot in a soup scene: closer to the fire than anybody else may stand.</summary>
        public bool AtSoup(int key) => byKey.TryGetValue(key, out var s) && IsSoupUse(s.use) && s.TryPart(key, clock, out _, out _);

        void ResetSoup() { soupPlan = null; soupEating = null; soupJob = SoupJob.None; soupReady = false; soupFilledDay = soupServedDay = long.MinValue; soupHad.Clear(); soupAte.Clear(); soupTryAt = soupStirAt = 0f; SoupInHands = false; }

        Vector2 PotAwayAt => Stash is Vector2 st ? SoupScenes.PotAway(st, meals.Fire) : meals.Fire + new Vector2(-0.6f, 0f);
        Vector2 PotBesideAt => SoupScenes.PotAside(Stash ?? meals.Fire + Vector2.left, meals.Fire, SoupToCam);

        /// <summary>The ground the pot and the block stand on now: nobody else's spot.</summary>
        public void SoupSpots(List<Vector2> into)
        {
            if (meals == null || !meals.CampPot || !meals.HasFire) return;
            if (SoupIsAt == SoupPlace.OverFire) into.Add(SoupGeo.Block(meals.Fire, SoupToCam)); else into.Add(SoupIsAt == SoupPlace.Away ? PotAwayAt : PotBesideAt);
        }

        // ================================================================== the rules, once a frame
        void StepSoup(IReadOnlyList<PersonActivity> acts, float time, bool camp, bool fire)
        {
            if (meals == null) return;
            meals.CampPot = camp; meals.ServeSoup = camp ? ServeEaters : null;
            SoupInHands = false;
            if (!camp || !fire) { meals.PotHot = !camp; soupPlan = null; soupJob = SoupJob.None; soupReady = false; return; }

            double at = now.Absolute;
            bool jumped = !soupReady || at < soupClock - 0.001 || at > soupClock + 1.0;
            soupClock = at;
            if (jumped) SoupJump();
            SoupWanted = Soup.For(sim, now.day, Hour, true, SpitHasFire);
            if (soupEating != null && !scenes.Contains(soupEating)) soupEating = null;
            if (soupPlan != null && soupJob == SoupJob.Serve && scenes.Contains(soupPlan.scene) && time >= soupPlan.scene.t0 + soupPlan.done && time < soupPlan.scene.End)
            { soupEating = soupPlan.scene; EndSoupScene(time); Index(); }
            if (soupPlan != null && (!scenes.Contains(soupPlan.scene) || time >= soupPlan.scene.End)) EndSoupScene(time);
            if (meals.Eaters >= ManyEat && SoupIsAt == SoupPlace.OverFire && Hour >= 17f)
                foreach (var a in acts) if (a.kind == ActivityKind.Eat && a.place.kind == PlaceKind.Fire && !a.moving) soupAte.Add(a.who.Key);
            if (soupPlan == null && SoupIsAt == SoupPlace.OverFire && SoupWanted.phase == SoupPhase.KeptWarm && SoupLevel > 0f) SoupLevel = Mathf.Min(SoupLevel, SoupWanted.level); // a bowl now and then
            if (!OnlyCheats) SoupWork(acts, time);
            SoupInHands = soupJob is SoupJob.Fill or SoupJob.Back or SoupJob.Away or SoupJob.Aside;
            meals.PotHot = SoupIsAt == SoupPlace.OverFire && SoupLevel > 0.1f;
            meals.SoupAt = SoupIsAt == SoupPlace.OverFire ? meals.Fire : SoupIsAt == SoupPlace.Away ? PotAwayAt : PotBesideAt;
            var block = SoupGeo.Block(meals.Fire, SoupToCam);
            meals.SoupFoot = block + (block - meals.Fire).normalized * 0.09f;
        }

        /// <summary>Tonight's meat has the fire, unless today's soup was already on when it came home (then it waits for the stew).</summary>
        bool SpitHasFire => SpitTonight() && soupFilledDay != now.day;

        /// <summary>The pot as the rules have it at this hour, with nobody seen doing it.</summary>
        void SoupJump()
        {
            if (soupPlan != null) scenes.Remove(soupPlan.scene);
            soupPlan = null; soupJob = SoupJob.None; soupFilledDay = soupServedDay = long.MinValue; soupHad.Clear(); soupAte.Clear();
            var want = Soup.For(sim, now.day, Hour, true, SpitTonight());
            // just before or in the hour of the filling: it is filled on view
            bool filling = want.phase == SoupPhase.Filling;
            bool kept = sim != null && sim.SoupKept(now.day);
            SoupIsAt = want.beside ? SoupPlace.Beside : want.Away || filling && !kept ? SoupPlace.Away : SoupPlace.OverFire;
            SoupLevel = SoupIsAt == SoupPlace.Away ? 0f : filling ? Soup.LeftNextDay : want.level;
            if (want.OverFire && !filling && Hour >= Soup.FillFrom) soupFilledDay = now.day;
            if (Hour >= Soup.ServeUntil) soupServedDay = now.day;
            soupReady = true; soupTryAt = 0f; soupStirAt = 0f; SoupJumps++;
            Index();
        }

        void EndSoupScene(float time)
        {
            var job = soupJob; soupPlan = null; soupJob = SoupJob.None;
            switch (job)
            {
                case SoupJob.Fill: SoupIsAt = SoupPlace.OverFire; SoupLevel = 1f; soupFilledDay = now.day; soupHad.Clear(); soupAte.Clear(); soupStirAt = time + 1f; break;
                case SoupJob.Back: SoupIsAt = SoupPlace.OverFire; break;
                case SoupJob.Away: SoupIsAt = SoupPlace.Away; SoupLevel = 0f; break;
                case SoupJob.Aside: SoupIsAt = SoupPlace.Beside; break;
                case SoupJob.Serve: SoupLevel = soupTo; if (Hour >= 17f && (Hour >= Soup.ServeUntil || SoupLevel <= SupperFloor + 0.05f)) soupServedDay = now.day; // else there is more for whoever comes next
                     soupStirAt = time + StirRest; break;
                case SoupJob.Stir: soupStirAt = time + Mathf.Max(soupStirRest, SoupWanted.Boiling ? StirRest : StirRestKept); soupStirRest = 0f; break;
                case SoupJob.Peek: if (soupCook != Nobody && !byKey.ContainsKey(soupCook) | Playing(CampUse.PotPeek)) StartStir(soupCook, time, 2.5f, true); break; // still up on the block: a last stir and down
            }
        }

        /// <summary>What supper leaves in the pot: a scrape, or the stew kept going.</summary>
        float SupperFloor => sim != null && sim.SoupKept(now.day) ? Soup.LeftAfterSupper : 0.05f;

        /// <summary>Somebody who comes when supper is called: sitting, playing, chatting or looking about, and also one or two who sat down to eat at
        /// the fire. Not mid-step, in a hand-over, a story, a hunt or a staged scene.</summary>
        bool ComesToSupper(in PersonActivity a)
        {
            if (a.moving || a.enRoute || a.hunt != HuntPhase.None || a.tent != TentPhase.None) return false;
            if (!(FreeKind(a.kind) || a.kind is ActivityKind.Chat or ActivityKind.SitTogether or ActivityKind.Watch || a.kind == ActivityKind.Eat && a.place.kind == PlaceKind.Fire)) return false;
            if (byKey.ContainsKey(a.who.Key) || meals.PokingNow(a.who.Key) || PairStage.TryCue(a.who.Key, clock, out _, out _)) return false;
            if (PeopleView.StagedSpot != null && PeopleView.StagedSpot(a, now, out _, out _, out _)) return false;
            if (PeopleView.LifeSpot != null && PeopleView.LifeSpot(a, now, out _, out _, out _)) return false;
            return PeopleView.StartHook == null || !PeopleView.StartHook(a, out _);
        }

        /// <summary>They are not in bed within the next seconds (real ones, at the clock's speed).</summary>
        bool StaysUp(PersonRef who, float seconds)
        {
            if (planner == null) return true;
            float scale = Mathf.Max(1f, pv.timeScale);
            for (int i = 0; i <= 4; i++)
                if (planner.Plan(who, LifeClock.Advance(now, seconds * scale * i / 4f)).kind is ActivityKind.Sleep or ActivityKind.Nap) return false;
            return true;
        }

        /// <summary>The nearest grown-up who can leave what they do and stays up for the whole job.</summary>
        int SupperHand(IReadOnlyList<PersonActivity> acts, float seconds, params int[] not) =>
            Nearest(acts, meals.Fire, SupperReach, a => IsGrown(a) && ComesToSupper(a) && StaysUp(a.who, seconds), not, false);

        static bool Up(in PersonActivity a) => a.kind is not (ActivityKind.Sleep or ActivityKind.Nap or ActivityKind.Indoors);

        void SoupWork(IReadOnlyList<PersonActivity> acts, float time)
        {
            var want = SoupWanted;
            if (soupJob is SoupJob.Fill or SoupJob.Back or SoupJob.Away or SoupJob.Aside or SoupJob.Serve or SoupJob.Peek) return;
            bool held = HeldMomentStage.Instance != null && HeldMomentStage.Instance.AnyPlayingStaging() != null;
            if (held) return; // B98.5: it stays as it is until the moment ends
            bool tryNow = time >= soupTryAt || time < soupTryAt - 10f, eating = soupEating != null && soupEatAtFire;
            bool wantsSoup = want.phase is SoupPhase.Filling or SoupPhase.Cooking or SoupPhase.Serving && !want.beside && Hour < 18.9f;
            if (tryNow)
            {
                string why = null; bool tried = true;
                if (SoupIsAt == SoupPlace.Beside && !want.beside) why = TryFill(acts, time, false, true);
                else if (SoupIsAt == SoupPlace.OverFire && want.beside && meals.Eaters < ManyEat) why = TryAway(acts, time, false, true);
                else if (wantsSoup && soupFilledDay != now.day && meals.Eaters < ManyEat) why = TryFill(acts, time, false, false);
                else if (SoupIsAt == SoupPlace.OverFire && want.Away && !eating && meals.Eaters < ManyEat && (Hour >= 6f && Hour < 22f) && (soupServedDay == now.day || soupHad.Count > 0 || Hour >= SupperLast || Hour < Soup.FillFrom)) why = TryAway(acts, time, false, false);
                else if (SoupIsAt == SoupPlace.OverFire && !eating && soupFilledDay == now.day && soupServedDay != now.day && Hour >= Soup.ServeFrom && Hour < (soupHad.Count > 0 ? Soup.ServeUntil : SupperLast) && meals.Eaters < ManyEat) why = TryServeNear(acts, time, false);
                else tried = false;
                if (tried) { soupTryAt = time + SoupRetry; if (why == null) return; Why(CampUse.PotFill, why); }
            }
            // the cook at it: up on the block, a stir and a taste, down again
            if (soupJob == SoupJob.None && SoupIsAt == SoupPlace.OverFire && SoupLevel > 0.1f && time >= soupStirAt && meals.Eaters < ManyEat)
            {
                bool cook = CookKey != Nobody && !byKey.ContainsKey(CookKey);
                int who = cook ? CookKey : want.Boiling ? PotHand(acts, false) : Nobody; // nobody cooking today (a young camp): whoever is free by the fire gives it a stir
                if (who == Nobody) { soupStirAt = time + SoupRetry; return; }
                StartStir(who, time, want.Boiling ? cook ? 9f : 5f : 3.5f, false);
                if (!cook) soupStirRest = StirRestAnybody;
            }
        }

        // ================================================================== starting the scenes
        bool PlaySoup(SoupScenes.Plan plan, SoupJob job, int cook)
        {
            bool was = forcing; forcing = true; // the pot's work: no cap on it, no turn-taking with the life uses
            try { Add(Thing(plan.scene, ThingPot)); } finally { forcing = was; }
            soupPlan = plan; soupJob = job; soupCook = cook;
            return true;
        }

        /// <summary>Whoever stirs now, if they are up on the block with the ladle in the pot (their next beat goes on from there). A cook stepping
        /// up or down: not yet (false).</summary>
        bool TakeOverStir(float time, out int cook, out bool onBlock)
        {
            cook = Nobody; onBlock = false;
            if (soupJob != SoupJob.Stir || soupPlan == null) return true;
            float t = time - soupPlan.scene.t0;
            if (t >= soupPlan.scene.c && t < soupPlan.scene.d - 0.05f) { cook = soupCook; onBlock = true; }
            else if (t >= soupPlan.scene.c - 0.5f) return false;
            return true;
        }

        void DropStir() { if (soupJob == SoupJob.Stir && soupPlan != null) { scenes.Remove(soupPlan.scene); soupPlan = null; soupJob = SoupJob.None; Index(); } }

        void StartStir(int cook, float time, float stirFor, bool onBlock)
        {
            if (!(At(cook) is Vector2 at)) return;
            PlaySoup(SoupScenes.Stir(cook, at, meals.Fire, SoupToCam, SoupLevel, stirFor, time, onBlock), SoupJob.Stir, cook);
        }

        /// <summary>A grown-up for the pot: somebody free near the fire, else (<paramref name="any"/>) whoever is up.</summary>
        int PotHand(IReadOnlyList<PersonActivity> acts, bool any, params int[] not)
        {
            int k = Nearest(acts, meals.Fire, SoupReach, a => IsGrown(a), not);
            return k != Nobody || !any ? k : Nearest(acts, meals.Fire, 9f, a => IsGrown(a) && Up(a) && !PairStage.TryCue(a.who.Key, clock, out _, out _), not, false);
        }

        string TryFill(IReadOnlyList<PersonActivity> acts, float time, bool force, bool back)
        {
            if (!(Stash is Vector2 stash)) return "no stash";
            if (!TakeOverStir(time, out _, out _)) return "the cook steps off the block first";
            DropStir();
            bool late = force || Hour >= Soup.FillFrom + 0.3f; // nobody free: fetch someone
            int cook = CookKey != Nobody && !byKey.ContainsKey(CookKey) && At(CookKey).HasValue ? CookKey : PotHand(acts, late);
            if (cook == Nobody) return "nobody to fill the pot";
            int helper = PotHand(acts, late, cook);
            if (helper == Nobody && !late) return "nobody to help yet";
            bool kept = !back && SoupIsAt == SoupPlace.OverFire;
            bool fish = sim != null && sim.StewOn(now.day) == StewKind.Fish;
            var plan = SoupScenes.Fill(cook, helper, At(cook).Value, helper != Nobody ? At(helper).Value : meals.Fire, stash, meals.Fire, SoupToCam, fish, kept, SoupLevel, time, back);
            if (!force && EndsInBedOrMeal(plan.scene)) return "bed or a meal comes first";
            PlaySoup(plan, back ? SoupJob.Back : SoupJob.Fill, cook);
            return null;
        }

        const float AwaySeconds = 22f, LastJobSeconds = 6f, ServeSeconds = 14f, BowlSeconds = 9f;

        string TryAway(IReadOnlyList<PersonActivity> acts, float time, bool force, bool aside)
        {
            if (!(Stash is Vector2 stash)) return "no stash";
            if (!TakeOverStir(time, out int on, out _)) return "the cook steps off the block first";
            DropStir();
            int cook = on != Nobody ? on : CookKey != Nobody && !byKey.ContainsKey(CookKey) && At(CookKey).HasValue ? CookKey : Nobody;
            if (!force && cook != Nobody && !StaysUp(KeyRef(cook), AwaySeconds)) cook = Nobody; // whoever goes to bed first leaves it to somebody who stays up
            if (cook == Nobody) { on = Nobody; cook = SupperHand(acts, AwaySeconds); }
            if (cook == Nobody && !force) { on = Nobody; cook = SupperHand(acts, LastJobSeconds); } // the last thing before bed: nobody lets go of the pot half way
            if (cook == Nobody && force) cook = PotHand(acts, true);
            if (cook == Nobody) return "nobody to put the pot away";
            int helper = SupperHand(acts, AwaySeconds, cook);
            if (helper == Nobody && force) helper = PotHand(acts, true, cook);
            int kid = aside ? Nobody : Nearest(acts, meals.Fire, SoupReach, a => IsKid(a) && Up(a) && (force || StaysUp(a.who, AwaySeconds)), new[] { cook, helper }, !force);
            var plan = SoupScenes.Away(cook, helper, kid, At(cook).Value, helper != Nobody ? At(helper).Value : meals.Fire, kid != Nobody ? At(kid).Value : meals.Fire, stash, meals.Fire, SoupToCam, time, aside, SoupLevel, on != Nobody && !aside);
            if (!force && aside && EndsInBedOrMeal(plan.scene)) return "bed or a meal comes first";
            PlaySoup(plan, aside ? SoupJob.Aside : SoupJob.Away, cook);
            return null;
        }

        /// <summary>The bowls for people who sit at the fire to eat (MealDirector's meal): each comes up to the block and sits back down with one.
        /// 0: no soup to give; 1: on their way; 2: wait, the pot is not ready.</summary>
        int ServeEaters(IReadOnlyList<int> keys, IReadOnlyList<Vector2> seats, float time, Dictionary<int, float> servedAt)
        {
            if (OnlyCheats && soupJob == SoupJob.Serve) return 0;
            if (soupJob is not (SoupJob.None or SoupJob.Stir)) return 2;
            if (SoupIsAt != SoupPlace.OverFire || SoupLevel < 0.1f) return SoupWanted.phase is SoupPhase.Filling or SoupPhase.Cooking && !SoupWanted.beside ? 2 : 0;
            if (!TakeOverStir(time, out int giver, out bool on)) return 2;
            if (giver == Nobody && CookKey != Nobody && !byKey.ContainsKey(CookKey)) giver = CookKey;
            for (int pass = 0; pass < 2 && giver == Nobody; pass++) // the cook if she eats here too, else a grown-up
                foreach (var a in pv.Activities)
                    if (Has(keys, a.who.Key) && IsGrown(a) && !byKey.ContainsKey(a.who.Key) && (pass == 1 || planner.JobOf(a.who) == "cook")) { giver = a.who.Key; break; }
            if (giver == Nobody || !(At(giver) is Vector2 giverAt)) return 0;
            var takers = new List<int>(); var at = new List<Vector2>();
            for (int i = 0; i < keys.Count && takers.Count < MostServed; i++) if (keys[i] != giver && !byKey.ContainsKey(keys[i])) { takers.Add(keys[i]); at.Add(seats[i]); }
            if (takers.Count == 0) return 0;
            StartServe(giver, giverAt, on, takers, at, at, false, time, 0f, servedAt);
            return 1;
        }
        static bool Has(IReadOnlyList<int> l, int k) { for (int i = 0; i < l.Count; i++) if (l[i] == k) return true; return false; }

        void StartServe(int giver, Vector2 giverAt, bool onBlock, List<int> takers, List<Vector2> at, List<Vector2> goTo, bool home, float time, float eatFor, Dictionary<int, float> servedAt)
        {
            DropStir();
            bool supper = Hour >= 17f, kept = sim != null && sim.SoupKept(now.day);
            float after = SoupLevel - BowlOfPot * takers.Count;
            soupTo = !supper ? Mathf.Max(0.3f, SoupLevel - 0.15f) : kept ? Mathf.Min(SoupLevel, Mathf.Max(Soup.LeftAfterSupper, after)) : Mathf.Max(0.05f, after);
            if (supper) foreach (int k in takers) soupHad.Add(k);
            var plan = SoupScenes.Serve(giver, giverAt, takers, at, goTo, home, meals.Fire, SoupToCam, SoupLevel, soupTo, time, onBlock, eatFor);
            PlaySoup(plan, SoupJob.Serve, giver);
            soupEatAtFire = false; foreach (var g in goTo) if ((g - meals.Fire).sqrMagnitude < 0.6f * 0.6f) soupEatAtFire = true;
            if (servedAt == null) return;
            foreach (int k in takers)
                foreach (var p in plan.scene.parts[plan.scene.IndexOf(k)])
                    if (p.prop == PropKind.Bowl) { servedAt[k] = time + p.from; break; }
        }

        /// <summary>An evening with nobody planned to eat at the fire: up to four at a time come up for a bowl, until all who are up have had one. Fresh each time: they carry it home;
        /// kept going: they sit down with it.</summary>
        string TryServeNear(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!TakeOverStir(time, out int giver, out bool on)) return "the cook steps off the block first";
            if (giver == Nobody) giver = CookKey != Nobody && !byKey.ContainsKey(CookKey) && At(CookKey).HasValue ? CookKey : SupperHand(acts, ServeSeconds);
            if (giver == Nobody) giver = PotHand(acts, force || Hour >= 18.7f);
            if (giver == Nobody || !(At(giver) is Vector2 giverAt)) return "nobody to give out the soup";
            var takers = new List<int> { giver }; var at = new List<Vector2>(); var goTo = new List<Vector2>();
            bool home = sim == null || !sim.SoupKept(now.day);
            while (takers.Count < 5)
            {
                int k = Nearest(acts, meals.Fire, force ? 9f : SupperReach, a => (IsGrown(a) || IsKid(a)) && Up(a) && (force || !soupHad.Contains(a.who.Key) && !soupAte.Contains(a.who.Key) && ComesToSupper(a) && StaysUp(a.who, BowlSeconds)), takers, false);
                if (k == Nobody) break;
                takers.Add(k); at.Add(At(k).Value);
                goTo.Add(home && Door(k) is Vector2 door ? door : meals.Fire + Rotate(SoupToCam, -65f + 40f * goTo.Count) * 0.36f);
            }
            takers.RemoveAt(0);
            if (takers.Count == 0) return "nobody near for a bowl";
            if (!force && takers.Count < 2 && soupHad.Count == 0 && Hour < 18.8f) return "waiting for more to come";
            StartServe(giver, giverAt, on, takers, at, goTo, home, time, 6f, null);
            return null;
        }

        /// <summary>In front of their own tent, when it is near enough to carry a bowl to.</summary>
        Vector2? Door(int key)
        {
            var h = planner.HomeOf(KeyRef(key));
            if (h.IsNone || !planner.Positions.TryGetPosition(h, out float x, out float z)) return null;
            var p = new Vector2(x, z); var d = meals.Fire - p; float m = d.magnitude;
            return m > 2f || m < 0.45f ? (Vector2?)null : p + d / m * Mathf.Min(0.1f, m - 0.4f);
        }

        string TryPotPeek(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (SoupIsAt != SoupPlace.OverFire || soupJob is not (SoupJob.None or SoupJob.Stir)) return "the pot is not over the fire, or somebody is at it";
            if (!TakeOverStir(time, out int cook, out bool on)) return "the cook steps off the block first";
            int kid = Nearest(acts, meals.Fire, force ? 9f : BorrowReach, a => IsKid(a) && Up(a), null, !force);
            if (kid == Nobody) return "no kid near the fire ('Two kids join the camp' first)";
            DropStir();
            PlaySoup(SoupScenes.Peek(kid, on ? cook : Nobody, At(kid).Value, meals.Fire, meals.Fire, SoupToCam, SoupLevel, time), SoupJob.Peek, on ? cook : Nobody);
            return null;
        }

        string TryDrum(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (SoupIsAt != SoupPlace.Away || ThingBusy(ThingPot)) return "the pot is not turned over by the stash";
            var pot = PotAwayAt; var kids = new List<int>(); var at = new List<Vector2>();
            while (kids.Count < 2)
            {
                int k = Nearest(acts, pot, force ? 9f : BorrowReach, a => IsKid(a) && Up(a), kids, !force);
                if (k == Nobody) break;
                kids.Add(k); at.Add(At(k).Value);
            }
            if (kids.Count == 0) return "no kid free ('Two kids join the camp' first)";
            int g = Nearest(acts, pot, force ? 6f : BorrowReach, a => IsGrown(a) && Up(a), null, !force);
            var s = CampScenes6.PotDrum(kids, at, g, g != Nobody ? At(g).Value : default, pot, SoupToCam, 3.5f, time);
            Add(Thing(s, ThingPot));
            return scenes.Contains(s) ? null : "not now";
        }

        /// <summary>The pot's life uses: a sniff in passing, a kid who wants to see in, a drum by day.</summary>
        void SoupLife(IReadOnlyList<PersonActivity> acts, float time, bool evening)
        {
            bool soup = SoupIsAt == SoupPlace.OverFire && SoupLevel > 0.1f;
            // B30.d: a grown-up passing the soup sniffs and nods (often, at most one per 20 s)
            if (soup && soupJob is SoupJob.None or SoupJob.Stir && Hour >= 7f && Hour < 20f && (!lastAt.TryGetValue(CampUse.PotSniff, out float ls) || time - ls > SniffGap))
                for (int i = 0; i < acts.Count; i++)
                {
                    var a = acts[i];
                    if (!a.moving || byKey.ContainsKey(a.who.Key) || !IsGrown(a) || a.hunt != HuntPhase.None || a.who.Key == CookKey) continue;
                    if (!(At(a.who.Key) is Vector2 p) || (p - meals.Fire).sqrMagnitude > 0.5f * 0.5f) continue;
                    if (Roll(CampUse.PotSniff) > Often) break;
                    Add(SoupScenes.Sniff(a.who.Key, p, meals.Fire, SoupToCam, SoupLevel, time).scene);
                    break;
                }
            // B30.c: a kid tries to look in at dusk (sometimes)
            if (soup && evening && !doneToday.Contains(CampUse.PotPeek) && Roll(CampUse.PotPeek) < Sometimes && LifeOk(CampUse.PotPeek) && soupServedDay != now.day && TryPotPeek(acts, time, false) == null) doneToday.Add(CampUse.PotPeek);
            // B54.i: kids drum on the pot turned over by the stash (by day, sometimes)
            if (Hour >= 8f && Hour < 14.5f && !doneToday.Contains(CampUse.PotDrum) && Roll(CampUse.PotDrum) < Sometimes && LifeOk(CampUse.PotDrum) && !TryWait(CampUse.PotDrum) && SoupIsAt == SoupPlace.Away)
            { TryMark(CampUse.PotDrum); if (TryDrum(acts, time, false) == null) doneToday.Add(CampUse.PotDrum); }
        }

        // ================================================================== drawn (after the dolls)
        void DrawSoup(Transform root, Material material, float time, Func<float, float, float> groundAt)
        {
            if (meals == null) return;
            if (!meals.CampPot || !soupReady || !meals.HasFire) { meals.HideSoup(); return; } // #656: no pot by a fire that isn't lit
            var fire = meals.Fire; var potAt = PotAwayAt;
            var scene = soupPlan?.scene;
            SoupFrame f;
            if (soupPlan != null) f = soupPlan.frame(time - scene.t0);
            else
            {
                f = new SoupFrame { ladleBy = -1, level = SoupLevel };
                if (SoupIsAt == SoupPlace.OverFire) { f.pot = new Vector3(fire.x, SoupGeo.PotBase, fire.y); f.open = 1f; f.block = true; }
                else if (SoupIsAt == SoupPlace.Beside) { var b = PotBesideAt; f.pot = new Vector3(b.x, 0f, b.y); }
                else { f.pot = new Vector3(potAt.x, 0f, potAt.y); f.turn = 180f; f.bowls = true; }
            }
            bool cooks = SoupWanted.phase is SoupPhase.Filling or SoupPhase.Cooking or SoupPhase.Serving && !SoupWanted.beside;
            bool full = f.level > 0.1f && !f.water && f.open > 0.5f && !f.onPole;
            Vector3 Hands(int m)
            {
                if (scene != null && m >= 0 && m < scene.Count)
                {
                    var v = pv.ViewOf(scene.keys[m]);
                    if (v != null && v.gameObject.activeInHierarchy) return root.InverseTransformPoint(HandsMid(v));
                    if (scene.TryPart(scene.keys[m], time, out var p, out _)) return new Vector3(p.pos.x, groundAt(p.pos.x, p.pos.y) + 0.12f, p.pos.y);
                }
                return new Vector3(fire.x, groundAt(fire.x, fire.y) + 0.15f, fire.y);
            }
            Vector2 Ahead(int m)
            {
                var v = scene != null && m >= 0 && m < scene.Count ? pv.ViewOf(scene.keys[m]) : null;
                if (v == null) return SoupToCam;
                var d = root.InverseTransformDirection(v.transform.forward);
                return new Vector2(d.x, d.z).normalized;
            }
            meals.DrawSoup(root, material, new MealDirector.SoupLook
            {
                frame = f, fire = fire, toCam = SoupToCam, bowls = SoupScenes.BowlsAt(potAt, SoupToCam), boils = full && cooks, wisp = full && !cooks,
                winter = LifeClock.SeasonOf(now.day) == Season.Winter, herbs = sim != null && sim.TravellersHerbs, stew = sim != null ? sim.StewOn(now.day) : StewKind.Thin,
                scene = scene, t = scene != null ? time - scene.t0 : 0f,
            }, Hands, Ahead, groundAt);
        }

        // ================================================================== the cheats
        string ForceSoup(CampUse use)
        {
            if (sim == null || planner == null || meals == null) return "no camp yet";
            if (!meals.CampPot) return "needs a camp (a village cooks by the long table)";
            if (!meals.HasFire || !soupReady) return "no fire in the camp";
            var acts = pv.Activities; float time = clock;
            if (soupJob is not (SoupJob.None or SoupJob.Stir)) return "somebody is at the pot already (" + soupJob + ")";
            if (use != CampUse.PotDrum && use != CampUse.PotSniff) DropStir();
            void Over(float level) { if (SoupIsAt != SoupPlace.OverFire || SoupLevel < level) { SoupIsAt = SoupPlace.OverFire; SoupLevel = level; } }
            switch (use)
            {
                case CampUse.PotFill:
                    if (SoupIsAt == SoupPlace.Beside) return TryFill(acts, time, true, true) ?? "the pot hung back over the fire";
                    soupFilledDay = long.MinValue;
                    if (SoupIsAt == SoupPlace.OverFire && !sim.SoupKept(now.day)) { SoupIsAt = SoupPlace.Away; SoupLevel = 0f; }
                    return TryFill(acts, time, true, false) ?? (SoupIsAt == SoupPlace.OverFire ? "the kept pot topped up" : "the pot hung over the fire and filled");
                case CampUse.PotOff:
                    if (SoupIsAt != SoupPlace.OverFire) Over(0.05f); else SoupLevel = 0.05f;
                    return TryAway(acts, time, true, false) ?? "the pot scraped, carried off and turned over";
                case CampUse.PotPeek:
                {
                    Over(0.6f);
                    int cook = PotHand(acts, true);
                    if (cook == Nobody) return TryPotPeek(acts, time, true) ?? "a kid tries to look in";
                    // the cook goes up first; the kid comes when she stirs
                    StartStir(cook, time, 12f, false);
                    var plan = soupPlan;
                    Later(plan.scene.c + 0.6f, () => { { if (soupPlan != plan) return "the cook is done already"; bool was = forcing; forcing = true; try { return TryPotPeek(pv.Activities, clock, true) ?? "the kid comes"; } finally { forcing = was; } } });
                    return "the cook stirs; a kid tries to look in";
                }
                case CampUse.PotSniff:
                {
                    Over(0.6f);
                    int g = Nearest(acts, meals.Fire, 8f, a => IsGrown(a) && Up(a) && a.who.Key != CookKey, null, false);
                    if (g == Nobody) return "no grown-up on view";
                    Add(SoupScenes.Sniff(g, At(g).Value, meals.Fire, SoupToCam, SoupLevel, time).scene);
                    return "someone sniffs the soup";
                }
                case CampUse.Ladle: Over(1f); return TryServeNear(acts, time, true) ?? (sim.SoupKept(now.day) ? "bowls round the fire" : "bowls carried home");
                case CampUse.BigPot:
                {
                    Over(0.6f);
                    int cook = PotHand(acts, true);
                    if (cook == Nobody) return "no grown-up on view";
                    StartStir(cook, time, 6f, false);
                    return "the cook stirs and tastes";
                }
                case CampUse.PotDrum:
                    if (SoupIsAt != SoupPlace.Away) { DropStir(); SoupIsAt = SoupPlace.Away; SoupLevel = 0f; }
                    return TryDrum(acts, time, true) ?? "kids drum on the pot";
            }
            return "not a soup use: " + use;
        }

        /// <summary>"Soup: ...": the pot straight in one of its five states (the hour goes to that state's; the supper pick with it).</summary>
        public string DebugSoup(SoupPhase phase)
        {
            if (sim == null || !(meals is { CampPot: true })) return "needs a camp with a fire";
            if (phase == SoupPhase.KeptWarm) sim.DebugSupper(SupperPick.Pot); else if (phase == SoupPhase.Away) sim.DebugSupper(SupperPick.Baskets);
            string r = PeopleView.DebugSetHour(phase switch { SoupPhase.Away => 11f, SoupPhase.KeptWarm => 11f, SoupPhase.Filling => Soup.FillFrom + 0.02f, SoupPhase.Cooking => 17f, _ => Soup.ServeFrom + 0.02f });
            soupReady = false;
            return $"soup {phase}: {r}";
        }

        /// <summary>The spit's cheat wants the fire: the pot is out of its way at once.</summary>
        void ClearFireForSpit()
        {
            if (soupPlan != null) { scenes.Remove(soupPlan.scene); soupPlan = null; soupJob = SoupJob.None; Index(); }
            soupFilledDay = long.MinValue;
            if (SoupIsAt != SoupPlace.OverFire) return;
            bool kept = sim != null && sim.SoupKept(now.day);
            SoupIsAt = kept ? SoupPlace.Beside : SoupPlace.Away; if (!kept) SoupLevel = 0f;
        }
    }
}
