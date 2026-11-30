using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Systems.Enums;
using Myria.Lib.Core.Services.Builder;
using System.Text.Json;

namespace Myria.Lib.Core.Services.Manager
{
    public static class StartingEquipmentService
    {
        private static readonly JsonSerializerOptions _opts = new() { PropertyNameCaseInsensitive = true };
        private static Dictionary<string, string[]> _starterItems = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Loads starting-item assignments from JSON. Moddable via Data/common/starting_items.json.
        /// Expected format: [{ "ClassId": "Rogue", "ItemIds": ["starter_dagger", ...] }, ...]
        /// </summary>
        public static void Load(string path = "Data/common/starting_items.json")
        {
            if (!File.Exists(path)) return;
            try
            {
                var entries = JsonSerializer.Deserialize<List<StartingItemEntry>>(
                    File.ReadAllText(path), _opts);
                if (entries == null) return;
                var starterItems = entries
                    .Where(e => !string.IsNullOrWhiteSpace(e.ClassId))
                    .ToDictionary(e => e.ClassId, e => e.ItemIds ?? [], StringComparer.OrdinalIgnoreCase);
                Load(starterItems);
            }
            catch { /* file error — skip silently */ }
        }

        /// <summary>Loads starting-item assignments from already-parsed data (e.g. read from a database).</summary>
        public static void Load(Dictionary<string, string[]> starterItemsByClass)
        {
            _starterItems = new(starterItemsByClass, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Puts the class's starting gear on the character - worn when its class may use it and its
        /// slot is still free (since v0.3 that's a full set of nine pieces), otherwise into the bag.</summary>
        public static void GrantStartingEquipment(Character character)
        {
            if (!_starterItems.TryGetValue(character.Class, out var itemIds)) return;
            foreach (var id in itemIds)
            {
                if (!ItemFactory.TryCreateItem(id, out var item) || item == null) continue;
                if (item is EquipmentItem piece && piece.FitsClass(character) && piece.MeetsLevel(character)
                    && character.EquipSlotFor(piece) is { } slot && character.InSlot(slot) is null
                    && !(slot == EquipmentType.OffHand && character.WeaponSlot is { TwoHanded: true }))
                    character.Equip(piece, slot);
                else
                    character.Inventory.AddItem(item, character);
            }
        }

        private sealed class StartingItemEntry
        {
            public string   ClassId  { get; set; } = "";
            public string[] ItemIds  { get; set; } = [];
        }
    }
}
