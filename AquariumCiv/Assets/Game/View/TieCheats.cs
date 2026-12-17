using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;

namespace AquariumCiv.View
{
    /// <summary>#1012 debug panel "Ties": a friend dies (the survivor's season of missing them can be watched: the grave visits, the
    /// evening sit alone or with someone close), two people made friends, and what the ties are now.</summary>
    public static class TieCheats
    {
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static string FriendDies()
        {
            var sim = Sim;
            if (sim == null) return "no living box";
            var who = sim.DebugFriendDies(out var dead, out string why);
            if (who == null) return "not now: " + why;
            return $"{dead.FullName} died; {who.FullName}, their close friend, misses them for a season (graves some evenings, sits alone or someone close comes)";
        }

        public static string MakeFriends()
        {
            var sim = Sim;
            if (sim == null) return "no living box";
            var grown = sim.State.notables.Where(n => n.alive && n.age >= 16f).OrderBy(n => n.id).ToList();
            foreach (var a in grown)
                foreach (var b in grown)
                    if (a.id < b.id && sim.Warmth(a.id, b.id) < SimCore.FriendAt && a.partnerId != b.id && a.parentId != b.id && b.parentId != a.id && (a.parentId < 0 || a.parentId != b.parentId))
                    {
                        sim.DebugWarm(a.id, b.id, 6);
                        return $"{a.FullName} and {b.FullName}: six months of meetings at once (warmth {sim.Warmth(a.id, b.id):0.00})";
                    }
            return "everyone grown is already friends";
        }

        public static string Show()
        {
            var sim = Sim;
            if (sim == null) return "no living box";
            var parts = sim.State.notables.Where(n => n.alive && n.age >= 16f).Select(n =>
            {
                var f = sim.FriendsOf(n).Select(o => o.name);
                var miss = sim.MissingNow(n);
                return $"{n.name}: {string.Join("/", f)}{(n.rivalId >= 0 ? " rival " + sim.FindNotable(n.rivalId)?.name : "")}{(miss != null ? " misses " + miss.name : "")}";
            });
            var ev = sim.State.tieEvents.Skip(System.Math.Max(0, sim.State.tieEvents.Count - 4)).Select(e => $"{e.kind}({e.why}) {sim.FindNotable(e.a)?.name}+{sim.FindNotable(e.b)?.name}");
            return string.Join("; ", parts) + " | last: " + string.Join(", ", ev);
        }
    }
}
