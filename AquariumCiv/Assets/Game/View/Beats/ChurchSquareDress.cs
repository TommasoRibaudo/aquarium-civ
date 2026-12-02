// #861 (owner 2026-12-02): the church square's furniture as the view and the beats see it: Sim.Settle.SquareFurniture's spots (the layout, the
// rules that keep it to the rim, shared with the planner's rings) in Vector2s, with the benches' seats. Pure: AnimBench compiles it.
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>One thing on the church square (a <see cref="SquareSpot"/>): its kind, middle (box x, z), the way it faces (a bench: the way its
    /// sitters look) and its footprint's half sizes along <see cref="Across"/> and <see cref="facing"/>.</summary>
    public struct SquareItem
    {
        public SquareThing kind;
        public Vector2 at, facing;
        public float halfLong, halfDeep;
        public Vector2 Across => new Vector2(-facing.y, facing.x);
        /// <summary>The piece's yaw (degrees) so its local −z (the front: a bench's sitters' side) looks along <see cref="facing"/>.</summary>
        public float Yaw => Mathf.Atan2(-facing.x, -facing.y) * Mathf.Rad2Deg;
        public const int Seats = 2;
        /// <summary>Seat <paramref name="i"/> of a bench, on the ground under the sitter.</summary>
        public Vector2 Seat(int i) => at + Across * ((i - 0.5f * (Seats - 1)) * ChurchSquareDress.SeatGap);
        /// <summary>Where a sitter stands before sitting down (just in front of the seat).</summary>
        public Vector2 Before(int i) => Seat(i) + facing * ChurchSquareDress.StandOff;
        /// <summary>The footprint's corners and edge midpoints (the clearance checks); a round thing's (the tree's ring, the lamp's foot) rim
        /// and middle, as <see cref="SquareFurniture"/> places them.</summary>
        public IEnumerable<Vector2> Samples()
        {
            if (kind == SquareThing.Tree || kind == SquareThing.Lamp)
            {
                yield return at;
                for (int k = 0; k < 12; k++) yield return at + new Vector2(Mathf.Cos(k * Mathf.PI / 6f), Mathf.Sin(k * Mathf.PI / 6f)) * halfLong;
                yield break;
            }
            var a = Across;
            for (int i = -2; i <= 2; i++)
                for (int j = -1; j <= 1; j++)
                    yield return at + a * (halfLong * i / 2f) + facing * (halfDeep * j);
        }
    }

    public static class ChurchSquareDress
    {
        /// <summary>Two sitters' spacing on a bench; how far before the seat a sitter stands.</summary>
        public const float SeatGap = 0.1f, StandOff = 0.06f;
        public static float BenchHalf => SquareFurniture.BenchHalf;
        public static float TreeRing => SquareFurniture.TreeRing;
        public static float PlanterHalf => SquareFurniture.PlanterHalf;

        static readonly List<SquareSpot> tmp = new List<SquareSpot>();

        /// <summary>The things on a church square (<see cref="SquareFurniture.Items"/>): centre <paramref name="c"/>, <paramref name="front"/> the way
        /// out of the church door, half sizes across and along it.</summary>
        public static void Items(int variant, Vector2 c, Vector2 front, float hw, float hd, List<SquareItem> into)
        {
            into.Clear();
            lock (tmp)
            {
                SquareFurniture.Items(variant, c.x, c.y, front.x, front.y, hw, hd, tmp);
                foreach (var s in tmp)
                    into.Add(new SquareItem { kind = s.kind, at = new Vector2(s.x, s.z), facing = new Vector2(s.fx, s.fz), halfLong = s.halfLong, halfDeep = s.halfDeep });
            }
        }

        /// <summary>The benches alone (in <see cref="Items"/>' order).</summary>
        public static void Benches(int variant, Vector2 c, Vector2 front, float hw, float hd, List<SquareItem> into)
        {
            Items(variant, c, front, hw, hd, into);
            into.RemoveAll(i => i.kind != SquareThing.Bench);
        }
    }
}
