using Myria.Lib.Core.Entities.Maps;
using Myria.Lib.Core.Services;
using Myria.Lib.Core.Services.Regestries;
using Myria.Lib.Core.Systems.Dungeons;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Dungeon packs scale with the party (v0.3): monster HP linearly per extra member; with the party's level inside the dungeon's band; with the dungeon's own
/// difficulty, and its solo difficulty for a player alone. Fights take one more monster than
/// there are fighters (2 to 5).
/// </summary>
[Collection("GameData")]
public class DungeonPartyScalingTests
{
    public DungeonPartyScalingTests(GameDataFixture _) { }

    private const int GrottoRoom = 74;

    private static Dungeon Grotto => DungeonRegistry.GetDungeonById("sunken_grotto")!;

    [Fact]
    public void PartyScales_AreOneSolo_AndGrowWithTheParty()
    {
        Assert.Equal(1f, DungeonRules.PartyHealthScale(1));
        Assert.Equal(1f, DungeonRules.PartyDamageScale(1));
        Assert.Equal(1.12f, DungeonRules.PartyHealthScale(2), 3);
        Assert.Equal(1.48f, DungeonRules.PartyHealthScale(5), 3);
        Assert.Equal(1f, DungeonRules.PartyDamageScale(2), 3);   // rooms don't grow with the party; damage doesn't either
        Assert.Equal(1f, DungeonRules.PartyDamageScale(5), 3);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    [InlineData(4, 5)]
    [InlineData(5, 5)]
    public void Fights_TakeOneMoreMonster_ThanThereAreFighters(int fighters, int monsters)
    {
        Assert.Equal(monsters, DungeonRules.PackPerFight(fighters));
    }

    [Fact]
    public void EveryDungeon_HasALevelBand_AndTheLaterOnesAreTougher()
    {
        var crypt = DungeonRegistry.GetDungeonById("hollow_crypt")!;
        foreach (var d in DungeonRegistry.GetAll())
        {
            Assert.True(d.MinLevel > 0 && d.MaxLevel > d.MinLevel, d.Id);
            Assert.True(d.MaxLevel <= LevelCap.Max, d.Id);
        }
        foreach (var id in new[] { "rootdeep_barrow", "ashen_aerie" })
        {
            var d = DungeonRegistry.GetDungeonById(id)!;
            // overall strength: the dungeon's multipliers times its stat scale (STR/END/INT/SPR/HP)
            Assert.True(Hp(d) > Hp(Grotto) && Dmg(d) > Dmg(Grotto), id);
            Assert.True(Hp(crypt) > Hp(d) && Dmg(crypt) > Dmg(d), id);
        }
    }

    private static float Hp(Myria.Lib.Core.Entities.Maps.Dungeon d) => d.HealthScale * (d.StatScale > 0 ? d.StatScale : 1f);
    private static float Dmg(Myria.Lib.Core.Entities.Maps.Dungeon d) => d.DamageScale * (d.StatScale > 0 ? d.StatScale : 1f);

    [Fact]
    public void SpawnPack_ScalesForThePartyAndTheDungeon()
    {
        var room = RoomService.GetRoomById(GrottoRoom);
        var solo = DungeonRun.SpawnPack(room);
        var trio = DungeonRun.SpawnPack(room, 3);

        Assert.Equal(solo.Count, trio.Count);   // same monsters, tougher
        for (int i = 0; i < solo.Count; i++)
        {
            Assert.Equal(DungeonRules.DamageScale(Grotto, 1), solo[i].DamageScale);
            Assert.Equal(DungeonRules.DamageScale(Grotto, 3), trio[i].DamageScale);
            Assert.Equal(Grotto.HealthScale * Grotto.SoloHealthScale, solo[i].HealthScale, 3);
            Assert.Equal(Grotto.HealthScale * DungeonRules.PartyHealthScale(3), trio[i].HealthScale, 3);
            Assert.Equal(trio[i].MaxHealth, trio[i].CurrentHealth);
        }
    }

    [Fact]
    public void Monsters_LevelUpWithTheParty_InsideTheBandOnly()
    {
        var room = RoomService.GetRoomById(GrottoRoom);
        int bottom = Grotto.MinLevel, top = Grotto.MaxLevel;
        var atBottom = DungeonRun.SpawnPack(room, 4, bottom)[0];
        var below = DungeonRun.SpawnPack(room, 4, bottom - 5)[0];
        var atTop = DungeonRun.SpawnPack(room, 4, top)[0];
        var above = DungeonRun.SpawnPack(room, 4, top + 10)[0];

        Assert.Equal(atBottom.Stats.GetBase("STR"), below.Stats.GetBase("STR"));
        float ratio = DungeonRules.LevelStatScale(Grotto, top);
        Assert.Equal(MathF.Pow((float)top / bottom, Grotto.LevelExponent > 0 ? Grotto.LevelExponent : DungeonRules.LevelStatExponent), ratio, 3);
        Assert.InRange(atTop.Stats.GetBase("STR"), (int)(atBottom.Stats.GetBase("STR") * ratio) - 1, (int)(atBottom.Stats.GetBase("STR") * ratio) + 1);
        Assert.Equal(atBottom.Stats.GetBase("DEX"), atTop.Stats.GetBase("DEX"));   // hit/dodge stays
        Assert.True(atTop.MaxHealth > atBottom.MaxHealth);
        Assert.Equal(atTop.Stats.GetBase("STR"), above.Stats.GetBase("STR"));      // stops at the top
    }

    [Fact]
    public void LevelScaling_LeavesTheMonsterTemplatesAlone()
    {
        var room = RoomService.GetRoomById(GrottoRoom);
        var template = room.Monsters.FirstOrDefault(m => m.Id == DungeonRun.SpawnPack(room)[0].Id)
                       ?? MonsterService.GetMonsterById(DungeonRun.SpawnPack(room)[0].Id)!;
        int str = template.Stats.GetBase("STR"), hp = template.Stats.BaseHealth;

        DungeonRun.SpawnPack(room, 5, Grotto.MaxLevel);

        Assert.Equal(str, template.Stats.GetBase("STR"));
        Assert.Equal(hp, template.Stats.BaseHealth);
    }

    [Fact]
    public void PartyLevel_IsTheAverage_RoundedUp()
    {
        Assert.Equal(11, DungeonRules.PartyLevel(new[] { 10, 11, 11 }));
        Assert.Equal(0, DungeonRules.PartyLevel(Array.Empty<int>()));
    }

    [Fact]
    public void Run_RollsPacksAtItsPartySizeAndLevel_AndClonesKeepTheScale()
    {
        var room = RoomService.GetRoomById(GrottoRoom);
        var low = new DungeonRun("sunken_grotto") { PartySize = 4, PartyLevel = Grotto.MinLevel };
        var high = new DungeonRun("sunken_grotto") { PartySize = 4, PartyLevel = Grotto.MaxLevel };

        var pack = low.Remaining(room);
        Assert.All(pack, m => Assert.Equal(DungeonRules.HealthScale(Grotto, 4), m.HealthScale));
        Assert.Equal(DungeonRules.DamageScale(Grotto, 4), pack[0].Clone().DamageScale);
        Assert.True(high.Remaining(room)[0].Stats.GetBase("STR") > pack[0].Stats.GetBase("STR"));
    }
}
