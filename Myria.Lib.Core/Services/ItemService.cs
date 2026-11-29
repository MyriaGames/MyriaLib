using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Entities.Characters;

namespace Myria.Lib.Core.Services
{
    public static class ItemService
    {
        /// <summary>
        /// Finds an item by name across the character's inventory and all equipped slots.
        /// Returns null if not found.
        /// </summary>
        public static Item? GetItemByNameFromCharacter(string name, Character character)
        {
            var item = character.Inventory.Items.FirstOrDefault(i =>
                i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (item != null) return item;
            return character.Equipped.Values.FirstOrDefault(e =>
                e?.Name.Equals(name, StringComparison.OrdinalIgnoreCase) == true);
        }

        public static Item? GetItemByNameFromInventory(string name, Inventory inventory)
        {
            return inventory.Items.FirstOrDefault(i =>
                i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
