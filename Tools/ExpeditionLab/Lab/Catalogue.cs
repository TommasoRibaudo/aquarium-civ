using System.Collections.Generic;
using System.Linq;

namespace ExpeditionLab
{
    public enum Kind { Deco, Equip, Both, Consumable, Doll, Bell }
    public enum Slot { None, Hand, Head, Arm, Pack }

    /// <summary>One find from research 31 (#450). Stats are research 31's points (1 point ≈ +10 % on that roll).</summary>
    public sealed class Item
    {
        public int id;
        public string code, name;
        public Kind kind;
        public Slot slot;
        public int room, tier;
        public int fg, fi, sa, sp;        // fights, finds, safety, speed
        public bool rare, deep;           // deep = needs the room's opener (climb / light)
        public bool climb, light, carry;  // what it opens / gives
        public int Points => fg + fi + sa + sp;
        public bool Unique => kind != Kind.Consumable;
        public bool IsDecoration => kind == Kind.Deco || kind == Kind.Both;
        public override string ToString() => code;
    }

    public enum Need { None, Climb, Light, ClimbLight }

    /// <summary>A room (or spot) of the house, research 30 §3.2. The four village spots, then the four town rooms.</summary>
    public sealed class Room
    {
        public int id;
        public string name, shortName;
        public int era;          // 1 village, 2 town
        public int tier;         // 1..3: base find chance, fights and falls get harder
        public double bugRate;   // encounters per hour in the room [est]
        public bool roach;       // cockroaches at night (×roachNightMult)
        public Need need;        // what opens its deep finds
        public string cat;       // cat level per period: dawn 5-8, morning 8-12, afternoon 12-17, dusk 17-21, night 21-5 (L/M/H)
    }

    public static class Catalogue
    {
        public static readonly Room[] Rooms =
        {
            new Room { id = 0, name = "Keeper's room: desk and shelf", shortName = "Desk",     era = 1, tier = 1, bugRate = 0.10, need = Need.None,       cat = "LLLLL" },
            new Room { id = 1, name = "Keeper's room: rug and armchair", shortName = "Rug",    era = 1, tier = 1, bugRate = 0.20, need = Need.None,       cat = "LHLLL" },
            new Room { id = 2, name = "Keeper's room: windowsill", shortName = "Sill",         era = 1, tier = 1, bugRate = 0.15, need = Need.None,       cat = "LLHLL" },
            new Room { id = 3, name = "Hallway", shortName = "Hallway",                        era = 1, tier = 1, bugRate = 0.15, need = Need.None,       cat = "MLLHL" },
            new Room { id = 4, name = "Bathroom", shortName = "Bathroom",                      era = 2, tier = 2, bugRate = 0.18, roach = true, need = Need.None, cat = "LLLLL" },
            new Room { id = 5, name = "Kitchen", shortName = "Kitchen",                        era = 2, tier = 2, bugRate = 0.22, roach = true, need = Need.Climb, cat = "HLLHL" },
            new Room { id = 6, name = "Living room: under the sofa", shortName = "Sofa",       era = 2, tier = 3, bugRate = 0.28, need = Need.Light,      cat = "MMLMH" },
            new Room { id = 7, name = "Attic", shortName = "Attic",                            era = 2, tier = 3, bugRate = 0.22, need = Need.ClimbLight, cat = "LLLLL" },
        };

        public static readonly Item[] Items;
        public static readonly Item Doll, Bell, Nib, Match, Raisin, Sugar;

        static Catalogue()
        {
            var l = new List<Item>();
            Item I(string code, string name, Kind k, Slot s, int room, int tier, int fg = 0, int fi = 0, int sa = 0, int sp = 0, string flags = "")
            {
                var it = new Item
                {
                    id = l.Count, code = code, name = name, kind = k, slot = s, room = room, tier = tier, fg = fg, fi = fi, sa = sa, sp = sp,
                    rare = flags.Contains("rare"), deep = flags.Contains("deep"), climb = flags.Contains("climb"),
                    light = flags.Contains("light"), carry = flags.Contains("carry"),
                };
                l.Add(it);
                return it;
            }
            // 0 desk and shelf (village, first trip)
            I("D1", "coin", Kind.Deco, Slot.None, 0, 1);
            I("D2", "eraser", Kind.Deco, Slot.None, 0, 1);
            I("E12", "paper clip", Kind.Equip, Slot.Pack, 0, 1, sp: 1);
            Nib = I("E3", "pen nib", Kind.Equip, Slot.Hand, 0, 2, fg: 2, fi: 1, flags: "rare");
            Doll = I("DOLL", "the stolen doll", Kind.Doll, Slot.None, 0, 1);
            // 1 rug and armchair
            I("E1", "needle", Kind.Equip, Slot.Hand, 1, 1, fg: 1);
            I("E6", "sequin", Kind.Equip, Slot.Head, 1, 1, fi: 1);
            I("E10", "button", Kind.Both, Slot.Arm, 1, 1, sa: 2);
            I("E11", "thread", Kind.Equip, Slot.Pack, 1, 1, sa: 1, flags: "climb");
            I("D3", "earring", Kind.Deco, Slot.None, 1, 1);
            I("D4", "curtain ring", Kind.Deco, Slot.None, 1, 1);
            // 2 windowsill
            I("D5", "marble", Kind.Deco, Slot.None, 2, 1);
            I("D6", "cork", Kind.Deco, Slot.None, 2, 1);
            I("D7", "poppy head", Kind.Deco, Slot.None, 2, 1);
            I("D8", "glass bead", Kind.Deco, Slot.None, 2, 1);
            Match = I("E13", "matchstick", Kind.Consumable, Slot.Pack, 2, 1, sa: 1, flags: "light");
            // 3 hallway (late village)
            I("E2", "hair tie", Kind.Equip, Slot.Hand, 3, 1, fg: 1, sa: 1);
            I("D9", "key", Kind.Deco, Slot.None, 3, 1);
            I("D10", "stamp", Kind.Deco, Slot.None, 3, 1);
            I("D11", "pebble", Kind.Deco, Slot.None, 3, 1);
            // 4 bathroom (town, first)
            I("E5", "cotton bud", Kind.Equip, Slot.Hand, 4, 2, fg: 1, sa: 1);
            I("E7", "bottle cap", Kind.Both, Slot.Head, 4, 2, sa: 1);
            I("E14", "floss", Kind.Equip, Slot.Pack, 4, 2, sa: 2, flags: "climb");
            I("D12", "shell", Kind.Deco, Slot.None, 4, 2);
            I("D14", "soap shard", Kind.Deco, Slot.None, 4, 2);
            I("D15", "rubber duck", Kind.Deco, Slot.None, 4, 2);
            I("D16", "hair grip", Kind.Deco, Slot.None, 4, 2);
            // 5 kitchen (deep = the counter, needs a climb)
            I("E4", "toothpick", Kind.Equip, Slot.Hand, 5, 2, sa: 1, sp: 1);
            I("E16", "twist tie", Kind.Equip, Slot.Pack, 5, 2, flags: "carry deep");
            I("D17", "grain of rice", Kind.Deco, Slot.None, 5, 2);
            I("D18", "bread tag", Kind.Deco, Slot.None, 5, 2, flags: "deep");
            I("D19", "macaroni", Kind.Deco, Slot.None, 5, 2);
            I("D20", "candle", Kind.Deco, Slot.None, 5, 2, flags: "deep");
            Raisin = I("E15", "raisin", Kind.Consumable, Slot.Pack, 5, 2, fi: 1, flags: "deep");
            Sugar = I("SUGAR", "sugar cube", Kind.Consumable, Slot.None, 5, 2, flags: "deep");
            // 6 under the sofa (deep = the dark, needs light)
            I("E8", "pen cap", Kind.Equip, Slot.Head, 6, 3, sa: 2);
            I("E17", "glow star", Kind.Equip, Slot.Pack, 6, 3, fi: 1, flags: "light deep rare");
            I("D21", "toy brick", Kind.Deco, Slot.None, 6, 3);
            I("D22", "die", Kind.Deco, Slot.None, 6, 3);
            I("D23", "jigsaw piece", Kind.Deco, Slot.None, 6, 3, flags: "deep");
            I("D24", "toy soldier", Kind.Deco, Slot.None, 6, 3, flags: "deep");
            I("D25", "crayon", Kind.Deco, Slot.None, 6, 3);
            // 7 attic (deep = rafters and dark, needs a climb and light)
            I("E9", "thimble", Kind.Both, Slot.Head, 7, 3, sa: 3, sp: -1);
            I("E18", "spyglass", Kind.Equip, Slot.Pack, 7, 3, fi: 3, flags: "deep rare");
            I("D26", "pocket watch", Kind.Deco, Slot.None, 7, 3, flags: "deep");
            I("D27", "bauble", Kind.Deco, Slot.None, 7, 3);
            I("D28", "cotton reel", Kind.Deco, Slot.None, 7, 3);
            I("D29", "medal", Kind.Deco, Slot.None, 7, 3, flags: "deep");
            Bell = I("BELL", "the cat's bell", Kind.Bell, Slot.None, 7, 3, flags: "deep");
            Items = l.ToArray();
        }

        public static IEnumerable<Item> Uniques => Items.Where(i => i.Unique);
        public static int DecorationsIn(int room) => Items.Count(i => i.room == room && i.IsDecoration);
    }
}
