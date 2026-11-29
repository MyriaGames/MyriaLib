using System.Text.Json;
using Myria.Lib.Core.Services;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 crafting tiers: every recipe's knowledge requirement can actually be reached through the
/// job's knowledge quests (recipes used to ask for knowledge 10-18 while the quests stopped at 6-9,
/// and tailors/artificers/herbalists had no quests at all), and every knowledge quest asks for items
/// the same job can craft.
/// </summary>
public class CraftingDataTests
{
    private static JsonElement Load(string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine("Data", "common", file))).RootElement;

    private static Dictionary<string, string> MasterJobs() =>
        Load("npcs.json").EnumerateArray()
            .Where(n => n.TryGetProperty("masterJobId", out _))
            .ToDictionary(n => n.GetProperty("id").GetString()!, n => n.GetProperty("masterJobId").GetString()!);

    [Fact]
    public void EveryRecipesKnowledge_IsReachableThroughTheJobsQuests()
    {
        var jobs = MasterJobs();
        var knowledge = new Dictionary<string, long>();
        foreach (var q in Load("quests.json").EnumerateArray())
            if (q.TryGetProperty("JobKnowledgeRewardJobId", out var j) && q.TryGetProperty("JobKnowledgeRewardAmount", out var a))
                knowledge[j.GetString()!] = knowledge.GetValueOrDefault(j.GetString()!) + a.GetInt64();

        foreach (var npc in Load("recipes.json").EnumerateObject())
        {
            string job = jobs[npc.Name];
            int reachable = JobXpService.GetLevel(knowledge.GetValueOrDefault(job));
            foreach (var r in npc.Value.EnumerateArray())
            {
                int need = r.TryGetProperty("RequiredKnowledgeLevel", out var k) ? k.GetInt32() : 1;
                Assert.True(need <= Math.Max(1, reachable),
                    $"{npc.Name}: {r.GetProperty("OutputId").GetString()} needs {job} knowledge {need}, quests reach {reachable}");
            }
        }
    }

    [Fact]
    public void KnowledgeQuests_AskForItemsTheirJobCanCraft()
    {
        var jobs = MasterJobs();
        var craftable = Load("recipes.json").EnumerateObject()
            .SelectMany(n => n.Value.EnumerateArray().Select(r => (Job: jobs[n.Name], Item: r.GetProperty("OutputId").GetString()!)))
            .ToHashSet();
        foreach (var q in Load("quests.json").EnumerateArray())
        {
            string id = q.GetProperty("Id").GetString()!;
            if (!id.Contains("_tier") || !q.TryGetProperty("JobKnowledgeRewardJobId", out var j)) continue;
            foreach (var item in q.GetProperty("RequiredItems").EnumerateObject())
                Assert.True(craftable.Contains((j.GetString()!, item.Name)), $"{id} asks for {item.Name}, which {j.GetString()} can't craft");
        }
    }
}
