// #1101 (docs/design/animation-specs.md B98): the camp's one pot, drawn. CampLife.Soup says each frame what the pot does (a SoupFrame, from the
// soup's rules or from the scene that plays); this draws it: the three poles, the pot at its level, the cord, the carrying pole, the long ladle,
// the cook's block, the stacked bowls, what is thrown in, and the steam and bubbles. Called after the dolls, so what is in hands is in hands.
using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class MealDirector
    {
        /// <summary>The camp's pot is CampLife's to run (a village cooks on its stand by the long table, B93).</summary>
        public bool CampPot;
        /// <summary>Where the camp's pot is now, and where its cook waits between two stirs (beside the block).</summary>
        public Vector2 SoupAt, SoupFoot;
        /// <summary>There is soup over the fire: the cook stands at it (B30.e: with none, the cook sits by the fire).</summary>
        public bool PotHot = true;

        /// <summary>One frame of the camp's pot, as CampLife asks for it.</summary>
        public struct SoupLook
        {
            public SoupFrame frame;
            public Vector2 fire, toCam, bowls;
            /// <summary>It bubbles and steams; or only a thin wisp (kept warm).</summary>
            public bool boils, wisp;
            public bool winter, herbs;
            public StewKind stew;
            /// <summary>The scene playing (its thrown things) and its second; null: none.</summary>
            public CampScene scene; public float t;
        }

        /// <summary>The flames low (kept warm: embers), and the pot over them (lower flames, no sparks through the soup): read by Stylized and Glow.</summary>
        static readonly int FireSoupId = Shader.PropertyToID("_AC_FireSoup");
        float fireLow, firePot;

        GameObject rig;
        readonly Transform[] poleT = new Transform[3];
        Transform tieT, herbT, cordT, carryT, ladleStickT, ladleBowlT, blockT, stackT;
        readonly List<Transform> thrown = new();
        readonly Dictionary<int, Mesh> soupMeshes = new();
        readonly List<Mesh> rigMeshes = new();
        Material rigMat;
        Mesh dropMesh, foodMesh;
        const int LevelSteps = 8;

        public bool SoupShown => rig != null && rig.activeInHierarchy;
        /// <summary>Tests: how full the pot is drawn (0..1), whether it hangs over the fire, and whether it lies upside down.</summary>
        public float LevelShown { get; private set; }
        public bool HangsNow { get; private set; }
        public bool TurnedOver { get; private set; }

        public void HideSoup()
        {
            if (rig != null && rig.activeSelf) rig.SetActive(false);
            HangsNow = TurnedOver = false; LevelShown = 0f;
            FireGlow(0f, 0f, true);
        }

        void FireGlow(float low, float pot, bool atOnce)
        {
            float d = atOnce ? 1f : Time.deltaTime / 1.5f; // the flames die down and come up, never a switch
            fireLow = Mathf.MoveTowards(fireLow, low, d); firePot = Mathf.MoveTowards(firePot, pot, pot > firePot ? d * 4f : d); // quick under a pot: nothing through it
            Shader.SetGlobalVector(FireSoupId, new Vector4(fireLow, firePot, 0f, 0f));
        }

        /// <param name="hands">The middle of a member's two hands, in the people root's space.</param>
        /// <param name="ahead">Which way that member faces (box x, z).</param>
        public void DrawSoup(Transform root, Material material, in SoupLook k, Func<int, Vector3> hands, Func<int, Vector2> ahead, Func<float, float, float> heightAt)
        {
            if (rig == null) BuildRig(root, material);
            rig.SetActive(true);
            var f = k.frame; var fire = k.fire;
            float ground = heightAt(k.fire.x, k.fire.y);
            Vector3 Fire3(float y) => new Vector3(fire.x, ground + y, fire.y);

            // the pot: in hands, or where the frame has it
            Vector3 foot;
            if (f.onPole) foot = (f.pole ? (hands(0) + hands(1)) * 0.5f : hands(0) + Vector3.up * (SoupGeo.Bail - 0.09f)) - Vector3.up * SoupGeo.Bail;
            else
            {
                bool overFire = (new Vector2(f.pot.x, f.pot.z) - k.fire).sqrMagnitude < 0.1f * 0.1f;
                foot = new Vector3(f.pot.x, (overFire ? ground : heightAt(f.pot.x, f.pot.z)) + f.pot.y, f.pot.z);
            }
            bool over = Vector2.Distance(new Vector2(foot.x, foot.z), fire) < 0.1f; // hung there, or held over it on the pole
            bool hangs = !f.onPole && f.open > 0.5f && f.pot.y > 0.06f;
            HangsNow = hangs; TurnedOver = f.turn > 170f; LevelShown = f.level;
            var q = Quaternion.AngleAxis(f.turn, new Vector3(k.toCam.x, 0f, k.toCam.y));
            var half = Vector3.up * (SoupGeo.PotH * 0.5f);
            var pt = potGo.transform;
            pt.localPosition = foot + half - q * half; pt.localRotation = q;
            int step = f.level < 0.02f ? 0 : Mathf.Clamp(Mathf.CeilToInt(f.level * LevelSteps), 1, LevelSteps);
            Stew = k.stew;
            potFilter.sharedMesh = SoupMesh(k.stew, f.water && step > 0, step);
            float stewY = StewY(step);

            // the steam and the bubbles
            bool up = f.turn < 10f && step > 0;
            float now = Time.time;
            var bm = BubbleMeshFor(k.stew);
            for (int i = 0; i < bubbles.Length; i++)
            {
                float s = BubbleAt(now, i, out Vector3 at);
                bubbles[i].gameObject.SetActive(k.boils && up);
                if (!k.boils || !up) continue;
                bubbleFilters[i].sharedMesh = bm;
                bubbles[i].localPosition = at + Vector3.up * (stewY - StewTop); bubbles[i].localScale = new Vector3(s, s * 0.8f, s);
            }
            if ((k.boils || k.wisp) && up)
            {
                DrawSteam(k.winter);
                if (steamGo != null) { steamGo.transform.localPosition = Vector3.up * (SoupGeo.PotH - PotTop); steamMat.SetFloat("_Alpha", k.boils ? SteamAlpha : SteamAlpha * 0.4f); }
            }
            else if (steamGo != null) steamGo.SetActive(false);
            DrawBurst();
            if (burstGo != null) burstGo.transform.localPosition = Vector3.up * (SoupGeo.PotH - PotTop);

            // the three poles: stood over the fire, or a bundle on a shoulder
            for (int i = 0; i < 3; i++)
            {
                if (f.polesHeld)
                {
                    var h = hands(f.polesBy); var a = ahead(f.polesBy); var fwd = new Vector3(a.x, 0f, a.y); var side = new Vector3(a.y, 0f, -a.x) * 0.01f;
                    Stick(poleT[i], h - fwd * 0.2f + Vector3.up * (0.06f + 0.008f * i) + side * i, h + fwd * 0.2f + Vector3.up * (0.008f * i) + side * i);
                }
                else if (f.open > 0.001f)
                {
                    var g = SoupGeo.Foot(i, k.fire, k.toCam) - k.fire; var gf = g * (0.2f + 0.8f * f.open);
                    Stick(poleT[i], Fire3(0f) + new Vector3(gf.x, 0f, gf.y), Fire3(SoupGeo.Apex + 0.04f) - new Vector3(gf.x, 0f, gf.y) * 0.12f);
                }
                else poleT[i].gameObject.SetActive(false);
            }
            bool stood = f.open > 0.5f && !f.polesHeld;
            Place(tieT, stood, Fire3(SoupGeo.Apex));
            Place(herbT, stood && k.herbs, Fire3(SoupGeo.Apex - 0.015f) + new Vector3(k.toCam.x, 0f, k.toCam.y) * 0.022f);
            if (hangs) Stick(cordT, foot + Vector3.up * SoupGeo.Bail, Fire3(SoupGeo.Apex)); else cordT.gameObject.SetActive(false);

            // the carrying pole, from hands to hands
            if (f.pole) { var a = hands(0); var b = hands(1); var d = (b - a).normalized * 0.05f; Stick(carryT, a - d, b + d); }
            else carryT.gameObject.SetActive(false);

            // the ladle: from a hand down to its scoop, or resting in the soup
            bool rest = f.ladleBy < 0 && hangs && step > 0 && !f.water;
            if (f.ladleBy >= 0 || rest)
            {
                Vector3 scoop, grip;
                if (rest) { scoop = pt.localPosition + new Vector3(-0.015f, stewY - 0.008f, 0f); grip = scoop + new Vector3(0.6f, 1f, -0.12f).normalized * 0.17f; }
                else { scoop = new Vector3(f.scoop.x, ground + f.scoop.y, f.scoop.z); var h = hands(f.ladleBy); grip = h + (h - scoop).normalized * 0.03f; }
                Stick(ladleStickT, scoop, grip);
                Place(ladleBowlT, true, scoop);
            }
            else { ladleStickT.gameObject.SetActive(false); ladleBowlT.gameObject.SetActive(false); }

            var bl = SoupGeo.Block(k.fire, k.toCam);
            Place(blockT, f.block, new Vector3(bl.x, heightAt(bl.x, bl.y), bl.y));
            Place(stackT, f.bowls, new Vector3(k.bowls.x, heightAt(k.bowls.x, k.bowls.y), k.bowls.y));

            // water and food in the air
            int n = 0;
            if (k.scene != null)
                foreach (var a in k.scene.arcs)
                {
                    float u = (k.t - a.from) / Mathf.Max(0.01f, a.seconds);
                    if (u < 0f || u > 1f) continue;
                    var t = Thrown(n++);
                    t.GetComponent<MeshFilter>().sharedMesh = a.water ? dropMesh : foodMesh;
                    t.localPosition = Vector3.Lerp(hands(a.member), new Vector3(a.to.x, ground + a.to.y, a.to.z), u) + Vector3.up * (4f * a.h * u * (1f - u));
                }
            for (int i = n; i < thrown.Count; i++) thrown[i].gameObject.SetActive(false);

            FireGlow(hangs && k.wisp ? 1f : 0f, over ? 1f : 0f, false);
        }

        /// <summary>The stew's middle over the pot's foot at a level step.</summary>
        static float StewY(int step) => SoupGeo.PotH * (StewAt(step) + 0.05f);
        /// <summary>How far up the pot the stew's edge is (0 the foot, 1 the rim).</summary>
        static float StewAt(int step) => Mathf.Lerp(0.2f, 0.93f, step / (float)LevelSteps);

        Mesh SoupMesh(StewKind stew, bool water, int step)
        {
            int key = step == 0 ? 0 : (water ? 1000 : ((int)stew + 1) * 100) + step;
            if (soupMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(3650) { jitter = 0.01f };
            AddStewPot(mb, 0f, SoupGeo.PotR * 0.77f, SoupGeo.PotR, SoupGeo.PotH, 3651, step == 0 ? EmptyLook : water ? WaterLook : LookOf(stew), StewAt(step));
            foreach (int s in new[] { -1, 1 }) // the bail
            {
                var from = new Vector3(s * SoupGeo.PotR, SoupGeo.PotH, 0f); var d = new Vector3(0f, SoupGeo.Bail, 0f) - from;
                mb.Prism(from, 0.0035f, 0.0035f, d.magnitude, 4, Palette.Bark, Quaternion.FromToRotation(Vector3.up, d.normalized));
            }
            m = mb.ToMesh("Camp_SoupPot_" + key); m.hideFlags = HideFlags.DontSave;
            return soupMeshes[key] = m;
        }

        // ---------------------------------------------------------------- the rig's parts
        void BuildRig(Transform root, Material material)
        {
            rigMat = material;
            rig = new GameObject("Camp soup") { hideFlags = HideFlags.DontSave };
            rig.transform.SetParent(root, false);
            Transform Part(string name, Action<MeshBuilder> build)
            {
                var mb = new MeshBuilder(9800); build(mb);
                var m = mb.ToMesh("Camp_Soup_" + name); m.hideFlags = HideFlags.DontSave; rigMeshes.Add(m);
                return Child(name, m, material, rig.transform).transform;
            }
            for (int i = 0; i < 3; i++) poleT[i] = Part("Pole", mb => mb.Prism(Vector3.zero, 0.009f, 0.007f, 1f, 5, Palette.Bark));
            tieT = Part("Tie", mb => mb.Ico(Vector3.zero, 0.016f, Vector3.one, Palette.WoodLight, 0.1f));
            herbT = Part("Herbs", mb =>
            {
                for (int i = 0; i < 6; i++)
                    mb.Prism(new Vector3((i - 2.5f) * 0.004f, 0f, (i % 2) * 0.004f), 0.002f, 0.009f, 0.05f, 4, Palette.LeafB, Quaternion.Euler(0f, 0f, 180f + (i - 2.5f) * 9f));
                mb.Ico(Vector3.zero, 0.009f, new Vector3(1.2f, 0.7f, 1f), Palette.Straw, 0.1f);
            });
            cordT = Part("Cord", mb => mb.Prism(Vector3.zero, 0.003f, 0.003f, 1f, 4, Palette.WoodLight));
            carryT = Part("Carrying pole", mb => mb.Prism(Vector3.zero, 0.008f, 0.007f, 1f, 5, Palette.WoodLight));
            var wood = new Color(0.36f, 0.24f, 0.14f);
            ladleStickT = Part("Ladle", mb => mb.Prism(Vector3.zero, 0.0045f, 0.004f, 1f, 5, wood));
            ladleBowlT = Part("Ladle scoop", mb => mb.Prism(new Vector3(0f, -0.008f, 0f), 0.01f, 0.018f, 0.014f, 7, wood, topCol: new Color(0.22f, 0.14f, 0.08f)));
            blockT = Part("Block of wood", mb => mb.Prism(Vector3.zero, 0.068f, 0.063f, SoupGeo.BlockTop, 9, Palette.Bark, topCol: Palette.WoodLight));
            stackT = Child("Stacked bowls", BuildStack(), material, rig.transform).transform; rigMeshes.Add(stackT.GetComponent<MeshFilter>().sharedMesh);
            var drop = new MeshBuilder(9801); drop.Ico(Vector3.zero, 0.011f, new Vector3(1f, 1.25f, 1f), new Color(0.42f, 0.66f, 0.80f), 0.1f); dropMesh = drop.ToMesh("Camp_Soup_Drop"); rigMeshes.Add(dropMesh);
            var food = new MeshBuilder(9802); food.Ico(Vector3.zero, 0.013f, new Vector3(1.2f, 0.8f, 1f), StewRoot, 0.2f); foodMesh = food.ToMesh("Camp_Soup_Food"); rigMeshes.Add(foodMesh);

            potGo = new GameObject("Camp stew pot") { hideFlags = HideFlags.DontSave };
            potGo.transform.SetParent(rig.transform, false);
            potFilter = potGo.AddComponent<MeshFilter>();
            potGo.AddComponent<MeshRenderer>().sharedMaterial = material;
            for (int i = 0; i < bubbles.Length; i++)
            {
                var b = Child("Stew bubble", null, material, potGo.transform);
                bubbleFilters[i] = b.GetComponent<MeshFilter>(); bubbles[i] = b.transform;
            }
        }

        Transform Thrown(int i)
        {
            while (thrown.Count <= i) thrown.Add(Child("Thrown in", foodMesh, rigMat, rig.transform).transform);
            thrown[i].gameObject.SetActive(true);
            return thrown[i];
        }

        static void Place(Transform t, bool show, Vector3 at)
        {
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            if (show) t.localPosition = at;
        }

        /// <summary>A stick a unit long, laid from <paramref name="a"/> to <paramref name="b"/>.</summary>
        static void Stick(Transform t, Vector3 a, Vector3 b)
        {
            var d = b - a; float len = d.magnitude;
            Place(t, len > 1e-4f, a);
            if (len <= 1e-4f) return;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d / len); t.localScale = new Vector3(1f, len, 1f);
        }

        void DestroySoup()
        {
            if (rig != null) UnityEngine.Object.Destroy(rig);
            foreach (var m in rigMeshes) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (var m in soupMeshes.Values) if (m != null) UnityEngine.Object.Destroy(m);
            rigMeshes.Clear(); soupMeshes.Clear(); thrown.Clear(); rig = null; potGo = null; potFilter = null; rigMat = null;
            if (burstMesh != null) UnityEngine.Object.Destroy(burstMesh);
            if (burstMat != null) UnityEngine.Object.Destroy(burstMat);
            burstGo = null; burstMesh = null; burstMat = null;
            FireGlow(0f, 0f, true);
        }
    }
}
