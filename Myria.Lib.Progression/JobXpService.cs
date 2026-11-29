namespace Myria.Lib.Core.Services
{
    /// <summary>
    /// XP and level calculations for job aspects (Skill, Knowledge, Fame).
    /// Levelling cost: XpForLevel(n) = n × XpCostBase (default linear, max level 100).
    /// Cumulative XP to reach level L = XpCostBase × (L-1) × L / 2.
    /// <para>
    /// <see cref="MaxLevel"/> is where the curves end (craft quality, fame and skill multipliers);
    /// the level actually reachable is <see cref="ReachableMaxLevel"/>, held down by the
    /// <see cref="LevelCap"/> (v0.3) - so raising the cap later unlocks the rest of each curve.
    /// </para>
    /// </summary>
    public static class JobXpService
    {
        public static int    MaxLevel      { get; set; } = 100;

        /// <summary>The highest level an aspect can reach now: <see cref="MaxLevel"/>, held down by the level cap.</summary>
        public static int ReachableMaxLevel => Math.Min(MaxLevel, LevelCap.Max);

        /// <summary>XP an aspect may hold: no more than reaching <see cref="ReachableMaxLevel"/> takes.</summary>
        public static long ClampXp(long totalXp) => Math.Clamp(totalXp, 0, TotalXpToReach(ReachableMaxLevel));
        public static long   XpCostBase    { get; set; } = 1_000;

        /// <summary>
        /// Added to 1.0 to produce the max Fame sell multiplier.
        /// Default 1.5 → multiplier scales from ×1.0 to ×2.5.
        /// </summary>
        public static double MaxFameBonus  { get; set; } = 1.5;

        /// <summary>
        /// Added to 1.0 to produce the max Skill gather/craft multiplier.
        /// Default 2.0 → multiplier scales from ×1.0 to ×3.0.
        /// </summary>
        public static double MaxSkillBonus { get; set; } = 2.0;

        /// <summary>
        /// Knowledge-level thresholds granting extra daily gather charges.
        /// Must be sorted ascending by Level. Default: (10,+1),(30,+2),(60,+3),(100,+4).
        /// </summary>
        public static (int Level, int Bonus)[] GatherBonusThresholds { get; set; } =
        {
            (10, 1), (30, 2), (60, 3), (100, 4)
        };

        /// <summary>
        /// Baseline max upgrade level when no gate threshold is met.
        /// Default: 2.
        /// </summary>
        public static int DefaultMaxUpgrade { get; set; } = 2;

        /// <summary>
        /// Knowledge-level gates controlling maximum equipment upgrade levels.
        /// Must be sorted ascending by Level. v0.3 (user 2026-11-29): +3 at 10, +4 at 30, +5 at 50 - the
        /// knowledge quests now reach 50, and the balance was tuned on +2 gear, so the steps up to the
        /// level-50 cap stay small; the higher gates wait for a higher cap.
        /// </summary>
        public static (int Level, int MaxUpgrade)[] UpgradeGates { get; set; } =
        {
            (10, 3), (30, 4), (50, 5), (75, 7), (100, 10)
        };

        // ── XP calculations ───────────────────────────────────────────────────────

        /// <summary>XP required to advance from level <paramref name="level"/> to the next.</summary>
        public static long XpForLevel(int level)
            => level >= ReachableMaxLevel ? long.MaxValue : level * XpCostBase;

        /// <summary>Cumulative XP required to reach exactly level <paramref name="level"/>.</summary>
        public static long TotalXpToReach(int level)
        {
            if (level <= 1) return 0;
            long n = level - 1;
            return XpCostBase * n * (n + 1) / 2;
        }

        /// <summary>Current level (1–MaxLevel) derived from total accumulated XP.</summary>
        public static int GetLevel(long totalXp)
        {
            int level = 1;
            while (level < ReachableMaxLevel && totalXp >= TotalXpToReach(level + 1))
                level++;
            return level;
        }

        /// <summary>XP earned within the current level.</summary>
        public static long XpInCurrentLevel(long totalXp)
            => totalXp - TotalXpToReach(GetLevel(totalXp));

        /// <summary>XP required to complete the current level.</summary>
        public static long XpForCurrentLevel(long totalXp)
        {
            int level = GetLevel(totalXp);
            return level >= ReachableMaxLevel ? 1 : XpForLevel(level);
        }

        /// <summary>Progress fraction (0.0–1.0) within the current level.</summary>
        public static double GetProgressFraction(long totalXp)
        {
            if (GetLevel(totalXp) >= ReachableMaxLevel) return 1.0;
            return (double)XpInCurrentLevel(totalXp) / XpForCurrentLevel(totalXp);
        }

        /// <summary>"1,200 / 3,400 XP" progress string, or "MAX" at max level.</summary>
        public static string FormatProgress(long totalXp)
        {
            if (GetLevel(totalXp) >= ReachableMaxLevel) return "MAX";
            return $"{XpInCurrentLevel(totalXp):N0} / {XpForCurrentLevel(totalXp):N0} XP";
        }

        // ── Multipliers ───────────────────────────────────────────────────────────

        /// <summary>
        /// Sell-value multiplier from Fame level.
        /// Scales linearly from ×1.0 (level 1) to ×(1.0 + MaxFameBonus) (max level).
        /// </summary>
        public static double GetFameMultiplier(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxLevel);
            return 1.0 + (clamped - 1) * (MaxFameBonus / (MaxLevel - 1));
        }

        /// <summary>Fame sell multiplier derived from accumulated Fame XP.</summary>
        public static double GetFameMultiplierFromXp(long fameXp)
            => GetFameMultiplier(GetLevel(fameXp));

        /// <summary>
        /// Multiplier applied to gathered amounts or crafted item stats.
        /// Scales linearly from ×1.0 (level 1) to ×(1.0 + MaxSkillBonus) (max level).
        /// </summary>
        public static double GetSkillMultiplier(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxLevel);
            return 1.0 + (clamped - 1) * (MaxSkillBonus / (MaxLevel - 1));
        }

        /// <summary>
        /// Quality of crafted (or master-upgraded) equipment from the crafter's skill level (v0.3):
        /// x1.0 at level 1 up to x(1 + MaxSkillBonus) = x3.0 at max level, on a convex curve - about
        /// x1.05 at 10, x1.3 at 30, x1.7 at 50, x2.4 at 80 - so the best gear comes from a master
        /// smith and a low-level smith adds little. (It used the linear gather multiplier.)
        /// </summary>
        public static double GetCraftQuality(int level)
        {
            int clamped = Math.Clamp(level, 1, MaxLevel);
            double t = (clamped - 1) / (double)(MaxLevel - 1);
            return 1.0 + CraftQualityMaxBonus * Math.Pow(t, CraftQualityExponent);
        }

        /// <summary>
        /// Craft quality at <see cref="MaxLevel"/> is 1 + this. v0.3: crafted gear is the shop gear of
        /// its tier at quality 1 (crafting level 1), so 0.72 puts a crafter at the level-50 cap at
        /// ~x1.25 - between the Rare (~x1.15) and Epic (~x1.3) dungeon sets of the same level. (It used
        /// to share MaxSkillBonus = 2, which would have made capped crafted gear outclass Epic sets.)
        /// </summary>
        public static double CraftQualityMaxBonus { get; set; } = 0.72;

        /// <summary>Shape of <see cref="GetCraftQuality"/>: 1 = linear, higher = slower early growth.</summary>
        public static double CraftQualityExponent { get; set; } = 1.5;

        public static double GetCraftQualityFromXp(long totalXp) => GetCraftQuality(GetLevel(totalXp));

        /// <summary>Skill multiplier derived from accumulated XP rather than a precomputed level.</summary>
        public static double GetSkillMultiplierFromXp(long totalXp)
            => GetSkillMultiplier(GetLevel(totalXp));

        /// <summary>
        /// Converts the skill multiplier into a concrete gathered integer amount using
        /// probabilistic rounding so progression feels smooth at every level.
        /// E.g. multiplier 1.7 → 70% chance of 2, 30% chance of 1.
        /// </summary>
        public static int ApplyGatherMultiplier(long skillXp)
        {
            double mult  = GetSkillMultiplierFromXp(skillXp);
            int    floor = (int)mult;
            return Random.Shared.NextDouble() < (mult - floor) ? floor + 1 : floor;
        }

        // ── Threshold lookups ─────────────────────────────────────────────────────

        /// <summary>
        /// Extra daily gather charges from knowledge level.
        /// Determined by <see cref="GatherBonusThresholds"/>.
        /// </summary>
        public static int GetGatherLimitBonus(int knowledgeLevel)
        {
            int bonus = 0;
            foreach (var (level, b) in GatherBonusThresholds)
                if (knowledgeLevel >= level) bonus = b;
            return bonus;
        }

        /// <summary>
        /// Maximum equipment upgrade level unlocked by the given knowledge level.
        /// Determined by <see cref="UpgradeGates"/> and <see cref="DefaultMaxUpgrade"/>.
        /// </summary>
        public static int GetMaxUpgradeLevel(int knowledgeLevel)
        {
            int max = DefaultMaxUpgrade;
            foreach (var (level, upgrade) in UpgradeGates)
                if (knowledgeLevel >= level) max = upgrade;
            return max;
        }
    }
}
