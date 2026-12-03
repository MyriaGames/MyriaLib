using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Builder;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>v0.3 (user, 2026-12-03): no skill slots any more - every skill whose level was reached is usable in a fight.</summary>
[Collection("GameData")]
public class CombatSkillServiceTests
{
    public CombatSkillServiceTests(GameDataFixture _) { }

    [Theory]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(50)]
    public void EverySkillOfTheClass_UpToTheLevel_IsUsable(int level)
    {
        var c = TestHelpers.CreateCharacter("Slotless", level);
        c.Class = "Fighter";
        SkillFactory.UpdateSkills(c);

        var expected = SkillFactory.All.Where(s => s.Class == "Fighter" && s.MinLevel <= level).Select(s => s.Id).OrderBy(id => id);
        Assert.Equal(expected, CombatSkillService.GetCombatSkills(c).Select(s => s.Id).OrderBy(id => id));
        Assert.True(CombatSkillService.GetCombatSkills(c).Count() >= 5, "a new Fighter has all five level-1 skills");
    }

    [Fact]
    public void CombatSkills_AreInUnlockOrder_AndSkipOtherClassesAndLockedOnes()
    {
        var c = TestHelpers.CreateCharacter("Mixed", 30);
        c.Class = "Fighter";
        SkillFactory.UpdateSkills(c);
        c.Skills.Add(SkillFactory.All.First(s => s.Class == "Cleric"));                        // stray skill of another class
        c.Skills.Add(SkillFactory.All.First(s => s.Class == "Fighter" && s.MinLevel > 30));  // not reached yet

        var skills = CombatSkillService.GetCombatSkills(c).ToList();
        Assert.All(skills, s => Assert.Equal("Fighter", s.Class));
        Assert.All(skills, s => Assert.True(s.MinLevel <= 30));
        Assert.Equal(skills.Select(s => s.MinLevel).OrderBy(l => l), skills.Select(s => s.MinLevel));
    }

    [Fact]
    public void ASaveWithTheOldSkillSlots_StillLoads_AndKeepsEverySkill()
    {
        var c = TestHelpers.CreateCharacter("Slotted", 8);
        c.Class = "Fighter";
        string json = CharacterService.SerializeCharacter(c);
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        node["Character"]!["SkillSlots"] = System.Text.Json.Nodes.JsonNode.Parse("[{\"Source\":0,\"SkillId\":\"heavy_blow\"}]");

        var back = CharacterService.DeserializeCharacter(node.ToJsonString())!;
        Assert.True(CombatSkillService.GetCombatSkills(back).Count() >= 5);
    }
}
