using Myria.Lib.Core.Entities.Jobs;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Manager;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// The level cap (v0.3, 50 by default): characters, classes and profession aspects stop there and
/// XP earned at the cap isn't kept. Profession curves keep their full length, so raising the cap
/// later unlocks the rest of them.
/// </summary>
[Collection("GameData")]
public class LevelCapTests
{
    public LevelCapTests(GameDataFixture _) { }

    [Fact]
    public void DefaultCap_Is50_AndClassesFollowIt()
    {
        Assert.Equal(50, LevelCap.Max);
        Assert.Equal(LevelCap.Max, ClassXpService.MaxLevel);
    }

    [Fact]
    public void Character_StopsAtTheCap_AndKeepsNoXp()
    {
        var ch = TestHelpers.CreateCharacter(level: LevelCap.Max - 1);
        ch.GainXp(ch.ExpForNextLvl * 5);

        Assert.Equal(LevelCap.Max, ch.Level);
        Assert.True(ch.IsAtLevelCap);
        Assert.Equal(0, ch.Experience);

        ch.GainXp(1_000_000);
        Assert.Equal(LevelCap.Max, ch.Level);
        Assert.Equal(0, ch.Experience);
    }

    [Fact]
    public void RaisingTheCap_LetsCharactersLevelOn()
    {
        int old = LevelCap.Max;
        try
        {
            var ch = TestHelpers.CreateCharacter(level: old);
            LevelCap.Max = old + 5;
            ch.GainXp(ch.ExpForNextLvl);
            Assert.Equal(old + 1, ch.Level);
        }
        finally { LevelCap.Max = old; }
    }

    [Fact]
    public void ProfessionAspects_StopAtTheCap_ButTheirCurvesKeepTheirLength()
    {
        Assert.Equal(LevelCap.Max, JobXpService.ReachableMaxLevel);
        long atCap = JobXpService.TotalXpToReach(LevelCap.Max);
        Assert.Equal(LevelCap.Max, JobXpService.GetLevel(atCap * 10));
        Assert.Equal("MAX", JobXpService.FormatProgress(atCap));
        // the quality curve still runs to the full max level: a capped smith is not a master yet
        Assert.True(JobXpService.GetCraftQuality(LevelCap.Max) < JobXpService.GetCraftQuality(JobXpService.MaxLevel));
        Assert.True(JobXpService.GetMaxUpgradeLevel(LevelCap.Max) < JobXpService.GetMaxUpgradeLevel(JobXpService.MaxLevel));
    }

    [Fact]
    public void JobXp_IsHeldAtTheCap()
    {
        var ch = TestHelpers.CreateCharacter(level: 10);
        ch.ActiveJobId = "blacksmith";
        long atCap = JobXpService.TotalXpToReach(LevelCap.Max);

        JobManager.GrantSkillXp(ch, "blacksmith", atCap * 3);
        JobManager.GrantKnowledgeXp(ch, "blacksmith", atCap * 3);
        JobManager.GrantFameXp(ch, "blacksmith", atCap * 3);

        var job = ch.Jobs.Single(j => j.JobId == "blacksmith");
        Assert.Equal(atCap, job.SkillXp);
        Assert.Equal(atCap, job.KnowledgeXp);
        Assert.Equal(atCap, job.FameXp);
    }
}
