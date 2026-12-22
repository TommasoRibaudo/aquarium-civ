using UnityEngine;
using UnityEngine.Rendering;

namespace AquariumCiv.View
{
    /// <summary>
    /// One peg doll in the scene: a Body renderer (body + head), two Arm transforms that can swing, and a prop slot.
    /// The parts are separate transforms so the activity view (#30) can bob, lean, swing an arm or carry a prop with
    /// plain transforms (life-in-the-box §9). Generated at runtime; nothing here is saved with the scene.
    /// </summary>
    public class PegDollView : MonoBehaviour
    {
        public Transform body, armL, armR, prop;
        /// <summary>Extra body part that goes with a prop (the chest strap of a back bundle); scaled like the body, not the prop.</summary>
        Transform propExtra;
        static readonly Mesh[] strapMeshes = new Mesh[2];
        /// <summary>How far hand tools lean out from the body, so they break the doll's outline (spec: 20-25 degrees).</summary>
        public const float ToolTilt = 22f;
        public PropKind propKind;
        public PropSlot propSlot;
        public float scale = 1f;
        public PegDoll.Look look;

        Material material;
        /// <summary>#1091: built for this doll alone (its look, its seed): they go with it. The props' and straps' are shared.</summary>
        Mesh ownBody, ownArm;
        /// <summary>The hand prop's turn in the fist as built (upright), and whether it's now turned out along the arm.</summary>
        Quaternion propRest = Quaternion.identity;
        /// <summary>#192: the baby this doll carries: a part of the doll, not a walker, shown in the arms or on the back.</summary>
        Transform baby, babyStraps;
        bool babyOnBack;
        float babyLift; // #370: 0 in the arms, 1 held up over the head
        float grip; // 0 carried .. 1 struck (SetGrip)
        /// <summary>#361: the basket rides in the left hand (the right hand picks): see <see cref="HoldInLeft"/>.</summary>
        bool inLeft;
        /// <summary>#361: the basket is in the left hand now (upright whatever the arm does).</summary>
        public bool BasketIsInLeft => inLeft;

        public static PegDollView Create(Transform parent, Material material, PegDoll.Look look, bool kid, int seed)
        {
            float s = kid ? PegDoll.KidScale : 1f;
            var go = new GameObject(kid ? "Kid" : "Villager") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<PegDollView>();
            v.material = material; v.look = look; v.scale = s;

            var bodyMb = new MeshBuilder(seed * 100 + 1) { jitter = 0.02f };
            PegDoll.Body(bodyMb, look, s);
            v.ownBody = bodyMb.ToMesh("DollBody");
            v.body = Part(go.transform, "Body", v.ownBody, material, Vector3.zero, Quaternion.identity);

            var armMb = new MeshBuilder(seed * 100 + 2) { jitter = 0.02f };
            PegDoll.Arm(armMb, look, s);
            var armMesh = v.ownArm = armMb.ToMesh("DollArm");
            float sy = PegDoll.BodyH * 0.92f * s, sx = PegDoll.ShoulderX * s;
            v.armL = Part(go.transform, "ArmL", armMesh, material, new Vector3(-sx, sy, 0), Quaternion.Euler(0, 0, -14f));
            v.armR = Part(go.transform, "ArmR", armMesh, material, new Vector3(sx, sy, 0), Quaternion.Euler(0, 0, 14f));
            return v;
        }

        void OnDestroy() { if (ownBody != null) Destroy(ownBody); if (ownArm != null) Destroy(ownArm); }

        static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            return go.transform;
        }

        static readonly Mesh[] babyStrapMeshes = new Mesh[2];

        static Mesh BabyStrapMesh(bool kid)
        {
            int i = kid ? 1 : 0;
            if (babyStrapMeshes[i] != null) return babyStrapMeshes[i];
            var mb = new MeshBuilder(192 + i) { jitter = 0.01f };
            PegDoll.BabyStraps(mb, kid ? PegDoll.KidScale : 1f);
            var m = mb.ToMesh("DollBabyStraps");
            m.hideFlags = HideFlags.DontSave;
            return babyStrapMeshes[i] = m;
        }

        static Mesh StrapMesh(bool kid)
        {
            int i = kid ? 1 : 0;
            if (strapMeshes[i] != null) return strapMeshes[i];
            var mb = new MeshBuilder(77 + i) { jitter = 0.02f };
            PegDoll.ChestStrap(mb, kid ? PegDoll.KidScale : 1f);
            var m = mb.ToMesh("DollStrap");
            m.hideFlags = HideFlags.DontSave;
            return strapMeshes[i] = m;
        }

        /// <summary>Puts a prop in a slot (or clears it with <see cref="PropKind.None"/>). Hand props ride on the right arm,
        /// so they swing with it; the arm is raised a little to hold the prop out.</summary>
        public void SetProp(PropKind kind, PropSlot slot)
        {
            propKind = kind; propSlot = slot; inLeft = false;
            if (prop != null) { if (Application.isPlaying) Destroy(prop.gameObject); else DestroyImmediate(prop.gameObject); prop = null; }
            if (propExtra != null) { if (Application.isPlaying) Destroy(propExtra.gameObject); else DestroyImmediate(propExtra.gameObject); propExtra = null; }
            armR.localRotation = Quaternion.Euler(0, 0, 14f);
            if (kind == PropKind.None) return;
            var (pos, rot) = PegDoll.SlotPose(slot);
            var parent = slot == PropSlot.Hand ? armR : transform;
            if (slot == PropSlot.Hand) armR.localRotation = Quaternion.Euler(-35f, 0, 10f);
            prop = Part(parent, "Prop_" + kind, PegDoll.PropMesh(kind), material, pos * scale, rot);
            prop.localScale = Vector3.one * Mathf.Lerp(1f, scale, 0.5f);
            if (kind == PropKind.Rabbit && slot == PropSlot.Hand) prop.localScale *= HeldRabbitScale; // t4-fixes: the catch reads at the default camera
            if (kind == PropKind.Rabbit && slot == PropSlot.Shoulder) // look-fix: over ONE shoulder, nose to tail front-to-back, the head down the back
                prop.SetLocalPositionAndRotation(new Vector3(PegDoll.ShoulderX * 0.9f, PegDoll.BodyH + 0.012f, 0.01f) * scale, Quaternion.Euler(-12f, 0f, 0f));
            if (slot == PropSlot.Hand)
            {
                // Upright in the raised hand, then leaned out from the body for tools (they break the outline).
                bool tool = kind is PropKind.Axe or PropKind.Hoe or PropKind.Spear or PropKind.Fish;
                prop.localRotation = Quaternion.Inverse(armR.localRotation) * Quaternion.Euler(0, 0, tool ? -ToolTilt : 0f) * rot;
            }
            propRest = prop.localRotation;
            grip = 0f;
            if (kind == PropKind.Bundle && slot == PropSlot.Back) propExtra = Part(transform, "ChestStrap", StrapMesh(scale < 1f), material, Vector3.zero, Quaternion.identity);
            // Something on the head or shoulder is held there by a hand (a mask is worn, not held).
            if (slot == PropSlot.Head && kind != PropKind.Mask) armR.localRotation = Quaternion.Euler(0, 0, 160f);
        }

        /// <summary>#192: a small baby on this doll, or none. Cheap to call every frame.</summary>
        public void SetBaby(bool on, bool onBack)
        {
            if (!on)
            {
                if (baby != null && baby.gameObject.activeSelf) baby.gameObject.SetActive(false);
                if (babyLift != 0f) LiftBaby(0f); // #370
                if (babyStraps != null && babyStraps.gameObject.activeSelf) babyStraps.gameObject.SetActive(false);
                return;
            }
            if (baby == null) { baby = Part(transform, "Baby", PegDoll.BabyMesh(), material, Vector3.zero, Quaternion.identity); babyOnBack = !onBack; }
            if (!baby.gameObject.activeSelf) baby.gameObject.SetActive(true);
            if (onBack && babyStraps == null) babyStraps = Part(transform, "BabyStraps", BabyStrapMesh(scale < 1f), material, Vector3.zero, Quaternion.identity);
            if (babyStraps != null && babyStraps.gameObject.activeSelf != onBack) babyStraps.gameObject.SetActive(onBack);
            if (babyOnBack == onBack) return;
            babyOnBack = onBack;
            babyLift = 0f; // #370: placed back in the arms below
            var (pos, _) = PegDoll.SlotPose(onBack ? PropSlot.Back : PropSlot.Arms);
            // Arms: held across the chest, the head at the crook. Back: upright in its wrap, looking back over the shoulder.
            var nudge = onBack ? new Vector3(0f, 0.03f, 0.022f) : new Vector3(0f, 0.008f, -0.018f); // the head over the shoulder; out in front of the chest
            baby.SetLocalPositionAndRotation((pos + nudge) * scale, onBack ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.Euler(0f, 0f, -68f));
            baby.localScale = Vector3.one * Mathf.Lerp(1f, scale, 0.5f);
        }

        /// <summary>#370: the newborn held up to the glass: 0 in the arms (as <see cref="SetBaby"/> holds it), 1 high over the head,
        /// upright and facing out (the arms at x 165). Cheap to call every frame.</summary>
        public void LiftBaby(float k)
        {
            k = Mathf.Max(0f, k);
            if (baby == null || babyOnBack || Mathf.Abs(k - babyLift) < 1e-4f) return;
            babyLift = k;
            var (pos, _) = PegDoll.SlotPose(PropSlot.Arms);
            var held = (pos + new Vector3(0f, 0.008f, -0.018f)) * scale;
            var high = new Vector3(0f, PegDoll.HeadY + PegDoll.HeadR + 0.04f, -0.03f) * scale;
            baby.SetLocalPositionAndRotation(Vector3.LerpUnclamped(held, high, k), Quaternion.SlerpUnclamped(Quaternion.Euler(0f, 0f, -68f), Quaternion.identity, Mathf.Min(1f, k)));
        }

        /// <summary>Turns a hand tool out along the arm (a strike: the axe head ends up in front, the rod out over the water)
        /// or back upright in the fist (carried).</summary>
        /// <param name="k">0 carried, 1 struck (<see cref="DollMotion.StrikeGrip"/>): owner 2026-12-04, the head strikes, never the handle.</param>
        public void SetGrip(float k)
        {
            if (prop == null || propSlot != PropSlot.Hand || Mathf.Abs(k - grip) < 1e-3f) return;
            grip = k;
            prop.localRotation = DollMotion.GripRotation(propRest, propKind, k); // #401
        }

        /// <summary>#361: a hand basket in the left hand while the right hand picks or digs (it stays upright whatever the arm does), else back in the right.
        /// Cheap to call every frame.</summary>
        public void HoldInLeft(bool on)
        {
            on &= prop != null && propSlot == PropSlot.Hand && propKind is PropKind.Basket or PropKind.Bowl or PropKind.BowlEmpty; // #365: the meal's bowl rides in the left hand too
            if (on == inLeft) return;
            inLeft = on;
            var (pos, rot) = PegDoll.SlotPose(PropSlot.Hand);
            if (on) { prop.SetParent(armL, false); prop.localPosition = new Vector3(-pos.x, pos.y, pos.z) * scale; prop.localRotation = Quaternion.Inverse(armL.localRotation) * rot; }
            else { prop.SetParent(armR, false); prop.localPosition = pos * scale; prop.localRotation = propRest; }
        }

        /// <summary>The arms (and the hand tool's grip) for one frame of a <see cref="DollPose"/>. The whole-doll part of the
        /// pose (lean, squash, offset) goes on this transform; <see cref="PeopleView"/> sets it with the position.</summary>
        public void ApplyArms(in DollPose pose)
        {
            armL.localRotation = Quaternion.Euler(pose.armL);
            armR.localRotation = Quaternion.Euler(pose.armR);
            SetGrip(propKind == PropKind.Pot ? 0f : DollMotion.StrikeGrip(pose, propKind)); // batch 5: a pot is never swung out along the arm; owner 2026-12-04: a hammer, axe or hoe swung forward strikes head first in every beat
            if (prop != null && propKind == PropKind.Pot && propSlot == PropSlot.Hand && !inLeft) prop.localRotation = Quaternion.Inverse(armR.localRotation); // batch 5: the potter's pot stays upright in the hand
            if (inLeft && prop != null) prop.localRotation = Quaternion.Inverse(armL.localRotation); // #361: the basket stays upright
            if (prop != null && propKind == PropKind.Rabbit && propSlot == PropSlot.Hand) HangRabbit();
            if (prop != null && propKind == PropKind.Spear && propSlot == PropSlot.Hand) prop.localRotation = Quaternion.Inverse(armR.localRotation) * SpearAim(pose.extend, pose.lean);
        }

        /// <summary>Batch 2 (#362, the user: "the spear is held weirdly, almost backwards"): the spear's point always leads forward, whatever the
        /// arm does (along the arm it pointed back on the wind-up): in the doll's frame (forward = -z), tipped up <see cref="SpearCarryUp"/> carried
        /// and on the stalk, nearly level (<see cref="SpearAimUp"/>) on the aim and the throw. Held a quarter from the butt (the mesh's grip).</summary>
        public static Quaternion SpearAim(bool aiming, float lean = 0f)
        {
            float e = (aiming ? SpearAimUp : SpearCarryUp) + lean; // the doll's lean is taken out: a lean back on the wind-up does not stand the spear up
            return Quaternion.Euler(e - 90f, 0f, 0f) /* +y (the point) to forward (-z), tipped up e */;
        }
        public const float SpearCarryUp = 30f, SpearAimUp = 12f;

        /// <summary>#429 (B16.b): the spear's point <paramref name="up"/> degrees above level in the doll's frame (down at the water to spear a fish,
        /// straight up with the catch), in place of <see cref="SpearAim"/>; call after <see cref="ApplyArms"/>. The doll's lean is taken out, as there.</summary>
        public void AimSpear(float up, float lean)
        {
            if (prop != null && propKind == PropKind.Spear && propSlot == PropSlot.Hand && !inLeft)
                prop.localRotation = Quaternion.Inverse(armR.localRotation) * SpearAt(up, lean);
        }

        /// <summary>The spear's grip rotation for a point <paramref name="up"/> degrees above level (AnimBench copies it).</summary>
        public static Quaternion SpearAt(float up, float lean) => Quaternion.Euler(up + lean - 90f, 0f, 0f);
        /// <summary>t4-fixes (tester run 3: the held rabbit read ~10 px): a rabbit held in the hand is drawn this much bigger.</summary>
        public const float HeldRabbitScale = 1.2f;

        /// <summary>Look-fix (visit loop, #362): the caught rabbit hangs from the fist by its scruff, head up, body down, turned with the doll
        /// only, so held up overhead it reads as an animal dangling from a raised hand, not a plank swung with the arm.</summary>
        void HangRabbit()
        {
            var (pos, _) = PegDoll.SlotPose(PropSlot.Hand);
            var fist = armR.TransformPoint(pos * scale);
            var rot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * PegDoll.RabbitHang;
            prop.rotation = rot;
            prop.position = fist - rot * (PegDoll.RabbitScruff * prop.lossyScale.x);
        }
    }
}
