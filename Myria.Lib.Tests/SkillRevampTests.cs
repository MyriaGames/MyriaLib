using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// The v0.3 skill revamp (user decisions 2026-11-29): one damage rule for attacks and skills
/// (raw x K / (K + DEF), K = the attack value), skills roll hit/block/crit like attacks, effects have
/// fixed values that grow with the skill's level (percentages don't), and aggro can be raised by
/// effects, upgrades and gear sets.
/// </summary>
[Collection("GameData")]
public class SkillRevampTests
{
    public SkillRevampTests(GameDataFixture _) { }

    private static Monster Dummy()
    {
        var m = new Monster(1, "Dummy", new Stats { BaseHealth = 1_000_000 }, "", exp: 0);
        m.ResetHealth();
        return m;
    }

    [Fact]
    public void NormalAttack_AddsHalfTheWeapon_OrOneBareHanded()
    {
        var c = TestHelpers.CreateCharacter(level: 10);
        var target = new TestCombatant { TotalPhysicalDefense = 0, TotalMagicDefense = 0 };
        float atk = c.TotalPhysicalAttack;
        Assert.Equal(atk + 1f, CombatSystem.NormalAttackDamage(c, target), 3);

        var sword = (Myria.Lib.Core.Entities.Items.EquipmentItem)ItemFactory.CreateItem("iron_sword")!;
        c.WeaponSlot = sword;
        float withSword = c.TotalPhysicalAttack;
        Assert.Equal(withSword + sword.Bonuses.ATK / 2f, CombatSystem.NormalAttackDamage(c, target), 3);
    }

    /// <summary>A skill with less Damage than half the weapon's attack hits softer than a normal attack.</summary>
    [Fact]
    public void TinySkillDamage_IsWeakerThanANormalAttack()
    {
        var c = TestHelpers.CreateCharacter(level: 10);
        c.WeaponSlot = (Myria.Lib.Core.Entities.Items.EquipmentItem)ItemFactory.CreateItem("iron_sword")!;
        var target = new TestCombatant { TotalPhysicalDefense = 50 };
        var weak = new Skill { Id = "weak", Damage = 1f, StatToScaleFrom = "ATK", Type = SkillType.Physical };
        var strong = new Skill { Id = "strong", Damage = 500f, StatToScaleFrom = "ATK", Type = SkillType.Physical };

        float normal = CombatSystem.NormalAttackDamage(c, target);
        Assert.True(CombatSystem.SkillDamageBeforeRolls(c, weak, target) < normal);
        Assert.True(CombatSystem.SkillDamageBeforeRolls(c, strong, target) > normal);
    }

    [Fact]
    public void Skills_CanMiss_LikeAttacks()
    {
        var c = TestHelpers.CreateCharacter(level: 10);   // no DEX, no gear: no aim
        var skill = new Skill { Id = "x", Damage = 100f, StatToScaleFrom = "ATK", Type = SkillType.Physical };
        var dodger = new TestCombatant { TotalEvasion = 1000 };
        Assert.Equal(0, CombatSystem.SkillStrike(c, skill, dodger, new Random(1)).Damage);
    }

    [Fact]
    public void Skills_CanCrit()
    {
        var c = TestHelpers.CreateCharacter(level: 10);
        var skill = new Skill { Id = "x", Damage = 100f, StatToScaleFrom = "ATK", Type = SkillType.Physical };
        var target = new TestCombatant { TotalEvasion = 0, BlockChance = 0f };
        var rng = new Random(7);
        var strikes = Enumerable.Range(0, 200).Select(_ => CombatSystem.SkillStrike(c, skill, target, rng)).ToList();
        Assert.Contains(strikes, s => s.IsCritical);
        Assert.Contains(strikes, s => !s.IsCritical);
    }

    /// <summary>Flat effects (poison, buffs) grow with the skill's level; percentages (lifesteal) don't.</summary>
    [Fact]
    public void FlatEffects_GrowWithSkillLevel_PercentagesDont()
    {
        var c = TestHelpers.CreateCharacter(level: 50);
        var skill = new Skill { Id = "fx", Damage = 10f, StatToScaleFrom = "ATK" };
        var progress = SkillLevelingService.GetOrCreate(c, skill.Id);
        progress.UsageCount = SkillLevelingService.LevelBreakpoints.First(b => b.Level == 20).Uses;
        SkillLevelingService.RecalculateLevelAndPoints(c, skill.Id);
        var effective = SkillLevelingService.ResolveEffectiveSkill(c, skill);

        float poison = EffectFactory.GetDefinition("poison_weak")!.Magnitude;
        float lifesteal = EffectFactory.GetDefinition("lifesteal_soul")!.Magnitude;
        Assert.Equal(poison * SkillLevelingService.LevelPower(20), EffectFactory.CreateEffect("poison_weak", effective)!.Magnitude, 2);
        Assert.Equal(lifesteal, EffectFactory.CreateEffect("lifesteal_soul", effective)!.Magnitude, 3);
    }

    [Fact]
    public void PowerUpgrades_ArePercentages_OnTopOfTheLevel()
    {
        var c = TestHelpers.CreateCharacter(level: 50);
        var skill = new Skill { Id = "pu", Damage = 100f, StatToScaleFrom = "ATK" };
        skill.UpgradeOptions.Add(new SkillUpgradeOption { Id = "pu_power", PowerPercent = 0.05f });
        var progress = SkillLevelingService.GetOrCreate(c, skill.Id);
        progress.UsageCount = SkillLevelingService.LevelBreakpoints.First(b => b.Level == 3).Uses;
        SkillLevelingService.RecalculateLevelAndPoints(c, skill.Id);
        Assert.True(SkillLevelingService.TrySpendPoint(c, skill, "pu_power", out _));
        Assert.True(SkillLevelingService.TrySpendPoint(c, skill, "pu_power", out _));

        Assert.Equal(100f * SkillLevelingService.LevelPower(3) * 1.10f, SkillLevelingService.ResolveEffectiveSkill(c, skill).Damage, 2);
    }

    [Fact]
    public void AggroUpgrades_RaiseTheSkillsAggro()
    {
        var c = TestHelpers.CreateCharacter(level: 50);
        var skill = new Skill { Id = "ag", Damage = 10f, StatToScaleFrom = "ATK", AggroModifier = 1f };
        skill.UpgradeOptions.Add(new SkillUpgradeOption { Id = "ag_taunt", AggroDelta = 2f });
        var progress = SkillLevelingService.GetOrCreate(c, skill.Id);
        progress.UsageCount = SkillLevelingService.LevelBreakpoints[0].Uses;
        SkillLevelingService.RecalculateLevelAndPoints(c, skill.Id);
        Assert.True(SkillLevelingService.TrySpendPoint(c, skill, "ag_taunt", out _));

        Assert.Equal(3f, SkillLevelingService.ResolveEffectiveSkill(c, skill).AggroModifier, 3);
        Assert.Equal(1f, skill.AggroModifier);   // template untouched
    }

    [Fact]
    public void AggroEffect_RaisesTheAggroAHostGenerates()
    {
        var ch = TestHelpers.CreateCharacter(level: 10);
        ch.Stats.BaseHealth = 1_000_000;
        ch.CurrentHealth = ch.MaxHealth;
        var enc = new GroupCombatEncounter(new[] { ch }, new List<Monster> { Dummy() });
        ch.ActiveEffects.Add(new ActiveEffect { DefinitionId = "taunt_minor", Name = "Taunting", Type = EffectType.Aggro, Magnitude = 0.5f, TurnsRemaining = 5 });
        float before = ch.AggroLevel;

        Assert.True(enc.CharacterAttack(ch.Name, 0));
        Assert.Equal(before + 1.5f, ch.AggroLevel, 3);   // a basic attack's 1 aggro, +50%
    }

    [Fact]
    public void Challenge_TauntsTheGuardian()
    {
        var challenge = SkillFactory.GetSkill("challenge")!;
        Assert.Contains(challenge.Effects, e => e.EffectId == "taunt_minor" && e.ApplyTo == EffectTarget.Caster);
        Assert.Equal(EffectType.Aggro, EffectFactory.GetDefinition("taunt_minor")!.Type);
    }

    /// <summary>The leveling curve keeps pace with the character (2026-11-29): a character needs ~4L kills per
    /// level (50 L^2 XP at ~12L XP a kill), a skill used in rotation gets ~0.7 uses a kill - from skill
    /// level 8 on, by every character level the skill has the uses for that level (below, it trails by
    /// at most two levels).</summary>
    [Fact]
    public void SkillLevels_KeepPaceWithTheCharacter()
    {
        var usesBy = new double[SkillLevelingService.MaxSkillLevel + 3];
        for (int level = 2; level < usesBy.Length; level++)
            usesBy[level] = usesBy[level - 1] + 0.7 * 4 * (level - 1);   // the kills of the level just finished
        for (int level = 2; level <= SkillLevelingService.MaxSkillLevel; level++)
        {
            int needed = SkillLevelingService.LevelBreakpoints.Single(b => b.Level == level).Uses;
            double have = level >= 8 ? usesBy[level] : usesBy[level + 2];
            Assert.True(needed <= have, $"skill level {level} needs {needed} uses, a skill has ~{have:0} by then");
        }
        Assert.Equal(Enumerable.Range(2, 49), SkillLevelingService.LevelBreakpoints.Select(b => b.Level));
    }

    /// <summary>A skill learnt late (v0.3, 2026-11-29: unlocked at 25/35/45) starts at its unlock level, climbs
    /// from there, and earns points only for the levels after its unlock.</summary>
    [Fact]
    public void ALateSkill_StartsAtItsUnlockLevel()
    {
        var c = TestHelpers.CreateCharacter(level: 40);
        c.Class = "Guardian";
        var judgement = SkillFactory.GetSkill("judgement")!;
        Assert.Equal(35, judgement.MinLevel);

        var fresh = SkillLevelingService.ResolveEffectiveSkill(c, judgement);
        Assert.Equal(judgement.Damage * SkillLevelingService.LevelPower(35), fresh.Damage, 1);

        var progress = SkillLevelingService.GetOrCreate(c, judgement.Id);
        Assert.Equal(35, progress.Level);
        Assert.Equal(0, progress.UnspentPoints);
        progress.UsageCount = SkillLevelingService.LevelBreakpoints.First(b => b.Level == 4).Uses;
        SkillLevelingService.RecalculateLevelAndPoints(c, judgement.Id);
        Assert.Equal(38, progress.Level);                                   // 3 levels of uses on top of 35
        Assert.Equal(3 * SkillLevelingService.PointsPerLevel, progress.UnspentPoints);

        progress.UsageCount = SkillLevelingService.LevelBreakpoints.First(b => b.Level == 20).Uses;
        SkillLevelingService.RecalculateLevelAndPoints(c, judgement.Id);
        Assert.Equal(40, progress.Level);                                   // never past the character
    }

    /// <summary>Every class has eight skills: the five from level 1 and three new ones at 25, 35 and 45.</summary>
    [Fact]
    public void EveryClass_LearnsThreeMoreSkills_At25_35_45()
    {
        foreach (var cls in Myria.Lib.Core.Systems.Enums.CharacterClass.AllBuiltIn)
        {
            // on this client: the Hunter's level 35 skill is a trap in Mono and an area attack here
            var late = SkillFactory.All.Where(s => s.Class == cls && s.MinLevel > 1 && SkillFactory.IsOnThisClient(s.Platform)).Select(s => s.MinLevel).OrderBy(l => l);
            Assert.Equal(new[] { 25, 35, 45 }, late);
        }
        var c = TestHelpers.CreateCharacter(level: 30);
        c.Class = "Cleric";
        SkillFactory.UpdateSkills(c);
        Assert.Contains(c.Skills, s => s.Id == "purify");
        Assert.DoesNotContain(c.Skills, s => s.Id == "condemn");   // level 35
    }

    /// <summary>Every damaging skill has Damage, every healing skill a Heal - nothing scales from a factor.</summary>
    [Fact]
    public void SkillData_UsesDamageAndHeal()
    {
        foreach (var s in SkillFactory.All)
        {
            if (s.IsHealing) Assert.True(s.Heal > 0f, $"{s.Id} heals nothing");
            else if (s.Target is SkillTarget.SingleEnemy or SkillTarget.AllEnemies) Assert.True(s.Damage >= 0f, s.Id);
        }
    }
}
