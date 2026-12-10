using System;
using System.Collections.Generic;

namespace AquariumCiv.View.ShowMe
{
    /// <summary>A point on the land (box space: x, z on the ground, y its height).</summary>
    public struct FramePoint
    {
        public float x, y, z;
        public FramePoint(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public override string ToString() => $"({x:0.00}, {z:0.00})";
    }

    /// <summary>The camera Show me frames with, as plain numbers (the view fills it from BoxCamera): yaw and pitch in degrees
    /// (looking down), the vertical field of view, the screen's aspect (width / height), the camera's distance at zoom 1
    /// (BoxCamera.FitDistance), how far its pivot sits above the aim's ground (BoxCameraMath.PivotOver), the zoom range, and a
    /// standing doll's height at a zoom (they grow a little as the camera backs off).</summary>
    public sealed class FrameLens
    {
        public float yaw, pitch = 52f, fov = 22f, aspect = 1179f / 2556f, fitDistance = 50f, pivotAbove = 0f;
        public float minZoom = 0.2f, maxZoom = 1f;
        public Func<float, float> dollHeight = _ => 0.213f;
    }

    /// <summary>Where Show me lands for a staged echo (#688 option A): the aim on the ground, the zoom, and who must stay in frame
    /// (indices into the cast list given; -1 is the echo's own spot).</summary>
    public sealed class EchoShot
    {
        public FramePoint aim;
        public float zoom = 1f;
        /// <summary>The cast kept in frame: the lead always, everyone within <see cref="ShowMeFrame.Reach"/> of the spot.</summary>
        public readonly List<int> framed = new List<int>();
        /// <summary>Everyone framed fits the band at <see cref="zoom"/> (false only when even the widest view can't hold them).</summary>
        public bool fits;
        public override string ToString() => $"aim {aim} zoom {zoom:0.00} framing {framed.Count}{(fits ? "" : " (doesn't fit)")}";
    }

    /// <summary>
    /// #688 option A (owner 2026-12-09: the weak part was where it lands): Show me stages the echo first, then lands where it plays and
    /// frames the people in it. Pure floats so it runs in dotnet test; the view is <c>ShowMeDirector</c>.
    /// <list type="bullet">
    /// <item><b>The aim</b> (<see cref="Aim"/>): the middle of the echo's spot and the cast near it, the lead always among them, so a
    /// lead who still has to walk in puts the aim between them and the spot. Never on nothing: with a cast there is always a person in it.</item>
    /// <item><b>The zoom</b> (<see cref="ZoomFor"/>): as the held-moment lean (#783) does, a standing doll at most
    /// <see cref="DollShare"/> of the screen's height, wider when the people framed don't fit the band between the caption at the top
    /// and the bar at the bottom (<see cref="X0"/>..<see cref="Y1"/>); never closer than the player's floor, never past the whole box.</item>
    /// <item><b>The anchor</b>: the aim at the screen's middle (<see cref="AnchorY"/>): the card has slid off, only the slim bar is left.</item>
    /// <item><b>The re-aim</b> (<see cref="NeedsReaim"/>): a look every <see cref="LookSeconds"/> while the echo plays; the camera follows
    /// when someone framed is leaving the band, the aim has drifted, or the cast has gathered (closer).</item>
    /// </list>
    /// </summary>
    public static class ShowMeFrame
    {
        /// <summary>How far from the echo's spot (box units) a member of the cast still counts as in it (the held lean's GroupReach).</summary>
        public const float Reach = 1.2f;
        /// <summary>The band the people stand in: the middle 80 % across; above the bar (bottom ~15 %) and under the caption (top ~20 %).</summary>
        public const float X0 = 0.1f, X1 = 0.9f, Y0 = 0.18f, Y1 = 0.78f;
        /// <summary>The aim sits at the middle of the screen (was 60 %: the card covered the bottom, but it slides off).</summary>
        public const float AnchorY = 0.5f;
        /// <summary>A standing doll's share of the screen's height (StoryLean.ScenePxShare, #783).</summary>
        public const float DollShare = 0.05f;
        /// <summary>A look a second while the echo plays (the held lean's).</summary>
        public const float LookSeconds = 1f;
        /// <summary>How far the aim may drift off the middle (viewport share) before the camera follows (StoryLean.FollowX/Y).</summary>
        public const float Drift = 0.07f;
        /// <summary>A zoom this much closer than now counts as "they've gathered": the camera comes in.</summary>
        public const float Tighten = 0.02f;
        const float ZoomStep = 0.005f;

        /// <summary>
        /// The aim for an echo playing at <paramref name="spot"/> (null: none, the cast's own middle) with <paramref name="cast"/> where
        /// they stand now; <paramref name="lead"/> is the lead's index in it (-1: none). Fills <see cref="EchoShot.framed"/> and
        /// <see cref="EchoShot.aim"/> only. False when there is nothing at all to frame.
        /// </summary>
        public static bool Aim(FramePoint? spot, IReadOnlyList<FramePoint> cast, int lead, EchoShot shot)
        {
            shot.framed.Clear();
            int n = cast?.Count ?? 0;
            if (n == 0 && spot == null) return false;
            var at = spot ?? Middle(cast, null);
            for (int i = 0; i < n; i++)
                if (i == lead || Dist(cast[i], at) <= Reach) shot.framed.Add(i);
            if (lead < 0 && n > 0 && shot.framed.Count == 0)
            {   // no lead named and nobody near the spot: the one nearest to it, so the frame is never empty ground
                int best = 0;
                for (int i = 1; i < n; i++) if (Dist(cast[i], at) < Dist(cast[best], at)) best = i;
                shot.framed.Add(best);
            }
            var pts = new List<FramePoint>(shot.framed.Count + 1);
            if (spot != null) pts.Add(spot.Value);
            foreach (int i in shot.framed) pts.Add(cast[i]);
            shot.aim = Middle(pts, null);
            return true;
        }

        /// <summary>The zoom for <paramref name="shot"/>'s aim and the people it frames (see the class). Sets <see cref="EchoShot.zoom"/>
        /// and <see cref="EchoShot.fits"/>.</summary>
        public static float ZoomFor(EchoShot shot, FramePoint? spot, IReadOnlyList<FramePoint> cast, FrameLens lens)
        {
            float lo = Math.Max(0.01f, lens.minZoom), hi = Math.Max(lo, lens.maxZoom);
            float zDoll = hi;
            for (float z = lo; z <= hi + 1e-4f; z += ZoomStep)
                if (DollShareAt(shot.aim, z, lens) <= DollShare) { zDoll = z; break; }
            float zFit = -1f;
            for (float z = lo; z <= hi + 1e-4f; z += ZoomStep)
                if (AllIn(shot, spot, cast, z, lens, 0f)) { zFit = z; break; }
            shot.fits = zFit > 0f;
            shot.zoom = Math.Min(hi, Math.Max(lo, Math.Max(zDoll, shot.fits ? zFit : hi)));
            return shot.zoom;
        }

        /// <summary>Aim and zoom in one (the director's call at the flight and at each look).</summary>
        public static EchoShot Shot(FramePoint? spot, IReadOnlyList<FramePoint> cast, int lead, FrameLens lens)
        {
            var s = new EchoShot();
            if (!Aim(spot, cast, lead, s)) return null;
            ZoomFor(s, spot, cast, lens);
            return s;
        }

        /// <summary>Should the camera, looking at <paramref name="aimNow"/> at <paramref name="zoomNow"/>, move to <paramref name="next"/>?
        /// Yes when someone framed has their feet or head outside the band (with <paramref name="slack"/>), when the aim has drifted more
        /// than <see cref="Drift"/> off the middle, or when <paramref name="next"/> comes closer by <see cref="Tighten"/>.</summary>
        public static bool NeedsReaim(FramePoint aimNow, float zoomNow, EchoShot next, FramePoint? spot, IReadOnlyList<FramePoint> cast, FrameLens lens, float slack = 0.02f)
        {
            if (next == null) return false;
            if (next.zoom < zoomNow - Tighten) return true;
            var v = Viewport(aimNow, zoomNow, lens, next.aim, 0f);
            if (Math.Abs(v.x - 0.5f) > Drift || Math.Abs(v.y - AnchorY) > Drift) return true;
            var probe = new EchoShot { aim = aimNow };
            probe.framed.AddRange(next.framed);
            return !AllIn(probe, spot, cast, zoomNow, lens, slack);
        }

        /// <summary>Is every framed person (feet and head) inside the band, with the camera aimed at <paramref name="shot"/>'s aim at
        /// <paramref name="zoom"/>? <paramref name="slack"/> widens the band (a re-aim's tolerance).</summary>
        public static bool AllIn(EchoShot shot, FramePoint? spot, IReadOnlyList<FramePoint> cast, float zoom, FrameLens lens, float slack)
        {
            float h = lens.dollHeight(zoom);
            foreach (int i in shot.framed)
            {
                if (cast == null || i < 0 || i >= cast.Count) continue;
                if (!InBand(Viewport(shot.aim, zoom, lens, cast[i], 0f), slack) || !InBand(Viewport(shot.aim, zoom, lens, cast[i], h), slack)) return false;
            }
            return true;
        }

        public static bool InBand((float x, float y, bool front) v, float slack = 0f) =>
            v.front && v.x >= X0 - slack && v.x <= X1 + slack && v.y >= Y0 - slack && v.y <= Y1 + slack;

        /// <summary>A standing doll's height at the aim as a share of the screen's height, at <paramref name="zoom"/>.</summary>
        public static float DollShareAt(FramePoint aim, float zoom, FrameLens lens)
        {
            var a = Viewport(aim, zoom, lens, aim, 0f);
            var b = Viewport(aim, zoom, lens, aim, lens.dollHeight(zoom));
            return Math.Abs(b.y - a.y);
        }

        /// <summary>
        /// Where <paramref name="p"/> (lifted by <paramref name="up"/>) lands on screen (viewport 0..1, y up) with the camera aimed so the
        /// screen's middle ray meets <paramref name="aim"/>: BoxCamera's pose (target + Euler(pitch, yaw) · back · FitDistance · zoom, looking
        /// at its pivot) with the pivot set by BoxCameraMath.PivotOver. <c>front</c> false = behind the camera.
        /// </summary>
        public static (float x, float y, bool front) Viewport(FramePoint aim, float zoom, FrameLens lens, FramePoint p, float up)
        {
            double y = lens.yaw * Math.PI / 180.0, pi = Math.Max(5.0, Math.Min(89.0, lens.pitch)) * Math.PI / 180.0;
            double sy = Math.Sin(y), cy = Math.Cos(y), sp = Math.Sin(pi), cp = Math.Cos(pi);
            // forward (Euler(pitch, yaw) · forward), right, up
            double fx = sy * cp, fy = -sp, fz = cy * cp;
            double rx = cy, ry = 0.0, rz = -sy;
            double ux = sy * sp, uy = cp, uz = cy * sp;
            double dist = lens.fitDistance * zoom + Math.Max(0f, lens.pivotAbove) / sp;
            double camX = aim.x - fx * dist, camY = aim.y - fy * dist, camZ = aim.z - fz * dist;
            double vx = p.x - camX, vy = p.y + up - camY, vz = p.z - camZ;
            double zc = vx * fx + vy * fy + vz * fz;
            if (zc <= 1e-4) return (0.5f, 0.5f, false);
            double xc = vx * rx + vy * ry + vz * rz, yc = vx * ux + vy * uy + vz * uz;
            double t = Math.Tan(lens.fov * 0.5 * Math.PI / 180.0);
            return ((float)(0.5 + 0.5 * xc / (zc * t * Math.Max(0.05f, lens.aspect))), (float)(0.5 + 0.5 * yc / (zc * t)), true);
        }

        static float Dist(FramePoint a, FramePoint b) { float dx = a.x - b.x, dz = a.z - b.z; return (float)Math.Sqrt(dx * dx + dz * dz); }

        /// <summary>The middle of the points' box (x, z), at their mean height.</summary>
        static FramePoint Middle(IReadOnlyList<FramePoint> pts, FramePoint? none)
        {
            if (pts == null || pts.Count == 0) return none ?? default;
            float x0 = pts[0].x, x1 = x0, z0 = pts[0].z, z1 = z0, ys = 0f;
            foreach (var q in pts)
            {
                x0 = Math.Min(x0, q.x); x1 = Math.Max(x1, q.x); z0 = Math.Min(z0, q.z); z1 = Math.Max(z1, q.z); ys += q.y;
            }
            return new FramePoint((x0 + x1) * 0.5f, ys / pts.Count, (z0 + z1) * 0.5f);
        }
    }
}
