// #930 (B89): the windmills' numbers, split out of PiecesMills.cs (#924) so the beat files (View/Beats/MillScenes.cs) and Tools/AnimBench
// read the same spots without UnityEngine meshes (the #786 *.Consts.cs rule). Same class, same values: the look is unchanged.
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class Pieces
    {
        /// <summary>Where the sails hang on each mill, from its foot (the mill's own axes): the post mill's hub rose from 0.54 to 0.62 with
        /// its trestle (#924); the smock mill's is the tower mill's.</summary>
        public static readonly Vector3 WindmillHub = new(0f, 0.62f, -0.13f), TowerHub = new(0f, 0.69f, -0.15f);

        /// <summary>The sails' length from the hub: the village's post mill, the town's smock mill (research 37 §6).</summary>
        public const float PostSailLength = 0.4f, SmockSailLength = 0.5f;

        /// <summary>The smock mill's stage: its floor's height and its outer radius (the corners). Its floor sits under the sails' lowest tip
        /// (<see cref="TowerHub"/>.y - <see cref="SmockSailLength"/> = 0.19) and its corners inside the 0.36 lot.</summary>
        public const float SmockStageY = 0.16f, SmockStageR = 0.19f;

        /// <summary>The post mill's ladder foot and the tail pole's end (the lot's +z is the back; the mill's lot is 0.36 square). Research 37
        /// drew them 0.06-0.14 past the lot's back; #924 keeps them inside: the ladder is steeper (a stair-ladder up to the back door), and the
        /// tail pole is shorter and angled to the right-hand back corner, ending at a person's hip height where the miller pushes it.</summary>
        public static readonly Vector3 PostLadderFoot = new(0f, 0f, 0.166f), PostTailEnd = new(0.1f, 0.1f, 0.15f);

        /// <summary>mills.py SAIL_TURN: the sails' rest angle (degrees; the smock's is <see cref="SmockSailTurnLess"/> less).</summary>
        public const float MillSailTurn = 45f, SmockSailTurnLess = 15f;

        /// <summary>The post mill's body (the buck): width, depth, the floor's height (the back door's sill) and the wall's height; the ladder
        /// has <see cref="PostLadderRungs"/> rungs between the sill and the foot.</summary>
        public const float PostBodyW = 0.19f, PostBodyD = 0.25f, PostBodyY = 0.34f, PostBodyH = 0.22f;
        public const int PostLadderRungs = 6;

        /// <summary>A sail's cloth on its lattice (#930, B89.b): it spans <see cref="SailClothFrom"/> to <see cref="SailClothTo"/> of the sail's
        /// length from the hub, its width the sail's (<see cref="PostSailWide"/>, <see cref="SmockSailWide"/>) beside the stock, 0.03 in front.</summary>
        public const float SailClothFrom = 0.23f, SailClothTo = 0.97f, PostSailWide = 0.07f, SmockSailWide = 0.085f, SailClothOut = 0.03f;
        /// <summary>A furled cloth (#930): its length bunched at the heel to this share of the full cloth, and that much thicker.</summary>
        public const float ClothFurledLength = 0.1f, ClothFurledThick = 3f;
    }
}
