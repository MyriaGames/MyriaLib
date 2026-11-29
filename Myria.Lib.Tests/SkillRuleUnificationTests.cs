using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 (user decision 2026-11-27): solo fights use the same skill damage rule as group and PvP
/// fights, and lifesteal / mana siphon heal the caster once per skill, not once per enemy hit.
/// </summary>
[Collection("GameData")]
public class SkillRuleUnificationTests
{
    public SkillRuleUnificationTests(GameDataFixture _) { }

    private static Monster Dummy()
    {
        var m = new Monster(1, "Dummy", new Stats { BaseHealth = 1_000_000 }, "", exp: 0);
        m.ResetHealth();
        return m;
    }

    private static Skill Drain(string target, string effectId) => new()
    {
        Id = "drain_test", Name = "Drain", Description = "", ManaCost = 0,
        Type = SkillType.Magical, Target = target, Damage = 20f, StatToScaleFrom = "MATK",
        Effects = { new SkillEffectEntry { EffectId = effectId } },
    };

    [Fact]
    public void SoloSkill_DealsSkillDamage_ThroughTheAttackRolls()
    {
        var ch = TestHelpers.CreateCharacter(level: 10);
        var enemy = Dummy();
        var enc = new CombatEncounter(ch, enemy);
        var skill = new Skill { Id = "hit", Name = "Hit", Description = "", Type = SkillType.Physical,
            Target = SkillTarget.SingleEnemy, Damage = 30f, StatToScaleFrom = "ATK" };

        int expected = CombatSystem.SkillDamage(ch, skill, enemy);
        int before = enemy.CurrentHealth;
        Assert.True(enc.CharacterBeginCast(skill));

        // v0.3 revamp: skills roll like attacks - a hit (the dummy can't dodge or block) or a crit
        int dealt = before - enemy.CurrentHealth;
        bool crit = enc.Log.Any(e => e.Key == "pg.fight.log.skillCrit");
        Assert.Equal(crit ? (int)(CombatSystem.SkillDamageBeforeRolls(ch, skill, enemy) * CombatSystem.CritMultiplier) : expected, dealt);
    }

    [Fact]
    public void AreaLifesteal_HealsOnce_FromTheTotalDamage()
    {
        var ch = TestHelpers.CreateCharacter(level: 10);
        ch.Stats.BaseHealth = 1_000_000;
        ch.CurrentHealth = ch.MaxHealth / 2;   // monsters may act first; the heal is read from the log
        var monsters = new List<Monster> { Dummy(), Dummy(), Dummy() };
        var enc = new GroupCombatEncounter(new[] { ch }, monsters);
        var skill = Drain(SkillTarget.AllEnemies, "lifesteal_soul");

        Assert.True(enc.CharacterCastSkill(ch.Name, skill, 0));

        int total = monsters.Sum(m => m.MaxHealth - m.CurrentHealth);
        var effect = EffectFactory.CreateEffect("lifesteal_soul", skill)!;
        // Read the heal from the log: the monsters act after the cast and change the caster's HP.
        var entry = Assert.Single(enc.Log, e => e.Key == "pg.fight.effect.lifesteal");
        Assert.Equal(Math.Max(1, (int)(total * effect.Magnitude)), (int)entry.Args[1]);
        Assert.All(monsters, m => Assert.True(m.CurrentHealth < m.MaxHealth));   // all three were hit
    }

    /// <summary>v0.3 gear rework: SPR-scaled skills (heals, wards) also scale with MATK from gear, at
    /// <see cref="CombatEntity.SpiritGearShare"/> per point, so a healer's gear matters.</summary>
    [Fact]
    public void SprSkills_ScaleWithGearMatk()
    {
        var ch = TestHelpers.CreateCharacter(level: 10);
        var heal = new Skill { Id = "heal_test", Name = "Heal", Description = "", IsHealing = true,
            Target = SkillTarget.Self, Heal = 40f, StatToScaleFrom = "SPR" };
        int bare = CombatSystem.SkillHeal(ch, heal);
        Assert.Equal(ch.TotalSPR, ch.SpiritPower);

        var staff = (EquipmentItem)ItemFactory.CreateItem("oaken_staff")!;
        ch.WeaponSlot = staff;

        Assert.Equal(ch.TotalSPR + (int)(staff.Bonuses.MATK * CombatEntity.SpiritGearShare), ch.SpiritPower);
        Assert.True(CombatSystem.SkillHeal(ch, heal) > bare);
    }

    [Fact]
    public void AreaManaSiphon_RestoresOnce()
    {
        var ch = TestHelpers.CreateCharacter(level: 10);
        ch.CurrentMana = 0;
        var enc = new GroupCombatEncounter(new[] { ch }, new List<Monster> { Dummy(), Dummy() });

        Assert.True(enc.CharacterCastSkill(ch.Name, Drain(SkillTarget.AllEnemies, "mana_siphon_arcane"), 0));
        Assert.Single(enc.Log, e => e.Key == "pg.fight.effect.manasiphon");
    }
}
