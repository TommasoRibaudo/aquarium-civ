using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>#1091: the meshes camp life builds for its box. They are DontSave (they hang on hidden roots), so Unity never frees them by
    /// itself: whoever closes the box does (<see cref="PeopleView"/>.OnDisable). They are built again on the next draw if the view comes back.
    /// A new mesh field or cache of a CampLife part goes in here; the static ones are shared between boxes and stay.</summary>
    public sealed partial class CampLife
    {
        public void FreeMeshes()
        {
            Free(tipMeshes); Free(campMeshes); Free(landMeshes); Free(villageMeshes); Free(buntingMeshes); Free(berryMeshes);
            Free(upgradeMeshes); Free(partMeshes); Free(statueMeshes);
            if (spitGo != null) foreach (var f in spitGo.GetComponentsInChildren<MeshFilter>(true)) Kill(f.sharedMesh); // the bar and the sticks
            FreeMeat();
            Free(ref crumbMesh); Free(ref glowMesh); Free(ref penTracksMesh); Free(ref goatRopeMesh); Free(ref goatStakeMesh);
            Free(ref logMesh); Free(ref halfMesh); Free(ref ladderMesh); Free(ref flourMesh); Free(ref carryLog); Free(ref staffMesh);
            Free(ref fishMesh); Free(ref charmMesh); Free(ref oneSack); Free(ref blockMesh); Free(ref ladleMesh);
            Free(oneBaskets); oneBaskets = null;
            Free(ref plankMesh); Free(ref smallBasketMesh); Free(ref heapLog); Free(ref emptyBasket); Free(ref bowlMesh);
            Free(ref supperTableMesh); Free(ref supperStandHot); Free(ref supperStandCold); Free(ref supperEmbersMesh); Free(ref supperAshMesh); Free(ref supperSnowMesh);
            Free(ref statueBlockMesh); Free(ref statueBunchMesh); Free(ref statueSprigMesh);
            Free(ref fruitMesh); Free(ref notchMesh); Free(ref rollStoneMesh);
            Free(ref flowerMesh); Free(ref figureMesh); Free(ref snowBallMesh); Free(ref carriedAntlers); Free(ref carriedWhite);
            foreach (var up in upgrades) FreeUpgrade(up);
        }

        void FreeMeat() { Free(meatMeshes); meatMeshes = null; meatKindBuilt = -1; }

        /// <summary>One beat's own meshes (a rebuilt home's old and new body, the strips of roof, ...): gone when the beat is over.</summary>
        void FreeUpgrade(Upgrade up)
        {
            Free(ref up.oldBody); Free(ref up.newBody); Free(ref up.tent); Free(ref up.darkOld); Free(ref up.darkNew);
            Free(ref up.floor); Free(ref up.upperFloor); Free(ref up.posts); Free(ref up.fenceMesh);
            foreach (var part in new[] { up.stripNew, up.stripOld, up.rafters, up.darkBand, up.panels, up.stones, up.arcs }) Free(part);
            up.built = false;
        }

        static void Free(ref Mesh m) { Kill(m); m = null; }
        static void Free(Mesh[] ms) { if (ms != null) for (int i = 0; i < ms.Length; i++) Free(ref ms[i]); }
        static void Free<K>(Dictionary<K, Mesh> cache) { foreach (var m in cache.Values) Kill(m); cache.Clear(); }
    }
}
