using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Regestries;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Dungeon gear (v0.3, user decision 2026-11-28): every dungeon drops a full set with a required
/// level (Grotto 10, Barrow 25, Aerie 35, Crypt 45), and each dungeon's gear at +0 beats the previous
/// dungeon's at +10. Gear worn below its level stays on but gives nothing.
/// </summary>
[Collection("GameData")]
public class DungeonGearTests
{
    public DungeonGearTests(GameDataFixture _) { }

    private static readonly string[] SelectableClasses =
        { "Knight", "Barbarian", "Fighter", "SoulsKnight", "Rogue", "Archer", "Hunter", "Cleric", "ArcanMage", "ElementalMage", "Druid" };

    private static readonly string[] Casters = { "Cleric", "ArcanMage", "ElementalMage", "Druid", "RunicMage" };

    private static readonly string[] Slots =
        { Myria.Lib.Core.Systems.Enums.EquipmentType.Weapon, Myria.Lib.Core.Systems.Enums.EquipmentType.Armor, Myria.Lib.Core.Systems.Enums.EquipmentType.Accessory };

    /// <summary>Dungeon sets in order, with the level they need.</summary>
    private static readonly (string Set, int Level)[] Chain =
        { ("siltshell", 10), ("breswelc", 10), ("rootwarden", 25), ("emberscale", 35), ("gravewarden", 45) };

    private static List<EquipmentItem> Pieces(string setId) =>
        ItemSetRegistry.All.Single(s => s.Id == setId).Items
            .Select(id => (EquipmentItem)ItemFactory.CreateItem(id)!).ToList();

    private static EquipmentItem PieceFor(string setId, string cls, string slot) =>
        Pieces(setId).Single(p => p.SlotType == slot && p.AllowedClasses.Contains(cls));

    /// <summary>What the piece gives its wearer: their attack (physical or magic), defenses and half the HP.</summary>
    private static float Power(EquipmentBonuses b, string cls) =>
        (Casters.Contains(cls) ? b.MATK : b.ATK) + b.DEF + b.MDEF + b.HP / 2f;

    [Fact]
    public void EveryDungeonSet_HasItsRequiredLevel()
    {
        foreach (var (set, level) in Chain)
            Assert.All(Pieces(set), p => Assert.Equal(level, p.RequiredLevel));
    }

    [Fact]
    public void EveryDungeonSet_GivesEveryClass_AWeaponArmourAndAccessory()
    {
        foreach (var (set, _) in Chain)
            foreach (var cls in SelectableClasses)
                foreach (var slot in Slots)
                    Assert.True(Pieces(set).Count(p => p.SlotType == slot && p.AllowedClasses.Contains(cls)) == 1,
                        $"{set}: {cls} needs exactly one {slot}");
    }

    [Fact]
    public void EachDungeon_AtPlusZero_BeatsThePreviousDungeon_AtPlusTen()
    {
        float plusTen = EquipmentItem.UpgradeMultiplier(10);
        for (int i = 2; i < Chain.Length; i++)   // Breswelc -> Barrow -> Aerie -> Crypt
            foreach (var cls in SelectableClasses)
                foreach (var slot in Slots)
                {
                    var now = PieceFor(Chain[i].Set, cls, slot);
                    var before = PieceFor(Chain[i - 1].Set, cls, slot);
                    Assert.True(Power(now.BaseStats, cls) > Power(before.BaseStats, cls) * plusTen,
                        $"{now.Id} +0 ({Power(now.BaseStats, cls)}) vs {before.Id} +10 ({Power(before.BaseStats, cls) * plusTen}) for {cls}");
                }
    }

    [Fact]
    public void CannotEquip_BelowTheRequiredLevel()
    {
        var ch = TestHelpers.CreateCharacter("Eager", 24);
        ch.Class = "Knight";
        var mail = (EquipmentItem)ItemFactory.CreateItem("wardens_thornmail")!;
        ch.Inventory.AddItem(mail, ch);

        Assert.True(mail.FitsClass(ch));
        Assert.False(mail.IsUsableBy(ch));
        Assert.False(ch.Inventory.SwapEquipment(mail, ch, out var reason));
        Assert.Contains("25", reason);

        ch.Level = 25;
        Assert.True(ch.Inventory.SwapEquipment(mail, ch, out _));
        Assert.Same(mail, ch.ArmorSlot);
    }

    [Fact]
    public void GearBelowItsLevel_StaysOn_ButGivesNothing()
    {
        var ch = TestHelpers.CreateCharacter("Boosted", 30);
        ch.Class = "Knight";
        int bareDef = ch.TotalPhysicalDefense, bareHp = ch.MaxHealth;
        ch.ArmorSlot = (EquipmentItem)ItemFactory.CreateItem("crimson_scale_mail")!;   // level 35

        Assert.Equal(bareDef, ch.TotalPhysicalDefense);
        Assert.Equal(bareHp, ch.MaxHealth);

        ch.Level = 35;
        Assert.True(ch.TotalPhysicalDefense > bareDef);
        Assert.True(ch.MaxHealth > bareHp);
    }

    [Fact]
    public void SetPieces_BelowTheirLevel_DontCountForTheSet()
    {
        var ch = TestHelpers.CreateCharacter("Collector", 30);
        ch.Class = "Knight";
        var set = ItemSetRegistry.All.Single(s => s.Id == "emberscale");
        ch.WeaponSlot = (EquipmentItem)ItemFactory.CreateItem("embermaw_greatblade")!;
        ch.ArmorSlot = (EquipmentItem)ItemFactory.CreateItem("crimson_scale_mail")!;

        Assert.Equal(0, ItemSetRegistry.EquippedPieces(ch, set));
        ch.Level = 35;
        Assert.Equal(2, ItemSetRegistry.EquippedPieces(ch, set));
    }

    [Fact]
    public void OtherGear_HasNoLevelRequirement()
    {
        var setItems = Chain.SelectMany(c => ItemSetRegistry.All.Single(s => s.Id == c.Set).Items).ToHashSet();
        foreach (var id in new[] { "iron_sword", "chain_armor", "tempered_blade", "mithril_plate" })
            Assert.Equal(0, ((EquipmentItem)ItemFactory.CreateItem(id)!).RequiredLevel);
        Assert.DoesNotContain("iron_sword", setItems);
    }
}
