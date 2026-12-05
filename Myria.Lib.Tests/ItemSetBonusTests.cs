using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Regestries;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Gear set effects (v0.3 equipment revamp, user decisions 2026-11-29): a set is a full set of pieces
/// (weapon(s), five armor pieces, at most two rings, amulet) and boosts ONE skill per class - a
/// different one in each set: 2 pieces strengthen its effect (or its damage when it has none), 4 make it
/// 20% cheaper, 6 take a turn off its cooldown, 8 strengthen it again. Rare sets give +20%, Epic +25%.
/// </summary>
[Collection("GameData")]
public class ItemSetBonusTests
{
    public ItemSetBonusTests(GameDataFixture _) { }

    private static EquipmentItem Piece(string id) => (EquipmentItem)ItemFactory.CreateItem(id)!;

    private static Myria.Lib.Core.Entities.Characters.Character Hero(string cls)
    {
        var c = TestHelpers.CreateCharacter("Setter", 50);
        c.Class = cls;
        return c;
    }

    private static Myria.Lib.Core.Entities.Skills.Skill Effective(Myria.Lib.Core.Entities.Characters.Character c, string id) =>
        SkillLevelingService.ResolveEffectiveSkill(c, SkillFactory.GetSkill(id)!);

    /// <summary>The pieces of <paramref name="setId"/> a character of its class can wear together: one
    /// main-hand weapon (v0.3 class rework: a set has a weapon per kind, e.g. the Druid's slingshot and
    /// spear) and every other piece that fits.</summary>
    private static List<EquipmentItem> Wearable(Myria.Lib.Core.Entities.Characters.Character c, string setId)
    {
        var fits = ItemSetRegistry.All.Single(s => s.Id == setId).Items.Select(Piece).Where(p => p.FitsClass(c)).ToList();
        var extraMainHands = fits.Where(p => p.SlotType == EquipmentType.Weapon && c.EquipSlotsFor(p)[0] == EquipmentType.Weapon).Skip(1);
        return fits.Except(extraMainHands).ToList();
    }

    private static void Wear(Myria.Lib.Core.Entities.Characters.Character c, IEnumerable<EquipmentItem> pieces)
    {
        foreach (var p in pieces) c.Equip(p);
    }

    [Fact]
    public void OnePiece_GivesNothing()
    {
        var c = Hero("Fighter");
        int mana = Effective(c, "heavy_blow").ManaCost;
        c.WeaponSlot = Piece("siltshell_cleaver");
        var blow = Effective(c, "heavy_blow");
        Assert.Equal(0f, blow.EffectPowerBonus);
        Assert.Equal(mana, blow.ManaCost);
    }

    [Fact]
    public void Tiers_At2_4_6_8_AllOnTheSetsOneSkill()
    {
        var c = Hero("Fighter");                      // Siltshell boosts the Fighter's Heavy Blow
        var raw = SkillFactory.GetSkill("heavy_blow")!;
        var plain = Effective(c, "heavy_blow");
        var pieces = Wearable(c, "siltshell");
        Assert.True(pieces.Count >= 8);

        Wear(c, pieces.Take(2));
        Assert.Equal(0.2f, Effective(c, "heavy_blow").EffectPowerBonus, 3);   // Rare: +20%
        Assert.Equal(plain.ManaCost, Effective(c, "heavy_blow").ManaCost);

        Wear(c, pieces.Skip(2).Take(2));
        Assert.Equal(plain.ManaCost + (int)Math.Round(raw.ManaCost * -0.20), Effective(c, "heavy_blow").ManaCost);
        Assert.Equal(plain.Cooldown, Effective(c, "heavy_blow").Cooldown);

        Wear(c, pieces.Skip(4).Take(2));
        Assert.Equal(Math.Max(0, plain.Cooldown - 1), Effective(c, "heavy_blow").Cooldown);

        Wear(c, pieces.Skip(6).Take(2));
        Assert.Equal(0.4f, Effective(c, "heavy_blow").EffectPowerBonus, 3);   // the full set: again
        Assert.Equal(0, Effective(c, "slam").EffectDurationBonus);            // one skill per set
    }

    [Fact]
    public void TheSameRingTwice_CountsAsOnePiece()
    {
        var c = Hero("Fighter");
        c.Equip(Piece("siltshell_ring"));
        c.Equip(Piece("siltshell_ring"));
        Assert.Equal(2, c.Equipped.Values.Count(e => e?.Id == "siltshell_ring"));   // two ring slots in use
        Assert.Equal(1, ItemSetRegistry.EquippedPieces(c, ItemSetRegistry.All.Single(s => s.Id == "siltshell")));
        Assert.Equal(0f, Effective(c, "heavy_blow").EffectPowerBonus);
    }

    [Fact]
    public void MixedSets_CountSeparately()
    {
        var c = Hero("Fighter");
        c.WeaponSlot = Piece("breswelc_greatblade");
        c.ArmorSlot = Piece("siltshell_plate");
        c.Equip(Piece("breswelc_plate_helm"));

        Assert.Equal(1, Effective(c, "slam").EffectDurationBonus);        // Breswelc 2 pieces: the Fighter's Slam
        Assert.Equal(0f, Effective(c, "heavy_blow").EffectPowerBonus);  // Siltshell only 1 piece
    }

    [Fact]
    public void EffectPower_StrengthensTheEffect_NotTheDamage()
    {
        var c = Hero("Fighter");
        var plain = Effective(c, "heavy_blow");
        float before = EffectFactory.CreateEffect("fighter_def_debuff", plain)!.Magnitude;

        Wear(c, Wearable(c, "siltshell").Take(2));
        var boosted = Effective(c, "heavy_blow");

        Assert.Equal(plain.Damage, boosted.Damage, 3);
        Assert.Equal(before * 1.2f, EffectFactory.CreateEffect("fighter_def_debuff", boosted)!.Magnitude, 2);
    }

    /// <summary>A stun or silence has no strength: one turn longer instead.</summary>
    [Fact]
    public void ControlEffects_GetATurnLonger()
    {
        var c = Hero("Fighter");                      // Breswelc boosts the Fighter's Slam (a stun)
        int turns = EffectFactory.CreateEffect("stun_short", Effective(c, "slam"))!.TurnsRemaining;
        Wear(c, Wearable(c, "breswelc").Take(2));
        Assert.Equal(turns + 1, EffectFactory.CreateEffect("stun_short", Effective(c, "slam"))!.TurnsRemaining);
    }

    /// <summary>User decision: only the Crypt end set touches the Druid's Verdant Vigor - pieces make the
    /// HP/MP buff stronger, and (here at 6 pieces) longer.</summary>
    [Fact]
    public void CryptEndSet_StrengthensAndLengthensVerdantVigor_OnlyIt()
    {
        foreach (var set in ItemSetRegistry.All.Where(s => s.Id != "gravewarden"))
            Assert.DoesNotContain(set.Tiers.SelectMany(t => t.Bonuses), b => b.SkillId == "verdant_vigor");

        var druid = Hero("Druid");
        var raw = SkillFactory.GetSkill("verdant_vigor")!.LastingBuff!;
        var basis = Effective(druid, "verdant_vigor").LastingBuff!;
        var pieces = Wearable(druid, "gravewarden");

        Wear(druid, pieces.Take(2));
        var two = Effective(druid, "verdant_vigor").LastingBuff!;
        Assert.True(two.HpPercent > basis.HpPercent && two.MpPercent > basis.MpPercent);
        Assert.Equal(raw.DurationMinutes, two.DurationMinutes);

        Wear(druid, pieces.Skip(2).Take(4));
        Assert.True(Effective(druid, "verdant_vigor").LastingBuff!.DurationMinutes > raw.DurationMinutes);
        Assert.Equal(60, raw.DurationMinutes);   // the template itself is untouched
    }

    /// <summary>The rule: a skill with effects gets an effect bonus (or a turn for stun/silence); a skill
    /// without effects gets damage (Power) - healing skills their heal.</summary>
    [Fact]
    public void Damage_OnlyForSkillsWithoutEffects()
    {
        foreach (var set in ItemSetRegistry.All)
            foreach (var b in set.Tiers.SelectMany(t => t.Bonuses).Where(b => b.Power != 0f || b.EffectPower != 0f || b.EffectDuration != 0))
            {
                var skill = SkillFactory.GetSkill(b.SkillId)!;
                bool hasEffects = skill.Effects.Count > 0 || skill.LastingBuff != null;
                Assert.True(b.Power == 0f ? hasEffects : !hasEffects, $"{set.Id}: {b.SkillId}");
            }
    }

    [Fact]
    public void EverySet_IsAFullSet_AndBoostsEveryClass_AtEveryTier()
    {
        string[] classes = Myria.Lib.Core.Systems.Enums.CharacterClass.AllBuiltIn.ToArray();
        Assert.Equal(8, ItemSetRegistry.All.Count);   // a stage-boss and an end-boss set per dungeon
        foreach (var set in ItemSetRegistry.All)
        {
            Assert.All(set.Items, id => Assert.Same(set, ItemSetRegistry.SetOf(id)));
            Assert.True(set.Items.Select(Piece).Count(p => p.SlotType == EquipmentType.Ring) <= 2, $"{set.Id}: more than two rings");
            Assert.Equal(new[] { 2, 4, 6, 8 }, set.Tiers.Select(t => t.Pieces));
            foreach (var cls in classes)
            {
                Assert.True(Wearable(Hero(cls), set.Id).Count >= 8, $"{set.Id}: {cls} can't reach 8 pieces");
                foreach (var tier in set.Tiers)
                    Assert.Single(tier.Bonuses, b => SkillFactory.GetSkill(b.SkillId)?.Class == cls);
            }
        }
    }

    /// <summary>Every set boosts a different skill per class (2026-11-29: three new skills per class, so
    /// no set repeats one) - and a skill the character already has when the set can be worn.</summary>
    [Fact]
    public void EachSet_BoostsADifferentSkill_ThatTheWearerHas()
    {
        var sets = ItemSetRegistry.All;
        var lead = sets.Select(s => s.Tiers.First().Bonuses.ToDictionary(b => SkillFactory.GetSkill(b.SkillId)!.Class, b => b.SkillId)).ToList();
        foreach (var cls in lead[0].Keys)
            Assert.Equal(sets.Count, lead.Select(l => l[cls]).Distinct().Count());
        for (int i = 0; i < sets.Count; i++)
        {
            int setLevel = Piece(sets[i].Items[0]).RequiredLevel;
            Assert.All(lead[i].Values, id => Assert.True(SkillFactory.GetSkill(id)!.MinLevel <= setLevel, $"{sets[i].Id}: {id}"));
        }
    }

    /// <summary>The effect bonus is the same in every set: Rare +20%, Epic +25%.</summary>
    [Fact]
    public void EffectBonus_IsFlat_RareBelowEpic()
    {
        foreach (var set in ItemSetRegistry.All)
        {
            float expected = Piece(set.Items[0]).Rarity == "Epic" ? 0.25f : 0.2f;
            Assert.All(set.Tiers.SelectMany(t => t.Bonuses).Where(b => b.EffectPower != 0f), b => Assert.Equal(expected, b.EffectPower, 3));
        }
    }
}
