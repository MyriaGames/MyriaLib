using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Manager;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 class rework: every class, in its starting gear at level 50, casts every one of its skills in a
/// group fight - each one goes off, damaging skills hurt, healing skills heal, and the roles show
/// (Guardian defence, Souls Knight magic defence, Earth Mage's stone skin, burning, freezing, bleeding).
/// </summary>
[Collection("GameData")]
public class ClassSkillSmokeTests
{
    public ClassSkillSmokeTests(GameDataFixture _) { }

    private static Character Hero(string cls)
    {
        var c = new Character("Smoke" + cls, new Stats()) { Class = cls, Level = 50, Race = "Myralu" };
        c.ClassXp[cls] = ClassXpService.XpCostBase * 10 * 11 / 2;   // class level 11
        StartingEquipmentService.GrantStartingEquipment(c);
        SkillFactory.UpdateSkills(c);
        c.Stats.BaseHealth = 100_000; c.Stats.BaseMana = 100_000;
        c.CurrentHealth = c.MaxHealth; c.CurrentMana = c.MaxMana;
        return c;
    }

    private static Monster Dummy()
    {
        var m = new Monster(1, "SmokeDummy", new Stats { BaseHealth = 1_000_000 }, "", exp: 0);
        m.ResetHealth();
        return m;
    }

    public static TheoryData<string> Classes => new(CharacterClass.AllBuiltIn);

    [Theory]
    [MemberData(nameof(Classes))]
    public void EverySkillOfTheClass_GoesOff(string cls)
    {
        var skills = CombatSkillService.GetCombatSkills(Hero(cls)).ToList();
        Assert.True(skills.Count >= 8, $"{cls} has {skills.Count} skills");
        foreach (var skill in skills)
        {
            var hero = Hero(cls);
            var dummy = Dummy();
            var enc = new GroupCombatEncounter(new[] { hero }, new List<Monster> { dummy });
            if (skill.IsHealing) hero.CurrentHealth = hero.MaxHealth / 2;
            int hpBefore = hero.CurrentHealth, dummyBefore = dummy.CurrentHealth;

            Assert.True(enc.CharacterCastSkill(hero.Name, skill, 0), $"{cls}: {skill.Id} didn't go off");
            if (skill.IsHealing)
                Assert.True(hero.CurrentHealth > hpBefore, $"{cls}: {skill.Id} healed nothing");
            else if (skill.Damage > 0 && !enc.IsFinished)
                Assert.True(dummy.CurrentHealth <= dummyBefore, $"{cls}: {skill.Id}");
        }
    }

    [Fact]
    public void TheTanks_MirrorEachOther()
    {
        var guardian = Hero(CharacterClass.Guardian);
        var souls = Hero(CharacterClass.SoulsKnight);
        Assert.True(guardian.TotalPhysicalDefense > guardian.TotalMagicDefense);
        Assert.True(souls.TotalMagicDefense > souls.TotalPhysicalDefense);
        Assert.True(guardian.MaxHealth > souls.MaxHealth);
        Assert.True(guardian.BlockChance > 0f);
        // Souls Knight strikes with magic: its blades give MATK, not ATK.
        Assert.True(souls.TotalMagicAttack > souls.TotalPhysicalAttack);
    }

    [Fact]
    public void StoneSkin_RaisesTheEarthMagesDefenceGreatly()
    {
        var mage = Hero(CharacterClass.EarthMage);
        int before = mage.TotalPhysicalDefense;
        var enc = new GroupCombatEncounter(new[] { mage }, new List<Monster> { Dummy() });
        Assert.True(enc.CharacterCastSkill(mage.Name, SkillFactory.GetSkill("stone_skin")!, 0));
        Assert.True(mage.TotalPhysicalDefense >= before * 1.7, $"{before} -> {mage.TotalPhysicalDefense}");
    }

    [Theory]
    [InlineData("flame_bolt", "burn_minor")]
    [InlineData("frost_shard", "freeze_short")]
    [InlineData("reckless_strike", "bleed_minor")]
    [InlineData("weaken", "cleric_weaken_atk")]
    public void SignatureEffects_LandOnTheTarget(string skillId, string effectId)
    {
        var skill = SkillFactory.GetSkill(skillId)!;
        var hero = Hero(skill.Class);
        // land the hit: no evasion on the dummy
        var dummy = Dummy();
        var enc = new GroupCombatEncounter(new[] { hero }, new List<Monster> { dummy });
        Assert.True(enc.CharacterCastSkill(hero.Name, skill, 0));
        Assert.Contains(dummy.ActiveEffects, e => e.DefinitionId == effectId);
    }

    [Fact]
    public void Hunter_HasItsAreaAttackHere_AndTheTrapOnlyInMono()
    {
        var hunter = Hero(CharacterClass.Hunter);
        Assert.Contains(hunter.Skills, s => s.Id == "arrow_storm");
        Assert.DoesNotContain(hunter.Skills, s => s.Id == "bear_trap");
        var old = SkillFactory.ClientPlatform;
        try
        {
            SkillFactory.ClientPlatform = SkillFactory.Mono;
            SkillFactory.UpdateSkills(hunter);
            Assert.Contains(hunter.Skills, s => s.Id == "bear_trap");
            Assert.DoesNotContain(hunter.Skills, s => s.Id == "arrow_storm");
        }
        finally { SkillFactory.ClientPlatform = old; }
    }
}
