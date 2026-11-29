using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Entities.NPCs;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Manager;
using Myria.Lib.Core.Systems;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// User decisions 2026-11-29 (v0.2): a quest hand-in takes the delivered items out of the bag (never
/// from the equipment slots), and the in-group class XP transfer moves XP instead of copying it.
/// </summary>
[Collection("GameData")]
public class QuestHandInAndClassXpTests
{
    public QuestHandInAndClassXpTests(GameDataFixture _) { }

    [Fact]
    public void HandIn_TakesStackablesFromTheBag()
    {
        var c = TestHelpers.CreateCharacter();
        var ore = ItemFactory.CreateItem("iron_ore", 10)!;
        Assert.True(c.Inventory.AddItem(ore, c));
        var quest = new Quest { Id = "q", Name = "", Description = "", RequiredItems = new() { ["iron_ore"] = 4 } };

        QuestManager.ConsumeRequiredItems(c, quest);

        Assert.Equal(6, c.Inventory.Items.Where(i => i.Id == "iron_ore").Sum(i => i.StackSize));
    }

    [Fact]
    public void HandIn_TakesTheLowestUpgradedPieceFromTheBag_AndNeverTheEquippedOne()
    {
        var c = TestHelpers.CreateCharacter();
        var equipped = (EquipmentItem)ItemFactory.CreateItem("iron_sword", 1, 0, 1f)!;
        c.WeaponSlot = equipped;
        Assert.True(c.Inventory.AddItem(ItemFactory.CreateItem("iron_sword", 1, 5, 1f)!, c));
        Assert.True(c.Inventory.AddItem(ItemFactory.CreateItem("iron_sword", 1, 1, 1f)!, c));
        var quest = new Quest { Id = "q", Name = "", Description = "", RequiredItems = new() { ["iron_sword"] = 1 } };

        QuestManager.ConsumeRequiredItems(c, quest);

        var left = Assert.Single(c.Inventory.Items.OfType<EquipmentItem>(), e => e.Id == "iron_sword");
        Assert.Equal(5, left.UpgradeLevel);
        Assert.Same(equipped, c.WeaponSlot);
    }

    [Fact]
    public void ClassChangeWithinAGroup_MovesHalfTheXp_InsteadOfCopyingIt()
    {
        var classes = ClassProfile.All.Keys.ToList();
        var pair = classes.SelectMany(a => classes.Where(b => b != a &&
                ClassManager.GetClassGroup(a) == ClassManager.GetClassGroup(b)).Select(b => (a, b)))
            .First();
        var c = TestHelpers.CreateCharacter();
        c.Class = pair.a;
        c.ClassXp[pair.a] = 1000;

        Assert.True(ClassManager.SetClass(c, pair.b));

        Assert.Equal(500, ClassManager.GetClassXp(c, pair.a));
        Assert.Equal(500, ClassManager.GetClassXp(c, pair.b));
    }
}
