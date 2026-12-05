using System.Text.Json;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 gear economy: NPCs sell one (middle) tier of equipment that still covers every class and
/// slot; the Sunken Grotto drops two sets - the stage boss's (Silt Matron, about a level-20 smith's
/// work, higher drop chance) and Old Breswelc's (about a level-50 smith's, rarer and better).
/// </summary>
[Collection("GameData")]
public class GrottoLootAndShopTests
{
    public GrottoLootAndShopTests(GameDataFixture _) { }

    private const int SiltMatron = 56, OldBreswelc = 43;

    private static readonly string[] SelectableClasses = Myria.Lib.Core.Systems.Enums.CharacterClass.AllBuiltIn.ToArray();

    // v0.3 revamp: a full set covers every piece; the off-hand only for the classes that use one
    private static readonly string[] Slots =
    {
        Myria.Lib.Core.Systems.Enums.EquipmentType.Weapon, Myria.Lib.Core.Systems.Enums.EquipmentType.Helmet,
        Myria.Lib.Core.Systems.Enums.EquipmentType.Armor, Myria.Lib.Core.Systems.Enums.EquipmentType.Gloves,
        Myria.Lib.Core.Systems.Enums.EquipmentType.Pants, Myria.Lib.Core.Systems.Enums.EquipmentType.Boots,
        Myria.Lib.Core.Systems.Enums.EquipmentType.Ring, Myria.Lib.Core.Systems.Enums.EquipmentType.Accessory,
    };

    // v0.3 class rework: off-hand pieces are shields, parrying daggers and tomes; the dual wielders
    // (Souls Knight, Barbarian) wear a second main-hand weapon instead.
    private static readonly string[] OffHandClasses = { "Guardian", "Rogue", "Cleric", "EarthMage", "FireMage", "IceMage", "NatureMage" };

    private static List<EquipmentItem> Loot(int monsterId) =>
        MonsterService.GetMonsterById(monsterId)!.UniqueLootTable
            .Select(e => ItemFactory.CreateItem(e.ItemId) as EquipmentItem).OfType<EquipmentItem>().ToList();

    private static int Power(EquipmentItem e) =>
        e.BaseStats.ATK + e.BaseStats.MATK + e.BaseStats.DEF + e.BaseStats.MDEF + e.BaseStats.HP / 2;

    [Theory]
    [InlineData(SiltMatron)]
    [InlineData(OldBreswelc)]
    public void EachSet_HasAWeaponArmourAndAccessory_ForEveryClass(int monsterId)
    {
        var set = Loot(monsterId);
        Assert.Equal(37, set.Count);   // 29 + the eight weapon kinds of the class rework
        foreach (var cls in SelectableClasses)
        {
            foreach (var slot in Slots)
                Assert.True(set.Any(i => i.SlotType == slot && i.AllowedClasses.Contains(cls)), $"{cls} has nothing in slot {slot} from monster {monsterId}");
            bool offHand = set.Any(i => i.SlotType == Myria.Lib.Core.Systems.Enums.EquipmentType.OffHand && i.AllowedClasses.Contains(cls));
            Assert.Equal(OffHandClasses.Contains(cls), offHand);
        }
        Assert.Equal(2, set.Count(i => i.SlotType == Myria.Lib.Core.Systems.Enums.EquipmentType.Ring));   // two rings at most
    }

    [Fact]
    public void BreswelcSet_IsStrongerAndRarer_ThanTheStageBossSet()
    {
        var stage = Loot(SiltMatron);
        var boss = Loot(OldBreswelc);
        foreach (var b in boss)
        {
            var match = stage.Where(s => s.SlotType == b.SlotType && s.WeaponType == b.WeaponType && s.AllowedClasses.SequenceEqual(b.AllowedClasses)).MaxBy(Power)!;
            Assert.True(Power(b) > Power(match) * 1.3, $"{b.Id} vs {match.Id}");
        }
        float stageChance = MonsterService.GetMonsterById(SiltMatron)!.UniqueLootTable.Min(e => e.DropChance);
        float bossChance = MonsterService.GetMonsterById(OldBreswelc)!.UniqueLootTable.Max(e => e.DropChance);
        Assert.True(stageChance > bossChance);
    }

    [Fact]
    public void TheStageBoss_HasItsOwnRoom_InTheMiddleOfTheGrotto()
    {
        var room = RoomService.GetRoomById(77);
        Assert.True(room.IsBossRoom);
        Assert.Equal(1, room.DungeonPack[SiltMatron]);
    }

    /// <summary>Everything NPCs sell without a level requirement (NPC stock and the equipment shop) is
    /// middle tier (v0.3 revamp: the Novice pieces) - the level 10-50 Common tiers (v0.3, 2026-11-29) are priced by level - and every
    /// selectable class can buy something for each slot.</summary>
    [Fact]
    public void NpcShops_SellOnlyTheMiddleTier_AndCoverEveryClassAndSlot()
    {
        using var shopsDoc = JsonDocument.Parse(File.ReadAllText("Data/common/shops.json"));
        var sold = NpcService.AllNpcs.SelectMany(n => n.ItemNames)
            .Concat(shopsDoc.RootElement.EnumerateArray().SelectMany(s => s.GetProperty("itemIds").EnumerateArray().Select(x => x.GetString()!)))
            .Select(id => ItemFactory.CreateItem(id) as EquipmentItem).OfType<EquipmentItem>()
            .Where(e => e.ToolType is null).DistinctBy(e => e.Id).ToList();

        // a level-0 piece costs its share of a full loadout (a ring a tenth of an amulet's worth)
        Assert.All(sold.Where(e => e.RequiredLevel == 0), e => Assert.InRange(e.BuyPrice, 1, 600));
        foreach (var cls in SelectableClasses)
            foreach (var slot in Slots)
                Assert.True(sold.Any(i => i.SlotType == slot && i.AllowedClasses.Contains(cls)), $"NPCs sell {cls} nothing for slot {slot}");
    }
}
