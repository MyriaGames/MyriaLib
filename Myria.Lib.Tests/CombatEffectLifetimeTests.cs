using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Effects;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Entities.Skills;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.2 audit (V02-023 / V02-024): combat effects outlived the fight, and a cast at a target that had
/// just died lost its mana (the "refund" was SpendMana(-cost), a no-op) and still ticked effects.
/// </summary>
[Collection("GameData")]
public class CombatEffectLifetimeTests
{
    public CombatEffectLifetimeTests(GameDataFixture _) { }

    private static Character Caster()
    {
        var c = new Character("Caster", new Stats { BaseHealth = 500, BaseMana = 100, Strength = 50 });
        c.RestoreMana(int.MaxValue);
        c.SetHealth(c.MaxHealth);
        return c;
    }

    private static ActiveEffect Buff(int turns = 5) => new()
    {
        DefinitionId = "test_buff", Name = "Buff", Type = EffectType.StatBuff,
        TurnsRemaining = turns, Magnitude = 20, StatName = "STR"
    };

    private static Skill EnemyBolt() => new()
    {
        Id = "test_bolt", Name = "Bolt", Description = "", ManaCost = 10,
        Type = SkillType.Magical, Target = SkillTarget.SingleEnemy,
        ScalingFactor = 1f, StatToScaleFrom = "INT"
    };

    [Fact]
    public void EffectsAreCleared_WhenTheFightIsWon()
    {
        var character = Caster();
        character.ActiveEffects.Add(Buff());
        var monster = new Monster(1, "Weakling", new Stats { BaseHealth = 1 }, "", 1);
        var encounter = new GroupCombatEncounter(new[] { character }, new[] { monster });

        for (int i = 0; i < 50 && !encounter.IsFinished; i++)
            encounter.CharacterAttack(character.Name, 0);

        Assert.True(encounter.IsFinished);
        Assert.Empty(character.ActiveEffects);
    }

    [Fact]
    public void CastAtDeadTarget_KeepsMana_AndDoesNotTickEffects()
    {
        var character = Caster();
        character.ActiveEffects.Add(Buff(turns: 3));
        var dead  = new Monster(1, "Dead",  new Stats { BaseHealth = 10 }, "", 1);
        var alive = new Monster(2, "Alive", new Stats { BaseHealth = 1_000_000 }, "", 1);
        var encounter = new GroupCombatEncounter(new[] { character }, new[] { dead, alive });
        dead.TakeDamage(1_000_000); // e.g. a party member killed it a moment ago
        Assert.False(dead.IsAlive);
        int manaBefore = character.CurrentMana;

        bool ok = encounter.CharacterCastSkill(character.Name, EnemyBolt(), targetIndex: 0);

        Assert.False(ok);
        Assert.Equal(manaBefore, character.CurrentMana);
        Assert.Equal(3, character.ActiveEffects.Single().TurnsRemaining);
    }

    [Fact]
    public void AttackAtDeadTarget_DoesNotTickEffects()
    {
        var character = Caster();
        character.ActiveEffects.Add(Buff(turns: 3));
        var dead  = new Monster(1, "Dead",  new Stats { BaseHealth = 10 }, "", 1);
        var alive = new Monster(2, "Alive", new Stats { BaseHealth = 1_000_000 }, "", 1);
        var encounter = new GroupCombatEncounter(new[] { character }, new[] { dead, alive });
        dead.TakeDamage(1_000_000); // e.g. a party member killed it a moment ago
        Assert.False(dead.IsAlive);

        Assert.False(encounter.CharacterAttack(character.Name, 0));
        Assert.False(encounter.CharacterAttack(character.Name, 0));
        Assert.Equal(3, character.ActiveEffects.Single().TurnsRemaining);
    }
}
