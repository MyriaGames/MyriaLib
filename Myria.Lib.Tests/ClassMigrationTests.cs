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
/// v0.3 class rework (2026-12-05): Knight is renamed to Guardian on load; characters of the removed
/// Elemental, Arcane and Runic Mage choose a new class for free and keep their class XP.
/// </summary>
[Collection("GameData")]
public class ClassMigrationTests
{
    public ClassMigrationTests(GameDataFixture _) { }

    private static Character Make(string cls, string race = "Myralu")
    {
        var c = TestHelpers.CreateCharacter("Migrant", 20);
        c.Race = race;
        c.Class = cls;
        return c;
    }

    [Fact]
    public void TheRoster_IsTheThirteenClassesOfTheRework()
    {
        Assert.Equal(CharacterClass.AllBuiltIn.OrderBy(c => c), ClassProfile.All.Keys.OrderBy(c => c));
        foreach (var removed in CharacterClass.Removed.Concat(CharacterClass.Renamed.Keys))
            Assert.False(ClassProfile.All.ContainsKey(removed), removed);
    }

    [Fact]
    public void AKnight_BecomesAGuardian_WithItsClassXpAndSkills()
    {
        var c = Make(CharacterClass.Knight);
        c.ClassXp[CharacterClass.Knight] = 12_345;
        c.ClassXp[CharacterClass.Fighter] = 100;

        Assert.True(RaceMigration.Apply(c));

        Assert.Equal(CharacterClass.Guardian, c.Class);
        Assert.Equal(12_345, ClassManager.GetClassXp(c, CharacterClass.Guardian));
        Assert.False(c.ClassXp.ContainsKey(CharacterClass.Knight));
        Assert.Equal(100, ClassManager.GetClassXp(c, CharacterClass.Fighter));
        Assert.NotEmpty(c.Skills);
        Assert.All(c.Skills, s => Assert.Equal(CharacterClass.Guardian, s.Class));
        Assert.False(ClassMigration.Apply(c));   // once only
    }

    [Fact]
    public void AKnightSave_LoadsAsAGuardian()
    {
        var c = Make(CharacterClass.Knight);
        c.ClassXp[CharacterClass.Knight] = 5_000;
        var loaded = CharacterService.DeserializeCharacter(CharacterService.SerializeCharacter(c))!;
        Assert.Equal(CharacterClass.Guardian, loaded.Class);
        Assert.Equal(5_000, ClassManager.GetClassXp(loaded, CharacterClass.Guardian));
    }

    [Fact]
    public void ARemovedMage_ChoosesANewClass_ForFree_AndKeepsItsClassXp()
    {
        var c = Make(CharacterClass.ArcanMage);
        c.ClassXp[CharacterClass.ArcanMage] = 30_000;
        c.LastClassChanged = DateTime.UtcNow;   // a recent change doesn't block the free choice

        Assert.True(ClassMigration.NeedsNewClass(c));
        Assert.False(ClassMigration.TryChooseNewClass(c, "NotAClass"));
        Assert.True(ClassMigration.TryChooseNewClass(c, CharacterClass.FireMage));

        Assert.Equal(CharacterClass.FireMage, c.Class);
        Assert.Equal(30_000, ClassManager.GetClassXp(c, CharacterClass.FireMage));
        Assert.False(c.ClassXp.ContainsKey(CharacterClass.ArcanMage));
        Assert.True(ClassManager.CanChangeClass(c));        // the next normal change isn't delayed
        Assert.False(ClassMigration.NeedsNewClass(c));
        Assert.False(ClassMigration.TryChooseNewClass(c, CharacterClass.IceMage));   // only once
    }

    [Fact]
    public void TheFreeChoice_StillFollowsTheRace()
    {
        var amato = Make(CharacterClass.ElementalMage, CharacterRace.Amato);
        Assert.False(ClassMigration.TryChooseNewClass(amato, CharacterClass.IceMage));
        Assert.False(ClassMigration.TryChooseNewClass(amato, CharacterClass.SoulsKnight));
        Assert.True(ClassMigration.TryChooseNewClass(amato, CharacterClass.Guardian));
    }

    [Fact]
    public void AnExistingClass_DoesntNeedANewOne()
    {
        var c = Make(CharacterClass.Rogue);
        Assert.False(ClassMigration.NeedsNewClass(c));
        Assert.False(ClassMigration.TryChooseNewClass(c, CharacterClass.Archer));
        Assert.Equal(CharacterClass.Rogue, c.Class);
    }

    [Fact]
    public void EveryWeapon_ListsExactlyTheClassesWhoseRulesAllowIt()
    {
        foreach (var id in ItemFactory.AllItemIds())
        {
            if (ItemFactory.CreateItem(id) is not EquipmentItem e || e.WeaponType is null) continue;
            var byRules = ClassProfile.All.Values.Where(p =>
                    e.SlotType == EquipmentType.Weapon
                        ? p.AllowsMainHand(e.WeaponType) || (!e.TwoHanded && p.AllowsOffHand(e.WeaponType))
                        : p.AllowsOffHand(e.WeaponType))
                .Select(p => p.Class).OrderBy(c => c);
            Assert.True(byRules.SequenceEqual(e.AllowedClasses.OrderBy(c => c)), $"{id}: {string.Join(",", e.AllowedClasses)} vs rules {string.Join(",", byRules)}");
        }
    }

    [Fact]
    public void EveryClass_HasAWeaponForEachOfItsKinds()
    {
        var weapons = ItemFactory.AllItemIds().Select(id => ItemFactory.CreateItem(id)).OfType<EquipmentItem>()
            .Where(e => e.WeaponType != null).ToList();
        foreach (var p in ClassProfile.All.Values)
        {
            foreach (var kind in p.MainHand)
                Assert.Contains(weapons, w => w.WeaponType == kind && w.SlotType == EquipmentType.Weapon);
            foreach (var kind in p.OffHand)
                Assert.Contains(weapons, w => w.WeaponType == kind);
        }
    }
}
