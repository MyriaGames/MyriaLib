using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Services.Builder;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Skill cooldowns (v0.3, user decision 2026-11-28): every skill waits at least 2 turns, a skill that
/// stuns at least 4 - also once an upgrade adds the stun. Exception: the Druid's Verdant Vigor, a
/// buff cast outside fights too.
/// </summary>
[Collection("GameData")]
public class SkillCooldownRuleTests
{
    public SkillCooldownRuleTests(GameDataFixture _) { }

    private static bool Stuns(IEnumerable<SkillEffectEntry> effects) =>
        effects.Any(e => EffectFactory.GetDefinition(e.EffectId)?.Type == EffectType.Stun);

    [Fact]
    public void EverySkill_HasAtLeastTwoTurns_StunsFour()
    {
        Assert.NotEmpty(SkillFactory.All);
        foreach (var skill in SkillFactory.All.Where(s => s.Id != "verdant_vigor"))
        {
            Assert.True(skill.Cooldown >= 2, $"{skill.Id}: cooldown {skill.Cooldown}");
            if (Stuns(skill.Effects))
                Assert.True(skill.Cooldown >= 4, $"{skill.Id} stuns: cooldown {skill.Cooldown}");
            foreach (var up in skill.UpgradeOptions.Where(u => Stuns(u.AddedEffects)))
                Assert.True(skill.Cooldown + up.CooldownDelta >= 4, $"{up.Id} adds a stun: cooldown {skill.Cooldown + up.CooldownDelta}");
        }
    }

    [Fact]
    public void VerdantVigor_HasNoCooldown()
    {
        Assert.Equal(0, SkillFactory.GetSkill("verdant_vigor")!.Cooldown);
    }
}
