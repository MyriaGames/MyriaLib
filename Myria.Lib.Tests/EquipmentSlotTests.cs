using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Models.Dto;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// The v0.3 equipment revamp (user decisions 2026-11-29): primary and secondary weapon (two-handers
/// block the secondary), helmet, chest, gloves, pants, boots, six ring slots, one amulet and one tool slot
/// per tool type (herbs included).
/// </summary>
[Collection("GameData")]
public class EquipmentSlotTests
{
    public EquipmentSlotTests(GameDataFixture _) { }

    private static EquipmentItem Piece(string id) => (EquipmentItem)ItemFactory.CreateItem(id)!;

    private static Myria.Lib.Core.Entities.Characters.Character Hero(string cls)
    {
        var c = TestHelpers.CreateCharacter("Slots", 50);
        c.Class = cls;
        return c;
    }

    [Fact]
    public void ACharacter_HasSeventeenSlots()
    {
        Assert.Equal(17, EquipmentType.AllSlots.Count);   // 2 weapons, 5 armor, 6 rings, amulet, 3 tools
        Assert.Equal(6, EquipmentType.AllSlots.Count(s => EquipmentType.ItemTypeOfSlot(s) == EquipmentType.Ring));
        Assert.Single(EquipmentType.AllSlots, s => s == EquipmentType.Accessory);   // one amulet
        Assert.Equal(new[] { "Tool:Ore", "Tool:Tree", "Tool:Herb" }, EquipmentType.AllSlots.Where(s => s.StartsWith("Tool:")));
    }

    [Fact]
    public void Rings_FillTheRingSlots_InOrder()
    {
        var c = Hero("Guardian");
        for (int i = 1; i <= 6; i++)
        {
            var ring = Piece("siltshell_ring");
            c.Inventory.Items.Add(ring);
            Assert.True(c.Inventory.SwapEquipment(ring, c, out _));
            Assert.Same(ring, c.InSlot(EquipmentType.RingSlot(i)));
        }
        // a seventh replaces the first ring (which goes back to the bag)
        var seventh = Piece("siltshell_band");
        c.Inventory.Items.Add(seventh);
        Assert.True(c.Inventory.SwapEquipment(seventh, c, out _));
        Assert.Same(seventh, c.InSlot(EquipmentType.RingSlot(1)));
        Assert.Contains(c.Inventory.Items, i => i.Id == "siltshell_ring");
    }

    [Fact]
    public void ARing_CanGoIntoAChosenRingSlot_ButNotAnotherSlot()
    {
        var c = Hero("Guardian");
        var ring = Piece("siltshell_ring");
        c.Inventory.Items.Add(ring);
        Assert.False(c.Inventory.SwapEquipment(ring, c, EquipmentType.Helmet, out _));
        Assert.True(c.Inventory.SwapEquipment(ring, c, EquipmentType.RingSlot(4), out _));
        Assert.Same(ring, c.InSlot("Ring4"));
    }

    [Fact]
    public void ATwoHandedWeapon_EmptiesTheOffHand_AndBlocksIt()
    {
        var c = Hero("Guardian");
        var sword = Piece("siltshell_cleaver");
        var shield = Piece("siltshell_shield");
        c.Inventory.Items.AddRange(new Item[] { sword, shield });
        Assert.True(c.Inventory.SwapEquipment(sword, c, out _));
        Assert.True(c.Inventory.SwapEquipment(shield, c, out _));
        Assert.Same(shield, c.OffHandSlot);

        var barbarian = Hero("Barbarian");
        var greataxe = Piece("siltshell_greataxe");
        Assert.True(greataxe.TwoHanded);
        barbarian.Inventory.Items.Add(greataxe);
        Assert.True(barbarian.Inventory.SwapEquipment(greataxe, barbarian, out _));
        var otherShield = Piece("siltshell_shield");
        barbarian.Inventory.Items.Add(otherShield);
        Assert.False(barbarian.Inventory.SwapEquipment(otherShield, barbarian, out _));   // not his class anyway

        // a dual wielder: a two-hander puts the off-hand axe back into the bag, and blocks it
        var c2 = Hero("Barbarian");
        c2.OffHandSlot = Piece("siltshell_hatchet");
        var bigOne = Piece("siltshell_greataxe");
        c2.Inventory.Items.Add(bigOne);
        Assert.True(c2.Inventory.SwapEquipment(bigOne, c2, out _));
        Assert.Null(c2.OffHandSlot);
        Assert.Contains(c2.Inventory.Items, i => i.Id == "siltshell_hatchet");

        var offHand = Piece("siltshell_hatchet");
        c2.Inventory.Items.Add(offHand);
        Assert.False(c2.Inventory.SwapEquipment(offHand, c2, Myria.Lib.Core.Systems.Enums.EquipmentType.OffHand, out var reason));
        Assert.Contains("both hands", reason);
    }

    [Fact]
    public void ATwoHander_WithAFullBag_IsRefused_InsteadOfDeletingTheOffHand()
    {
        // CON-001: the two-hander frees one slot, the old weapon takes it, and the off-hand used to vanish.
        var c = Hero("Barbarian");
        var oldWeapon = Piece("siltshell_hatchet");
        var offAxe = Piece("siltshell_hatchet");
        c.Inventory.Items.AddRange(new Item[] { oldWeapon, offAxe });
        Assert.True(c.Inventory.SwapEquipment(oldWeapon, c, out _));
        Assert.True(c.Inventory.SwapEquipment(offAxe, c, out _));
        Assert.Same(offAxe, c.OffHandSlot);

        var bigOne = Piece("siltshell_greataxe");
        c.Inventory.Items.Add(bigOne);
        while (c.Inventory.Items.Count < c.Inventory.Capacity) c.Inventory.Items.Add(Piece("siltshell_shield"));

        Assert.False(c.Inventory.SwapEquipment(bigOne, c, out var reason));
        Assert.Equal("inventory_full", reason);
        Assert.Same(oldWeapon, c.WeaponSlot);
        Assert.Same(offAxe, c.OffHandSlot);
        Assert.Contains(bigOne, c.Inventory.Items);
    }

    [Fact]
    public void ArmorPieces_GoIntoTheirOwnSlots()
    {
        var c = Hero("Guardian");
        foreach (var (id, slot) in new[] { ("siltshell_plate_helm", EquipmentType.Helmet), ("siltshell_plate", EquipmentType.Armor),
                     ("siltshell_plate_gloves", EquipmentType.Gloves), ("siltshell_plate_pants", EquipmentType.Pants),
                     ("siltshell_plate_boots", EquipmentType.Boots), ("siltshell_amulet", EquipmentType.Accessory) })
        {
            var p = Piece(id);
            Assert.Equal(slot, p.SlotType);
            c.Inventory.Items.Add(p);
            Assert.True(c.Inventory.SwapEquipment(p, c, out _));
            Assert.Same(p, c.InSlot(slot));
        }
    }

    [Fact]
    public void Tools_GoIntoTheToolSlotOfTheirType()
    {
        var c = Hero("Guardian");
        foreach (var (id, type) in new[] { ("pickaxe", GatheringType.Ore), ("woodcutter_axe", GatheringType.Tree), ("herbalist_sickle", GatheringType.Herb) })
        {
            var tool = Piece(id);
            Assert.Equal(EquipmentType.Tool, tool.SlotType);
            c.Inventory.Items.Add(tool);
            Assert.True(c.Inventory.SwapEquipment(tool, c, out _));
            Assert.Same(tool, c.InSlot(EquipmentType.ToolSlot(type)));
            Assert.True(c.HasToolFor(type));
        }
        Assert.Null(c.WeaponSlot);   // tools aren't weapons anymore
    }

    [Fact]
    public void TheSnapshot_CarriesEverySlot()
    {
        var c = Hero("Rogue");
        c.Equip(Piece("siltshell_dirk"));
        c.Equip(Piece("siltshell_parrying_dagger"));
        c.Equip(Piece("siltshell_leather_boots"));
        c.Equip(Piece("siltshell_ring"));
        c.Equip(Piece("siltshell_band"));
        c.Equip(Piece("pickaxe"));

        var copy = Hero("Rogue");
        copy.ApplySyncedEquipment(EquippedSnapshot.Of(c));
        foreach (var slot in EquipmentType.AllSlots)
            Assert.Equal(c.InSlot(slot)?.Id, copy.InSlot(slot)?.Id);
        Assert.Equal(c.TotalPhysicalAttack, copy.TotalPhysicalAttack);
    }

    /// <summary>The gear budget moved, it didn't grow: a full Siltshell loadout gives about what the old
    /// weapon + armor + accessory did.</summary>
    [Fact]
    public void AFullLoadout_IsWhatTheOldThreePiecesGave()
    {
        var c = Hero("Guardian");
        foreach (var id in new[] { "siltshell_cleaver", "siltshell_shield", "siltshell_plate_helm", "siltshell_plate", "siltshell_plate_gloves",
                     "siltshell_plate_pants", "siltshell_plate_boots", "siltshell_amulet" })
            c.Equip(Piece(id));
        for (int i = 0; i < 6; i++) c.Equip(Piece("siltshell_ring"));
        int gearDef = c.GetBonusFromGear(g => g.Bonuses.DEF);
        // old: plate 149 + band 50 = 199 DEF; the shield adds a bit on top for the tanks
        Assert.InRange(gearDef, 180, 240);
    }
}
