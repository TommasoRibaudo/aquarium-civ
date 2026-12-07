namespace AquariumCiv.Sim { public enum Era { Camp, Village, Town } }
namespace AquariumCiv.Sim.Settle { public enum HouseSet { A, C } public class Lot { public float x, z, yaw, w, d; } } // #923: ChurchLooks.ToBox
namespace AquariumCiv.View
{
    public enum PieceKind { Home, Tavern, Shop, Workshop, Guildhall, Smithy, Bakery }
    public class PieceData { public PieceKind kind; public float w, d; public AquariumCiv.Sim.Era era; public AquariumCiv.Sim.Settle.HouseSet houseSet; public int houseLook; public int seed; }
    public static partial class Pieces { public static float Phase(int seed) => 0.3f; public const float DoorLineH = 0.022f; public enum Trade { Weaver, Tanner, Cooper } }
}
