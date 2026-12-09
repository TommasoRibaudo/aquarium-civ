using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #440 (animation-specs B20): the raven, a small low-poly black bird (0.03 u long) built in code like the other animals (PondLife's
    /// ducks, <see cref="QuadDoll"/>): a body with the head and the beak baked in, a wedge tail, two thin legs, and two wings that hinge
    /// at the shoulder (a flap while it flies, folded down along its sides on the ground, half open for a hop). One mesh per part, shared.
    /// </summary>
    public sealed class RavenDoll
    {
        public readonly GameObject go;
        readonly Transform body, wingL, wingR;
        static Mesh bodyMesh, wingLMesh, wingRMesh;

        /// <summary>Wing beat amplitude while flying (degrees), and the folded wing's droop on the ground.</summary>
        public const float FlapDeg = 48f, FoldDeg = 78f;
        static readonly Vector3 ShoulderL = new(-0.004f, 0.016f, 0.003f), ShoulderR = new(0.004f, 0.016f, 0.003f);

        public RavenDoll(Transform parent, Material mat)
        {
            Build();
            go = new GameObject("Raven") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            body = Part(go.transform, "Body", bodyMesh, mat, Vector3.zero);
            wingL = Part(body, "WingL", wingLMesh, mat, ShoulderL);
            wingR = Part(body, "WingR", wingRMesh, mat, ShoulderR);
            go.SetActive(false);
        }

        static void Build()
        {
            if (bodyMesh != null) return;
            var black = Palette.Frame; var dark = Palette.Iron;
            var mb = new MeshBuilder(440) { jitter = 0.01f };
            mb.Ico(new Vector3(0f, 0.012f, 0f), 0.009f, new Vector3(0.85f, 0.8f, 1.6f), black, 0.05f);         // body
            mb.Ico(new Vector3(0f, 0.019f, 0.013f), 0.0065f, Vector3.one, black, 0.04f);                       // head
            mb.Box(new Vector3(0f, 0.0175f, 0.0215f), new Vector3(0.0032f, 0.0032f, 0.009f), dark, Quaternion.Euler(8f, 0f, 0f)); // the heavy beak
            mb.Box(new Vector3(0f, 0.0135f, -0.017f), new Vector3(0.009f, 0.0018f, 0.012f), black, Quaternion.Euler(-12f, 0f, 0f)); // wedge tail
            mb.Box(new Vector3(-0.003f, 0.0035f, 0.001f), new Vector3(0.0015f, 0.007f, 0.0015f), dark);       // legs
            mb.Box(new Vector3(0.003f, 0.0035f, 0.001f), new Vector3(0.0015f, 0.007f, 0.0015f), dark);
            bodyMesh = mb.ToMesh("RavenBody");
            wingLMesh = Wing(-1f, black);
            wingRMesh = Wing(1f, black);
        }

        static Mesh Wing(float side, Color col)
        {
            var mb = new MeshBuilder(441) { jitter = 0f };
            mb.Box(new Vector3(side * 0.012f, 0f, -0.002f), new Vector3(0.024f, 0.0016f, 0.012f), col);
            mb.Box(new Vector3(side * 0.026f, 0f, -0.004f), new Vector3(0.006f, 0.0014f, 0.008f), col); // the fingered tip
            return mb.ToMesh(side < 0f ? "RavenWingL" : "RavenWingR");
        }

        static Transform Part(Transform parent, string name, Mesh m, Material mat, Vector3 at)
        {
            var g = new GameObject(name) { hideFlags = HideFlags.DontSave };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        /// <summary>Poses it: where (box-local), heading (degrees), flying or not, the wing beat (0..1 of a flap; on the ground how far the
        /// wings open, 0 folded), a bank (degrees, into a turn) and a peck (0..1, head and body tip down).</summary>
        public void Apply(Vector3 at, float yawDeg, bool flying, float wing, float bank = 0f, float peck = 0f)
        {
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            body.localRotation = Quaternion.Euler(flying ? -6f : 22f * Mathf.Clamp01(peck), 0f, flying ? bank : 0f);
            float a = flying ? FlapDeg * Mathf.Sin(wing * Mathf.PI * 2f) : Mathf.Lerp(FoldDeg, 10f, Mathf.Clamp01(wing * 4f));
            wingL.localRotation = Quaternion.Euler(0f, 0f, a); // + swings the left wing down
            wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
            SetActive(true);
        }

        public void SetActive(bool on) { if (go.activeSelf != on) go.SetActive(on); }

        public void Destroy() { if (go == null) return; if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go); }
    }
}
