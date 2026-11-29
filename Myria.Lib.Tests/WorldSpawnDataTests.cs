using System.Text.Json;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Pins the shipped world data: every overworld room spawns exactly two neighbouring monster levels
/// (v0.3 spawn rework), and every kill quest asks for a monster that can actually be met somewhere.
/// Several quests used to count a monster their text didn't name - one even a monster that never
/// spawned - so they could only be finished by accident.
/// </summary>
public class WorldSpawnDataTests
{
    private static JsonElement Load(string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine("Data", "common", file))).RootElement;

    private static Dictionary<int, int> MonsterLevels() =>
        Load("monsters.json").EnumerateArray().ToDictionary(m => m.GetProperty("Id").GetInt32(), m => m.GetProperty("Level").GetInt32());

    private static IEnumerable<(int RoomId, bool Dungeon, int[] Monsters)> Rooms() =>
        Load("rooms.json").EnumerateArray().Select(r => (
            r.GetProperty("Id").GetInt32(),
            r.TryGetProperty("IsDungeonRoom", out var d) && d.GetBoolean(),
            r.TryGetProperty("EncounterableMonsters", out var e)
                ? e.EnumerateObject().Select(p => int.Parse(p.Name)).ToArray()
                : Array.Empty<int>()));

    [Fact]
    public void EveryOverworldRoom_SpawnsExactlyTwoNeighbouringLevels()
    {
        var levels = MonsterLevels();
        foreach (var (roomId, dungeon, monsters) in Rooms().Where(r => !r.Dungeon && r.Monsters.Length > 0))
        {
            var lv = monsters.Select(m => levels[m]).Distinct().OrderBy(l => l).ToArray();
            Assert.True(lv.Length == 2 && lv[1] - lv[0] == 1,
                $"room {roomId} spawns levels {string.Join(", ", lv)}");
        }
    }

    [Fact]
    public void EveryKillQuestTarget_SpawnsSomewhere()
    {
        var spawning = Rooms().SelectMany(r => r.Monsters).ToHashSet();
        foreach (var q in Load("quests.json").EnumerateArray())
        {
            if (!q.TryGetProperty("RequiredKills", out var kills)) continue;
            foreach (var k in kills.EnumerateObject())
                Assert.True(spawning.Contains(int.Parse(k.Name)),
                    $"quest {q.GetProperty("Id").GetString()} needs monster {k.Name}, which spawns nowhere");
        }
    }
}
