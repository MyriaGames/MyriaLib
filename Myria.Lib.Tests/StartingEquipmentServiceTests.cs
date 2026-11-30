using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Manager;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 has 17 slots, but new characters still started with weapon + chest + one accessory in the bag, and
/// the shops sold the same three-piece gear - so the aim (now mostly on helmet, gloves, pants, boots and
/// rings) was missing and everyone missed a lot (user, 2026-11-30). Now: the full shop-tier set, worn.
/// </summary>
[Collection("GameData")]
public class StartingEquipmentServiceTests
{
    public StartingEquipmentServiceTests(GameDataFixture _) { }

    public static TheoryData<string> Classes => new()
    {
        "Knight", "Barbarian", "Fighter", "SoulsKnight", "Rogue", "Archer", "Hunter",
        "Cleric", "ArcanMage", "ElementalMage", "Druid", "RunicMage",
    };

    [Theory]
    [MemberData(nameof(Classes))]
    public void ANewCharacter_WearsAFullSet_AndNothingLandsInTheBag(string cls)
    {
        var character = new Character("test", new Stats()) { Class = cls };

        StartingEquipmentService.GrantStartingEquipment(character);

        Assert.Empty(character.Inventory.Items);
        foreach (var slot in new[] { EquipmentType.Weapon, EquipmentType.Armor, EquipmentType.Helmet, EquipmentType.Gloves,
                     EquipmentType.Pants, EquipmentType.Boots, EquipmentType.Accessory, EquipmentType.RingSlot(1) })
        {
            var piece = character.InSlot(slot);
            Assert.True(piece != null, $"{cls} starts without {slot}");
            Assert.True(piece!.FitsClass(character), $"{cls} can't use {piece.Id}");
        }
        if (character.WeaponSlot!.TwoHanded) Assert.Null(character.OffHandSlot);
        Assert.True(character.GetBonusFromGear(g => g.Bonuses.Aim) >= 40, $"{cls} starts with little aim");
    }

    [Fact]
    public void StartingGear_ThatDoesntFit_GoesIntoTheBag()
    {
        StartingEquipmentService.Load(new Dictionary<string, string[]> { ["Knight"] = new[] { "iron_sword", "iron_sword", "leather_vest" } });
        try
        {
            var knight = new Character("test", new Stats()) { Class = "Knight" };
            StartingEquipmentService.GrantStartingEquipment(knight);
            Assert.Equal("iron_sword", knight.WeaponSlot?.Id);
            Assert.Equal(2, knight.Inventory.Items.Count);          // the second sword, the rogue's vest
        }
        finally { StartingEquipmentService.Load(); }
    }

    private static readonly List<string> AllItemIds = System.Text.Json.JsonDocument.Parse(File.ReadAllText("Data/common/items.json"))
        .RootElement.EnumerateArray().Select(i => i.GetProperty("Id").GetString()!).ToList();

    [Fact]
    public void EveryNpcGearTier_IsSoldByExactlyOneSpecialist()
    {
        string[] specialists = { "smith_default", "leathersmith_default", "tailor_default", "artificer_default" };
        var stock = specialists.ToDictionary(id => id, id => { Assert.True(NpcService.TryGet(id, out var n)); return n!.ItemNames; });

        foreach (var tier in new[] { "novice_", "militia_", "garrison_", "sentinel_" })
        {
            var pieces = AllItemIds.Where(id => id.StartsWith(tier)).ToList();
            Assert.NotEmpty(pieces);
            foreach (var id in pieces)
                Assert.True(stock.Count(s => s.Value.Contains(id)) == 1, $"{id} is sold by {stock.Count(s => s.Value.Contains(id))} specialists");
        }
    }
}
