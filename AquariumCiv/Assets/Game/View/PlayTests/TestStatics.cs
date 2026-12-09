using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AquariumCiv.Audio;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using UnityEngine;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #821: a whole PlayMode batch is one play session, so a static a test sets (a debug switch, a cheat, a "hold") stays set for every
    /// class after it, and tests failed in batches but passed alone. This snapshots every static, non-readonly, non-const field of a
    /// primitive, enum, string or nullable-primitive type in the game's runtime assemblies (public or not, auto-property backing fields
    /// too) once per run, before the first test (<see cref="SaveSandbox"/>), and <see cref="Restore"/> puts back each one a test changed.
    /// A public, test-settable switch that comes back is logged ("[statics] restored ShowMeDirector.BubblesOn False -> True") so a leak
    /// is visible; the game's private state (counters, caches, the guard of a rebuild) comes back quietly. Reference-type statics
    /// (singletons, queues, lists) are not snapshotted: <see cref="ClearShared"/> empties the ones known to carry state between boxes.
    /// Don't rely on it for order: a test still sets what it needs.
    /// </summary>
    public static class TestStatics
    {
        /// <summary>Never restored. Each is "TypeName.field" (a property's backing field by the property's name), with the reason.</summary>
        static readonly Dictionary<string, string> Excluded = new()
        {
            // SaveSandbox points every clock at the test save folder for the whole run; OpenBox moves it to a folder per load and
            // CloseSlice moves it back. A restore must never be able to point a clock at the player's save.
            ["GameClock.SaveFolderOverride"] = "the run's save sandbox",
            // Application-lifetime guard of Application.logMessageReceived: put back to false, the next call hooks the ring twice.
            ["LogRing.hooked"] = "a once-per-application hook",
            // The frost's switches live behind setters that start or stop the frame copy (Refresh); writing the field skips that and
            // leaves the copy running with frost off (or the reverse). TestStatics puts On/Blur/Suspended back through the setters.
            ["FrostSwitch.on"] = "restored through FrostSwitch.On",
            ["FrostSwitch.blur"] = "restored through FrostSwitch.Blur",
            ["FrostSwitch.suspended"] = "restored through FrostSwitch.Suspended",
            ["FrostSwitch.owned"] = "paired with the frame copy",
            ["FrostSwitch.tintAlpha"] = "the day light writes it every frame",
            // Mirrors of state outside the field, rewritten by the running game: putting the field back alone makes it disagree with
            // what it mirrors (the next scene sets them again anyway).
            ["SeasonCalendar.Shift"] = "every SimCore sets it from its save",
            ["FrameRateDirector.Target"] = "mirrors Application.targetFrameRate",
            ["NightLamps.Level"] = "mirrors a shader global",
            ["SeasonLook.Snow"] = "mirrors a shader global",
            ["SeasonLook.Writes"] = "guards the shader globals' write (paired with Snow)",
            ["HudInk.Daylight"] = "the day light writes it every frame",
        };

        /// <summary>Restored but not logged: the harness sets them for every test (OpenSlice: AcceptInputUnfocused), so a line each
        /// test would only bury the real leaks.</summary>
        static readonly HashSet<string> Quiet = new() { "GlassMotion.Instant" };

        sealed class Entry
        {
            public FieldInfo field;
            public string name;
            public bool loud;
            public object value;
        }

        static List<Entry> snapshot;
        static bool frostOn, frostSuspended;
        static float frostBlur;

        /// <summary>True once the run's snapshot is taken.</summary>
        public static bool Taken => snapshot != null;

        /// <summary>The fields restored by the last <see cref="Restore"/> ("Type.field old -> new").</summary>
        public static readonly List<string> LastRestored = new();

        /// <summary>Takes the run's snapshot (once; later calls do nothing).</summary>
        public static void Snapshot()
        {
            if (snapshot != null) return;
            snapshot = Take();
            frostOn = FrostSwitch.On; frostBlur = FrostSwitch.Blur; frostSuspended = FrostSwitch.Suspended;
        }

        /// <summary>The values now, for a later <see cref="Put"/> (OpenBox uses it so a box's build leaves no switch behind).</summary>
        public static object Capture() => Take();

        /// <summary>Puts back the fields <paramref name="captured"/> (from <see cref="Capture"/>) holds, quietly. Returns how many changed.</summary>
        public static int Put(object captured) => Apply((List<Entry>)captured, false);

        /// <summary>Puts back every snapshotted field a test changed, logs the public ones, and empties the shared collections. Takes
        /// the snapshot instead when there is none yet (a class run alone outside the namespace's SaveSandbox). Returns how many changed.</summary>
        public static int Restore()
        {
            if (snapshot == null) { Snapshot(); return 0; }
            int n = Apply(snapshot, true);
            FrostSwitch.On = frostOn; FrostSwitch.Blur = frostBlur; FrostSwitch.Suspended = frostSuspended;
            ClearShared();
            return n;
        }

        /// <summary>
        /// Static collections and singletons that carry one box's state into the next test's box. Each is emptied with the game's own
        /// reset where it has one. Not cleared, on purpose: mesh caches (PegDoll, QuadDoll, LifeLooks, ShapingMeshes, CampLife.Dogs:
        /// application-lifetime meshes, rebuilding them leaks), the word tables (readonly lookups), EcoLand's land cache (pure function
        /// of the preset), LogRing's lines (the feedback log), and the view hooks on PeopleView (each view sets its own at Awake).
        /// Known and left (no reset hook, low risk): MusicDirector's holds, GlassTapGuard's live list.
        /// </summary>
        public static void ClearShared()
        {
            GameUiPanel.Toasts.Clear(); // a toast or a held lane from the last box covers what the next test taps
            GameUiPanel.Toasts.ClearHolds();
            GameUiPanel.Bubbles.Clear(); // a speaker from a destroyed scene keeps the one-word slot
            CampLife.ForgetTreeVisits(); // weddings and quiet visits done, by id: a box with the same seed would skip them
            ConsequencePropsView.HeldBack.Clear();
            ConsequencePropsView.ResetLooks();
            PairStage.Clear();
            CampBedrolls.Clear();
            PondLife.DuckStarts.Clear();
            UiInput.DebugBlocks.Clear();
            Sfx.ResetLog();
            HeldMomentLean.DebugForget();
            // the game's own "fresh play session" resets ([RuntimeInitializeOnLoadMethod(SubsystemRegistration)]: StagedMoments' lives
            // and counters, the deer and wolf hand-offs, ReplayGate, ...). Each must stay safe to call again (tooling.md, #821).
            foreach (var m in SessionResets()) m.Invoke(null, null);
        }

        static List<MethodInfo> sessionResets;
        static List<MethodInfo> SessionResets()
        {
            if (sessionResets != null) return sessionResets;
            sessionResets = new List<MethodInfo>();
            foreach (var t in GameTypes())
                foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var at = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                    if (at != null && at.loadType == RuntimeInitializeLoadType.SubsystemRegistration && m.GetParameters().Length == 0) sessionResets.Add(m);
                }
            return sessionResets;
        }

        /// <summary>The game's runtime assemblies: "AquariumCiv.*", not tests, not the Editor, not the prototypes or spikes (the Slice
        /// scene never loads them).</summary>
        static IEnumerable<Type> GameTypes()
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = a.GetName().Name;
                if (!name.StartsWith("AquariumCiv.") || name.Contains("Tests") || name.Contains("Editor") || name.Contains("Prototypes") || name.Contains("Spikes")) continue;
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in types) if (!t.ContainsGenericParameters) yield return t;
            }
        }

        static bool Simple(Type t)
        {
            var u = Nullable.GetUnderlyingType(t) ?? t;
            return u.IsPrimitive || u.IsEnum || u == typeof(string) || u == typeof(decimal);
        }

        /// <summary>"Type.Name" for a field, a property's backing field by the property's name.</summary>
        static string NameOf(FieldInfo f, out PropertyInfo prop)
        {
            prop = null;
            string n = f.Name;
            if (n.StartsWith("<") && n.Contains(">k__BackingField"))
            {
                n = n.Substring(1, n.IndexOf('>') - 1);
                prop = f.DeclaringType.GetProperty(n, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            }
            return f.DeclaringType.Name + "." + n;
        }

        static List<Entry> Take()
        {
            var list = new List<Entry>();
            foreach (var t in GameTypes())
                foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.IsLiteral || f.IsInitOnly || !Simple(f.FieldType)) continue;
                    if (f.IsDefined(typeof(ThreadStaticAttribute), false)) continue; // a value per thread: the main thread's is all a test sees
                    string name = NameOf(f, out var prop);
                    if (Excluded.ContainsKey(name)) continue;
                    // loud: a switch a test can set (a public field, or a property with a public setter)
                    bool loud = (prop != null ? prop.SetMethod != null && prop.SetMethod.IsPublic : f.IsPublic) && !Quiet.Contains(name);
                    object v;
                    try { v = f.GetValue(null); }
                    catch (Exception) { continue; } // a type whose static constructor throws outside the game: not ours to restore
                    list.Add(new Entry { field = f, name = name, loud = loud, value = v });
                }
            return list;
        }

        static int Apply(List<Entry> entries, bool log)
        {
            if (entries == null) return 0;
            if (log) LastRestored.Clear();
            int n = 0;
            foreach (var e in entries)
            {
                object now;
                try { now = e.field.GetValue(null); }
                catch (Exception) { continue; }
                if (Equals(now, e.value)) continue;
                e.field.SetValue(null, e.value);
                n++;
                if (!log) continue;
                string line = $"{e.name} {Show(now)} -> {Show(e.value)}";
                LastRestored.Add(line);
                if (e.loud) Debug.Log("[statics] restored " + line);
            }
            return n;
        }

        static string Show(object v) => v == null ? "null" : v is string s ? "\"" + s + "\"" : v.ToString();
    }
}
