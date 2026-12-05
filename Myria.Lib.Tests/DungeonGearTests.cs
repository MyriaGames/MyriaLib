using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Regestries;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Dungeon gear (v0.3, user decisions 2026-11-28/29): every dungeon's stage boss and end boss each drop a
/// full set - stage sets (Rare) at 10/25/35/45, end sets (Epic) at the top of the band, 15/30/40/50. A
/// dungeon's stage set at +0 beats the previous dungeon's end set at +10; its end set beats its stage
/// set. Gear worn below its level stays on but gives nothing.
/// </summary>
[Collection("GameData")]
public class DungeonGearTests
{
    public DungeonGearTests(GameDataFixture _) { }

    private static readonly string[] SelectableClasses = Myria.Lib.Core.Systems.Enums.CharacterClass.AllBuiltIn.ToArray();

    private static readonly string[] Slots =
        { Myria.Lib.Core.Systems.Enums.EquipmentType.Weapon, Myria.Lib.Core.Systems.Enums.EquipmentType.Armor, Myria.Lib.Core.Systems.Enums.EquipmentType.Accessory };

    /// <summary>Dungeon sets in order, with the level they need.</summary>
    private static readonly (string Set, int Level)[] Chain =
        { ("siltshell", 10), ("breswelc", 15), ("thornguard", 25), ("rootwarden", 30),
          ("crimsonwing", 35), ("emberscale", 40), ("sepulcher", 45), ("gravewarden", 50) };

    private static List<EquipmentItem> Pieces(string setId) =>
        ItemSetRegistry.All.Single(s => s.Id == setId).Items
            .Select(id => (EquipmentItem)ItemFactory.CreateItem(id)!).ToList();

    private static EquipmentItem PieceFor(string setId, string cls, string slot, string? kind = null) =>
        Pieces(setId).Single(p => p.SlotType == slot && p.AllowedClasses.Contains(cls) && (kind is null || p.WeaponType == kind));

    /// <summary>The kinds to compare a slot by: each main-hand weapon kind of the class for the weapon slot
    /// (v0.3 class rework: a Guardian has a sword and a hammer in every set), one entry for other slots.</summary>
    private static IEnumerable<string?> KindsFor(string cls, string slot) =>
        slot == Myria.Lib.Core.Systems.Enums.EquipmentType.Weapon ? ClassProfile.All[cls].MainHand : new string?[] { null };

    /// <summary>What the piece gives its wearer: its attack (physical or magic, whichever it has more of),
    /// defenses and half the HP. (v0.3 class rework: healers fight physically but heal with MATK gear.)</summary>
    private static float Power(EquipmentBonuses b, string cls) =>
        Math.Max(b.ATK, b.MATK) + b.DEF + b.MDEF + b.HP / 2f;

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
                    foreach (var kind in KindsFor(cls, slot))
                        Assert.True(Pieces(set).Count(p => p.SlotType == slot && p.AllowedClasses.Contains(cls) && (kind is null || p.WeaponType == kind)) == 1,
                            $"{set}: {cls} needs exactly one {slot} {kind}");
    }

    [Fact]
    public void EachDungeon_AtPlusZero_BeatsThePreviousDungeon_AtPlusTen()
    {
        float plusTen = EquipmentItem.UpgradeMultiplier(10);
        for (int i = 2; i < Chain.Length; i += 2)   // stage sets vs the previous end set
            foreach (var cls in SelectableClasses)
                foreach (var slot in Slots)
                foreach (var kind in KindsFor(cls, slot))
                {
                    var now = PieceFor(Chain[i].Set, cls, slot, kind);
                    var before = PieceFor(Chain[i - 1].Set, cls, slot, kind);
                    Assert.True(Power(now.BaseStats, cls) > Power(before.BaseStats, cls) * plusTen,
                        $"{now.Id} +0 ({Power(now.BaseStats, cls)}) vs {before.Id} +10 ({Power(before.BaseStats, cls) * plusTen}) for {cls}");
                }
    }

    [Fact]
    public void EndSet_BeatsItsStageSet()
    {
        for (int i = 1; i < Chain.Length; i += 2)   // Breswelc > Siltshell, Rootwarden > Thornguard ...
            foreach (var cls in SelectableClasses)
                foreach (var slot in Slots)
                foreach (var kind in KindsFor(cls, slot))
                {
                    var end = PieceFor(Chain[i].Set, cls, slot, kind);
                    var stage = PieceFor(Chain[i - 1].Set, cls, slot, kind);
                    Assert.True(Power(end.BaseStats, cls) > Power(stage.BaseStats, cls) * 1.3f, $"{end.Id} vs {stage.Id} for {cls}");
                }
    }

    [Fact]
    public void StageSets_AreRare_EndSets_Epic()
    {
        for (int i = 0; i < Chain.Length; i++)
            Assert.All(Pieces(Chain[i].Set), p => Assert.Equal(i % 2 == 0 ? "Rare" : "Epic", p.Rarity.ToString()));
    }

    [Fact]
    public void CannotEquip_BelowTheRequiredLevel()
    {
        var ch = TestHelpers.CreateCharacter("Eager", 29);
        ch.Class = "Guardian";
        var mail = (EquipmentItem)ItemFactory.CreateItem("wardens_thornmail")!;
        ch.Inventory.AddItem(mail, ch);

        Assert.True(mail.FitsClass(ch));
        Assert.False(mail.IsUsableBy(ch));
        Assert.False(ch.Inventory.SwapEquipment(mail, ch, out var reason));
        Assert.Contains("30", reason);

        ch.Level = 30;
        Assert.True(ch.Inventory.SwapEquipment(mail, ch, out _));
        Assert.Same(mail, ch.ArmorSlot);
    }

    [Fact]
    public void GearBelowItsLevel_StaysOn_ButGivesNothing()
    {
        var ch = TestHelpers.CreateCharacter("Boosted", 30);
        ch.Class = "Guardian";
        int bareDef = ch.TotalPhysicalDefense, bareHp = ch.MaxHealth;
        ch.ArmorSlot = (EquipmentItem)ItemFactory.CreateItem("crimson_scale_mail")!;   // level 40

        Assert.Equal(bareDef, ch.TotalPhysicalDefense);
        Assert.Equal(bareHp, ch.MaxHealth);

        ch.Level = 40;
        Assert.True(ch.TotalPhysicalDefense > bareDef);
        Assert.True(ch.MaxHealth > bareHp);
    }

    [Fact]
    public void SetPieces_BelowTheirLevel_DontCountForTheSet()
    {
        var ch = TestHelpers.CreateCharacter("Collector", 30);
        ch.Class = "Guardian";
        var set = ItemSetRegistry.All.Single(s => s.Id == "emberscale");
        ch.WeaponSlot = (EquipmentItem)ItemFactory.CreateItem("embermaw_greatblade")!;
        ch.ArmorSlot = (EquipmentItem)ItemFactory.CreateItem("crimson_scale_mail")!;

        Assert.Equal(0, ItemSetRegistry.EquippedPieces(ch, set));
        ch.Level = 40;
        Assert.Equal(2, ItemSetRegistry.EquippedPieces(ch, set));
    }

    [Fact]
    public void OtherGear_HasNoLevelRequirement()
    {
        var setItems = Chain.SelectMany(c => ItemSetRegistry.All.Single(s => s.Id == c.Set).Items).ToHashSet();
        foreach (var id in new[] { "iron_sword", "chain_armor", "leather_vest", "linen_robe" })
            Assert.Equal(0, ((EquipmentItem)ItemFactory.CreateItem(id)!).RequiredLevel);
        Assert.DoesNotContain("iron_sword", setItems);
    }
}
