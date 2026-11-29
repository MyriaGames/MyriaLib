using System.Text.Json;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Services.Regestries;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// Rarity as a gear guideline (v0.3, user decision 2026-11-29): Common = NPC gear (shops, starter),
/// the weakest for its level and sold every 10 levels; Rare = stage-boss sets; Epic = end-boss sets;
/// Unique = crafted gear; Legendary and Godly come later (v0.4+); Uncommon is unused for now.
/// </summary>
[Collection("GameData")]
public class RarityGuidelineTests
{
    public RarityGuidelineTests(GameDataFixture _) { }

    private static string DataText(string file)
    {
        // the data is copied next to the binaries; GameService loads it from the working directory too
        var path = Path.Combine("Data", "common", file);
        return File.ReadAllText(File.Exists(path) ? path : Path.Combine(AppContext.BaseDirectory, path));
    }

    private static List<EquipmentItem> AllGear() =>
        JsonDocument.Parse(DataText("items.json")).RootElement.EnumerateArray()
            .Where(e => e.TryGetProperty("SlotType", out _))
            .Select(e => ItemFactory.CreateItem(e.GetProperty("Id").GetString()!) as EquipmentItem)
            .Where(i => i != null).Cast<EquipmentItem>().ToList();

    private static readonly string[] Classes =
        { "Knight", "Barbarian", "Fighter", "SoulsKnight", "Rogue", "Archer", "Hunter", "Cleric", "ArcanMage", "ElementalMage", "Druid" };

    [Fact]
    public void NoLegendaryOrGodlyGear_Yet()
    {
        Assert.DoesNotContain(AllGear(), i => i.Rarity is "Legendary" or "Godly");
    }

    [Fact]
    public void CraftedOnlyGear_IsUnique()
    {
        string recipes = DataText("recipes.json"), shops = DataText("shops.json"), start = DataText("starting_items.json");
        var crafted = AllGear().Where(i => recipes.Contains($"\"{i.Id}\"") && !shops.Contains($"\"{i.Id}\"")
                                           && !start.Contains($"\"{i.Id}\"") && ItemSetRegistry.SetOf(i.Id) == null).ToList();
        Assert.NotEmpty(crafted);
        Assert.All(crafted, i => Assert.Equal("Unique", i.Rarity));
    }

    [Fact]
    public void NpcGear_EveryTenLevels_ForEveryClass_SoldInTheShop()
    {
        string shops = DataText("shops.json");
        var common = AllGear().Where(i => i.Rarity == "Common" && i.RequiredLevel > 0).ToList();
        foreach (int level in new[] { 10, 20, 30, 40, 50 })
        {
            var tier = common.Where(i => i.RequiredLevel == level).ToList();
            foreach (var cls in Classes)
                foreach (var slot in new[] { EquipmentType.Weapon, EquipmentType.Armor, EquipmentType.Accessory })
                    Assert.Contains(tier, i => i.SlotType == slot && i.AllowedClasses.Contains(cls));
            Assert.All(tier, i => Assert.Contains($"\"{i.Id}\"", shops));
        }
    }

    /// <summary>Common is the weakest for its level: below the dungeon set that needs the same level or less.</summary>
    [Fact]
    public void NpcGear_IsWeakerThanTheDungeonGearOfItsLevel()
    {
        var gear = AllGear();
        foreach (var (level, set) in new[] { (10, "siltshell"), (30, "rootwarden"), (40, "emberscale"), (50, "gravewarden") })
        {
            var dungeon = ItemSetRegistry.All.Single(s => s.Id == set).Items.Select(id => gear.Single(g => g.Id == id)).ToList();
            foreach (var npc in gear.Where(i => i.Rarity == "Common" && i.RequiredLevel == level))
            {
                var match = dungeon.First(d => d.SlotType == npc.SlotType && d.AllowedClasses.Intersect(npc.AllowedClasses).Any());
                int npcMain = npc.BaseStats.ATK + npc.BaseStats.MATK + npc.BaseStats.DEF + npc.BaseStats.HP;
                int setMain = match.BaseStats.ATK + match.BaseStats.MATK + match.BaseStats.DEF + match.BaseStats.HP;
                Assert.True(npcMain < setMain, $"{npc.Id} ({npcMain}) vs {match.Id} ({setMain})");
            }
        }
    }
}
