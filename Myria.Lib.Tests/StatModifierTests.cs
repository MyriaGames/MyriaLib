using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Manager;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 class rework: every calculated stat is (value from base stats + flat) × (1 + percent), and the
/// class, gear and buffs can each add flat and percent bonuses to any of them.
/// </summary>
public class StatModifierTests
{
    private const string TestClass = "StatModTestClass";

    /// <summary>Runs <paramref name="test"/> with an extra class profile registered next to the real ones.</summary>
    private static void WithClass(ClassProfile profile, Action test)
    {
        var snapshot = ClassProfile.All.Values.ToList();
        try
        {
            ClassProfile.Load(snapshot.Where(p => p.Class != profile.Class).Append(profile).ToList());
            test();
        }
        finally
        {
            ClassProfile.Load(snapshot);
        }
    }

    private static Character Make(int classLevel = 0)
    {
        var c = Bare();
        c.Class = TestClass;
        if (classLevel > 0)
            c.ClassXp[TestClass] = ClassXpService.XpCostBase * classLevel * (classLevel + 1) / 2;
        return c;
    }

    /// <summary>A character whose class has no profile, so no class modifiers (the default Fighter has some).</summary>
    private static Character Bare()
    {
        var c = TestHelpers.CreateCharacter();
        c.Class = "StatModBareClass";
        return c;
    }

    private static EquipmentItem Gear(string slot, EquipmentBonuses bonuses) => new()
    {
        Id = "statmod_" + slot, Name = slot, SlotType = slot, BaseStats = bonuses, Bonuses = bonuses,
    };

    [Fact]
    public void StatModifier_AppliesFlatThenPercent()
    {
        var m = new StatModifier(10, 0.5f);
        Assert.Equal(45f, m.Apply(20));          // (20 + 10) × 1.5
        Assert.Equal(0f, new StatModifier(-50, 0).Apply(20));   // never below zero
    }

    [Fact]
    public void ClassPercent_RaisesDefence()
    {
        WithClass(new ClassProfile
        {
            Class = TestClass,
            Modifiers = { ["DEF"] = new ClassStatModifier { Percent = 0.5f } },
        }, () =>
        {
            var c = Make();
            int plain = c.TotalEND * CombatEntity.StatToCombatValue;
            Assert.Equal((int)(plain * 1.5f), c.TotalPhysicalDefense);
            Assert.Equal(c.TotalSPR * CombatEntity.StatToCombatValue, c.TotalMagicDefense);   // other stats untouched
        });
    }

    [Fact]
    public void ClassFlatPerLevel_GrowsWithClassLevel()
    {
        WithClass(new ClassProfile
        {
            Class = TestClass,
            Modifiers = { ["MATK"] = new ClassStatModifier { FlatPerLevel = 4 } },
        }, () =>
        {
            var c0 = Make();
            var c3 = Make(classLevel: 3);
            int levels = ClassManager.GetClassLevel(c3, TestClass) - ClassManager.GetClassLevel(c0, TestClass);
            Assert.True(levels > 0);
            Assert.Equal(c0.TotalMagicAttack + 4 * levels, c3.TotalMagicAttack);
        });
    }

    [Fact]
    public void GearPercentAndFlat_StackWithClass()
    {
        WithClass(new ClassProfile
        {
            Class = TestClass,
            Modifiers = { ["ATK"] = new ClassStatModifier { Percent = 0.2f } },
        }, () =>
        {
            var c = Make();
            float plain = c.TotalSTR * CombatEntity.StatToCombatValue;
            c.WeaponSlot = Gear(EquipmentType.Weapon, new EquipmentBonuses
            {
                ATK = 10, Percent = new() { ["ATK"] = 10f },
            });
            Assert.Equal((int)((plain + 10) * 1.3f), c.TotalPhysicalAttack);
        });
    }

    [Fact]
    public void PercentBuff_RaisesStat_AndDebuffLowersIt()
    {
        var c = Bare();
        int plain = c.TotalPhysicalDefense;
        c.ActiveEffects.Add(new ActiveEffect { Type = EffectType.StatBuff, StatName = "DEF%", Magnitude = 1f, TurnsRemaining = 3 });
        Assert.Equal(plain * 2, c.TotalPhysicalDefense);
        c.ActiveEffects.Add(new ActiveEffect { Type = EffectType.StatBuff, StatName = "DEF%", Magnitude = -1.5f, TurnsRemaining = 3 });
        Assert.Equal(plain / 2, c.TotalPhysicalDefense);
    }

    [Fact]
    public void HpPercent_StacksWithFlatGearHp()
    {
        var c = Bare();
        int plain = c.MaxHealth;
        c.ArmorSlot = Gear(EquipmentType.Armor, new EquipmentBonuses { Percent = new() { ["HP"] = 50f } });
        Assert.Equal((int)Math.Round(plain * 1.5), c.MaxHealth);
    }

    [Fact]
    public void Crit_ChanceAndDamage_TakeBonuses_AndChanceIsCapped()
    {
        var c = Bare();
        float baseChance = Math.Min(0.30f, 0.10f + c.TotalDEX / 500f);
        Assert.Equal(baseChance, CombatSystem.CritChance(c), 4);
        Assert.Equal(CombatSystem.CritMultiplier, CombatSystem.CritDamageMultiplier(c), 4);

        c.WeaponSlot = Gear(EquipmentType.Weapon, new EquipmentBonuses { Crit = 10f, CritDamage = 50f });
        Assert.Equal(baseChance + 0.1f, CombatSystem.CritChance(c), 4);
        Assert.Equal(CombatSystem.CritMultiplier + 0.5f, CombatSystem.CritDamageMultiplier(c), 4);

        c.OffHandSlot = Gear(EquipmentType.OffHand, new EquipmentBonuses { Crit = 500f });
        Assert.Equal(CombatEntity.MaxChance, c.CritChance, 4);
    }

    [Fact]
    public void Block_ComesOnlyFromBonuses()
    {
        var c = Bare();
        // Gear END used to grant block chance; it no longer does.
        c.ArmorSlot = Gear(EquipmentType.Armor, new EquipmentBonuses { END = 100 });
        Assert.Equal(0f, c.BlockChance);
        c.OffHandSlot = Gear(EquipmentType.OffHand, new EquipmentBonuses { Block = 20f });
        Assert.Equal(0.2f, c.BlockChance, 4);
    }

    [Fact]
    public void HealPower_ScalesSkillHeals()
    {
        var c = Bare();
        var heal = new Skill { Id = "t_heal", Name = "Heal", IsHealing = true, Heal = 100, StatToScaleFrom = "SPR" };
        int plain = CombatSystem.SkillHeal(c, heal);
        c.AccessorySlot = Gear(EquipmentType.Accessory, new EquipmentBonuses { HealPower = 50f });
        Assert.Equal(1.5f, c.HealPowerMultiplier, 4);
        Assert.InRange(CombatSystem.SkillHeal(c, heal), (int)(plain * 1.5f) - 1, (int)(plain * 1.5f) + 1);
    }

    [Fact]
    public void LifeSteal_And_BackAttack_StartAtZero()
    {
        var c = Bare();
        Assert.Equal(0f, c.LifeStealFraction);
        Assert.Equal(0f, c.BackAttackDamage);
        Assert.Equal(0f, c.BackAttackCrit);
        c.WeaponSlot = Gear(EquipmentType.Weapon, new EquipmentBonuses { LifeSteal = 10f });
        Assert.Equal(0.1f, c.LifeStealFraction, 4);
    }

    [Fact]
    public void GearPercent_ScalesWithUpgrades()
    {
        var b = new EquipmentBonuses { Percent = new() { ["DEF"] = 10f } };
        var scaled = b.Scale(2f);
        Assert.Equal(0.2f, scaled.PercentFor("def"), 4);
        Assert.Equal(0.1f, b.PercentFor("DEF"), 4);   // the original is not changed
    }
}
