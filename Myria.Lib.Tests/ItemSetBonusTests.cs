using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Regestries;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Gear set effects (v0.3): two pieces of a set give the first skill bonus, the third piece adds
/// more; one piece gives nothing, and two sets count separately. Skills with effects get stronger
/// (or longer) effects, not more damage; damage only where a class has no effect skill left.
/// </summary>
[Collection("GameData")]
public class ItemSetBonusTests
{
    public ItemSetBonusTests(GameDataFixture _) { }

    private static EquipmentItem Piece(string id) => (EquipmentItem)ItemFactory.CreateItem(id)!;

    private static Myria.Lib.Core.Entities.Characters.Character Fighter()
    {
        var c = TestHelpers.CreateCharacter("Setter", 15);
        c.Class = "Fighter";
        return c;
    }

    private static Myria.Lib.Core.Entities.Skills.Skill Effective(Myria.Lib.Core.Entities.Characters.Character c, string id) =>
        SkillLevelingService.ResolveEffectiveSkill(c, SkillFactory.GetSkill(id)!);

    [Fact]
    public void OnePiece_GivesNothing()
    {
        var c = Fighter();
        int mana = Effective(c, "heavy_blow").ManaCost;
        c.WeaponSlot = Piece("siltshell_cleaver");
        var blow = Effective(c, "heavy_blow");
        Assert.Equal(0f, blow.EffectPowerBonus);
        Assert.Equal(mana, blow.ManaCost);
    }

    [Fact]
    public void TwoPieces_GiveTheFirstBonus_TheThirdAddsMore()
    {
        var c = Fighter();
        var raw = SkillFactory.GetSkill("heavy_blow")!;
        float baseScaling = Effective(c, "heavy_blow").ScalingFactor;
        int baseMana = Effective(c, "heavy_blow").ManaCost;

        c.WeaponSlot = Piece("siltshell_cleaver");
        c.ArmorSlot = Piece("siltshell_plate");
        // Heavy Blow has an effect (Battered Guard): the set strengthens that, not the damage.
        Assert.Equal(baseScaling, Effective(c, "heavy_blow").ScalingFactor, 3);
        Assert.Equal(0.2f, Effective(c, "heavy_blow").EffectPowerBonus, 3);
        Assert.Equal(baseMana, Effective(c, "heavy_blow").ManaCost);
        Assert.Equal(0, Effective(c, "slam").EffectDurationBonus);

        c.AccessorySlot = Piece("siltshell_band");
        Assert.Equal(baseMana + (int)Math.Round(raw.ManaCost * -0.20), Effective(c, "heavy_blow").ManaCost);
        Assert.Equal(1, Effective(c, "slam").EffectDurationBonus);   // a stun has no strength: one turn longer
    }

    [Fact]
    public void MixedSets_CountSeparately()
    {
        var c = Fighter();
        c.WeaponSlot = Piece("breswelc_greatblade");
        c.ArmorSlot = Piece("siltshell_plate");
        c.AccessorySlot = Piece("breswelc_scale_charm");

        Assert.True(Effective(c, "war_cry").EffectPowerBonus > 0f);     // Breswelc 2 pieces
        Assert.Equal(0f, Effective(c, "heavy_blow").EffectPowerBonus);  // Siltshell only 1, Breswelc's 3rd tier not reached
    }

    [Fact]
    public void EffectPower_StrengthensTheEffect_NotTheDamage()
    {
        var c = Fighter();
        var plain = Effective(c, "heavy_blow");
        int stat = Myria.Lib.Core.Systems.CombatSystem.SkillEffectStat(c, plain);
        float before = EffectFactory.CreateEffect("fighter_def_debuff", plain, stat)!.Magnitude;

        c.WeaponSlot = Piece("siltshell_cleaver");
        c.ArmorSlot = Piece("siltshell_plate");
        var boosted = Effective(c, "heavy_blow");

        Assert.Equal(plain.ScalingFactor, boosted.ScalingFactor, 3);
        Assert.Equal(before * 1.2f, EffectFactory.CreateEffect("fighter_def_debuff", boosted, stat)!.Magnitude, 2);
    }

    [Fact]
    public void EffectDuration_AddsTurnsToTheEffect()
    {
        var c = Fighter();
        int turns = EffectFactory.CreateEffect("stun_short", Effective(c, "slam"), 10)!.TurnsRemaining;
        c.WeaponSlot = Piece("siltshell_cleaver");
        c.ArmorSlot = Piece("siltshell_plate");
        c.AccessorySlot = Piece("siltshell_band");
        Assert.Equal(turns + 1, EffectFactory.CreateEffect("stun_short", Effective(c, "slam"), 10)!.TurnsRemaining);
    }

    /// <summary>User decision: only the Crypt set touches the Druid's Verdant Vigor - two pieces make
    /// the HP/MP buff stronger, the third makes it last longer.</summary>
    [Fact]
    public void CryptSet_StrengthensAndLengthensVerdantVigor_OnlyIt()
    {
        foreach (var set in ItemSetRegistry.All.Where(s => s.Id != "gravewarden"))
            Assert.DoesNotContain(set.Tiers.SelectMany(t => t.Bonuses), b => b.SkillId == "verdant_vigor");

        var druid = TestHelpers.CreateCharacter("Grove", 50);
        druid.Class = "Druid";
        var raw = SkillFactory.GetSkill("verdant_vigor")!.LastingBuff!;
        var basis = Effective(druid, "verdant_vigor").LastingBuff!;
        var pieces = ItemSetRegistry.All.Single(s => s.Id == "gravewarden").Items
            .Select(Piece).Where(p => p.FitsClass(druid)).ToList();

        druid.WeaponSlot = pieces.Single(p => p.SlotType == Myria.Lib.Core.Systems.Enums.EquipmentType.Weapon);
        druid.ArmorSlot = pieces.Single(p => p.SlotType == Myria.Lib.Core.Systems.Enums.EquipmentType.Armor);
        var two = Effective(druid, "verdant_vigor").LastingBuff!;
        Assert.True(two.HpPercent > basis.HpPercent && two.MpPercent > basis.MpPercent);
        Assert.Equal(raw.DurationMinutes, two.DurationMinutes);

        druid.AccessorySlot = pieces.Single(p => p.SlotType == Myria.Lib.Core.Systems.Enums.EquipmentType.Accessory);
        Assert.True(Effective(druid, "verdant_vigor").LastingBuff!.DurationMinutes > raw.DurationMinutes);
        Assert.Equal(60, raw.DurationMinutes);   // the template itself is untouched
    }

    /// <summary>The rule: a bonus on a skill with effects is an effect bonus; damage (Power) only on
    /// skills without effects, and only when the class has no effect skill left in that set.
    /// Healing skills keep Power (their healing).</summary>
    [Fact]
    public void Damage_OnlyWhereTheClassHasNoEffectSkillLeft()
    {
        foreach (var set in ItemSetRegistry.All)
        {
            var bonuses = set.Tiers.SelectMany(t => t.Bonuses).ToList();
            foreach (var b in bonuses.Where(b => b.Power != 0f || b.EffectPower != 0f || b.EffectDuration != 0))
            {
                var skill = SkillFactory.GetSkill(b.SkillId)!;
                bool hasEffects = skill.Effects.Count > 0 || skill.LastingBuff != null;
                if (b.Power == 0f) { Assert.True(hasEffects, $"{set.Id}: {b.SkillId} has no effect to boost"); continue; }

                Assert.False(hasEffects, $"{set.Id}: {b.SkillId} has effects but gets damage");
                if (skill.IsHealing) continue;
                var targeted = bonuses.Select(x => x.SkillId).ToHashSet();
                var unused = SkillFactory.All.Where(s => s.Class == skill.Class && s.Effects.Count > 0 && s.LastingBuff == null && !targeted.Contains(s.Id));
                Assert.Empty(unused);
            }
        }
    }

    /// <summary>Every set covers every selectable class at both tiers with skills that exist.</summary>
    [Fact]
    public void EverySet_BoostsEveryClass_AtBothTiers()
    {
        string[] classes = { "Knight", "Barbarian", "Fighter", "SoulsKnight", "Rogue", "Archer", "Hunter", "Cleric", "ArcanMage", "ElementalMage", "Druid" };
        Assert.Equal(8, ItemSetRegistry.All.Count);   // a stage-boss and an end-boss set per dungeon
        foreach (var set in ItemSetRegistry.All)
        {
            Assert.InRange(set.Items.Count, 8, 9);       // the Aerie and Crypt have a physical and a caster accessory
            Assert.All(set.Items, id => Assert.Same(set, ItemSetRegistry.SetOf(id)));
            foreach (var tier in set.Tiers)
                foreach (var cls in classes)
                    Assert.Contains(tier.Bonuses, b => SkillFactory.GetSkill(b.SkillId)?.Class == cls);
        }
    }
}
