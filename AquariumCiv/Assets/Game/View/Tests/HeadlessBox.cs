using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #823: a live box with no scene (EditMode): a BoxView, its SimLayoutSource and a PeopleView on one object, the people stepped by
    /// hand with <see cref="PeopleView.Tick"/>. Built for the PlayMode classes that only ever ticked the planner or the people by hand.
    /// <para>No static Find-based debug cheat is used on it (PeopleView.DebugSetHour, SimLayoutSource.DebugSkipYears, ...): an EditMode
    /// run shares the Editor's open scene, whose own PeopleView those would find. The helpers here call the same code on this box.</para>
    /// </summary>
    internal static class HeadlessBox
    {
        /// <summary>The frame time the hand-driven helpers step by (the phone's 30 fps).</summary>
        public const float Dt = 1f / 30f;

        static readonly FieldInfo PreviewField = typeof(SimLayoutSource).GetField("preview", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>What Slice.unity's GameClock plays with: the scene's serialized config (only festivalMoodLift differs from the code's
        /// defaults) plus what GameClock.Awake switches on (moments, married births, the living land when asked).</summary>
        public static SimConfig SliceConfig(bool livingLand) => new SimConfig
        {
            festivalMoodLift = 0.05f,
            moments = true,
            marriedBirths = true,
            ecology = livingLand,
        };

        /// <summary>A new box as a PlayMode test's <c>OpenSlice(seed)</c> starts it: a new world, the first run skipped, the stock set
        /// down (NewStartView with AutoArrival off). The scene's bootstraps and views add nothing to the sim here.</summary>
        public static SimCore NewSliceSim(int seed, bool livingLand = false)
        {
            var cfg = SliceConfig(livingLand);
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            FirstRun.Begin(sim).SkipAll();
            sim.SetDownStock();
            return sim;
        }

        /// <summary>The box on <paramref name="sim"/> (null: the SimLayoutSource's own preview of <paramref name="seed"/> lived
        /// <paramref name="years"/>, as PeopleViewTests always built it). The caller destroys the returned object.</summary>
        public static GameObject New(SimCore sim, out BoxView box, out PeopleView people, int seed = 20261029, float years = 10f)
        {
            var go = new GameObject("TestPeopleBox");
            go.SetActive(false);
            box = go.AddComponent<BoxView>();
            box.bakeAO = false;
            box.logRebuilds = false;
            var src = go.AddComponent<SimLayoutSource>();
            src.previewSeed = seed;
            src.previewYears = years;
            if (sim != null)
            {
                Assert.IsNotNull(PreviewField, "SimLayoutSource keeps its preview sim in a field named 'preview'");
                PreviewField.SetValue(src, sim);
            }
            people = go.AddComponent<PeopleView>();
            go.SetActive(true);
            people.Tick(0f);
            return go;
        }

        public static GameObject New(int seed, float years, out BoxView box, out PeopleView people) => New(null, out box, out people, seed, years);

        /// <summary>A box on a new Slice sim (<see cref="NewSliceSim"/>).</summary>
        public static GameObject Slice(int seed, bool livingLand, out SimCore sim, out BoxView box, out PeopleView people)
        {
            sim = NewSliceSim(seed, livingLand);
            return New(sim, out box, out people);
        }

        /// <summary>#888: what a new play session (and PlayMode's TestStatics.ClearShared) resets, for a headless box. An EditMode assembly run
        /// shares the game's statics across tests: a box built earlier with the same seed left CampLife's tree visits done, and a later
        /// box's quiet visit and wedding were skipped (RunInViewTests.ATownsRunInsPlayClean passed alone, failed in the assembly run). Call
        /// it before building a box. It leaves out what needs the scene (CampBedrolls.Clear destroys its drawn rolls, the HUD's toasts).</summary>
        public static void FreshSession()
        {
            CampLife.ForgetTreeVisits();
            PairStage.Clear();
            PondLife.DuckStarts.Clear();
            PeopleView.ExtraSolids.Clear();
            PeopleView.KeepClear.Clear();
            ConsequencePropsView.HeldBack.Clear();
            ConsequencePropsView.ResetLooks();
            foreach (var m in SessionResets()) m.Invoke(null, null);
        }

        static List<MethodInfo> sessionResets;
        /// <summary>The game's own "fresh play session" resets: [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] on a static method with
        /// no parameters, in the AquariumCiv.* runtime assemblies (as TestStatics finds them in PlayMode).</summary>
        static List<MethodInfo> SessionResets()
        {
            if (sessionResets != null) return sessionResets;
            sessionResets = new List<MethodInfo>();
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = a.GetName().Name;
                if (!name.StartsWith("AquariumCiv.") || name.Contains("Tests") || name.Contains("Editor") || name.Contains("Prototypes") || name.Contains("Spikes")) continue;
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in types)
                {
                    if (t.ContainsGenericParameters) continue;
                    foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        var at = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                        if (at != null && at.loadType == RuntimeInitializeLoadType.SubsystemRegistration && m.GetParameters().Length == 0) sessionResets.Add(m);
                    }
                }
            }
            return sessionResets;
        }

        /// <summary><paramref name="n"/> frames of <see cref="Dt"/> (a PlayMode <c>Frames(n)</c> / <c>yield return null</c>).</summary>
        public static void Frames(PeopleView pv, int n)
        {
            for (int i = 0; i < n; i++) pv.Tick(Dt);
        }

        /// <summary>About <paramref name="seconds"/> of frames (a PlayMode <c>WaitForSecondsRealtime</c>).</summary>
        public static void Wait(PeopleView pv, float seconds) => Frames(pv, Mathf.CeilToInt(seconds / Dt));

        /// <summary>SimLayoutSource.DebugSkipYears on this box: lives the years a year at a time, crossing eras when ready if the
        /// source does, and rebuilds the box.</summary>
        public static void SkipYears(GameObject go, float years)
        {
            var src = go.GetComponent<SimLayoutSource>();
            SimLayoutSource.Skip(src.Sim, years, src.autoAdvanceEras);
            go.GetComponent<BoxView>().Refresh();
        }

        /// <summary>MomentPlayer.DebugGrowVillage on this box (it needs a GameClock): a camp lives 12 hours and crosses into the
        /// village, the village lives <paramref name="years"/> (GameClock.DebugSkipHours: one real hour is a year), the glass is cleaned
        /// and the town made ready.</summary>
        public static void GrowVillage(GameObject go, float years)
        {
            var sim = go.GetComponent<SimLayoutSource>().Sim;
            if (sim.State.era == Era.Camp) { sim.Advance(12f); sim.ForceNextEra(); }
            Assert.AreEqual(Era.Village, sim.State.era, "grown into a village");
            sim.Advance(years);
            sim.CleanAll();
            if (!sim.State.eraReady) sim.ForceEraReady();
            go.GetComponent<BoxView>().Refresh();
        }

        /// <summary>Sim.ForceNextEra on this box, rebuilt at once (the scene plays the era wave).</summary>
        public static void NextEra(GameObject go)
        {
            go.GetComponent<SimLayoutSource>().Sim.ForceNextEra();
            go.GetComponent<BoxView>().Refresh();
        }
    }
}
