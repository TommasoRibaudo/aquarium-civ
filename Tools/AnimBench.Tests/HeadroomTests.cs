// #935 (owner 2026-12-08, the mix: "a bit bigger places, a bit smaller people"; "the 85% with small clipping is fine"): the shared fit-under
// rule (View/Beats/CampScene.cs: CampRoof, Headroom; PegDoll.SizeToFit). Every door and roofed spot of a use's place declares its room
// (HouseFront.AddRoofs from Pieces.HouseSpotsOf, a shop's door, the church door, the ale bush); a doll under one is drawn no taller than the
// room less the headroom, never under 85% of its size (a shop keeper inside the opening keeps B90's deeper fit), easing in and out.
// The rooms against the built meshes: Tools/HouseBench `headroom`.
using System.IO;
using System.Linq;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class HeadroomTests
    {
        static readonly HouseFront Front = new HouseFront(Vector2.zero, Vector2.down, 0.05f) { doorTop = 0.16f, doorHalf = 0.05f };

        // ---------------------------------------------------------------- pure: the rule
        [Test]
        public void SizeToFit_NeverUnder85Percent_ExceptAKeeperInTheOpening()
        {
            for (float fit = 0.001f; fit <= 0.4f; fit += 0.003f)
                foreach (float scale in new[] { 0.68f, 1f, 1.2f, 1.3f, 0.68f * 1.2f })
                {
                    float s = PegDoll.SizeToFit(fit, scale);
                    Assert.That(s, Is.GreaterThanOrEqualTo(PegDoll.MinFitSize - 1e-6f), $"fit {fit:0.000} at scale {scale}: drawn {s:0.000}");
                    Assert.That(s, Is.LessThanOrEqualTo(1f));
                    // fitted exactly where the room allows more than the floor
                    float want = fit / (PegDoll.DressedTop * scale);
                    if (want >= PegDoll.MinFitSize && want <= 1f) Assert.That(s, Is.EqualTo(want).Within(1e-5f));
                }
            Assert.That(PegDoll.SizeToFit(0f, 1f), Is.EqualTo(1f), "no room known: its own size");
            Assert.That(PegDoll.SizeToFit(0.12f, 1f, true), Is.EqualTo(0.12f / PegDoll.DressedTop).Within(1e-5f), "B90: the keeper in the opening goes deeper");
            Assert.That(PegDoll.MinFitSize, Is.EqualTo(0.85f), "owner 2026-12-08: the cap is 85%");
        }

        [Test]
        public void ADoorway_FitsWhoStandsInIt_NotWhoPassesFarOut_NorASitterUpOnASeat()
        {
            var roofs = new System.Collections.Generic.List<CampRoof>();
            Front.AddRoofs(roofs);
            Assert.That(roofs.Count, Is.EqualTo(1));
            float fit = Headroom.FitAt(roofs, Front.Door(0.03f), 0f);
            Assert.That(fit, Is.EqualTo(0.16f - PegDoll.HeadRoom).Within(1e-5f), "in the step: the door's top less the headroom");
            Assert.That(Headroom.FitAt(roofs, Front.Inside, 0f), Is.GreaterThan(0f), "just inside (hidden): already fitted, so they appear fitted");
            Assert.That(Headroom.FitAt(roofs, Front.Door(0.15f), 0f), Is.EqualTo(0f), "a step past the lead: their own size");
            Assert.That(Headroom.FitAt(roofs, Front.At(Front.doorX + 0.12f, 0.02f), 0f), Is.EqualTo(0f), "beside the door, along the wall: not under it");
            Assert.That(Headroom.FitAt(roofs, Front.Door(0.03f), Headroom.GroundLift + 0.01f), Is.EqualTo(0f), "lifted (a seat, a floor): not the ground's door");
            Assert.That(Headroom.FitAt(roofs, Front.Door(0.03f), 0.03f), Is.EqualTo(0.16f - 0.03f - PegDoll.HeadRoom).Within(1e-5f), "a hop: the room over the lifted feet");
            // the eave over the step, when lower than the door's top, is the room
            var eaved = Front; eaved.eaveLow = 0.14f; roofs.Clear(); eaved.AddRoofs(roofs);
            Assert.That(Headroom.FitAt(roofs, Front.Door(0.03f), 0f), Is.EqualTo(0.14f - PegDoll.HeadRoom).Within(1e-5f));
        }

        [Test]
        public void ThePorch_AndTheGallery_FitWhoIsUnderThem()
        {
            var f = new HouseFront(Vector2.zero, Vector2.down, 0f)
            {
                doorTop = 0.157f, doorHalf = 0.047f, porchWall = 0.2f, porchEdge = 0.17f, porchOut = 0.095f, porchHalf = 0.1f,
                galleryFloor = 0.2f, galleryHalf = 0.25f, galleryDeep = 0.1f, galleryRoom = 0.14f,
            };
            var roofs = new System.Collections.Generic.List<CampRoof>();
            f.AddRoofs(roofs);
            // under the porch by a post (the lean): the porch roof's underside there
            var post = f.At(f.doorX + 0.1f + 0.03f, HousePieceGeo.PorchPostOut); // past the roof's end by a head: still under it
            float o = HousePieceGeo.PorchPostOut;
            Assert.That(Headroom.FitAt(roofs, post, 0f), Is.EqualTo(Mathf.Lerp(0.2f, 0.17f, o / 0.095f) - PegDoll.HeadRoom).Within(1e-4f), "the post lean is under the porch");
            Assert.That(Headroom.FitAt(roofs, f.At(f.doorX + 0.1f + Headroom.Lead + 0.01f, 0.05f), 0f), Is.EqualTo(0f), "a bench past the porch's end: open");
            // the gallery: who stands on its floor (lifted by it) is fitted to its room; who walks below it is not (the street door has its own)
            var rail = HousePieceScenes.RailSpot(f, 1);
            Assert.That(Headroom.FitAt(roofs, rail, 0.2f), Is.EqualTo(0.14f - PegDoll.HeadRoom).Within(1e-5f), "a leaner at the rail");
            Assert.That(Headroom.FitAt(roofs, rail, 0f), Is.EqualTo(0f), "below the gallery, away from the door: open (its floor is high)");
        }

        // ---------------------------------------------------------------- the clips: everyone under a roof is fitted, at least 85%
        static Track Run(string name, out Clip c)
        {
            c = Clip.Load(Path.Combine(ClipPrincipleTests.ClipsDir(), name + ".json"));
            return new Simulator(c).Run();
        }

        /// <summary>For each clip whose place has roofs: a grown-up seen under one (for longer than the ease) is drawn at the rule's size; nobody
        /// is drawn under 85% outside a shop's opening; every spot named is reached and fitted.</summary>
        [TestCase("b86-porch", "leaner,goesIn", 0.85f)]
        [TestCase("b86-gallery", "leanerA,leanerB,friend", 0.85f)]
        [TestCase("b86-brew-day", "innkeeper", 0.85f)]
        [TestCase("b86-barrels", "innkeeper", 0.85f)]
        [TestCase("b86-tavern-evening", "server", 0.85f)]
        [TestCase("b86-woodpile", "", 0.85f)]
        [TestCase("b90-open-shut", "keeper", 0.85f)]
        public void EveryoneUnderARoof_IsFitted_AtLeast85Percent(string name, string mustFit, float min)
        {
            var t = Run(name, out var clip);
            Assert.That(clip.Roofs.Count, Is.GreaterThan(0), $"{name}: the place's doors and roofs are in the clip");
            float ease = (1f - PegDoll.MinFitSize) / PegDoll.SizePerSecond + 0.05f;
            var fitted = new System.Collections.Generic.HashSet<string>();
            foreach (var d in t.Dolls)
            {
                float since = -9f; bool deepBefore = false;
                for (int f = 0; f < t.Count; f++)
                {
                    var fr = d.Frames[f];
                    float size = fr.Size > 0f ? fr.Size : 1f;
                    var seg = d.Spec.Segments[fr.Segment];
                    if (fr.Style == DollStyle.Hidden) { since = -9f; deepBefore = seg.FitDeep; continue; }
                    if (!seg.FitDeep && !deepBefore) Assert.That(size, Is.GreaterThanOrEqualTo(min - 1e-4f), $"{name}: {d.Spec.Id} drawn {size:0.000} at {t.Times[f]:0.00}s (under 85%)");
                    if (seg.FitDeep) { deepBefore = true; continue; }
                    float fit = Headroom.FitAt(clip.Roofs, fr.Pos, fr.Pose.lift);
                    if (fit <= 0f) { since = -9f; continue; }
                    if (since < -1f) since = t.Times[f];
                    if (t.Times[f] - since < ease) continue;
                    deepBefore = false;
                    float want = PegDoll.SizeToFit(Headroom.Min(seg.Fit, fit), d.Scale);
                    // never bigger than the rule once eased in (smaller is fine: easing back up from a lower room, or a seg's own fit)
                    Assert.That(size, Is.LessThanOrEqualTo(want + 0.01f), $"{name}: {d.Spec.Id} under a roof at {t.Times[f]:0.00}s is drawn {size:0.000}, the rule says {want:0.000}");
                    if (want < 1f && size < 1f) fitted.Add(d.Spec.Id);
                }
            }
            foreach (var who in mustFit.Split(',').Where(x => x.Length > 0))
                Assert.That(fitted, Does.Contain(who), $"{name}: {who} is never seen fitted under the place's door or roof");
        }

        /// <summary>Kids (0.68 of a grown-up: 0.156 u with a hat) all but fit under these roofs: the rule touches them only a little (a hop
        /// at the mead hall's 0.157 u door takes a kid to ~92%), never under 85%.</summary>
        [TestCase("b86-porch")]
        [TestCase("b86-bush-jump")]
        [TestCase("b86-gallery")]
        public void Kids_AreTouchedLittle_NeverUnder85Percent(string name)
        {
            var t = Run(name, out var clip);
            foreach (var d in t.Dolls.Where(x => x.Spec.Kid))
                for (int f = 0; f < t.Count; f++)
                    if (d.Frames[f].Style != DollStyle.Hidden)
                        Assert.That(d.Frames[f].Size > 0f ? d.Frames[f].Size : 1f, Is.GreaterThanOrEqualTo(PegDoll.MinFitSize - 1e-4f), $"{name}: {d.Spec.Id} at {t.Times[f]:0.00}s");
        }
    }
}
