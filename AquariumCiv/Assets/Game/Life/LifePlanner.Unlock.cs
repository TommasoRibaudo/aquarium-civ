using System;
using System.Collections.Generic;

namespace AquariumCiv.Life
{
    /// <summary>#993: the town no longer turns on the same second. The schedule is written as clock marks (the kids off to the green at
    /// 10, the story until 11, lunch at 12, the evening talk until 17.6, the supper at 18.3 ...), the same for every person, so the
    /// TownLifeWatch probe saw up to 20 of 35 people change what they did in the same real second, some thirteen times a day. Each
    /// person now keeps their day's shape but turns to the next thing a little early or late: their own roll per mark, per day. Walks
    /// move as a whole (the stay after them takes the difference); a short beat keeps its length and a stay keeps most of its time; a play group still
    /// changes games together (#358); role beats, scenes and held moments keep their marks (those are meant to happen together).</summary>
    public sealed partial class LifePlanner
    {
        /// <summary>How far a person's marks may move, either side (view hours) [est]: ±0.22 h is about ±3.5 real s at the morning's and
        /// the evening's pace (16-17 s a view hour), ±5.5 s at midday's, so a group change spreads over seconds instead of one.</summary>
        public const float MarkSpread = 0.22f;
        /// <summary>A mark moves only between two stays this long (view hours): a beat (tipping a basket, hanging the fish, the dawn
        /// water) keeps its length; and each keeps at least <see cref="KeepStay"/>, so nobody walks to the table to sit down for a second.</summary>
        public const float SpreadStay = 0.25f, KeepStay = 0.15f;
        /// <summary>The marks spread: from waking to bedtime.</summary>
        public const float SpreadFrom = 6f, SpreadTo = 21f;

        /// <summary>A pair's own lag for the same mark: a couple or two friends turn together, not with everyone else.</summary>
        float PairLag(Person a, Person b, long day, float mark) => (R(a != null && b != null ? PairKey(a, b) : a?.key ?? 0, day, 9930 + (int)(mark * 20f)) * 2f - 1f) * MarkSpread;

        float Lag(Person p, long day, float mark) => (R(p.key, day, 9930 + (int)(mark * 20f)) * 2f - 1f) * MarkSpread;

        /// <summary>A short beat with its own timing (the tip of a basket, the fish hung on the rack, the dawn water).</summary>
        static bool Told(ActivityKind k) => k == ActivityKind.Listen || k == ActivityKind.ListenStory || k == ActivityKind.StoryTell;
        static bool Beat(ActivityKind k) => k == ActivityKind.TipLoad || k == ActivityKind.HangFish || k == ActivityKind.FetchWater;

        /// <summary>Spreads the schedule's marks in <paramref name="s"/> (the base day, before the layers go on top).</summary>
        void Unlock(Person p, DayInfo d, List<Seg> s)
        {
            for (int i = 0; i + 1 < s.Count; i++)
            {
                var a = s[i];
                float mark = a.end;
                if (mark < SpreadFrom || mark > SpreadTo) continue;
                if (a.src != ActivitySource.Schedule || a.kind == ActivityKind.Walk || a.from != a.place) continue; // a walk ends when it arrives
                var next = s[i + 1];
                if (next.src != ActivitySource.Schedule || Math.Abs(next.start - mark) > 1e-3f) continue;
                bool travel = next.from != next.place;
                int si = travel ? i + 2 : i + 1;
                if (si >= s.Count) continue;
                var stay = s[si];
                if (stay.src != ActivitySource.Schedule || stay.from != stay.place) continue;
                if (a.kind == ActivityKind.Play && stay.kind == ActivityKind.Play) continue; // #358: a play group changes games together
                if (a.end - a.start < SpreadStay || stay.end - stay.start < SpreadStay || Beat(a.kind) || Beat(stay.kind)) continue; // a beat keeps its length
                if (d.tellerPicked && (Told(a.kind) || Told(stay.kind))) continue; // #717: the story starts for everyone at once and ends on one laugh
                float lag = Lag(p, d.day, mark);
                // #1009: a listener and the speaker share the talk: the listener is there before it starts and stays until after it ends
                // (each their own while before and after), never arriving late or leaving while the speaker still talks.
                if (Told(stay.kind)) lag = -Math.Abs(lag);
                else if (Told(a.kind)) lag = Math.Abs(lag);
                // #1009: the lunch call: each already finishes what they hold after it (FinishThenGo); nobody sits down before the bell
                if (d.calls.lunchCalled && stay.kind == ActivityKind.Eat && mark >= d.calls.lunch - MarkSpread && mark <= d.calls.lunch + 1f) lag = Math.Max(lag, d.calls.lunch - mark);
                float lo = a.start + KeepStay - mark;                         // the stay before keeps its time
                float hi = stay.end - KeepStay - (travel ? next.end : mark);  // the stay after keeps its time
                if (lo > hi) continue;
                lag = Math.Max(lo, Math.Min(hi, lag));
                if ((Told(stay.kind) && lag > 0f) || (Told(a.kind) && lag < 0f)) continue; // #1009: no room: keep the talk's own mark
                if (Math.Abs(lag) < 0.005f) continue;
                a.end += lag; s[i] = a;
                if (travel) { next.start += lag; next.end += lag; s[i + 1] = next; }
                stay.start += lag; s[si] = stay;
            }
        }
    }
}
