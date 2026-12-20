// #786: constants (and pure helpers) the offline beat files use, split out of PegDoll.cs / PegDoll.Statue.cs so Tools/AnimBench compiles them without UnityEngine.
// Same values, same class (a partial): the game is unchanged.
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class PegDoll
    {
        public const float KidScale = 0.68f;
        /// <summary>The plinth's two steps (box units), where the figure's feet stand on it, and the figure's size (1.3 x a person: 0.28 u of doll).</summary>
        public const float StatueLowW = 0.14f, StatueStepH = 0.03f, StatueUpW = 0.09f, StatueFeetY = 0.06f, StatueScale = 1.3f;

        /// <summary>The proportions every part hangs from (adult; multiply by the doll's scale).</summary>
        public const float BodyH = 0.13f, ShoulderX = 0.046f, ArmLen = 0.075f, HeadR = 0.043f;
        public static float HeadY => BodyH + 0.04f;
        /// <summary>B90 fix (owner 2026-12-07): the highest point of a dressed doll over the head's middle: the straw hat's crown (Body: its
        /// crown's base at HeadY + 0.03, 0.03 tall), above the hair (HeadY + 0.05) and the bun.</summary>
        public const float HatCrown = 0.06f;
        /// <summary>The top of a dressed doll, hat included (adult units, feet at 0; ~0.23).</summary>
        public static float DressedTop => HeadY + HatCrown;

        /// <summary>B90 fix / #935: the gap kept between a dressed doll's top and what is over it (a lintel, a roof's underside) when it is fitted
        /// under it (was ShopGeo.HeadRoom) [est].</summary>
        public const float HeadRoom = 0.008f;
        /// <summary>#935 (owner 2026-12-08, "the 85% with small clipping is fine"): the shared fit-under rule never draws a doll smaller than this
        /// share of its size; a roof or a door lower than that touches the hat a little (accepted). Only a shop's keeper inside the opening goes
        /// smaller (B90, signed off at 0.52-0.70: <see cref="SizeToFit(float, float, bool)"/>'s <c>deep</c>).</summary>
        public const float MinFitSize = 0.85f;

        /// <summary>B90 fix (owner 2026-12-07: "the seller is huge and clipping"; shrink the one inside a building so they fit) and #935 (the shared
        /// rule at every door and roofed spot): the size a doll drawn at <paramref name="drawnScale"/> (its scale x the zoom's) is drawn at so its
        /// dressed top stays under <paramref name="fit"/> (box units over its feet: a lintel or a roof less <see cref="HeadRoom"/>), never under
        /// <see cref="MinFitSize"/> unless <paramref name="deep"/> (a keeper inside a shop's opening, B90). 1 with no fit (0) or when it fits already.</summary>
        public static float SizeToFit(float fit, float drawnScale, bool deep = false, float top = 0f) =>
            fit <= 0f || drawnScale <= 0f ? 1f : Mathf.Clamp(fit / ((top > 0f ? top : DressedTop) * drawnScale), deep ? 0f : MinFitSize, 1f);
        /// <summary>How fast a drawn size changes in view (size a second: a keeper's 1 → 0.6 takes 0.4 s, no pop).</summary>
        public const float SizePerSecond = 1f;
        /// <summary>One frame of the drawn size easing to <paramref name="target"/>; out of view (hidden, or the first frame) it is there at once.</summary>
        public static float EaseSize(float size, float target, bool unseen, float dt) =>
            unseen || dt <= 0f || size <= 0f ? target : Mathf.MoveTowards(size, target, SizePerSecond * dt);
    }
}
