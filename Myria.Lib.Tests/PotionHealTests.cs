using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services.Builder;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Healing potions heal a percentage of max HP (v0.3): T1 5%, T2 7.5%, T3 10%. A flat amount
/// fell far behind HP growth - 25 HP was under 2% of a level-10 fighter.
/// </summary>
[Collection("GameData")]
public class PotionHealTests
{
    public PotionHealTests(GameDataFixture _) { }

    [Theory]
    [InlineData("t1_healing_potion", 10.0, 1)]      // crafted (herbalist): twice the trader's
    [InlineData("t2_healing_potion", 15.0, 20)]
    [InlineData("t3_healing_potion", 20.0, 40)]
    [InlineData("t1_healing_tonic", 5.0, 1)]        // trader
    [InlineData("t2_healing_tonic", 7.5, 20)]
    [InlineData("t3_healing_tonic", 10.0, 40)]
    public void HealingPotions_AreDefinedAsPercentages(string id, double percent, int level)
    {
        var potion = Assert.IsType<ConsumableItem>(ItemFactory.CreateItem(id));
        Assert.Equal(percent, potion.HealPercent);
        Assert.Equal(level, potion.RequiredLevel);
    }

    [Theory]
    [InlineData("t1_mana_potion", 10.0, 1)]
    [InlineData("t2_mana_potion", 15.0, 20)]
    [InlineData("t3_mana_potion", 20.0, 40)]
    [InlineData("t1_mana_tonic", 5.0, 1)]
    [InlineData("t2_mana_tonic", 7.5, 20)]
    [InlineData("t3_mana_tonic", 10.0, 40)]
    public void ManaPotions_AreDefinedAsPercentages(string id, double percent, int level)
    {
        var potion = Assert.IsType<ConsumableItem>(ItemFactory.CreateItem(id));
        Assert.Equal(percent, potion.ManaPercent);
        Assert.Equal(level, potion.RequiredLevel);
    }

    [Fact]
    public void PercentManaPotion_RestoresItsShareOfMaxMp_RoundedUp()
    {
        var character = TestHelpers.CreateCharacter(level: 10);
        int max = character.MaxMana;
        character.CurrentMana = 0;
        var potion = new ConsumableItem { Id = "m", Name = "m", Description = "", ManaPercent = 15 };

        potion.Use(character);

        Assert.Equal(Math.Min(max, (int)Math.Ceiling(max * 15 / 100.0)), character.CurrentMana);
    }

    [Fact]
    public void ALevelLockedPotion_CantBeUsedBelowItsLevel()
    {
        var character = TestHelpers.CreateCharacter(level: 19);
        var potion = Assert.IsType<ConsumableItem>(ItemFactory.CreateItem("t2_healing_potion"));
        character.Inventory.AddItem(potion, character);
        character.CurrentHealth = 1;

        Assert.False(character.Inventory.UseItem("t2_healing_potion", character));
        Assert.Equal(1, character.CurrentHealth);
        Assert.Contains(character.Inventory.Items, i => i.Id == "t2_healing_potion");   // not used up
    }

    [Fact]
    public void PercentPotion_HealsItsShareOfMaxHp_RoundedUp()
    {
        var character = TestHelpers.CreateCharacter(level: 10);
        int max = character.MaxHealth;
        character.CurrentHealth = 1;
        var potion = new ConsumableItem { Id = "p", Name = "p", Description = "", HealPercent = 7.5 };

        potion.Use(character);

        Assert.Equal(1 + (int)Math.Ceiling(max * 7.5 / 100.0), character.CurrentHealth);
    }

    [Fact]
    public void PercentWinsOverFlatAmount_AndFlatStillWorksAlone()
    {
        var character = TestHelpers.CreateCharacter(level: 10);
        var both = new ConsumableItem { Id = "a", Name = "a", Description = "", HealAmount = 1, HealPercent = 10 };
        var flat = new ConsumableItem { Id = "b", Name = "b", Description = "", HealAmount = 25 };

        Assert.Equal((int)Math.Ceiling(character.MaxHealth / 10.0), both.HealFor(character));
        Assert.Equal(25, flat.HealFor(character));
    }
}
