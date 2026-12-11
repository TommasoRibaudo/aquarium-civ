// #878 (B91): which beat a B91 use plays and whom it needs, pure (no scene state): CampLife.SmokeTanUses picks the people and the places,
// this builds the HouseUse from the beats worker's builders (View/Beats/SmokehouseScenes.cs, TanneryScenes.cs, RackGoScenes.cs). The EditMode
// test builds every use on the bench lot.
using System.Collections.Generic;
using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>B91: the people and places a use is built from. <see cref="a"/> is the worker (the smoker, the tanner, the fisher, the hunter,
    /// the gatherer, the first sitter or kid); <see cref="b"/> the second (a kid's friend, a neighbour, a helper, a sitter); kids for d.1 / d.2;
    /// <see cref="n"/> fish, strips or pelts; <see cref="store"/> where a carry ends; <see cref="rack"/> / <see cref="along"/> a camp rack's middle
    /// and bar (B91.e); <see cref="which"/> B91.e's rack (0 fish, 1 hide, 2 the mat) or c.7 / c.8's rail spot.</summary>
    public struct SmokeTanCast
    {
        public int a, b;
        public Vector2 aAt, bAt;
        public int[] kids;
        public Vector2[] kidsAt;
        public int n, which, pile;
        public bool flag, elder;
        public Vector2 store, rack, along, to;
    }

    public static class SmokeTanDirector
    {
        const int Nobody = VillageScenes.Nobody;

        /// <summary>The smokehouse's uses (B91.a, B91.b); the rest of the range is the tannery's and B91.e.</summary>
        public static bool IsSmokehouse(CampUse u) => u >= CampUse.SmokeCatch && u <= CampUse.SmokePup;
        public static bool IsSmokeTan(CampUse u) => u >= CampUse.SmokeCatch && u <= CampUse.RacksGo;

        /// <summary>How many people a use needs: grown-ups (the worker first) and kids. B91.e takes two grown-ups for the racks, one for the mat.</summary>
        public static (int grown, int kids) Needs(CampUse u, int which = 0) => u switch
        {
            CampUse.SmokeSneak => (1, 2),
            CampUse.SmokePlume => (0, 2),
            CampUse.SmokeWarmWall => (2, 0),
            CampUse.SmokeShare => (2, 0),
            CampUse.TanNoses => (0, 2),
            CampUse.TanDare => (1, 3),
            CampUse.TanBreak or CampUse.TanBench or CampUse.TanShow => (2, 0),
            CampUse.RacksGo => (which == 2 ? 1 : 2, 0),
            _ => (1, 0),
        };

        /// <summary>The use built on <paramref name="lot"/> (the smokehouse's for B91.a/b and B91.e's fish rack and mat, the tannery's for B91.c/d
        /// and the hide rack). Null when the cast is short.</summary>
        public static HouseUse Build(CampUse u, SmokeTanLot lot, in SmokeTanCast c, float t0)
        {
            // tester 2026-12-10: the beats' walks go round the building's walls (straight lines took the tanner through the house to the wash)
            var body = IsSmokehouse(u) || u == CampUse.RacksGo && c.which != 1 ? SmokeTanSpots.SmokeBody : SmokeTanSpots.TanBody;
            HousePieceScenes.Who.KeepOut = (a, b) => Round(lot, body, a, b);
            try { return BuildRaw(u, lot, c, t0); }
            finally { HousePieceScenes.Who.KeepOut = null; }
        }

        /// <summary>The corners (box points) a walk from a to b takes round the walls <paramref name="body"/> of this lot; null: straight.</summary>
        public static List<Vector2> Round(SmokeTanLot lot, float[] body, Vector2 a, Vector2 b)
        {
            Vector2 L(Vector2 p) { var r = p - lot.mid; return new Vector2(Vector2.Dot(r, lot.Right) / lot.k, -Vector2.Dot(r, lot.outward) / lot.k); }
            Vector2 la = L(a), lb = L(b);
            int n = SmokeTanSpots.Around(body, la.x, la.y, lb.x, lb.y, out float c1x, out float c1z, out float c2x, out float c2z);
            if (n == 0) return null;
            var list = new List<Vector2> { lot.At(c1x, c1z) };
            if (n == 2) list.Add(lot.At(c2x, c2z));
            return list;
        }

        static HouseUse BuildRaw(CampUse u, SmokeTanLot lot, in SmokeTanCast c, float t0)
        {
            int kid0 = c.kids != null && c.kids.Length > 0 ? c.kids[0] : Nobody, kid1 = c.kids != null && c.kids.Length > 1 ? c.kids[1] : Nobody;
            Vector2 k0At = c.kidsAt != null && c.kidsAt.Length > 0 ? c.kidsAt[0] : c.aAt, k1At = c.kidsAt != null && c.kidsAt.Length > 1 ? c.kidsAt[1] : k0At;
            switch (u)
            {
                case CampUse.SmokeCatch: return SmokehouseScenes.CatchIn(c.a, c.aAt, lot, t0);
                case CampUse.SmokeSplit: return SmokehouseScenes.SplitAndSalt(c.a, c.aAt, lot, Mathf.Clamp(c.n, 3, 5), t0);
                case CampUse.SmokeHang: return SmokehouseScenes.HangAtHatch(c.a, c.aAt, lot, Mathf.Clamp(c.n, 1, 5), t0);
                case CampUse.SmokeFeed: return SmokehouseScenes.FeedTheSmoke(c.a, c.aAt, lot, t0);
                case CampUse.SmokeCheck: return SmokehouseScenes.CheckAFish(c.a, c.aAt, lot, Mathf.Max(1, c.n), c.flag, t0);
                case CampUse.SmokeTakeDown: return SmokehouseScenes.TakeDown(c.a, c.aAt, lot, Mathf.Clamp(c.n, 1, 6), c.store, t0);
                case CampUse.SmokeMeat: return SmokehouseScenes.MeatIn(c.a, c.aAt, lot, Mathf.Clamp(c.n, 2, 4), t0);
                case CampUse.SmokeBerries: return SmokehouseScenes.BerriesToLoft(c.a, c.aAt, lot, t0);
                case CampUse.SmokeSack: return SmokehouseScenes.SackTheLoft(c.a, c.aAt, lot, c.store, t0);
                case CampUse.SmokeSneak:
                    if (kid0 == Nobody) return null;
                    return SmokehouseScenes.SneakFish(c.a, kid0, k0At, kid1, k1At, lot, t0);
                case CampUse.SmokePlume:
                    if (kid0 == Nobody) return null;
                    return SmokehouseScenes.WatchThePlume(kid0, k0At, kid1, k1At, lot, t0);
                case CampUse.SmokeSniff: return SmokehouseScenes.SniffTheSmoke(c.a, c.aAt, c.to, lot, t0);
                case CampUse.SmokeWarmWall:
                {
                    bool two = c.b != Nobody;
                    var sitters = two ? new[] { c.a, c.b } : new[] { c.a };
                    var at = two ? new[] { c.aAt, c.bAt } : new[] { c.aAt };
                    return SmokehouseScenes.WarmWall(sitters, at, c.elder ? sitters[sitters.Length - 1] : Nobody, lot, 8f, t0);
                }
                case CampUse.SmokeShare:
                    if (c.b == Nobody) return null;
                    return SmokehouseScenes.ShareAFish(c.a, c.aAt, c.b, 0, lot, t0);
                case CampUse.SmokePup:
                {
                    var table = lot.At(SmokehouseB.Table);
                    return SmokehouseScenes.PupShooed(c.a, lot.At(SmokehouseB.TableStand), table, SmokehouseScenes.TendHatchPose, lot.At(0.35f, -0.4f), table,
                        lot.At(-0.4f, -0.45f), lot, t0);
                }
                case CampUse.TanHideIn: return TanneryScenes.HideIn(c.a, c.aAt, lot, t0);
                case CampUse.TanStir: return TanneryScenes.StirTheLime(c.a, c.aAt, lot, t0);
                case CampUse.TanBeam: return TanneryScenes.BeamWork(c.a, c.aAt, lot, t0);
                case CampUse.TanBark: return TanneryScenes.BarkIn(c.a, c.aAt, lot, t0);
                case CampUse.TanStretch: return TanneryScenes.StretchInTheLoft(c.a, c.aAt, lot, Mathf.Clamp(c.which, 0, 2), t0);
                case CampUse.TanTakeDown: return TanneryScenes.LeatherDown(c.a, c.aAt, lot, Mathf.Clamp(c.which, 0, 2), Mathf.Max(0, c.pile), t0);
                case CampUse.TanNoses:
                    if (kid0 == Nobody) return null;
                    return TanneryScenes.NosesPinched(c.kids, c.kidsAt, c.b, c.bAt, c.to, lot, t0);
                case CampUse.TanDare:
                {
                    if (c.kids == null || c.kids.Length < 2) return null;
                    var others = new int[c.kids.Length - 1];
                    System.Array.Copy(c.kids, 1, others, 0, others.Length);
                    return TanneryScenes.TheDare(c.a, c.kids[0], others, k0At, lot, t0);
                }
                case CampUse.TanWash: return TanneryScenes.TannerWashes(c.a, c.aAt, lot, t0);
                case CampUse.TanBreak:
                case CampUse.TanBench:
                {
                    if (c.b == Nobody) return null;
                    var chat = TanneryScenes.SitAndChat(c.a, c.aAt, c.b, c.bAt, u == CampUse.TanBench, lot, u == CampUse.TanBreak ? 6f : 8f, t0);
                    if (chat != null) chat.scene.use = u; // d.6 is its own use (the day's once), though the beat is d.8's sit
                    return chat;
                }
                case CampUse.TanShow:
                    if (c.b == Nobody) return null;
                    return TanneryScenes.ShowTheLeather(c.a, c.b, c.bAt, c.to, lot, t0);
                case CampUse.RacksGo:
                    switch (c.which)
                    {
                        case 0: return c.b == Nobody ? null : RackGoScenes.FishRackGoes(c.a, c.aAt, c.b, c.bAt, c.rack, c.along, lot, t0);
                        case 1: return c.b == Nobody ? null : RackGoScenes.HideRackGoes(c.a, c.aAt, c.b, c.bAt, c.rack, c.along, Mathf.Clamp(c.n, 1, 3), lot, t0);
                        default: return RackGoScenes.MatGoes(c.a, c.aAt, c.rack, c.along, lot, t0);
                    }
            }
            return null;
        }
    }
}
