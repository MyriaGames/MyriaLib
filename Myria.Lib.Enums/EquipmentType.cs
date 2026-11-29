namespace Myria.Lib.Core.Systems.Enums
{
    /// <summary>
    /// Equipment (v0.3 revamp, user decision 2026-11-29): what kind of piece an item is (its
    /// SlotType), and the character slots pieces go into. Stored and compared as strings - like
    /// <see cref="CharacterClass"/>/<see cref="ItemRarity"/>.
    /// <para>
    /// A character wears a primary weapon, a secondary (off-hand, blocked by two-handed weapons),
    /// helmet, chestplate, gloves, pants, boots, six rings, one amulet and one tool per gathering
    /// type. The item types <see cref="Weapon"/>, <see cref="Armor"/> and <see cref="Accessory"/>
    /// keep their old names (and slot keys) for the primary weapon, the chestplate and the amulet,
    /// so stored data keeps its meaning.
    /// </para>
    /// </summary>
    public static class EquipmentType
    {
        // ── Item types (an item's SlotType) ─────────────────────────────────────
        /// <summary>Primary weapon (main hand). Two-handed ones block the off-hand.</summary>
        public const string Weapon    = "Weapon";
        /// <summary>Secondary weapon: shield, off-hand blade, tome, orb.</summary>
        public const string OffHand   = "OffHand";
        public const string Helmet    = "Helmet";
        /// <summary>Chestplate (body armor).</summary>
        public const string Armor     = "Armor";
        public const string Gloves    = "Gloves";
        public const string Pants     = "Pants";
        public const string Boots     = "Boots";
        /// <summary>A ring: worn in any of the <see cref="RingSlots"/> ring slots.</summary>
        public const string Ring      = "Ring";
        /// <summary>Amulet: one at a time.</summary>
        public const string Accessory = "Accessory";
        /// <summary>A gathering tool: one slot per tool type (its ToolType - Ore, Tree, Herb).</summary>
        public const string Tool      = "Tool";

        public static readonly IReadOnlyList<string> AllBuiltIn =
            new[] { Weapon, OffHand, Helmet, Armor, Gloves, Pants, Boots, Ring, Accessory, Tool };

        /// <summary>How many rings a character can wear.</summary>
        public const int RingSlots = 6;

        /// <summary>The tool types with a tool slot (the gathering types).</summary>
        public static readonly IReadOnlyList<string> ToolTypes = new[] { GatheringType.Ore, GatheringType.Tree, GatheringType.Herb };

        // ── Character slot keys ─────────────────────────────────────────────────
        /// <summary>Slot key of ring slot <paramref name="index"/> (1-based).</summary>
        public static string RingSlot(int index) => $"{Ring}{index}";

        /// <summary>Slot key of the tool slot for <paramref name="toolType"/>.</summary>
        public static string ToolSlot(string toolType) => $"{Tool}:{toolType}";

        /// <summary>Every slot a character has, in display order.</summary>
        public static readonly IReadOnlyList<string> AllSlots =
            new[] { Weapon, OffHand, Helmet, Armor, Gloves, Pants, Boots }
                .Concat(Enumerable.Range(1, RingSlots).Select(RingSlot))
                .Append(Accessory)
                .Concat(ToolTypes.Select(ToolSlot))
                .ToArray();

        /// <summary>The slots a piece of <paramref name="itemType"/> can go into (a tool: the slot of
        /// its <paramref name="toolType"/>; none for an unknown type or a tool without one).</summary>
        public static IReadOnlyList<string> SlotsFor(string itemType, string? toolType = null) => itemType switch
        {
            Ring => Enumerable.Range(1, RingSlots).Select(RingSlot).ToArray(),
            Tool => toolType is not null && ToolTypes.Contains(toolType) ? new[] { ToolSlot(toolType) } : Array.Empty<string>(),
            _ when AllBuiltIn.Contains(itemType) => new[] { itemType },
            _ => new[] { itemType },   // a mod-added type: a slot of its own name
        };

        /// <summary>The item type a slot holds (Ring3 -> Ring, Tool:Ore -> Tool).</summary>
        public static string ItemTypeOfSlot(string slotKey)
        {
            if (slotKey.StartsWith(Tool + ":", StringComparison.OrdinalIgnoreCase)) return Tool;
            if (slotKey.StartsWith(Ring, StringComparison.OrdinalIgnoreCase) && slotKey.Length > Ring.Length) return Ring;
            return slotKey;
        }

        /// <summary>
        /// Maps items.json's integer SlotType (and the SQL mirror's int?) to item types: the old
        /// 0/1/2 (weapon, armor, accessory) plus the v0.3 revamp's new pieces.
        /// </summary>
        public static readonly IReadOnlyDictionary<int, string> FromLegacyInt =
            new Dictionary<int, string>
            {
                [0] = Weapon,
                [1] = Armor,
                [2] = Accessory,
                [3] = OffHand,
                [4] = Helmet,
                [5] = Gloves,
                [6] = Pants,
                [7] = Boots,
                [8] = Ring,
                [9] = Tool,
            };
    }
}
