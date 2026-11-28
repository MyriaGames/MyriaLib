using Myria.Lib.Core.Entities;
using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Entities.Monsters;
using Myria.Lib.Core.Systems;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Using consumables in fights (v0.3), solo and group: free (the turn stays the user's), but one
/// item every other turn (ConsumableItem.CombatCooldown = 1, counted like a skill cooldown).
/// Also covers a bug the solo path used to have: it removed the whole stack via
/// Inventory.RemoveItem, so drinking one potion out of a stack of 5 deleted all 5.
/// </summary>
public class CombatItemUseTests
{
    private const int PotionHeal = 25;

    private static Monster MakeHarmlessMonster()
    {
        var m = new Monster(1, "TestDummy", new Stats(), "", exp: 0);
        m.Stats.BaseHealth = 1_000_000; // never dies to the attacks that pass the turns
        return m;
    }

    private static Character MakeWoundedCharacter(string name = "TestChar")
    {
        var character = TestHelpers.CreateCharacter(name, level: 10);
        character.Stats.BaseHealth = 1_000_000; // survive any number of monster turns
        character.CurrentHealth = 100;          // far below max, so a potion's heal is never capped
        return character;
    }

    private static ConsumableItem GivePotions(Character character, int count)
    {
        var potion = new ConsumableItem
        {
            Id = "t1_healing_potion",
            Name = "item.t1_healing_potion",
            Description = "",
            MaxStackSize = 100,
            StackSize = count,
            HealAmount = PotionHeal,
        };
        character.Inventory.Items.Add(potion);
        return potion;
    }

    // ── Inventory.ConsumeOne ──────────────────────────────────────────────

    [Fact]
    public void ConsumeOne_DecrementsAStack_AndRemovesTheLastUnit()
    {
        var character = TestHelpers.CreateCharacter();
        var potion = GivePotions(character, 2);

        Assert.True(character.Inventory.ConsumeOne(potion));
        Assert.Equal(1, potion.StackSize);
        Assert.Contains(potion, character.Inventory.Items);

        Assert.True(character.Inventory.ConsumeOne(potion));
        Assert.DoesNotContain(potion, character.Inventory.Items);
    }

    [Fact]
    public void ConsumeOne_ItemNotInInventory_ReturnsFalse()
    {
        var character = TestHelpers.CreateCharacter();
        var stranger = new ConsumableItem { Id = "x", Name = "x", Description = "" };

        Assert.False(character.Inventory.ConsumeOne(stranger));
    }

    // ── Solo ──────────────────────────────────────────────────────────────

    [Fact]
    public void Solo_UseItem_ConsumesOneFromStack_AndKeepsTheTurn()
    {
        var character = MakeWoundedCharacter();
        var potion = GivePotions(character, 5);
        var encounter = new CombatEncounter(character, MakeHarmlessMonster());
        int hpBefore = character.CurrentHealth;
        int logBefore = encounter.Log.Count;

        Assert.True(encounter.CharacterUseItem(potion));

        Assert.Equal(4, potion.StackSize); // one used, not the whole stack
        Assert.Equal(hpBefore + PotionHeal, character.CurrentHealth);
        // Free: only the item was logged (the enemy didn't act), and it's still the character's turn.
        Assert.Equal(new[] { "pg.fight.log.usedItem" }, encounter.Log.Skip(logBefore).Select(e => e.Key));
        Assert.Equal(CombatPhase.CharacterTurn, encounter.Phase);
    }

    [Fact]
    public void Solo_NextItem_OnlyEveryOtherTurn()
    {
        var character = MakeWoundedCharacter();
        var potion = GivePotions(character, 5);
        var encounter = new CombatEncounter(character, MakeHarmlessMonster());

        Assert.True(encounter.CharacterUseItem(potion));
        Assert.False(encounter.CharacterUseItem(potion));            // same turn
        Assert.Contains(encounter.Log, e => e.Key == "pg.fight.log.itemCooldown");

        encounter.CharacterAttack();
        Assert.Equal(1, encounter.ItemCooldownRemaining);
        Assert.False(encounter.CharacterUseItem(potion));            // the next turn
        encounter.CharacterAttack();
        Assert.Equal(0, encounter.ItemCooldownRemaining);
        Assert.True(encounter.CharacterUseItem(potion));             // the turn after
        Assert.Equal(3, potion.StackSize);
    }

    [Fact]
    public void Solo_Stunned_CantUseAnItem()
    {
        var character = MakeWoundedCharacter();
        var potion = GivePotions(character, 2);
        var encounter = new CombatEncounter(character, MakeHarmlessMonster());
        EffectProcessor.Apply(character, new Myria.Lib.Core.Entities.Effects.ActiveEffect
            { DefinitionId = "stun_short", Type = Myria.Lib.Core.Entities.Effects.EffectType.Stun, TurnsRemaining = 2 });

        Assert.False(encounter.CharacterUseItem(potion));
        Assert.Equal(2, potion.StackSize);
        Assert.Contains(encounter.Log, e => e.Key == "pg.fight.log.itemStunned");
    }

    [Fact]
    public void Solo_UseLastPotion_RemovesItFromInventory()
    {
        var character = MakeWoundedCharacter();
        var potion = GivePotions(character, 1);
        var encounter = new CombatEncounter(character, MakeHarmlessMonster());

        Assert.True(encounter.CharacterUseItem(potion));
        Assert.DoesNotContain(potion, character.Inventory.Items);
    }

    [Fact]
    public void Solo_ItemNotInInventory_IsRejectedWithoutSpendingTheTurn()
    {
        var character = MakeWoundedCharacter();
        var notOwned = new ConsumableItem { Id = "t1_healing_potion", Name = "p", Description = "", HealAmount = PotionHeal };
        var encounter = new CombatEncounter(character, MakeHarmlessMonster());
        int hpBefore = character.CurrentHealth;
        int logBefore = encounter.Log.Count;

        Assert.False(encounter.CharacterUseItem(notOwned));
        Assert.Equal(hpBefore, character.CurrentHealth);
        Assert.Equal(logBefore, encounter.Log.Count);
        Assert.Equal(CombatPhase.CharacterTurn, encounter.Phase);
    }

    // ── Group ─────────────────────────────────────────────────────────────

    [Fact]
    public void Group_UseItem_OnOwnTurn_HealsConsumesOne_AndKeepsTheTurn()
    {
        var a = MakeWoundedCharacter("Alpha");
        var b = MakeWoundedCharacter("Beta");
        var encounter = new GroupCombatEncounter(new[] { a, b }, new[] { MakeHarmlessMonster() });

        var actor = encounter.Characters.First(c => c.Name == encounter.CurrentTurnCharacterName);
        var potion = GivePotions(actor, 3);
        int hpBefore = actor.CurrentHealth;
        int logBefore = encounter.Log.Count;

        Assert.True(encounter.CharacterUseItem(actor.Name, potion));

        Assert.Equal(hpBefore + PotionHeal, actor.CurrentHealth);   // nobody else acted
        Assert.Equal(2, potion.StackSize);
        Assert.Equal(new[] { "pg.fight.log.usedItem" }, encounter.Log.Skip(logBefore).Select(e => e.Key));
        Assert.Equal(actor.Name, encounter.CurrentTurnCharacterName);      // still their turn
        Assert.False(encounter.CharacterUseItem(actor.Name, potion));      // but no second item
        Assert.Equal(2, encounter.GetItemCooldownRemaining(actor.Name));
    }

    [Fact]
    public void Group_NextItem_OnlyEveryOtherOwnTurn()
    {
        var a = MakeWoundedCharacter("Alpha");
        var b = MakeWoundedCharacter("Beta");
        var encounter = new GroupCombatEncounter(new[] { a, b }, new[] { MakeHarmlessMonster() });
        var actor = encounter.Characters.First(c => c.Name == encounter.CurrentTurnCharacterName);
        var potion = GivePotions(actor, 3);

        Assert.True(encounter.CharacterUseItem(actor.Name, potion));
        PassUntilTurnOf(encounter, actor, ownTurns: 1);
        Assert.False(encounter.CharacterUseItem(actor.Name, potion));       // their next turn
        PassUntilTurnOf(encounter, actor, ownTurns: 1);
        Assert.True(encounter.CharacterUseItem(actor.Name, potion));        // the one after
        Assert.Equal(1, potion.StackSize);
    }

    /// <summary>Everyone attacks until <paramref name="actor"/> has ended <paramref name="ownTurns"/>
    /// turns and it's their turn again.</summary>
    private static void PassUntilTurnOf(GroupCombatEncounter encounter, Character actor, int ownTurns)
    {
        for (int ended = 0, guard = 0; guard < 50; guard++)
        {
            bool mine = encounter.CurrentTurnCharacterName == actor.Name;
            if (mine && ended == ownTurns) return;
            if (mine) ended++;
            encounter.CharacterAttack(encounter.CurrentTurnCharacterName, 0);
        }
        throw new InvalidOperationException("turn never came back");
    }

    [Fact]
    public void Group_UseItem_NotYourTurn_IsRejected()
    {
        var a = MakeWoundedCharacter("Alpha");
        var b = MakeWoundedCharacter("Beta");
        var encounter = new GroupCombatEncounter(new[] { a, b }, new[] { MakeHarmlessMonster() });

        var waiting = encounter.Characters.First(c => c.Name != encounter.CurrentTurnCharacterName);
        var potion = GivePotions(waiting, 1);

        Assert.False(encounter.CharacterUseItem(waiting.Name, potion));
        Assert.Equal(1, potion.StackSize);
    }

    [Fact]
    public void Group_UseItem_FromAnotherCharactersInventory_IsRejectedWithoutSpendingTheTurn()
    {
        var a = MakeWoundedCharacter("Alpha");
        var b = MakeWoundedCharacter("Beta");
        var encounter = new GroupCombatEncounter(new[] { a, b }, new[] { MakeHarmlessMonster() });

        var actor = encounter.Characters.First(c => c.Name == encounter.CurrentTurnCharacterName);
        var other = encounter.Characters.First(c => c != actor);
        var othersPotion = GivePotions(other, 1);

        Assert.False(encounter.CharacterUseItem(actor.Name, othersPotion));
        Assert.Equal(1, othersPotion.StackSize);
        Assert.Equal(actor.Name, encounter.CurrentTurnCharacterName);
    }
}
